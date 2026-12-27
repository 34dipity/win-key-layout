namespace KeyLayout.Tests;

[TestClass]
public sealed class PracticeTests
{
    [TestMethod]
    public void IdenticalPressesCanBeReplayedAndForgotten()
    {
        var session = new PracticeSession(Presets.Practice);
        session.Down(Key.K, 100);
        session.Advance(160);
        session.Down(Key.A, 180);
        session.Up(Key.K, 200);
        session.Up(Key.A, 260);
        Assert.AreEqual("いの", session.Text);
        Assert.IsNotNull(session.LastPair);
        Assert.AreEqual(80, session.LastPair.Gap);
        Assert.AreEqual(20, session.LastPair.Overlap);
        Assert.AreEqual("いの", session.LastPair.Replay(session.Layout).Text);
        Assert.AreEqual("ほ", session.LastPair.Replay(session.Layout.WithWindow(100)).Text);
        Assert.AreEqual("いの", session.Text);
        session.Clear();
        Assert.IsNull(session.LastPair);
        Assert.AreEqual("", session.Text);
        Assert.IsTrue(session.IsIdle);
    }

    [TestMethod]
    public void ReleasingBeforeSecondPressCannotBeFixedByExtendingTime()
    {
        var session = new PracticeSession(Presets.Practice);
        session.Down(Key.K, 50);
        session.Up(Key.K, 75);
        session.Down(Key.A, 80);
        session.Up(Key.A, 95);
        Assert.IsNotNull(session.LastPair);
        Assert.AreEqual(0, session.LastPair.Overlap);
        Assert.AreEqual("いの", session.LastPair.Replay(session.Layout.WithWindow(300)).Text);
    }

    [TestMethod]
    public void FocusLossDiscardsPendingInputAndCannotJoinSeparateVisits()
    {
        var session = new PracticeSession(Presets.Practice);
        session.Down(Key.K, 5);
        session.Blur();
        session.Down(Key.A, 12);
        session.Up(Key.A, 16);
        session.Advance(90);
        Assert.AreEqual("の", session.Text);
        Assert.IsNull(session.LastPair);
    }

    [TestMethod]
    public void DuplicateAndUndoOnlyChangeTheIntendedMapping()
    {
        var original = Presets.Practice;
        var editor = new Editor(original);
        editor.Swap(Key.K, Key.A);
        Assert.AreEqual("い", editor.Current.Bindings[new(Key.A)]);
        Assert.AreEqual("ほ", editor.Current.Bindings[new(Key.K, Key.A)]);
        Assert.AreEqual(2, editor.Changes.Count);
        Assert.IsTrue(editor.ImpactedPairs.Contains(new(Key.A, Key.K)));
        editor.Set(new(Key.K, Key.A), "な");
        Assert.AreEqual("な", editor.Current.Bindings[new(Key.A, Key.K)]);
        editor.Undo();
        Assert.AreEqual("ほ", editor.Current.Bindings[new(Key.K, Key.A)]);
        editor.Undo();
        Assert.AreEqual(0, editor.Changes.Count);
        editor.Redo();
        Assert.AreEqual("の", editor.Current.Bindings[new(Key.K)]);
        Assert.AreEqual("い", original.Bindings[new(Key.K)]);
        editor.ChangeWindow(100);
        Assert.IsFalse(editor.CanRedo);
        Assert.AreEqual(100, editor.Current.WindowMs);
        Assert.AreEqual(60, original.WindowMs);
    }

    [TestMethod]
    public void InvalidEditsDoNotTouchTheUndoStack()
    {
        var editor = new Editor(Presets.Practice);
        Assert.Throws<ArgumentException>(() => editor.Set(new(Key.K), "{ENTER}"));
        Assert.Throws<ArgumentException>(() => editor.Set(new(Key.K), ""));
        Assert.Throws<ArgumentException>(() => editor.ChangeWindow(0));
        Assert.IsFalse(editor.CanUndo);
        Assert.AreEqual(0, editor.Changes.Count);
        Assert.AreEqual(new Gesture(Key.K, Key.Q), editor.Current.Find("ふぁ").Single());
        Assert.AreEqual(new Gesture(Key.A, Key.L), editor.Current.Find("を").Single());
        Assert.IsFalse(Presets.Nicola.Supports(Board.Us));
        Assert.IsTrue(Presets.Nicola.Supports(Board.Jis));
        Assert.IsTrue(Presets.Practice.Supports(Board.Us));
    }

