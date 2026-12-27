using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using KeyLayout.Core;
using KeyLayout.Windows;
using Key = KeyLayout.Core.Key;

namespace KeyLayout.Probe;

internal static partial class ImeProbe
{
    [LibraryImport("imm32.dll")]
    private static partial nint ImmGetContext(nint window);
    [LibraryImport("imm32.dll")]
    private static partial int ImmReleaseContext(nint window, nint context);
    [LibraryImport("imm32.dll")]
    private static partial int ImmGetCompositionStringW(nint context, uint type, Span<ushort> text, uint bytes);

    private sealed class TestField : TextBox
    {
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x010f && (m.LParam & 8) != 0)
            {
                var context = ImmGetContext(Handle);
                if (context != 0)
                {
                    try
                    {
                        Span<ushort> buffer = stackalloc ushort[16];
                        int length = ImmGetCompositionStringW(context, 8, buffer, 32);
                        if (length is > 0 and <= 32) Announce(MemoryMarshal.Cast<ushort, char>(buffer)[..(length / 2)], "pending");
                    }
                    finally
                    {
                        if (ImmReleaseContext(Handle, context) == 0) Console.WriteLine("release failed");
                    }
                }
            }
            base.WndProc(ref m);
            if (m.Msg == 0x010e) Console.WriteLine("end");
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Announce(Text, "text");
        }

        private static void Announce(ReadOnlySpan<char> value, string change)
        {
            string code = value switch
            {
                "ほ" => "ho",
                "いの" => "ino",
                "ヴ" => "vu",
                "ゔ" => "hiragana-vu",
                "を" => "wo",
                "う" => "u",
                "ho" => "direct",
                "" => "empty",
                _ => "other"
            };
            Console.WriteLine($"{change} {code}");
        }
    }

    internal static int Receiver()
    {
        ApplicationConfiguration.Initialize();
        using var form = new Form { Text = "Key Layout Studio IME test", StartPosition = FormStartPosition.CenterScreen, ClientSize = new Size(460, 96) };
        using var field = new TestField { Name = "ImeFixture", AccessibleName = "ImeFixture", Dock = DockStyle.Top, ImeMode = ImeMode.Hiragana };
        using var note = new Label { Dock = DockStyle.Bottom, Height = 56, Text = "Temporary test field for Japanese composition.\nThe test stops if the window loses keyboard focus." };
        using var close = new System.Windows.Forms.Timer { Interval = 45000 };
        close.Tick += (_, _) => form.Close();
        form.Controls.Add(field);
        form.Controls.Add(note);
        form.Shown += (_, _) =>
        {
            close.Start();
            Console.WriteLine($"ready {field.Handle} {form.Handle} {InputLanguage.CurrentInputLanguage.Culture.Name} {field.ImeMode}/{form.Visible}/{field.Focused}");
        };
        Application.Run(form);
        return 0;
    }

    internal static int Verify()
    {
        string executable = Environment.ProcessPath ?? throw new InvalidOperationException();
        if (!executable.EndsWith("KeyLayout.Probe.exe", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException();
        using var child = Process.Start(new ProcessStartInfo(executable, "--interactive receiver")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true
        }) ?? throw new InvalidOperationException("Missing probe.");
        try
        {
            string[] parts = Read(child).Split(' ');
            if (parts is not ["ready", _, _, "ja-JP", _]) throw new InvalidOperationException("The test requires Japanese input.");
            nint field = nint.Parse(parts[1], CultureInfo.InvariantCulture);
            nint window = nint.Parse(parts[2], CultureInfo.InvariantCulture);
            bool Permitted() => !child.HasExited && Native.GetForegroundWindow() == window
                && Native.GetWindowThreadProcessId(window, out uint id) != 0 && id == child.Id;
            var port = new Foreground(executable, Permitted);
            Console.WriteLine("Waiting for the temporary IME test field to become active.");
            if (!SpinWait.SpinUntil(() =>
            {
                port.Refresh();
                return port.ReadFocus()?.Control == field;
            }, TimeSpan.FromSeconds(30)))
            {
                Console.WriteLine($"Active={Permitted()}, target={port.ProcessId == child.Id}, field={port.ReadFocus()?.Control == field}.");
                throw new InvalidOperationException("The receiver must be active.");
            }
            void Guard()
            {
                if (port.ReadFocus() is not { } focus || focus.Control != field || focus.Process != child.Id)
                {
                    throw new InvalidOperationException("The receiver lost focus.");
                }
            }
            Thread.Sleep(500);
            Guard();
            using var worker = new DesktopRemapper();
            var profile = new Profile(executable, Board.Jis, Presets.Practice);
            var started = worker.BeginAsync(profile, 60).GetAwaiter().GetResult();
            if (!started.Attached) throw new InvalidOperationException($"Failed to attach to fixture. {started.Reason}");
            var route = new InputRoute(profile, port);
            void Stroke(Key key, bool down, long now)
            {
                Guard();
                if (!route.KeyEvent(key, down, now) || route.Failed) throw new InvalidOperationException("The route rejected the test.");
            }
            void Send(ushort key)
            {
                Guard();
                if (new WindowsTransport().Send([new(key, 0, 0), new(key, 0, 2)]) != 2) throw new InvalidOperationException("Incomplete input.");
            }
            void Expect(string value)
            {
                for (int i = 0; i < 40; i++)
                {
                    worker.Pulse();
                    var message = Read(child);
                    if (message == value) return;
                    if (message is "text direct" or "release failed") break;
                }
                throw new InvalidOperationException($"Missing {value}.");
            }
            void Finish(string pending, string? committed)
            {
                List<string> notifications = [pending];
                for (int i = 0; i < 40; i++)
                {
                    worker.Pulse();
                    var message = Read(child);
                    notifications.Add(message);
                    if (CompositionCheck.Accepts(notifications, pending, committed)) return;
                    if (message is "text direct" or "release failed") break;
                }
                throw new InvalidOperationException("Incomplete composition.");
            }
            Stroke(Key.K, true, 0);
            Stroke(Key.A, true, 12);
            Stroke(Key.K, false, 53);
            Stroke(Key.A, false, 60);
            Expect("pending ho");
            Send(0x1b);
            Finish("pending ho", null);
            Stroke(Key.K, true, 200);
            Stroke(Key.K, false, 210);
            Stroke(Key.A, true, 230);
            Stroke(Key.A, false, 240);
            Expect("pending ino");
            Send(0x0d);
            Finish("pending ino", "text ino");
            var ended = worker.RestoreAsync().GetAwaiter().GetResult();
            if (ended.Current != null || ended.Attached) throw new InvalidOperationException("The fixture did not detach.");
        }
        finally
        {
            if (!child.HasExited) child.CloseMainWindow();
            if (!child.WaitForExit(47000)) Console.Error.WriteLine("The fixture is still open.");
        }
        if (!child.HasExited) return 1;
        Console.WriteLine("IME composition, cancellation, commitment, and restoration passed.");
        return 0;
    }

    private static string Read(Process child)
    {
        string line = child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(4)).GetAwaiter().GetResult()
            ?? throw new InvalidOperationException("The receiver exited.");
        Console.WriteLine(line);
        return line;
    }
}
