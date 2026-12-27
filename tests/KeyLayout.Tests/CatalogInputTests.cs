namespace KeyLayout.Tests;

[TestClass]
public sealed class CatalogInputTests
{
    [TestMethod]
    public void EveryShortcutStaysNativeUntilReleaseOnEveryLayout()
    {
        var keys = Enum.GetValues<Key>();
        foreach (var layout in Presets.All)
        {
            var engine = new TypingEngine(layout);
            foreach (var key in keys)
            {
                if (key == Key.None) continue;
                for (int flags = 2; flags < 16; flags++)
                {
                    if (engine.Down(key, 0, (Modifiers)flags) != default
                        || engine.Down(key, 1000) != default
                        || engine.Up(key, 1001) != default || !engine.IsIdle)
                    {
                        Assert.Fail($"{layout.Name}, {key}, {(Modifiers)flags}");
                    }
                }
            }
        }
    }

    [TestMethod]
    public void ShiftMatchesThePublishedLayerAndNeverStartsASequence()
    {
        var keys = Enum.GetValues<Key>();
        foreach (var layout in Presets.All)
        {
            var engine = new TypingEngine(layout);
            foreach (var key in keys)
            {
                if (key == Key.None) continue;
                var expected = layout.Output(Gesture.Shift(key));
                var down = engine.Down(key, 0, Modifiers.Shift);
                Assert.AreEqual(Key.None, engine.Prefix);
                var up = engine.Up(key, 0);
                if ((expected != null) != down.Consumed || up.Consumed != down.Consumed
                    || down.Text + up.Text != (expected ?? "") || !engine.IsIdle)
                {
                    Assert.Fail($"{layout.Name} Shift+{key}, expected {expected}, observed {down} and {up}.");
                }
            }
        }
    }

    [TestMethod]
    public void AllChordsSeparateExactlyAtTheDeadlineInEitherOrder()
    {
        foreach (var layout in Presets.All)
        {
            var engine = new TypingEngine(layout);
            foreach (var (gesture, output) in layout.Bindings)
            {
                if (!gesture.IsPair) continue;
                CheckOrder(gesture.First, gesture.Second);
                CheckOrder(gesture.Second, gesture.First);

                void CheckOrder(Key first, Key second)
                {
                    int window = layout.WindowMs;
                    Assert.AreEqual(new Decision(true), engine.Down(first, 0));
                    Assert.AreEqual(new Decision(true, output, Reason: Resolution.Chord), engine.Down(second, window - 1));
                    Assert.AreEqual(new Decision(true), engine.Up(second, window));
                    Assert.AreEqual(new Decision(true), engine.Up(first, window + 1));
                    Assert.IsTrue(engine.IsIdle);

                    Assert.AreEqual(new Decision(true), engine.Down(first, 0));
                    var firstSingle = layout.Bindings[new Gesture(first)];
                    var secondSingle = layout.Bindings[new Gesture(second)];
                    Assert.AreEqual(new Decision(true, firstSingle, Reason: Resolution.Deadline), engine.Down(second, window));
                    Assert.AreEqual(new Decision(true), engine.Up(first, window));
                    Assert.AreEqual(new Decision(true, secondSingle, Reason: Resolution.Released), engine.Up(second, window));
                    Assert.IsTrue(engine.IsIdle);
                }
            }
        }
    }

    [TestMethod]
    public void AllShortScanCodesDistinguishExtendedAndUnknownPositions()
    {
        var codes = Enum.GetValues<Key>().ToDictionary(key => (uint)key);
        for (uint scan = 0; scan <= 0xffff; scan++)
        {
            Assert.AreEqual(Key.None, Keyboard.Position(scan, extended: true));
            Assert.AreEqual(codes.GetValueOrDefault(scan), Keyboard.Position(scan));
        }
        Assert.AreEqual(Key.None, Keyboard.Position(uint.MaxValue));
    }

