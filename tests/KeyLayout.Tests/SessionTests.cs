namespace KeyLayout.Tests;

[TestClass]
public sealed class SessionTests
{
    private static readonly Profile Normal = new("Editor", Board.Us, Presets.Dvorak);
    private static readonly Profile Candidate = new("Notes", Board.Jis, Presets.Practice);
    private static readonly Focus Field = new(1, 2, 3, 4, 5);

    [TestMethod]
    public void TrialAdoptionRequiresAReservedStopKeyAndALiveSession()
    {
        var session = new TrialSession();
        Assert.IsNull(session.Current);
        Assert.IsFalse(session.Begin(Candidate, 60, 0, stopReserved: false));
        Assert.IsNull(session.Current);
        Assert.AreEqual(StopReason.ShortcutUnavailable, session.Reason);
        Assert.IsTrue(session.Begin(Candidate, 60, 5, stopReserved: true));
        Assert.IsTrue(session.IsTrial);
        Assert.AreEqual(60, session.SecondsLeft(6));
        Assert.IsTrue(session.Adopt(60004));
        Assert.IsFalse(session.IsTrial);
        session.Check(120000, 120000);
        Assert.AreEqual(Candidate, session.Current);
        session.Stop(StopReason.Emergency);
        Assert.IsNull(session.Current);
        Assert.IsFalse(session.Adopt(120001));
    }

    [TestMethod]
    public void ExpiryAndRestoreReinstateThePreviousProfileExactly()
    {
        var session = new TrialSession();
        Assert.IsTrue(session.Resume(Normal, true));
        Assert.IsTrue(session.Begin(Candidate, 120, 100, true));
        Assert.AreEqual(1, session.SecondsLeft(120099));
        Assert.IsFalse(session.Adopt(120100));
        Assert.AreEqual(Normal, session.Current);
        Assert.AreEqual(StopReason.Expired, session.Reason);
        Assert.IsTrue(session.Begin(Candidate, 60, 121000, true));
        session.Restore();
        Assert.AreEqual(Normal, session.Current);
        session.Stop(StopReason.Manual);
        Assert.IsTrue(session.Begin(Candidate, 60, 122000, true));
        session.Check(182000, 181999);
        Assert.IsNull(session.Current);
    }

    [TestMethod]
    public void LostUiAndEmergencyStopNeverRestoreAnActiveProfile()
    {
        var session = new TrialSession();
        session.Resume(Normal, true);
        session.Begin(Candidate, 60, 1000, true);
        session.Check(5000, 1000);
        Assert.AreEqual(StopReason.Disconnected, session.Reason);
        session.Restore();
        Assert.IsNull(session.Current);
        session.Resume(Normal, true);
        session.Begin(Candidate, 60, 10000, true);
        session.Stop(StopReason.Emergency);
        session.Restore();
        Assert.IsNull(session.Current);
    }

    [TestMethod]
    public void DeclinesAnIncompatibleBoardOrInvalidDuration()
    {
        var session = new TrialSession();
        Assert.IsFalse(session.Begin(new("Notes", Board.Us, Presets.Nicola), 60, 0, true));
        Assert.IsFalse(session.Begin(Candidate, 0, 0, true));
        Assert.IsFalse(session.Begin(Candidate, 601, 0, true));
        Assert.IsFalse(session.Begin(new("", Board.Jis, Presets.Nicola), 60, 0, true));
        Assert.IsNull(session.Current);
    }

