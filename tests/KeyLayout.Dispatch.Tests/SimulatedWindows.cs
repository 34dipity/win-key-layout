using System.Runtime.InteropServices;

namespace KeyLayout.Windows;

internal static partial class Native
{
    internal static SimulatedDesktop Desktop { get; set; } = new();
    internal static long EventTime => Desktop.Now;
    internal static ulong GetTickCount64()
    {
        ulong reading = (ulong)Desktop.Now;
        var after = Desktop.AfterClockRead;
        Desktop.AfterClockRead = null;
        after?.Invoke();
        return reading;
    }
    internal static nint GetModuleHandleW(nint moduleName) => 1;
    internal static uint GetCurrentThreadId() => 123;
    internal static int PeekMessageW(out Message message, nint window, uint first, uint last, uint flags)
    {
        Desktop.Worker = Thread.CurrentThread;
        Desktop.Check(Fault.Start);
        message = default;
        return 0;
    }

    internal static int GetMessageW(out Message message, nint window, uint first, uint last) => Desktop.Read(out message);
    internal static int PostThreadMessageW(uint thread, uint id, nuint wParam, nint lParam) =>
        thread == 123 && Desktop.Post(id) ? 1 : 0;
    internal static nint DispatchMessageW(in Message message) => 0;
    internal static nint GetForegroundWindow() => Desktop.Window;

    internal static uint GetWindowThreadProcessId(nint window, out uint process)
    {
        if (window == Desktop.Window)
        {
            process = Desktop.Process;
            return Desktop.WindowThread;
        }
        process = Desktop.ChildProcess ?? Desktop.Process;
        return Desktop.InputThread;
    }

    internal static int GetGUIThreadInfo(uint thread, ref GuiInfo info)
    {
        if (Desktop.GuiUnavailable || info.Size != Marshal.SizeOf<GuiInfo>() || thread != Desktop.WindowThread) return 0;
        info.Active = Desktop.Active ?? Desktop.Window;
        info.Focus = Desktop.Control;
        info.MenuOwner = Desktop.MenuOwner;
        info.MoveSize = Desktop.MoveSize;
        return 1;
    }

    internal static nint GetKeyboardLayout(uint thread) => thread == Desktop.InputThread ? Desktop.Layout : 0;
    internal static short GetAsyncKeyState(int key) => key == Desktop.Modifier ? short.MinValue : (short)0;
    internal static nint CallNextHookEx(nint hook, int code, nuint message, nint data) => 0;

    internal static nint SetWindowsHookExW(int id, nint procedure, nint module, uint thread)
    {
        if (id != 13 || !Desktop.Acquire(Resource.Keyboard)) return 0;
        Desktop.Keyboard = Marshal.GetDelegateForFunctionPointer<KeyboardHandler>(procedure);
        return 41;
    }

    internal static int UnhookWindowsHookEx(nint hook)
    {
        Desktop.Keyboard = null;
        return hook == 41 && Desktop.Release(Resource.Keyboard) ? 1 : 0;
    }

    internal static nint SetWinEventHook(uint first, uint last, nint library, nint callback, uint process, uint thread, uint flags)
    {
        if (first != FocusEvent || last != FocusEvent || !Desktop.Acquire(Resource.Focus)) return 0;
        Desktop.ObservedProcesses.Add(process);
        Desktop.Focus = Marshal.GetDelegateForFunctionPointer<FocusHandler>(callback);
        return 42;
    }

    internal static int UnhookWinEvent(nint hook)
    {
        Desktop.Focus = null;
        return hook == 42 && Desktop.Release(Resource.Focus) ? 1 : 0;
    }

    internal static int RegisterHotKey(nint hwnd, int id, uint modifiers, uint key)
    {
        Desktop.ShortcutId = id;
        Desktop.Shortcut = (modifiers, key);
        return Desktop.Acquire(Resource.Shortcut) ? 1 : 0;
    }

    internal static int UnregisterHotKey(nint hwnd, int id) =>
        id == Desktop.ShortcutId && Desktop.Release(Resource.Shortcut) ? 1 : 0;

    internal static nuint SetTimer(nint window, nuint id, uint interval, nint procedure) =>
        interval > 0 && Desktop.Acquire(Resource.Timer) ? 43u : 0u;

    internal static int KillTimer(nint window, nuint id) => id == 43 && Desktop.Release(Resource.Timer) ? 1 : 0;

    internal static uint PowerRegisterSuspendResumeNotification(uint flags, in PowerSubscription subscription, out nint handle)
    {
        handle = 0;
        if (flags != 2 || !Desktop.Acquire(Resource.Power)) return 1;
        Desktop.Power = Marshal.GetDelegateForFunctionPointer<PowerHandler>(subscription.Callback);
        handle = 44;
        return 0;
    }

    internal static uint PowerUnregisterSuspendResumeNotification(nint handle)
    {
        Desktop.Power = null;
        return handle == 44 && Desktop.Release(Resource.Power) ? 0u : 1u;
    }
}