    [TestMethod]
    public void PracticeReplaysEveryBuiltInPair()
    {
        foreach (var layout in Presets.All)
        {
            foreach (var (gesture, expected) in layout.Bindings.Where(b => b.Key.IsPair))
            {
                var session = new PracticeSession(layout);
                session.Down(gesture.Second, 10);
                session.Down(gesture.First, 15);
                session.Up(gesture.Second, 30);
                session.Up(gesture.First, 35);
                Assert.AreEqual(expected, session.Text, gesture.ToString());
                Assert.IsNotNull(session.LastPair);
                Assert.AreEqual(expected, session.LastPair.Replay(layout).Text);
                Assert.IsTrue(session.IsIdle);
            }
        }
    }

    [TestMethod]
    public void PairMeasurementsUseTheActualReleaseOrder()
    {
        var example = PressPair.Example;
        Assert.IsTrue(example.HeldAtSecond);
        Assert.AreEqual(100L, example.First.Length);
        Assert.AreEqual(80L, example.Second.Length);
        Assert.AreEqual(160L, example.Length);
        var nested = new PressPair(new(Key.K, 5000, 5300), new(Key.A, 5050, 5100), true);
        Assert.AreEqual(300L, nested.First.Length);
        Assert.AreEqual(50L, nested.Second.Length);
        Assert.AreEqual(50L, nested.Gap);
        Assert.AreEqual(50L, nested.Overlap);
        Assert.AreEqual(300L, nested.Length);
        Assert.AreEqual(("ほ", Resolution.Chord), nested.Replay(Presets.Practice));
    }

    [TestMethod]
    public void ReplayExplainsTheDecisionThatDeterminedThePair()
    {
        var layout = Presets.Practice;
        var pair = new PressPair(new(Key.K, 100, 200), new(Key.A, 160, 230), true);
        Assert.AreEqual(("いの", Resolution.Deadline), pair.Replay(layout));
        Assert.AreEqual(("ほ", Resolution.Chord), pair.Replay(layout.WithWindow(61)));
        var released = pair with { First = new(Key.K, 100, 160), HeldAtSecond = false };
        Assert.AreEqual(("いの", Resolution.Released), released.Replay(layout.WithWindow(100)));
        var ordered = new Layout("Ordered", Script.Text, 60, new Dictionary<Gesture, string>
        {
            [new(Key.A)] = "a",
            [Gesture.Sequence(Key.K, Key.A)] = "x"
        });
        Assert.AreEqual(("x", Resolution.Sequence), released.Replay(ordered));
        var unmatched = new PressPair(new(Key.K, 0, 100), new(Key.L, 20, 90), true);
        Assert.AreEqual(("いし", Resolution.Interrupted), unmatched.Replay(layout));
    }

    [TestMethod]
    [DataRow(0, 0, 0)]
    [DataRow(0, 7, 0)]
    [DataRow(20, 35, 40)]
    [DataRow(20, 40, 35)]
    public void HeldRepeatsAndDuplicateReleasesDoNotChangeTheTimeline(int gap, int firstEnd, int secondEnd)
    {
        var session = new PracticeSession(Presets.Practice);
        Assert.IsTrue(session.Down(Key.K, 0));
        Assert.IsTrue(session.Down(Key.K, 0));
        Assert.IsTrue(session.Down(Key.A, gap));
        Assert.IsTrue(session.Down(Key.A, gap));
        Key early = firstEnd <= secondEnd ? Key.K : Key.A;
        Assert.IsTrue(session.Up(early, Math.Min(firstEnd, secondEnd)));
        Assert.IsFalse(session.Up(early, Math.Max(firstEnd, secondEnd) + 1));
        Assert.IsTrue(session.Up(early == Key.A ? Key.K : Key.A, Math.Max(firstEnd, secondEnd) + 2));
        var pair = session.LastPair;
        Assert.IsNotNull(pair);
        Assert.AreEqual(Math.Min(firstEnd, secondEnd), Math.Min(pair.First.End, pair.Second.End));
        Assert.IsTrue(pair.HeldAtSecond);
        Assert.AreEqual("ほ", session.Text);
    }

