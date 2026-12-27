using System.Runtime.InteropServices;
using KeyLayout.Windows;

namespace KeyLayout.Tests;

[TestClass]
public sealed class DesktopTests
{
    [TestMethod]
    public void NativeLayoutsMatchTheWindowsX64Contract()
    {
        Assert.AreEqual(8, IntPtr.Size);
        Assert.AreEqual(40, Marshal.SizeOf<Packet>());
        Assert.AreEqual(24, Marshal.SizeOf<Native.KeyboardEvent>());
        Assert.AreEqual(72, Marshal.SizeOf<Native.GuiInfo>());
        Assert.AreEqual(48, Marshal.SizeOf<Native.Message>());
    }
}
