using System.Diagnostics;
using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace KeyLayout.Windows;

internal static partial class Native
{
    internal static long EventTime => (long)Stopwatch.GetElapsedTime(0).TotalMilliseconds;

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial nint SetWindowsHookExW(int id, nint procedure, nint module, uint thread);
    [LibraryImport("user32.dll")]
    internal static partial nint CallNextHookEx(nint hook, int code, nuint message, nint data);
    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial int UnhookWindowsHookEx(nint hook);
    [LibraryImport("kernel32.dll")]
    internal static partial nint GetModuleHandleW(nint moduleName);

    [LibraryImport("user32.dll")]
    internal static partial nint SetWinEventHook(uint first, uint last, nint library, nint callback, uint process, uint thread, uint flags);
    [LibraryImport("user32.dll")]
    internal static partial int UnhookWinEvent(nint hook);

    [LibraryImport("user32.dll")]
    internal static partial int RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [LibraryImport("user32.dll")]
    internal static partial int UnregisterHotKey(nint hwnd, int id);

    [LibraryImport("user32.dll")]
    internal static partial nint GetForegroundWindow();
    [LibraryImport("user32.dll")]
    internal static partial uint GetWindowThreadProcessId(nint window, out uint process);
    [LibraryImport("user32.dll")]
    internal static partial int GetGUIThreadInfo(uint thread, ref GuiInfo info);
    [LibraryImport("user32.dll")]
    internal static partial nint GetKeyboardLayout(uint thread);
    [LibraryImport("user32.dll")]
    internal static partial short GetAsyncKeyState(int key);

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetCurrentThreadId();
    [LibraryImport("user32.dll")]
    internal static partial int PeekMessageW(out Message message, nint window, uint first, uint last, uint flags);
    [LibraryImport("user32.dll")]
    internal static partial int GetMessageW(out Message message, nint window, uint first, uint last);
    [LibraryImport("user32.dll")]
    internal static partial int PostThreadMessageW(uint thread, uint id, nuint wParam, nint lParam);
    [LibraryImport("user32.dll")]
    internal static partial nint DispatchMessageW(in Message message);
    [LibraryImport("user32.dll")]
    internal static partial nuint SetTimer(nint window, nuint id, uint interval, nint procedure);
    [LibraryImport("user32.dll")]
    internal static partial int KillTimer(nint window, nuint id);

    [LibraryImport("powrprof.dll")]
    internal static partial uint PowerRegisterSuspendResumeNotification(uint flags, in PowerSubscription subscription, out nint handle);
    [LibraryImport("powrprof.dll")]
    internal static partial uint PowerUnregisterSuspendResumeNotification(nint handle);

    [LibraryImport("kernel32.dll")]
    internal static partial ulong GetTickCount64();
}

internal sealed partial class WindowsTransport : ITransport
{
    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint SendInput(uint count, ReadOnlySpan<Packet> packets, int size);

    [LibraryImport("user32.dll")]
    private static partial short VkKeyScanExW(ushort symbol, nint language);

    public short Translate(char symbol, nint language) => VkKeyScanExW(symbol, language);

    public int Send(ReadOnlySpan<Packet> keys) =>
        (int)SendInput((uint)keys.Length, keys, Marshal.SizeOf<Packet>());
}