    [TestMethod]
    public void RouteRejectsAMissingProfileOrInputPortBeforeUse()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new InputRoute(null!, new Port()));
        Assert.ThrowsExactly<ArgumentNullException>(() => new InputRoute(Candidate, null!));
    }

    [TestMethod]
    public void AnInitiallyMissingTargetCannotCaptureKeys()
    {
        var port = new Port { Current = null };
        var route = new InputRoute(Candidate, port);
        Assert.IsFalse(route.KeyEvent(Key.K, true, 0));
        Assert.IsFalse(route.KeyEvent(Key.K, false, 1));
        Assert.IsTrue(route.IsIdle);
        port.Current = Field;
        route.Tick(100);
        Assert.IsEmpty(port.Sent);
    }

    [TestMethod]
    public void AnActiveTimerDeliversOnlyOnceWithUnchangedFocus()
    {
        var port = new Port();
        var route = new InputRoute(Candidate, port);
        Assert.IsTrue(route.KeyEvent(Key.K, true, 1));
        route.Tick(60);
        Assert.IsEmpty(port.Sent);
        route.Tick(61);
        Assert.AreEqual("い", port.Sent.Single());
        route.Tick(62);
        Assert.IsTrue(route.KeyEvent(Key.K, false, 63));
        Assert.IsTrue(route.IsIdle);
        Assert.HasCount(1, port.Sent);
    }

    [TestMethod]
    public void NoDelayedOutputSurvivesATargetChange()
    {
        Focus?[] changes = [null, Field with { Window = 9 }, Field with { Control = 9 }, Field with { Process = 9 },
            Field with { Thread = 9 }, Field with { Language = 9 }];
        foreach (var change in changes)
        {
            var port = new Port();
            var route = new InputRoute(Candidate, port);
            Assert.IsTrue(route.KeyEvent(Key.K, true, 0));
            port.Current = change;
            route.Tick(80);
            port.Current = Field;
            route.Tick(90);
            Assert.IsEmpty(port.Sent);
            route.KeyEvent(Key.A, true, 100);
            route.KeyEvent(Key.A, false, 110);
            Assert.AreEqual("の", port.Sent.Single());
        }
    }

    [TestMethod]
    public void RejectsATargetSwitchEvenBetweenDecisionAndSend()
    {
        var port = new Port();
        var route = new InputRoute(Candidate, port);
        route.KeyEvent(Key.K, true, 0);
        port.SwitchAfterRead = true;
        route.KeyEvent(Key.A, true, 1);
        Assert.IsEmpty(port.Sent);
        Assert.IsTrue(route.IsIdle);
    }

    [TestMethod]
    public void SendFailureStopsWithoutRetrying()
    {
        var port = new Port { Failure = true };
        var route = new InputRoute(Candidate, port);
        route.KeyEvent(Key.K, true, 0);
        route.KeyEvent(Key.A, true, 1);
        Assert.IsTrue(route.Failed);
        Assert.IsTrue(route.IsIdle);
        int reads = port.Reads;
        Assert.IsFalse(route.KeyEvent(Key.K, true, 2));
        route.Tick(100);
        Assert.AreEqual(reads, port.Reads);
        Assert.AreEqual("ほ", port.Sent.Single());
    }

    [TestMethod]
    public void MissingOptionalPositionsCannotProduceOutputOnAnotherBoard()
    {
        var map = new Dictionary<Gesture, string> { [new(Key.A)] = "a", [new(Key.IntlBackslash)] = "<" };
        var profile = new Profile("Writer", Board.Us, new Layout("ISO", Script.Text, 100, map));
        var port = new Port { Selected = profile };
        var route = new InputRoute(profile, port);
        Assert.IsTrue(profile.IsValid);
        Assert.IsFalse(route.KeyEvent(Key.IntlBackslash, true, 0));
        Assert.IsFalse(route.KeyEvent(Key.IntlBackslash, false, 1));
        Assert.IsTrue(route.IsIdle);
        Assert.IsEmpty(port.Sent);
    }

    [TestMethod]
    public void FocusLossCancelsAPrefixEvenIfTheSameControlReturns()
    {
        var map = new Dictionary<Gesture, string>
        {
            [new(Key.C)] = "c",
            [Gesture.Sequence(Key.A, Key.B, Key.C)] = "x"
        };
        var profile = new Profile("Writer", Board.Us, new Layout("Ordered", Script.Text, 60, map));
        var port = new Port { Selected = profile };
        var route = new InputRoute(profile, port);
        route.Tick(0);
        Assert.AreEqual(0, port.Reads);
        Assert.IsTrue(route.KeyEvent(Key.A, true, 1));
        Assert.IsTrue(route.KeyEvent(Key.A, false, 2));
        Assert.IsTrue(route.KeyEvent(Key.B, true, 3));
        Assert.IsTrue(route.KeyEvent(Key.B, false, 4));
        port.Current = null;
        Assert.IsFalse(route.KeyEvent(Key.C, true, 5));
        Assert.IsTrue(route.IsIdle);
        port.Current = Field;
        Assert.IsTrue(route.KeyEvent(Key.C, true, 6));
        Assert.IsTrue(route.KeyEvent(Key.C, false, 7));
        Assert.AreEqual("c", port.Sent.Single());
    }

    [TestMethod]
    public void ATransientFocusChangeBetweenEventsCancelsPendingOutput()
    {
        Focus?[] changes = [null, Field with { Control = 23 }];
        foreach (var focus in changes)
        {
            var port = new Port();
            var route = new InputRoute(Candidate, port);
            Assert.IsTrue(route.KeyEvent(Key.K, true, 0));
            port.Current = focus;
            Assert.AreEqual(focus.HasValue, route.RefreshFocus());
            Assert.IsTrue(route.IsIdle);
            port.Current = Field;
            Assert.IsTrue(route.RefreshFocus());
            route.Tick(500);
            Assert.IsEmpty(port.Sent);
            Assert.IsFalse(route.KeyEvent(Key.K, false, 501));
        }
    }

    [TestMethod]
    public void InvalidatingAVisitDiscardsHeldKeysAndPendingOutput()
    {
        var port = new Port();
        var route = new InputRoute(Candidate, port);
        Assert.IsTrue(route.KeyEvent(Key.K, true, 0));
        route.Invalidate();
        Assert.IsTrue(route.IsIdle);
        Assert.IsFalse(route.KeyEvent(Key.K, false, 100));
        route.Tick(200);
        Assert.IsEmpty(port.Sent);
    }

    [TestMethod]
    public void RoutingRechecksEveryDestinationFieldAtDelivery()
    {
        Focus[] changes = [Field with { Window = 9 }, Field with { Control = 9 }, Field with { Process = 9 },
            Field with { Thread = 9 }, Field with { Language = 9 }];
        foreach (var change in changes)
        {
            var port = new Port { Next = change };
            var route = new InputRoute(Candidate, port);
            Assert.IsTrue(route.KeyEvent(Key.K, true, 0));
            port.SwitchAfterRead = true;
            route.Tick(500);
            Assert.IsEmpty(port.Sent);
            Assert.IsTrue(route.IsIdle);
            Assert.IsFalse(route.Failed);
            port.SwitchAfterRead = false;
            Assert.IsFalse(route.KeyEvent(Key.K, false, 501));
        }
    }

    [TestMethod]
    public void AModifierFlushesTheWaitingSingleAndKeepsTheShortcutPhysical()
    {
        var port = new Port();
        var route = new InputRoute(Candidate, port);
        route.KeyEvent(Key.K, true, 0);
        Assert.IsFalse(route.KeyEvent(Key.None, true, 3));
        Assert.IsFalse(route.KeyEvent(Key.C, true, 4, Modifiers.Control));
        Assert.IsFalse(route.KeyEvent(Key.C, false, 5));
        Assert.IsTrue(route.KeyEvent(Key.K, false, 6));
        Assert.AreEqual("い", port.Sent.Single());
        Assert.IsTrue(route.IsIdle);
    }

    [TestMethod]
    public void TrialAndPracticeMatchOnAllBuiltInBindings()
    {
        foreach (var layout in Presets.All)
        {
            var keyboard = PhysicalCatalog.Suggest(layout, Board.Us);
            Assert.IsNotNull(keyboard, layout.Name);
            Assert.IsEmpty(keyboard.Missing(layout), layout.Name);
            var selected = new Profile("Notes", keyboard.Board, layout);
            Assert.IsTrue(selected.IsValid, layout.Name);
            foreach (var (gesture, expected) in layout.Bindings)
            {
                var port = new Port { Selected = selected };
                var route = new InputRoute(selected, port);
                var practice = new PracticeSession(layout);
                void Down(Key key, int now)
                {
                    var modifiers = gesture.Kind == GestureKind.Shift ? Modifiers.Shift : Modifiers.None;
                    Assert.IsTrue(practice.Down(key, now, modifiers));
                    Assert.IsTrue(route.KeyEvent(key, true, now, modifiers));
                }
                void Up(Key key, int now)
                {
                    Assert.IsTrue(practice.Up(key, now));
                    Assert.IsTrue(route.KeyEvent(key, false, now));
                }
                Down(gesture.First, 0);
                if (gesture.Kind == GestureKind.Sequence)
                {
                    Up(gesture.First, 5);
                    Down(gesture.Second, 15);
                    if (gesture.Third != Key.None)
                    {
                        Up(gesture.Second, 20);
                        Down(gesture.Third, 25);
                    }
                }
                else if (gesture.IsPair) Down(gesture.Second, 15);
                Up(gesture.Third != Key.None ? gesture.Third : gesture.Kind == GestureKind.Sequence ? gesture.Second : gesture.First, 40);
                if (gesture.IsPair) Up(gesture.Second, 60);
                route.Tick(600);
                Assert.AreEqual(expected, practice.Text);
                Assert.AreEqual(practice.Text, port.Sent.Single());
                Assert.IsTrue(practice.IsIdle && route.IsIdle);
            }
        }
    }

    private sealed class Port : IInputPort
    {
        public Profile Selected { get; init; } = Candidate;
        public Focus? Current { get; set; } = Field;
        public int Reads { get; private set; }
        public Focus? Next { get; init; }
        public bool SwitchAfterRead { get; set; }
        public bool Failure { get; set; }
        public List<string> Sent { get; } = [];

        public Focus? ReadFocus()
        {
            Reads++;
            var result = Current;
            if (SwitchAfterRead) Current = Next;
            return result;
        }

        public bool TrySend(Focus destination, Profile profile, Decision decision)
        {
            Assert.AreEqual(Current, destination);
            Assert.AreEqual(Selected, profile);
            Sent.Add(decision.Text);
            return !Failure;
        }
    }
}
