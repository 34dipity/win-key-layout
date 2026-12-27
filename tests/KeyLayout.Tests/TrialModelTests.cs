namespace KeyLayout.Tests;

[TestClass]
public sealed class TrialModelTests
{
    private static readonly Profile Primary = new("Writer", Board.Us, Presets.Dvorak);
    private static readonly Profile Alternate = new("Notes", Board.Jis, Presets.Practice);

    private enum Command
    {
        ResumePrimary, ResumeAlternate, TryPrimary, TryAlternate, RejectDuration, NoShortcut, ResumeWithoutShortcut,
        Adopt, LateAdopt, Restore, Alive, Expire, LoseContact, LoseContactAtExpiry, Emergency, Stop
    }

    private readonly record struct State(Profile? Saved, Profile? Trial, StopReason Reason = StopReason.None)
    {
        public State After(Command command) => command switch
        {
            Command.Emergency => new(null, null, StopReason.Emergency),
            Command.Stop => new(null, null, StopReason.Manual),
            Command.LoseContact or Command.LoseContactAtExpiry when (Trial ?? Saved) != null
                => new(null, null, StopReason.Disconnected),
            Command.Adopt when Trial != null => new(Trial, null),
            Command.Expire or Command.LateAdopt when Trial != null => new(Saved, null, StopReason.Expired),
            Command.Restore when Trial != null => new(Saved, null, StopReason.Restored),
            _ when Trial != null => this,
            Command.ResumePrimary => new(Primary, null),
            Command.ResumeAlternate => new(Alternate, null),
            Command.TryPrimary => new(Saved, Primary),
            Command.TryAlternate => new(Saved, Alternate),
            Command.RejectDuration => new(Saved, null, StopReason.Unsupported),
            Command.NoShortcut or Command.ResumeWithoutShortcut => new(null, null, StopReason.ShortcutUnavailable),
            _ => this
        };
    }

    [TestMethod]
    public void EveryReachableTrialStateHandlesEveryCommand()
    {
        var commands = Enum.GetValues<Command>();
        var queue = new Queue<(State State, Command[] Path)>();
        var seen = new HashSet<State> { default };
        queue.Enqueue((default, []));
        while (queue.TryDequeue(out var node))
        {
            foreach (var command in commands)
            {
                Command[] path = [.. node.Path, command];
                Replay(path);
                var next = node.State.After(command);
                if (seen.Add(next)) queue.Enqueue((next, path));
            }
        }
        Assert.AreEqual(22, seen.Count);
    }

    private static void Replay(Command[] path)
    {
        var session = new TrialSession();
        var spec = new State();
        long now = 10_000;
        string trace = string.Join(" > ", path);
        foreach (var command in path)
        {
            bool free = spec.Trial == null;
            switch (command)
            {
                case Command.ResumePrimary: Assert.AreEqual(free, session.Resume(Primary, true), trace); break;
                case Command.ResumeAlternate: Assert.AreEqual(free, session.Resume(Alternate, true), trace); break;
                case Command.TryPrimary: Assert.AreEqual(free, session.Begin(Primary, 60, now, true), trace); break;
                case Command.TryAlternate: Assert.AreEqual(free, session.Begin(Alternate, 60, now, true), trace); break;
                case Command.RejectDuration: Assert.IsFalse(session.Begin(Alternate, 59, now, true), trace); break;
                case Command.NoShortcut: Assert.IsFalse(session.Begin(Primary, 60, now, false), trace); break;
                case Command.ResumeWithoutShortcut: Assert.IsFalse(session.Resume(Primary, false), trace); break;
                case Command.Adopt: now += 59_999; Assert.AreEqual(!free, session.Adopt(now), trace); break;
                case Command.LateAdopt: now += 60_000; Assert.IsFalse(session.Adopt(now), trace); break;
                case Command.Restore: session.Restore(); break;
                case Command.Alive: session.Check(now, now - 2999); break;
                case Command.Expire: now += 60_000; session.Check(now, now); break;
                case Command.LoseContactAtExpiry: now += 60_000; session.Check(now, now - 3000); break;
                case Command.LoseContact: session.Check(now, now - 3000); break;
                case Command.Emergency: session.Stop(StopReason.Emergency); break;
                case Command.Stop: session.Stop(StopReason.Manual); break;
                default: throw new InvalidOperationException();
            }
            spec = spec.After(command);
            Assert.AreSame(spec.Trial ?? spec.Saved, session.Current, trace);
            Assert.AreEqual(spec.Trial != null, session.IsTrial, trace);
            Assert.AreEqual(spec.Reason, session.Reason, trace);
            Assert.AreEqual(spec.Trial == null ? 0 : 60, session.SecondsLeft(now), trace);
        }
        session.Restore();
        Assert.AreSame(spec.Saved, session.Current, trace);
        Assert.IsFalse(session.IsTrial, trace);
        Assert.AreEqual(spec.Trial == null ? spec.Reason : StopReason.Restored, session.Reason, trace);
    }

    [TestMethod]
    public void EveryAllowedDurationRoundsUpAndExpiresAtTheMillisecondBoundary()
    {
        const long start = 1_000_000_000;
        for (int seconds = 60; seconds <= 600; seconds++)
        {
            var session = new TrialSession();
            Assert.IsTrue(session.Begin(Primary, seconds, start, true));
            for (int i = 0; i < seconds; i++)
            {
                long tick = start + i * 1000;
                Assert.AreEqual(seconds - i, session.SecondsLeft(tick));
                Assert.AreEqual(seconds - i, session.SecondsLeft(tick + 999));
            }
            long end = start + seconds * 1000;
            session.Check(end - 1, end - 1);
            Assert.IsTrue(session.IsTrial);
            Assert.AreEqual(0, session.SecondsLeft(end));
            Assert.AreEqual(0, session.SecondsLeft(end + 10_000));
            session.Check(end, end);
            Assert.IsFalse(session.IsTrial);
            Assert.AreEqual(StopReason.Expired, session.Reason);
        }
    }

    [TestMethod]
    public void AMonotonicClockNearItsUpperBoundStillGivesTheFullTrial()
    {
        var session = new TrialSession();
        const long start = long.MaxValue - 59_999;
        Assert.IsTrue(session.Begin(Primary, 60, start, true));
        session.Check(start, start);
        Assert.AreEqual(60, session.SecondsLeft(start));
        Assert.IsTrue(session.Adopt(long.MaxValue));
        Assert.AreSame(Primary, session.Current);
    }

    [TestMethod]
    public void RejectsInvalidProfilesIndependently()
    {
        Profile[] invalid = [Primary with { Target = " " }, Primary with { Board = (Board)99 }, Primary with { Layout = Presets.Nicola }];
        foreach (var profile in invalid)
        {
            var session = new TrialSession();
            Assert.IsTrue(session.Resume(Alternate, true));
            Assert.IsFalse(session.Resume(profile, true));
            Assert.IsFalse(session.Begin(profile, 60, 0, true));
            Assert.AreSame(Alternate, session.Current);
            Assert.AreEqual(StopReason.Unsupported, session.Reason);
        }
    }
}
