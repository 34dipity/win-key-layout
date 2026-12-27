namespace KeyLayout.Tests;

[TestClass]
public sealed class InputModelTests
{
    private enum Action { Down, Up, Tick, Interrupt, Cancel }

    private readonly record struct Event(Action Action, Key Key = Key.None, int Delay = 0, Modifiers Modifiers = Modifiers.None);

    private static readonly Event[] Alphabet =
    [
        new(Action.Down, Key.A), new(Action.Down, Key.B), new(Action.Down, Key.C), new(Action.Down, Key.D),
        new(Action.Up, Key.A), new(Action.Up, Key.B), new(Action.Up, Key.C), new(Action.Up, Key.D),
        new(Action.Down, Key.A, Modifiers: Modifiers.Control), new(Action.Down, Key.A, Modifiers: Modifiers.Shift),
        new(Action.Tick, Delay: 1), new(Action.Tick, Delay: 2), new(Action.Interrupt), new(Action.Cancel),
        new(Action.Down, Key.A, 1), new(Action.Down, Key.B, 2)
    ];

    private static Layout Mixed(int window) => new("Mixed", Script.Text, window, new Dictionary<Gesture, string>
    {
        [new(Key.A)] = "a",
        [new(Key.B)] = "b",
        [new(Key.C)] = "c",
        [Gesture.Shift(Key.A)] = "!",
        [new(Key.A, Key.B)] = "x",
        [Gesture.Sequence(Key.D, Key.A)] = "u",
        [Gesture.Sequence(Key.D, Key.B, Key.C)] = "v",
        [Gesture.Sequence(Key.D, Key.D, Key.A)] = "w"
    });

    [TestMethod]
    public void AllFiveEventTracesMatchTheSpecification()
    {
        var engine = new TypingEngine(Mixed(2));
        var trace = new Event[5];
        int combinations = 1;
        for (int depth = 0; depth < trace.Length; depth++) combinations *= Alphabet.Length;
        Assert.AreEqual(1_048_576, combinations);
        for (int index = 0; index < combinations; index++)
        {
            int value = index;
            for (int i = 0; i < trace.Length; i++, value /= Alphabet.Length)
            {
                trace[i] = Alphabet[value % Alphabet.Length];
            }
            CheckTrace(engine, trace, index);
        }
    }

    private readonly record struct State(int Forwarded, int Captured, bool Repeating, Key Prefix,
        Key Continuation, Key Pending, string? Output, long Remaining);

    [TestMethod]
    public void EveryReachableModelStateHandlesEveryEventAndReleasesItsKeys()
    {
        var engine = new TypingEngine(Mixed(2));
        Key[] keys = [Key.A, Key.B, Key.C, Key.D, Key.Q];
        Event[] events = [
            .. Alphabet,
            .. keys.Skip(1).Select(key => new Event(Action.Down, key, Modifiers: Modifiers.Shift)),
            .. keys.Skip(1).Select(key => new Event(Action.Down, key, Modifiers: Modifiers.Control)),
            new(Action.Down, Key.Q), new(Action.Up, Key.Q), new(Action.Down), new(Action.Up)
        ];
        Event[] release = [.. keys.Select(key => new Event(Action.Up, key)), new(Action.Interrupt)];
        var seen = new HashSet<State> { default };
        var paths = new Queue<Event[]>();
        paths.Enqueue([]);
        int transitions = 0;
        while (paths.TryDequeue(out var prefix))
        {
            foreach (var step in events)
            {
                Event[] path = [.. prefix, step];
                State next = CheckTrace(engine, [.. path, .. release], transitions++, path.Length);
                Assert.IsTrue(engine.IsIdle);
                if (seen.Add(next)) paths.Enqueue(path);
            }
        }
        Assert.AreEqual(28, events.Distinct().Count());
        Assert.AreEqual(1176, seen.Count);
        Assert.AreEqual(576, seen.Count(state => state.Pending != Key.None));
        Assert.AreEqual(384, seen.Count(state => state.Prefix != Key.None));
        Assert.AreEqual(events.Length * seen.Count, transitions);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(60)]
    [DataRow(500)]
    public void GeneratedHeldKeysAndClockChangesMatchTheSpecification(int window)
    {
        var engine = new TypingEngine(Mixed(window));
        Key[] keys = [Key.A, Key.B, Key.C, Key.D, Key.Q, Key.None, (Key)255];
        int[] delays = [0, 0, 0, 1, window - 1, window, window + 1, 10_000];
        var trace = new Event[128];
        for (int seed = 0; seed < 512; seed++)
        {
            var random = new Random(seed);
            for (int i = 0; i < trace.Length; i++)
            {
                var action = random.Next(20) switch
                {
                    < 10 => Action.Down,
                    < 16 => Action.Up,
                    < 18 => Action.Tick,
                    18 => Action.Interrupt,
                    _ => Action.Cancel
                };
                var key = keys[random.Next(keys.Length)];
                var mods = random.Next(6) switch { 0 => Modifiers.Shift, 1 => (Modifiers)random.Next(16), _ => Modifiers.None };
                trace[i] = new(action, key, delays[random.Next(delays.Length)], mods);
            }
            CheckTrace(engine, trace, seed);
        }
    }

