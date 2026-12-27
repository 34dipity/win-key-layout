using System.Runtime.InteropServices;
using KeyLayout.Core;

namespace KeyLayout.Windows;

public sealed record RuntimeStatus(Profile? Current, bool IsTrial, int SecondsLeft, StopReason Reason, bool Attached);

public sealed class DesktopRemapper : IDisposable
{
    private sealed record Request(long Generation, Action? Action, TaskCompletionSource<RuntimeStatus> Completion);
    private const int StopId = 0x4b4c;
    private readonly TrialSession session = new();
    private readonly Thread worker;
    private readonly Lock requestGate = new();
    private readonly Queue<Request> requests = new();
    private readonly TaskCompletionSource<uint> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Native.KeyboardHandler keyCallback;
    private readonly Native.FocusHandler focusCallback;
    private readonly Native.PowerHandler powerCallback;
    private volatile RuntimeStatus status = new(null, false, 0, StopReason.None, false);
    private InputRoute? route;
    private Foreground? foreground;
    private Profile? configured;
    private nint hook, focusHook, subscription;
    private nuint timer;
    private bool stopReserved;
    private long heartbeat;
    private long stopGeneration;
    private long appliedGeneration;
    private int disposed;
    private volatile bool suspended;
    private volatile bool ended;

    public DesktopRemapper()
    {
        keyCallback = OnKeyboard;
        focusCallback = OnFocus;
        powerCallback = OnPower;
        worker = new Thread(Work) { IsBackground = true, Name = "Key layout dispatch" };
        worker.Start();
    }

    public RuntimeStatus Status => status;
    public void Pulse()
    {
        long now = Now;
        long previous;
        do
        {
            previous = Volatile.Read(ref heartbeat);
            if (now <= previous || status.Current != null && now - previous >= TrialSession.HeartbeatTimeoutMs) return;
        }
        while (Interlocked.CompareExchange(ref heartbeat, now, previous) != previous);
    }

    public Task<RuntimeStatus> BeginAsync(Profile profile, int seconds) =>
        Submit(() => session.Begin(profile, seconds, Now, Reserve()));
    public Task<RuntimeStatus> ResumeAsync(Profile profile) => Submit(() => session.Resume(profile, Reserve()));
    public Task<RuntimeStatus> AdoptAsync() => Submit(() => session.Adopt(Now));
    public Task<RuntimeStatus> RestoreAsync() => Submit(session.Restore);
    public Task<RuntimeStatus> StopAsync() => Submit(null);

    private static long Now => (long)Native.GetTickCount64();

