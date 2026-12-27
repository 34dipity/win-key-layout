using System.Diagnostics;
using System.Globalization;
using Axe.Windows.Automation;
using FlaUI.UIA3;
using KeyLayout.Windows;

namespace KeyLayout.Probe;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args is ["--interactive", "receiver"]) return ImeProbe.Receiver();
        if (args is ["--interactive", "ime"]) return ImeProbe.Verify();
        if (args is ["--interactive", "scan", var id]) return Scan(int.Parse(id, CultureInfo.InvariantCulture));
        if (args is ["--interactive", "keys", var pid]) return Press(int.Parse(pid, CultureInfo.InvariantCulture));
        Console.Error.WriteLine("Use --interactive and a probe command only on a dedicated test desktop.");
        return 2;
    }

    private static int Press(int id)
    {
        using var process = Process.GetProcessById(id);
        if (process.ProcessName != "KeyLayoutStudio" || process.MainWindowHandle == 0) throw new InvalidOperationException();
        using var automation = new UIA3Automation();
        var window = automation.FromHandle(process.MainWindowHandle);
        if (Native.GetForegroundWindow() != process.MainWindowHandle) throw new InvalidOperationException("Select the practice window first.");
        var pad = window.FindFirstDescendant(c => c.ByAutomationId("PracticePad")) ?? throw new InvalidOperationException("Missing PracticePad.");
        var output = window.FindFirstDescendant(c => c.ByAutomationId("PracticeText")) ?? throw new InvalidOperationException("Missing PracticeText.");
        var clear = window.FindFirstDescendant(c => c.ByAutomationId("ClearText")) ?? throw new InvalidOperationException("Missing ClearText.");
        var input = new WindowsTransport();
        Packet k = new(0, 0x25, 8), a = new(0, 0x1e, 8);
        Packet releaseK = new(0, 0x25, 10), releaseA = new(0, 0x1e, 10);
        void Expect(string expected, params Packet[] keys)
        {
            if (Native.GetForegroundWindow() != process.MainWindowHandle) throw new InvalidOperationException("The practice window lost focus.");
            clear.Patterns.Invoke.Pattern.Invoke();
            Thread.Sleep(150);
            if (!pad.Properties.HasKeyboardFocus.Value || Native.GetForegroundWindow() != process.MainWindowHandle)
            {
                throw new InvalidOperationException("The practice area must have keyboard focus.");
            }
            if (input.Send(keys) != keys.Length) throw new InvalidOperationException("Incomplete test input.");
            if (!SpinWait.SpinUntil(() => output.Name == expected, TimeSpan.FromSeconds(2)))
            {
                throw new InvalidOperationException($"Expected {expected}, got {output.Name}.");
            }
            Console.WriteLine($"Practice output matched {expected}.");
        }
        Expect("いの", new(0x4b, 0, 0), new(0x4b, 0, 2), new(0x41, 0, 0), new(0x41, 0, 2));
        Expect("いの", k, releaseK, a, releaseA);
        Expect("ほ", k, a, releaseK, releaseA);
        Expect("ほ", a, k, releaseA, releaseK);
        return 0;
    }

    private static int Scan(int id)
    {
        using var process = Process.GetProcessById(id);
        if (process.ProcessName != "KeyLayoutStudio" || process.MainWindowHandle == 0) throw new InvalidOperationException();
        using var automation = new UIA3Automation();
        var root = automation.FromHandle(process.MainWindowHandle);
        var controls = root.FindAllDescendants();
        int count = 0, failures = 0;
        foreach (var item in controls.Where(item => item.Properties.IsKeyboardFocusable.ValueOrDefault && !item.IsOffscreen))
        {
            if (item.ControlType is not (FlaUI.Core.Definitions.ControlType.Button
                or FlaUI.Core.Definitions.ControlType.Edit or FlaUI.Core.Definitions.ControlType.ComboBox)) continue;
            count++;
            if (string.IsNullOrEmpty(item.Properties.Name.ValueOrDefault)
                || string.IsNullOrEmpty(item.Properties.AutomationId.ValueOrDefault))
            {
                Console.WriteLine($"Unnamed control {item.ControlType} {item.ClassName} {item.AutomationId} {item.Name}");
                failures++;
            }
        }
        if (count < 5) throw new InvalidOperationException("Missing focusable controls.");
        var config = Config.Builder.ForProcessId(id).WithOutputFileFormat(OutputFileFormat.None).Build();
        var output = ScannerFactory.CreateScanner(config).Scan(null);
        if (output.WindowScanOutputs.Count == 0) throw new InvalidOperationException("No window was scanned.");
        foreach (var window in output.WindowScanOutputs)
        {
            failures += window.ErrorCount;
            foreach (var error in window.Errors)
            {
                Console.WriteLine($"{error.Rule.Description} {string.Join(", ", error.Element.Properties.Select(p => $"{p.Key}={p.Value}"))}");
            }
        }
        Console.WriteLine($"{controls.Length} elements, {count} focusable controls, {failures} failures.");
        return failures == 0 ? 0 : 1;
    }
}