    [TestMethod]
    public void RepeatDoesNotMoveTheFirstPressOrEraseTheLatestDecision()
    {
        var session = new PracticeSession(Presets.Practice);
        session.Down(Key.K, 1000);
        session.Down(Key.K, 1020);
        session.Down(Key.A, 1055);
        session.Up(Key.K, 1100);
        session.Up(Key.A, 1110);
        session.Advance(1250);
        Assert.IsNotNull(session.LastPair);
        Assert.AreEqual(1000L, session.LastPair.First.Start);
        Assert.AreEqual(55L, session.LastPair.Gap);
        Assert.AreEqual(Resolution.Chord, session.LastReason);
        Assert.AreEqual("ほ", session.Text);
    }

    [TestMethod]
    public void AReleaseAtZeroIsDifferentFromAHeldKey()
    {
        var session = new PracticeSession(Presets.Practice);
        session.Down(Key.K, 0);
        session.Up(Key.K, 0);
        session.Down(Key.A, 0);
        session.Up(Key.A, 0);
        Assert.IsNotNull(session.LastPair);
        Assert.IsFalse(session.LastPair.HeldAtSecond);
        Assert.AreEqual(0L, session.LastPair.Length);
        Assert.AreEqual(("いの", Resolution.Released), session.LastPair.Replay(session.Layout));
    }

    [TestMethod]
    public void OnlyNearbyPressesParticipateInTheComparison()
    {
        var session = new PracticeSession(Presets.Qwerty);
        foreach (int gap in new[] { 1499, 1500, 1501 })
        {
            session.Clear();
            session.Down(Key.K, 5000);
            session.Up(Key.K, 5010);
            session.Down(Key.A, 5000 + gap);
            session.Up(Key.A, 5010 + gap);
            Assert.AreEqual(gap <= 1500, session.LastPair != null);
        }
    }

    [TestMethod]
    public void CancelClearAndShortcutDoNotCarryAnUnfinishedStrokeIntoTheNextPair()
    {
        var session = new PracticeSession(Presets.Practice);
        session.Down(Key.K, 1);
        session.Clear();
        session.Advance(100);
        Assert.IsTrue(session.IsIdle);
        Assert.AreEqual("", session.Text);
        session.Down(Key.K, 101);
        Assert.IsFalse(session.Down(Key.A, 102, Modifiers.Control));
        Assert.IsFalse(session.Up(Key.A, 103));
        Assert.IsTrue(session.Up(Key.K, 104));
        session.Down(Key.A, 105);
        session.Up(Key.A, 106);
        Assert.IsNull(session.LastPair);
        Assert.AreEqual("いの", session.Text);
        Assert.AreEqual(Resolution.Released, session.LastReason);
        session.Clear();
        Assert.AreEqual(Resolution.None, session.LastReason);
    }

    [TestMethod]
    public void ADirectKanaKeyNeverRepeatsUntilReleased()
    {
        var engine = new TypingEngine(new Layout("Kana", Script.Kana, 60,
            new Dictionary<Gesture, string> { [new(Key.A)] = "あ" }));
        Assert.AreEqual("あ", engine.Down(Key.A, 0).Text);
        Assert.AreEqual(new Decision(true), engine.Down(Key.A, 500));
        Assert.IsTrue(engine.Up(Key.A, 510).Consumed);
        Assert.AreEqual("あ", engine.Down(Key.A, 520).Text);
    }

    [TestMethod]
    public void BufferKeepsExactlyOneHundredCodeUnitsWhenTheCutFallsBetweenElements()
    {
        var session = new PracticeSession(Presets.Qwerty);
        for (int i = 0; i < 100; i++) session.Down(Key.A, i);
        Assert.AreEqual(new string('a', 100), session.Text);
        session.Down(Key.B, 100);
        Assert.AreEqual(new string('a', 99) + "b", session.Text);
    }

    [TestMethod]
    public void BackspaceErasesOneElementAndAnEmptyBufferIsStable()
    {
        var session = new PracticeSession(new Layout("Text", Script.Text, 60,
            new Dictionary<Gesture, string> { [new(Key.A)] = "e\u0301", [new(Key.B)] = "\U0001F642" }));
        session.Backspace();
        session.Down(Key.A, 0);
        session.Down(Key.B, 1);
        session.Backspace();
        Assert.AreEqual("e\u0301", session.Text);
        session.Backspace();
        Assert.AreEqual("", session.Text);
        session.Backspace();
        Assert.AreEqual("", session.Text);
    }
}