    private async Task<RuntimeStatus> Submit(Action? action)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        long generation = action == null ? Interlocked.Increment(ref stopGeneration) : Volatile.Read(ref stopGeneration);
        uint thread = await ready.Task.ConfigureAwait(false);
        var request = new Request(generation, action, new(TaskCreationOptions.RunContinuationsAsynchronously));
        Pulse();
        Enqueue(thread, request);
        return await request.Completion.Task.ConfigureAwait(false);
    }

    private void Enqueue(uint thread, Request request)
    {
        lock (requestGate)
        {
            if (ended || Native.PostThreadMessageW(thread, Native.Command, 0, 0) == 0)
            {
                throw new InvalidOperationException("入力処理を開始できません。");
            }
            requests.Enqueue(request);
        }
    }

    private Request? TakeRequest()
    {
        lock (requestGate) return requests.TryDequeue(out var request) ? request : null;
    }

    private void Work()
    {
        try
        {
            Native.PeekMessageW(out _, 0, 0, 0, 0);
            ready.SetResult(Native.GetCurrentThreadId());
            if (Volatile.Read(ref disposed) != 0) return;
            int result;
            while ((result = Native.GetMessageW(out var message, 0, 0, 0)) > 0)
            {
                if (message.Id == Native.Shutdown || Volatile.Read(ref disposed) != 0) return;
                if (message.Id == Native.Command)
                {
                    if (TakeRequest() is { } request) Process(request);
                    continue;
                }
                if (message.Id == Native.HotKey && message.WParam == StopId) CancelRequests(StopReason.Emergency);
                else if (message.Id != Native.Timer) Native.DispatchMessageW(in message);
                Update();
            }
            if (result < 0) CancelRequests(StopReason.SystemError);
        }
        catch (Exception)
        {
            CancelRequests(StopReason.SystemError);
        }
        finally
        {
            ended = true;
            ready.TrySetResult(0);
            if (session.Reason != StopReason.SystemError) session.Stop(StopReason.Manual);
            Release();
            Publish();
            while (TakeRequest() is { } request) request.Completion.TrySetResult(status);
        }
    }

    private void Process(Request request)
    {
        try
        {
            CheckHealth();
            if (request.Generation == appliedGeneration) request.Action?.Invoke();
            Update();
        }
        catch (Exception)
        {
            CancelRequests(StopReason.SystemError);
            Release();
            Publish();
        }
        request.Completion.TrySetResult(status);
    }

    private bool Reserve()
    {
        if (stopReserved) return true;
        stopReserved = Native.RegisterHotKey(0, StopId, 0x4003, 0x79) != 0;
        return stopReserved;
    }

    private void CancelRequests(StopReason reason)
    {
        appliedGeneration = Interlocked.Increment(ref stopGeneration);
        session.Stop(reason);
    }

    private void CheckHealth()
    {
        long generation = Volatile.Read(ref stopGeneration);
        if (appliedGeneration != generation)
        {
            appliedGeneration = generation;
            session.Stop(StopReason.Manual);
            Release();
        }
        if (suspended)
        {
            suspended = false;
            CancelRequests(StopReason.Suspended);
        }
        bool active = session.Current != null;
        session.Check(Now, Interlocked.Read(ref heartbeat));
        if (active && session.Reason == StopReason.Disconnected) appliedGeneration = Interlocked.Increment(ref stopGeneration);
    }

    private void Update()
    {
        CheckHealth();
        if (session.Current != configured)
        {
            Detach();
            configured = session.Current;
            foreground = null;
            route = null;
            if (configured != null)
            {
                foreground = new Foreground(configured.Target, Permitted);
                route = new InputRoute(configured, foreground);
                if (!StartTimer()) CancelRequests(StopReason.Unavailable);
            }
        }
        else if (session.IsTrial != status.IsTrial) route?.Invalidate();
        if (session.Current != null && foreground != null && route != null)
        {
            var previousWindow = foreground.Window;
            uint previousProcess = foreground.ProcessId;
            foreground.Refresh();
            uint process = foreground.ProcessId;
            if (process == 0 || previousWindow != foreground.Window || previousProcess != process) Detach();
            if (session.Current != null && process != 0 && hook == 0 && !Attach(process)) CancelRequests(StopReason.Unavailable);
            if (hook != 0) route.Tick(Native.EventTime);
            if (route.Failed) CancelRequests(StopReason.SendFailure);
        }
        if (session.Current == null) Release();
        Publish();
    }

    private bool Permitted() => !suspended && Volatile.Read(ref disposed) == 0
        && appliedGeneration == Volatile.Read(ref stopGeneration)
        && session.Current != null && Now - Interlocked.Read(ref heartbeat) < TrialSession.HeartbeatTimeoutMs
        && (!session.IsTrial || session.SecondsLeft(Now) > 0);

    private bool StartTimer()
    {
        if (timer != 0) return true;
        var power = new Native.PowerSubscription { Callback = Marshal.GetFunctionPointerForDelegate(powerCallback) };
        if (Native.PowerRegisterSuspendResumeNotification(2, in power, out subscription) != 0) return false;
        timer = Native.SetTimer(0, 0, 10, 0);
        return timer != 0;
    }

    private bool Attach(uint process)
    {
        focusHook = Native.SetWinEventHook(Native.FocusEvent, Native.FocusEvent, 0,
            Marshal.GetFunctionPointerForDelegate(focusCallback), process, 0, 0);
        if (focusHook == 0) return false;
        hook = Native.SetWindowsHookExW(13, Marshal.GetFunctionPointerForDelegate(keyCallback), Native.GetModuleHandleW(0), 0);
        return hook != 0;
    }

    private void Detach()
    {
        route?.Invalidate();
        if (hook != 0 && Native.UnhookWindowsHookEx(hook) == 0) CancelRequests(StopReason.SystemError);
        if (focusHook != 0 && Native.UnhookWinEvent(focusHook) == 0) CancelRequests(StopReason.SystemError);
        hook = focusHook = 0;
    }

    private void Release()
    {
        Detach();
        configured = null;
        foreground = null;
        route = null;
        if (subscription != 0 && Native.PowerUnregisterSuspendResumeNotification(subscription) != 0) CancelRequests(StopReason.SystemError);
        if (timer != 0 && Native.KillTimer(0, timer) == 0) CancelRequests(StopReason.SystemError);
        if (stopReserved && Native.UnregisterHotKey(0, StopId) == 0) CancelRequests(StopReason.SystemError);
        subscription = 0;
        timer = 0;
        stopReserved = false;
    }

    private void Publish()
    {
        int seconds = session.SecondsLeft(Now);
        bool attached = hook != 0 && route?.RefreshFocus() == true;
        if (status.Current != session.Current || status.IsTrial != session.IsTrial || status.SecondsLeft != seconds
            || status.Reason != session.Reason || status.Attached != attached)
        {
            status = new(session.Current, session.IsTrial, seconds, session.Reason, attached);
        }
    }

    private uint OnPower(nint context, uint type, nint setting)
    {
        suspended = true;
        return 0;
    }

    private void OnFocus(nint handle, uint id, nint window, int obj, int child, uint thread, uint time)
    {
        if (handle == focusHook) route?.Invalidate();
    }

    private nint OnKeyboard(int code, nuint message, nint data)
    {
        try
        {
            if (code == 0 && route?.RefreshFocus() == true)
            {
                var input = Marshal.PtrToStructure<Native.KeyboardEvent>(data);
                if ((input.Flags & Native.Injected) == 0)
                {
                    bool down = message is Native.KeyDown or Native.SystemKeyDown;
                    var key = Keyboard.Position(input.ScanCode, (input.Flags & 1) != 0);
                    bool blocked = route.KeyEvent(key, down, Native.EventTime, down ? ModifiersHeld() : Modifiers.None);
                    if (route.Failed) CancelRequests(StopReason.SendFailure);
                    if (blocked) return 1;
                }
            }
        }
        catch (Exception)
        {
            CancelRequests(StopReason.SystemError);
        }
        return Native.CallNextHookEx(0, code, message, data);
    }

    private static Modifiers ModifiersHeld()
    {
        static bool Down(int key) => Native.GetAsyncKeyState(key) < 0;
        return (Down(0x10) ? Modifiers.Shift : 0) | (Down(0x11) ? Modifiers.Control : 0)
            | (Down(0x12) ? Modifiers.Alt : 0) | (Down(0x5b) || Down(0x5c) ? Modifiers.Windows : 0);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        bool started = ready.Task.Wait(TimeSpan.FromSeconds(2));
        bool signaled = started && (ended || Native.PostThreadMessageW(ready.Task.Result, Native.Shutdown, 0, 0) != 0);
        if (!started || !worker.Join(TimeSpan.FromSeconds(2)) || !signaled)
        {
            status = new(null, false, 0, StopReason.SystemError, false);
        }
        GC.SuppressFinalize(this);
    }
}
