using System.Runtime.InteropServices;
using System.Threading.Channels;

namespace KeyLayout.Windows;

public enum Resource { Shortcut, Power, Timer, Focus, Keyboard }

internal enum Fault { Start, Lookup, Send }

internal sealed class SimulatedDesktop
{
    private sealed record Step(Native.Message Message, Action? Deliver = null, TaskCompletionSource? Acknowledge = null, int Result = 1);

    private readonly Channel<Step> messages = Channel.CreateBounded<Step>(128);
    private TaskCompletionSource? previous;

    internal long Now { get; set; } = 10_000;
    internal Action? AfterClockRead { get; set; }
    internal nint Window { get; set; } = 1;
    internal nint Control { get; set; } = 2;
    internal nint Layout { get; set; } = 3;
    internal nint MenuOwner { get; set; }
    internal nint MoveSize { get; set; }
    internal nint? Active { get; set; }
    internal uint Process { get; set; } = 54321;
    internal uint? ChildProcess { get; set; }
    internal uint InputThread { get; set; } = 12;
    internal uint WindowThread { get; set; } = 11;
    internal bool GuiUnavailable { get; set; }
    internal string Target { get; set; } = "Writer";
    internal int Modifier { get; set; }
    internal Fault? Fault { get; set; }
    internal bool RejectPost { get; set; }
    internal bool RejectShutdown { get; set; }
    internal Resource? Failure { get; set; }
    internal Resource? ReleaseError { get; set; }
    internal int SendLimit { get; set; } = 64;
    internal HashSet<Resource> Held { get; } = [];
    internal List<Resource> Released { get; } = [];
    internal List<Packet[]> Sent { get; } = [];
    internal List<uint> ObservedProcesses { get; } = [];
    internal Native.KeyboardHandler? Keyboard { get; set; }
    internal Native.FocusHandler? Focus { get; set; }
    internal Native.PowerHandler? Power { get; set; }
    internal Thread? Worker { get; set; }
    internal int ShortcutId { get; set; }
    internal (uint Modifiers, uint Key) Shortcut { get; set; }

    internal void Check(Fault operation)
    {
        if (Fault == operation) throw new InvalidOperationException(operation.ToString());
    }

    internal bool Acquire(Resource resource) => Failure != resource && Held.Add(resource);

    internal bool Release(Resource resource)
    {
        Released.Add(resource);
        return Held.Remove(resource) && ReleaseError != resource;
    }

    internal bool Post(uint id)
    {
        if (RejectShutdown && id == Native.Shutdown)
        {
            messages.Writer.TryWrite(new(new Native.Message { Id = Native.Timer }));
            return false;
        }
        return !(RejectPost && id == Native.Command) && messages.Writer.TryWrite(new(new Native.Message { Id = id }));
    }

    internal int Read(out Native.Message message)
    {
        previous?.TrySetResult();
        var step = messages.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
        previous = step.Acknowledge;
        message = step.Message;
        step.Deliver?.Invoke();
        return step.Result;
    }

    internal bool EndLoop(int result, Action? beforeExit = null)
    {
        return messages.Writer.TryWrite(new(default, beforeExit, Result: result)) && Worker!.Join(TimeSpan.FromSeconds(3));
    }

    internal Task Dispatch(uint id = Native.Timer, nuint argument = 0, Action? deliver = null)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!messages.Writer.TryWrite(new(new Native.Message { Id = id, WParam = argument }, deliver, done)))
        {
            throw new InvalidOperationException("The simulated message queue is full.");
        }
        return done.Task.WaitAsync(TimeSpan.FromSeconds(4));
    }

    internal async Task<bool> Press(Key key, bool down = true, uint flags = 0, int code = 0, bool system = false)
    {
        nint result = 0;
        await Dispatch(deliver: () =>
        {
            var input = new Native.KeyboardEvent { ScanCode = (uint)key, Flags = flags };
            nint data = Marshal.AllocHGlobal(Marshal.SizeOf<Native.KeyboardEvent>());
            try
            {
                Marshal.StructureToPtr(input, data, false);
                uint message = down ? system ? Native.SystemKeyDown : Native.KeyDown : 0x0101;
                result = Keyboard!(code, message, data);
            }
            finally
            {
                Marshal.FreeHGlobal(data);
            }
        });
        return result == 1;
    }
}

internal static class TargetApp
{
    internal static bool Matches(uint id, string target)
    {
        Native.Desktop.Check(Fault.Lookup);
        return id == Native.Desktop.Process && string.Equals(Native.Desktop.Target, target, StringComparison.OrdinalIgnoreCase);
    }
}

internal sealed class WindowsTransport : ITransport
{
    public short Translate(char symbol, nint language) => -1;

    public int Send(ReadOnlySpan<Packet> keys)
    {
        Native.Desktop.Check(Fault.Send);
        Native.Desktop.Sent.Add(keys.ToArray());
        return Math.Min(keys.Length, Native.Desktop.SendLimit);
    }
}