    private static State CheckTrace(TypingEngine engine, Event[] trace, int index, int observeAfter = 0)
    {
        var spec = new Specification();
        State observed = default;
        engine.Cancel();
        long clock = 0;
        for (int i = 0; i < trace.Length; i++)
        {
            var input = trace[i];
            clock += input.Delay;
            var expected = spec.Accept(input, clock, engine.Layout.WindowMs);
            if (i + 1 == observeAfter) observed = spec.Observe(clock);
            Decision actual = default;
            switch (input.Action)
            {
                case Action.Down: actual = engine.Down(input.Key, clock, input.Modifiers); break;
                case Action.Up: actual = engine.Up(input.Key, clock); break;
                case Action.Tick: actual = engine.Advance(clock); break;
                case Action.Interrupt: actual = engine.Interrupt(); break;
                case Action.Cancel: engine.Cancel(); break;
                default: throw new InvalidOperationException();
            }
            if (expected != actual || spec.Waiting != engine.Waiting || spec.Idle != engine.IsIdle
                || spec.Prefix != engine.Prefix || spec.Continuation != engine.Continuation)
            {
                Assert.Fail($"Case {index} at step {i}, expected {expected}, observed {actual}.\n"
                    + $"Expected state {spec.Idle}/{spec.Waiting}/{spec.Prefix}/{spec.Continuation}, "
                    + $"observed {engine.IsIdle}/{engine.Waiting}/{engine.Prefix}/{engine.Continuation}.\n"
                    + string.Join("\n", trace.Take(i + 1)));
            }
        }
        return observed;
    }

    private struct Specification
    {
        private int forwarded;
        private int captured;
        private bool repeating;
        private (Key Key, string Text, long Due)? deferred;
        public Key Prefix { get; private set; }
        public Key Continuation { get; private set; }
        public readonly bool Waiting => deferred != null;
        public readonly bool Idle => captured == 0 && forwarded == 0 && !Waiting && Prefix == Key.None;

        public readonly State Observe(long clock) => new(forwarded, captured, repeating, Prefix, Continuation,
            deferred?.Key ?? Key.None, deferred?.Text, deferred?.Due - clock ?? 0);

        public Decision Accept(Event input, long now, int window)
        {
            if (input.Action == Action.Cancel)
            {
                this = default;
                return default;
            }
            if (input.Action == Action.Interrupt) return Finish(Resolution.Interrupted);
            Decision due = deferred?.Due <= now ? Finish(Resolution.Deadline) : default;
            if (input.Action == Action.Tick) return due;
            Key key = input.Key;
            int bit = key switch { Key.A => 1, Key.B => 2, Key.C => 4, Key.D => 8, Key.Q => 16, _ => 0 };
            bool active = (captured & bit) != 0;
            if (input.Action == Action.Up)
            {
                captured &= ~bit;
                forwarded &= ~bit;
                if (key == Key.C) repeating = false;
                if (deferred?.Key == key) due = Finish(Resolution.Released);
                return due with { Consumed = active };
            }

            bool shifted = input.Modifiers == Modifiers.Shift;
            bool shortcut = (input.Modifiers & (Modifiers.Control | Modifiers.Alt | Modifiers.Windows)) != 0;
            if (active && (key != Key.C || !repeating || shortcut)) return due with { Consumed = true };
            if (bit == 0 || key == Key.Q || (forwarded & bit) != 0 || shortcut || shifted && key == Key.D)
            {
                forwarded |= bit;
                return due.First == null ? Finish(Resolution.Interrupted) : due;
            }

            captured |= bit;
            if (!active && !shifted && Prefix == Key.D)
            {
                string? word = (Continuation, key) switch
                {
                    (Key.None, Key.A) => "u",
                    (Key.B, Key.C) => "v",
                    (Key.D, Key.A) => "w",
                    _ => null
                };
                if (word != null)
                {
                    Prefix = Continuation = Key.None;
                    return new(true, word, Reason: Resolution.Sequence);
                }
                if (Continuation == Key.None && key is Key.D or Key.B)
                {
                    Continuation = key;
                    return new(true);
                }
            }
            if ((deferred?.Key, key) is (Key.A, Key.B) or (Key.B, Key.A))
            {
                deferred = null;
                return new(true, shifted ? "X" : "x", Reason: Resolution.Chord);
            }

            var result = due.First == null ? Finish(Resolution.Interrupted) : due;
            result = result with { Consumed = true };
            switch (key)
            {
                case Key.D:
                    Prefix = key;
                    return result;
                case Key.A:
                case Key.B:
                    string single = key == Key.A ? shifted ? "!" : "a" : shifted ? "B" : "b";
                    deferred = (key, single, now + window);
                    return result;
                case Key.C:
                    repeating = true;
                    string letter = shifted ? "C" : "c";
                    return result.First == null
                        ? new(true, letter, Reason: active ? Resolution.Repeated : Resolution.Direct)
                        : result with { Second = letter };
                default:
                    throw new InvalidOperationException();
            }
        }

        private Decision Finish(Resolution reason)
        {
            string? text = deferred?.Text;
            deferred = null;
            Prefix = Continuation = Key.None;
            return text == null ? default : new(false, text, Reason: reason);
        }
    }
}
