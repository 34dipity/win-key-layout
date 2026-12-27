[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]

namespace KeyLayout.Tests;

[TestClass]
public sealed class ChordTests
{
    [TestMethod]
    [DataRow(0, true)]
    [DataRow(59, true)]
    [DataRow(60, false)]
    [DataRow(61, false)]
    [DataRow(80, false)]
    public void ChordNeedsOverlapStrictlyBeforeDeadline(int delay, bool chord)
    {
        foreach (bool reverseDown in new[] { true, false })
        {
            foreach (bool reverseUp in new[] { true, false })
            {
                var engine = new TypingEngine(Presets.Practice);
                var first = reverseDown ? Key.A : Key.K;
                var second = reverseDown ? Key.K : Key.A;
                var result = engine.Down(first, 0).Text
                    + engine.Down(second, delay).Text
                    + engine.Up(reverseUp ? second : first, 90).Text
                    + engine.Up(reverseUp ? first : second, 100).Text;
                Assert.AreEqual(chord ? "ほ" : reverseDown ? "のい" : "いの", result);
                Assert.IsTrue(engine.IsIdle);
            }
        }
    }

    [TestMethod]
    public void KeyUpEndsTheWindowEvenAtTheSameTimeAsAnotherPress()
    {
        var engine = new TypingEngine(Presets.Practice);
        Assert.IsTrue(engine.Down(Key.K, 0).Consumed);
        Assert.AreEqual("い", engine.Up(Key.K, 20).Text);
        Assert.AreEqual("", engine.Down(Key.A, 20).Text);
        Assert.AreEqual("の", engine.Up(Key.A, 40).Text);
        Assert.IsTrue(engine.IsIdle);
    }

    [TestMethod]
    public void DeadlineAndCancellationLeaveNoDeferredOutput()
    {
        var engine = new TypingEngine(Presets.Practice);
        Assert.AreEqual("", engine.Down(Key.K, 10).Text);
        Assert.AreEqual("", engine.Advance(69).Text);
        Assert.AreEqual("い", engine.Advance(70).Text);
        Assert.AreEqual("", engine.Up(Key.K, 72).Text);
        engine.Down(Key.K, 81);
        engine.Cancel();
        Assert.AreEqual("", engine.Advance(150).Text);
        Assert.IsFalse(engine.Up(Key.K, 160).Consumed);
        Assert.IsTrue(engine.IsIdle);
    }

    [TestMethod]
    public void ThirdPressCannotReuseHeldKeysOrRepeatTheChord()
    {
        var engine = new TypingEngine(Presets.Practice);
        engine.Down(Key.K, 0);
        Assert.AreEqual("ほ", engine.Down(Key.A, 1).Text);
        Assert.AreEqual("", engine.Down(Key.K, 2).Text);
        engine.Up(Key.A, 3);
        Assert.AreEqual("", engine.Down(Key.Q, 4).Text);
        Assert.AreEqual("ー", engine.Up(Key.Q, 5).Text);
        engine.Up(Key.K, 6);
        Assert.IsTrue(engine.IsIdle);
    }

    [TestMethod]
    public void UnmatchedPressFlushesTheOlderPressInOrder()
    {
        var engine = new TypingEngine(Presets.Practice);
        engine.Down(Key.A, 1);
        Assert.AreEqual("の", engine.Down(Key.Q, 2).Text);
        Assert.AreEqual("ふぁ", engine.Down(Key.K, 3).Text);
        engine.Up(Key.A, 4);
        engine.Up(Key.Q, 5);
        engine.Up(Key.K, 6);
        Assert.IsTrue(engine.IsIdle);
    }

