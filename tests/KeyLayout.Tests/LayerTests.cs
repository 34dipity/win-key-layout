using System.Text.Json;
using KeyLayout.Windows;

namespace KeyLayout.Tests;

[TestClass]
public sealed class LayerTests
{
    private static Layout Sequential => new("Two steps", Script.Kana, 60, new Dictionary<Gesture, string>
    {
        [new(Key.E)] = "し",
        [new(Key.A)] = "は",
        [Gesture.Sequence(Key.D, Key.E)] = "ほ"
    });

    private static Layout Accents => new("Accents", Script.Text, 60, new Dictionary<Gesture, string>
    {
        [new(Key.D2)] = "é",
        [Gesture.Shift(Key.D2)] = "2",
        [new(Key.Q)] = "あ",
        [new(Key.Backquote)] = "²",
        [new(Key.IntlBackslash)] = "<"
    });

    [TestMethod]
    public void PrefixSurvivesReleaseButNeverRepeatsOrLeaks()
    {
        var session = new PracticeSession(Sequential);
        Assert.IsTrue(session.Down(Key.D, 0));
        Assert.IsTrue(session.Down(Key.D, 10));
        Assert.IsTrue(session.Up(Key.D, 20));
        session.Advance(5000);
        Assert.AreEqual("", session.Text);
        Assert.AreEqual(Key.D, session.Prefix);
        session.Down(Key.E, 5001);
        session.Up(Key.E, 5100);
        Assert.AreEqual("ほ", session.Text);
        Assert.IsTrue(session.IsIdle);
        session.Down(Key.D, 5200);
        session.Up(Key.D, 5210);
        session.Blur();
        session.Down(Key.E, 5500);
        session.Up(Key.E, 5510);
        Assert.AreEqual("ほし", session.Text);
    }

    [TestMethod]
    public void AnUnmatchedKeyConsumesOnlyOnePrefix()
    {
        var engine = new TypingEngine(Sequential);
        engine.Down(Key.D, 0);
        Assert.AreEqual("は", engine.Down(Key.A, 2).Text);
        Assert.AreEqual("し", engine.Down(Key.E, 3).Text);
        engine.Cancel();
        engine.Down(Key.D, 10);
        Assert.IsFalse(engine.Down(Key.C, 15, Modifiers.Control).Consumed);
        Assert.AreEqual("し", engine.Down(Key.E, 20).Text);
        engine.Cancel();
        engine.Down(Key.D, 31);
        Assert.IsFalse(engine.Down(Key.None, 32).Consumed);
        Assert.AreEqual("し", engine.Down(Key.E, 33).Text);
    }

    [TestMethod]
    public void DirectTextRespectsExplicitShiftAndShortcutPositions()
    {
        var e = new TypingEngine(Accents);
        Assert.AreEqual("é", e.Down(Key.D2, 1).Text);
        Assert.IsTrue(e.Up(Key.D2, 2).Consumed);
        Assert.AreEqual("2", e.Down(Key.D2, 3, Modifiers.Shift).Text);
        Assert.AreEqual("2", e.Down(Key.D2, 4, Modifiers.Shift).Text);
        e.Up(Key.D2, 5);
        Assert.IsFalse(e.Down(Key.D2, 6, Modifiers.Control | Modifiers.Alt).Consumed);
        Assert.IsFalse(e.Up(Key.D2, 7).Consumed);
        Assert.AreEqual(Gesture.Shift(Key.D2), Accents.Find("2").Single());
        Assert.AreEqual("Shift + 2", Gesture.Shift(Key.D2).Label(Board.Us));
        Assert.IsTrue(e.IsIdle);
    }

    [TestMethod]
    public void ExtraKeysAreRestrictedToMatchingStandards()
    {
        Assert.AreEqual(Key.Backquote, Keyboard.Position(0x29));
        Assert.AreEqual(Key.IntlBackslash, Keyboard.Position(0x56));
        Assert.IsTrue(Board.Iso.HasKey(Key.IntlBackslash));
        Assert.IsFalse(Board.Us.HasKey(Key.IntlBackslash));
        Assert.IsFalse(Board.Jis.HasKey(Key.Backquote));
        Assert.IsFalse(Board.Jis.HasKey(Key.IntlBackslash));
        Assert.IsTrue(Board.Jis.HasKey(Key.Yen));
        Assert.IsFalse(Board.Iso.HasKey(Key.Ro));
        Assert.IsTrue(Accents.Supports(Board.Us));
        Assert.IsTrue(Accents.Supports(Board.Jis));
        var japanese = new InputRoute(new Profile("Notes", Board.Jis, Accents), new DisabledPort());
        Assert.IsFalse(japanese.KeyEvent(Key.Backquote, true, 1));
        Assert.IsFalse(japanese.KeyEvent(Key.IntlBackslash, true, 2));
    }

