using System.Runtime.InteropServices;
using KeyLayout.Core;

namespace KeyLayout.Windows;

internal sealed class Foreground(string target, Func<bool> permitted) : IInputPort
{
    private readonly KeySender sender = new(new WindowsTransport());
    private nint window;
    private uint process;
    private bool eligible;
    internal uint ProcessId => eligible ? process : 0;
    internal nint Window => window;

    internal void Refresh()
    {
        nint current = Native.GetForegroundWindow();
        Native.GetWindowThreadProcessId(current, out uint id);
        if (current == window && id == process) return;
        window = current;
        process = id;
        eligible = false;
        if (window == 0 || id == 0 || id == Environment.ProcessId) return;
        eligible = TargetApp.Matches(id, target);
    }

    public Focus? ReadFocus()
    {
        if (!eligible || !permitted() || Native.GetForegroundWindow() != window) return null;
        uint thread = Native.GetWindowThreadProcessId(window, out uint id);
        if (thread == 0 || id != process) return null;
        var gui = new Native.GuiInfo { Size = Marshal.SizeOf<Native.GuiInfo>() };
        if (Native.GetGUIThreadInfo(thread, ref gui) == 0 || gui.Active != window || gui.Focus == 0
            || gui.MenuOwner != 0 || gui.MoveSize != 0) return null;
        uint inputThread = Native.GetWindowThreadProcessId(gui.Focus, out uint child);
        if (child != process || inputThread == 0) return null;
        nint language = Native.GetKeyboardLayout(inputThread);
        return language == 0 ? null : new Focus(window, gui.Focus, id, inputThread, language);
    }

    public bool TrySend(Focus destination, Profile profile, Decision decision)
    {
        if (ReadFocus() != destination) return false;
        return sender.Send(decision, profile.Layout.Script, destination.Language);
    }
}