    [TestMethod]
    public void LatinDoesNotWaitAndShortcutsStayPhysical()
    {
        var engine = new TypingEngine(Presets.Dvorak);
        Assert.AreEqual("j", engine.Down(Key.C, 0).Text);
        Assert.IsTrue(engine.Up(Key.C, 1).Consumed);
        Assert.AreEqual("J", engine.Down(Key.C, 2, Modifiers.Shift).Text);
        engine.Up(Key.C, 3);
        foreach (var modifier in new[] { Modifiers.Control, Modifiers.Alt, Modifiers.Windows })
        {
            Assert.IsFalse(engine.Down(Key.C, 4, modifier).Consumed);
            Assert.IsFalse(engine.Up(Key.C, 5).Consumed);
        }
    }

    [TestMethod]
    public void ShiftPreservesNamedKeysInCustomLatinLayouts()
    {
        var layout = new Layout("Space layer", Script.Latin, 60, new Dictionary<Gesture, string>
        {
            [new(Key.Space)] = "Space",
            [new(Key.C)] = "c",
            [new(Key.Space, Key.C)] = "j"
        });
        var engine = new TypingEngine(layout);
        engine.Down(Key.Space, 0, Modifiers.Shift);
        Assert.AreEqual("Space", engine.Up(Key.Space, 1).Text);
        Assert.IsTrue(engine.IsIdle);
    }

    [TestMethod]
    [DataRow("j", "J")]
    [DataRow("[", "{")]
    public void ShiftAppliesToTheOutputOfALatinChord(string plain, string shifted)
    {
        var editor = new Editor(Presets.Dvorak);
        editor.Set(new(Key.K, Key.A), plain);
        var engine = new TypingEngine(editor.Current);
        engine.Down(Key.K, 0, Modifiers.Shift);
        Assert.AreEqual(shifted, engine.Down(Key.A, 1, Modifiers.Shift).Text);
        engine.Up(Key.K, 10);
        engine.Up(Key.A, 15);
        Assert.IsTrue(engine.IsIdle);
    }

    [TestMethod]
    public void ThumbAloneRunsOnceAndEachSideHasItsOwnChord()
    {
        var engine = new TypingEngine(Presets.Nicola);
        Assert.AreEqual("", engine.Down(Key.NonConvert, 0).Text);
        Assert.AreEqual("無変換", engine.Up(Key.NonConvert, 50).Text);
        engine.Down(Key.Convert, 51);
        Assert.AreEqual("変換", engine.Advance(111).Text);
        Assert.AreEqual("", engine.Up(Key.Convert, 112).Text);
        engine.Down(Key.A, 120);
        Assert.AreEqual("う", engine.Up(Key.A, 121).Text);
        foreach (var (thumb, expected) in new[] { (Key.NonConvert, "を"), (Key.Convert, "ヴ") })
        {
            engine.Down(thumb, 130);
            Assert.AreEqual(expected, engine.Down(Key.A, 131).Text);
            engine.Up(thumb, 140);
            engine.Up(Key.A, 142);
            Assert.IsTrue(engine.IsIdle);
        }
    }

    [TestMethod]
    public void AShiftOnlyBindingKeepsItsKeyUntilRelease()
    {
        var layout = new Layout("Shift", Script.Text, 60, new Dictionary<Gesture, string>
        {
            [new(Key.A)] = "a",
            [Gesture.Shift(Key.Q)] = "!",
            [Gesture.Sequence(Key.Q, Key.A)] = "z"
        });
        var engine = new TypingEngine(layout);
        Assert.AreEqual(new Decision(true, "!", Reason: Resolution.Direct), engine.Down(Key.Q, 0, Modifiers.Shift));
        Assert.AreEqual(new Decision(true), engine.Down(Key.Q, 1));
        Assert.AreEqual(new Decision(true, "!", Reason: Resolution.Repeated), engine.Down(Key.Q, 2, Modifiers.Shift));
        Assert.AreEqual(new Decision(true), engine.Up(Key.Q, 3));
        Assert.IsTrue(engine.IsIdle);
        Assert.AreEqual(new Decision(true), engine.Down(Key.Q, 4));
        Assert.AreEqual(Key.Q, engine.Prefix);
    }
}