    [TestMethod]
    public void UnicodePacketsUseMatchedUtf16UnitsAndRejectCommands()
    {
        var transport = new Capture();
        var sender = new KeySender(transport);
        Assert.IsTrue(sender.Send(new(true, "é", "𠮷"), Script.Text, 0));
        Assert.AreEqual("é𠮷", new string(transport.Keys.Where(k => k.Flags == 4).Select(k => (char)k.Scan).ToArray()));
        Assert.HasCount(6, transport.Keys);
        for (int i = 0; i < 6; i += 2)
        {
            Assert.AreEqual((ushort)0, transport.Keys[i].VirtualKey);
            Assert.AreEqual(transport.Keys[i].Scan, transport.Keys[i + 1].Scan);
            Assert.AreEqual(6u, transport.Keys[i + 1].Flags);
        }
        foreach (string invalid in new[] { "{ENTER}", "a\nb", "\u202e", "\ud800", "\0", "123456789" })
        {
            Assert.IsFalse(sender.Send(new(true, invalid), Script.Text, 0));
            Assert.IsFalse(Symbols.IsValid(Script.Text, new(Key.A), invalid));
        }
        Assert.AreEqual(1, transport.Calls);
    }

    [TestMethod]
    public void AStandaloneSpaceProducesANativeSpaceOnlyInKanaMode()
    {
        var transport = new Capture();
        var sender = new KeySender(transport);
        Assert.IsTrue(sender.Send(new(true, " "), Script.Kana, 0));
        Assert.AreEqual(2, transport.Keys.Length);
        Assert.AreEqual((ushort)0x20, transport.Keys[0].VirtualKey);
        Assert.AreEqual(2u, transport.Keys[1].Flags);
        Assert.IsTrue(sender.Send(new(true, " "), Script.Text, 0));
        Assert.AreEqual(4u, transport.Keys[0].Flags);
    }

    [TestMethod]
    public void ExtendedGesturesKeepTheirSemanticsAfterEditAndImport()
    {
        foreach (var layout in new[] { Sequential, Accents })
        {
            var editor = new Editor(layout);
            editor.ChangeWindow(120);
            var json = LayoutFile.Write(editor.Current.Rename("Copy"));
            var copy = LayoutFile.Read(json);
            Assert.AreEqual(120, copy.WindowMs);
            foreach (var (gesture, output) in layout.Bindings) Assert.AreEqual(output, copy.Bindings[gesture]);
            Assert.AreEqual(json, LayoutFile.Write(copy));
            Assert.Throws<JsonException>(() => LayoutFile.Read(json.Replace("\"version\": 2", "\"version\": 1", StringComparison.Ordinal)));
        }
        var change = new Editor(Accents);
        change.Swap(Key.Q, Key.D2);
        Assert.AreEqual("2", change.Current.Bindings[Gesture.Shift(Key.Q)]);
        change.Undo();
        Assert.AreEqual("2", change.Current.Bindings[Gesture.Shift(Key.D2)]);
        Assert.Throws<ArgumentException>(() => new Editor(Sequential).Set(new(Key.D), "い"));
    }

    [TestMethod]
    public void LookupIncludesComputedShiftOutputAndHonorsOverrides()
    {
        var editor = new Editor(Presets.Qwerty);
        var number = Gesture.Shift(Key.D1);
        Assert.AreEqual(number, editor.Current.Find("!").Single());
        Assert.AreEqual(Gesture.Shift(Key.A), editor.Current.Find("A").Single());
        Assert.AreEqual(new Gesture(Key.A), editor.Current.Find("a").Single());
        Assert.AreEqual("!", editor.Current.Output(number));
        editor.Set(number, "§");
        Assert.AreEqual(Script.Text, editor.Current.Script);
        Assert.IsEmpty(editor.Current.Find("!"));
        Assert.AreEqual(number, editor.Current.Find("§").Single());
        var engine = new TypingEngine(LayoutFile.Read(LayoutFile.Write(editor.Current)));
        Assert.AreEqual("§", engine.Down(Key.D1, 0, Modifiers.Shift).Text);
        editor.Undo();
        Assert.AreSame(Presets.Qwerty, editor.Current);
        editor.Set(new(Key.A), "é");
        Assert.AreEqual("É", editor.Current.Output(Gesture.Shift(Key.A)));
        editor.Set(Gesture.Shift(Key.A), "ç");
        Assert.AreEqual("ç", editor.Current.Output(Gesture.Shift(Key.A)));
        Assert.IsEmpty(editor.Current.Find("É"));
        editor.Remove(Gesture.Shift(Key.A));
        Assert.AreEqual("É", editor.Current.Output(Gesture.Shift(Key.A)));
    }

    [TestMethod]
    public void TextModeDoesNotTurnNamedKeysIntoTypedWords()
    {
        var original = new Layout("Thumb", Script.Latin, 60, new Dictionary<Gesture, string>
        {
            [new(Key.Space)] = "Space",
            [new(Key.A)] = "a",
            [new(Key.A, Key.Space)] = "b"
        });
        var editor = new Editor(original);
        Assert.ThrowsExactly<ArgumentException>(() => editor.Set(Gesture.Shift(Key.A), "©"));
        Assert.AreSame(original, editor.Current);
        Assert.ThrowsExactly<ArgumentException>(() => new Editor(Presets.Qwerty).Set(new(Key.B), "{BS}"));
    }

    private sealed class DisabledPort : IInputPort
    {
        public Focus? ReadFocus() => new Focus(1, 2, 3, 4, 5);
        public bool TrySend(Focus destination, Profile profile, Decision decision) => throw new AssertFailedException();
    }

    private sealed class Capture : ITransport
    {
        public short Translate(char symbol, nint language) => throw new AssertFailedException();
        public Packet[] Keys { get; private set; } = [];
        public int Calls { get; private set; }
        public int Send(ReadOnlySpan<Packet> keys)
        {
            Calls++;
            Keys = keys.ToArray();
            return keys.Length;
        }
    }
}