    [TestMethod]
    public void KeyPositionsAndLabelsFollowTheSelectedStandard()
    {
        var labels = new Dictionary<Key, string>
        {
            [Key.Backquote] = "'",
            [Key.OpenBracket] = "´",
            [Key.CloseBracket] = "[",
            [Key.Semicolon] = "Ç",
            [Key.Quote] = "~",
            [Key.Backslash] = "]",
            [Key.IntlBackslash] = @"\",
            [Key.Slash] = ";",
            [Key.Ro] = "/"
        };
        foreach (var item in labels)
        {
            Assert.IsTrue(Board.Abnt2.HasKey(item.Key));
            Assert.AreEqual(item.Value, new Keycap(item.Key, null, 0, 0).Label(Board.Abnt2));
        }
        Assert.AreEqual("ISO", Key.IntlBackslash.Label(Board.Iso));
        Assert.AreEqual("ろ", Key.Ro.Label(Board.Programmable));
        Assert.AreEqual("単打", Key.None.Label(Board.Jis));
        Assert.IsFalse(((Board)99).HasKey(Key.A));
        Assert.IsFalse(Board.Programmable.HasKey((Key)999));
        Assert.AreEqual("A → A", Gesture.Sequence(Key.A, Key.A).Label(Board.Us));
        Assert.AreEqual("A → B → C", Gesture.Sequence(Key.A, Key.B, Key.C).Label(Board.Us));
        Assert.IsFalse(Gesture.Sequence(Key.A, Key.B).Includes(Key.None));
        Assert.IsNull(new DiagramLayer(GestureKind.Standard, Key.A).Output(Presets.Practice, Key.A));
    }

    [TestMethod]
    public void MissingPunctuationKeysCannotHideLettersOrCompoundGestures()
    {
        var map = new Dictionary<Gesture, string> { [new(Key.IntlBackslash)] = "<" };
        Layout Create() => new("Punctuation", Script.Text, 60, map);
        Assert.IsFalse(Create().Supports(Board.Us));
        map.Add(new(Key.A), "a");
        Assert.IsTrue(Create().Supports(Board.Us));
        map.Add(Gesture.Shift(Key.IntlBackslash), "A");
        Assert.IsFalse(Create().Supports(Board.Us));
        map[Gesture.Shift(Key.IntlBackslash)] = ">";
        map.Add(new(Key.A, Key.IntlBackslash), "?");
        Assert.IsFalse(Create().Supports(Board.Us));
        Assert.IsTrue(Create().Supports(Board.Iso));
    }

    [TestMethod]
    public void AnInvalidGestureCannotBeHiddenAmongValidBindings()
    {
        var bindings = new Dictionary<Gesture, string> { [new(Key.A)] = "a", [new(Key.B)] = "b" };
        var map = bindings.Append(new KeyValuePair<Gesture, string>(new(Key.A), "x"));
        Assert.Throws<ArgumentException>(() => new Layout("Duplicate", Script.Text, 60, map));
        Assert.Throws<ArgumentException>(() => new Layout("Shift", Script.Text, 60,
            new Dictionary<Gesture, string> { [Gesture.Shift(Key.A)] = "!" }));
        Assert.Throws<ArgumentException>(() => new Layout("Kana", Script.Kana, 60,
            new Dictionary<Gesture, string> { [new(Key.A)] = "あ", [Gesture.Shift(Key.A)] = "い" }));
        Assert.Throws<ArgumentException>(() => new Gesture(Key.None));
        Assert.Throws<ArgumentException>(() => new Gesture(Key.A, Key.A));
        Assert.Throws<ArgumentException>(() => new Gesture((Key)255, Key.B));
        Assert.Throws<ArgumentException>(() => new Gesture(Key.A, (Key)255));
        Assert.Throws<ArgumentException>(() => Gesture.Sequence(Key.A, Key.B, (Key)255));
        Assert.Throws<ArgumentException>(() => Gesture.Sequence(Key.A, Key.None));
        Assert.ThrowsExactly<ArgumentNullException>(() => new TypingEngine(null!));
    }
}
