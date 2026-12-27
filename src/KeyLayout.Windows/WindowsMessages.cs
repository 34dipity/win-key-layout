using System.Runtime.InteropServices;

namespace KeyLayout.Windows;

internal static partial class Native
{
    internal const uint Timer = 0x0113;
    internal const uint HotKey = 0x0312;
    internal const uint Command = 0x8001;
    internal const uint Shutdown = 0x8002;
    internal const uint FocusEvent = 0x8005;
    internal const uint KeyDown = 0x0100;
    internal const uint SystemKeyDown = 0x0104;
    internal const uint Injected = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    internal struct Message
    {
        internal nint Window;
        internal uint Id;
        internal nuint WParam;
        internal nint LParam;
        internal uint Time;
        internal int X, Y;
        internal uint Private;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct KeyboardEvent
    {
        internal uint VirtualKey, ScanCode, Flags, Time;
        internal nuint Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GuiInfo
    {
        internal int Size;
        internal uint Flags;
        internal nint Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        internal int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PowerSubscription
    {
        internal nint Callback, Context;
    }

    internal delegate nint KeyboardHandler(int code, nuint message, nint data);
    internal delegate void FocusHandler(nint hook, uint id, nint window, int obj, int child, uint thread, uint time);
    internal delegate uint PowerHandler(nint context, uint type, nint setting);
}
