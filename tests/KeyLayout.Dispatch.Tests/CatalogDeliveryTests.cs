namespace KeyLayout.Windows;

[TestClass]
public sealed class CatalogDeliveryTests
{
    [TestMethod]
    public void EveryCompleteKeyboardAndLayoutDeliversEachAssignmentExactlyOnce()
    {
        var destination = new Destination();
        int combinations = 0, complete = 0, bindings = 0;
        foreach (var keyboard in PhysicalCatalog.All)
        {
            var positions = keyboard.Keys.Select(cap => Keyboard.Position((uint)cap.Key)).ToHashSet();
            foreach (var layout in Presets.All)
            {
                combinations++;
                var missing = layout.RequiredKeys.Except(positions).Order().ToArray();
                CollectionAssert.AreEqual(missing, keyboard.Missing(layout).ToArray());
                Assert.AreEqual(missing.Length == 0, keyboard.Covers(layout));
                if (missing.Length != 0) continue;
                complete++;
                var profile = new Profile("Editor", keyboard.Board, layout);
                Assert.IsTrue(profile.IsValid, $"{keyboard.Name} / {layout.Name}");
                var route = new InputRoute(profile, destination);
                long time = 0;
                foreach (var (gesture, output) in layout.Bindings)
                {
                    destination.Expect(output);
                    if (!Replay(gesture, route, time) || !route.IsIdle || route.Failed || !destination.Delivered)
                    {
                        Assert.Fail($"{keyboard.Name} / {layout.Name} / {gesture} did not deliver {output} exactly once.");
                    }
                    time += 1000;
                    bindings++;
                }
            }
        }
        Console.WriteLine($"Combinations {combinations}, complete {complete}, delivered bindings {bindings}.");
        Assert.AreEqual(PhysicalCatalog.All.Count * Presets.All.Count, combinations);
        Assert.IsTrue(complete >= 102_741);
        Assert.IsTrue(bindings >= Presets.All.Sum(layout => layout.Bindings.Count));
    }

    private static bool Replay(Gesture gesture, InputRoute route, long time)
    {
        var modifiers = gesture.Kind == GestureKind.Shift ? Modifiers.Shift : Modifiers.None;
        if (!route.KeyEvent(gesture.First, true, time, modifiers)) return false;
        if (gesture.IsPair && !route.KeyEvent(gesture.Second, true, time)) return false;
        if (!route.KeyEvent(gesture.First, false, time + 1)) return false;
        if (gesture.IsPair) return route.KeyEvent(gesture.Second, false, time + 2);
        if (gesture.Kind != GestureKind.Sequence) return true;
        if (!route.KeyEvent(gesture.Second, true, time + 2) || !route.KeyEvent(gesture.Second, false, time + 3)) return false;
        return gesture.Third == Key.None || route.KeyEvent(gesture.Third, true, time + 4)
            && route.KeyEvent(gesture.Third, false, time + 5);
    }

    private sealed class Destination : IInputPort, ITransport
    {
        private static readonly Focus Field = new(1, 2, 3, 4, 5);
        private readonly KeySender sender;
        private string? expected;
        internal bool Delivered { get; private set; }

        internal Destination() => sender = new(this);

        internal void Expect(string output)
        {
            expected = output;
            Delivered = false;
        }

        public Focus? ReadFocus() => Field;

        public bool TrySend(Focus destination, Profile profile, Decision decision) =>
            destination == Field && decision.First == expected && decision.Second == null && !Delivered
            && sender.Send(decision, profile.Layout.Script, destination.Language);

        public short Translate(char symbol, nint language) => symbol switch
        {
            >= '0' and <= '9' => (short)symbol,
            ',' => 0xbc,
            '-' => 0xbd,
            '.' => 0xbe,
            '/' => 0xbf,
            '[' => 0xdb,
            ']' => 0xdd,
            _ => -1
        };

        public int Send(ReadOnlySpan<Packet> keys)
        {
            if (Delivered || keys.Length is < 2 or > 64 || keys.Length % 2 != 0) return 0;
            for (int i = 0; i < keys.Length; i += 2)
            {
                var down = keys[i];
                var up = keys[i + 1];
                if (down.Type != 1 || up.Type != 1 || down.VirtualKey != up.VirtualKey || down.Scan != up.Scan
                    || (down.VirtualKey == 0) == (down.Scan == 0) || down.Flags != (down.Scan == 0 ? 0u : 4u)
                    || up.Flags != down.Flags + 2) return 0;
            }
            Delivered = true;
            return keys.Length;
        }
    }
}
