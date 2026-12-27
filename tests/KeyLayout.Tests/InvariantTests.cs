namespace KeyLayout.Tests;

[TestClass]
public sealed class InvariantTests
{
    private static readonly Key[] Positions = [Key.K, Key.A, Key.Q];

    [TestMethod]
    [DataRow(0)]
    [DataRow(59)]
    [DataRow(60)]
    [DataRow(61)]
    public void SixEdgesAlwaysAccountForEachDistinctPressOnce(int gap)
    {
        var engine = new TypingEngine(Presets.Practice);
        for (int trace = 0; trace < 46_656; trace++)
        {
            var check = new Balance();
            int remaining = trace;
            for (int step = 0; step < 6; step++, remaining /= 6)
            {
                int key = remaining % 3;
                bool down = remaining % 6 < 3;
                var result = down ? engine.Down(Positions[key], gap * step) : engine.Up(Positions[key], gap * step);
                if (!check.Accepts(key, down, result)) Assert.Fail($"Trace {trace}, edge {step}, gap {gap}.");
            }
            for (int key = 0; key < Positions.Length; key++)
            {
                var result = engine.Up(Positions[key], 6 * gap);
                if (!check.Accepts(key, false, result)) Assert.Fail($"Trace {trace}, release {key}, gap {gap}.");
            }
            if (!check.Complete || !engine.IsIdle || engine.Advance(6 * gap + 1000) != default)
            {
                Assert.Fail($"Trace {trace} left a pending press at gap {gap}.");
            }
        }
    }

    [TestMethod]
    public void PressAccountingRejectsDuplicatedOutputAndMissingReleases()
    {
        var check = new Balance();
        Assert.IsTrue(check.Accepts(0, true, new(true)));
        Assert.IsTrue(check.Accepts(1, true, new(true, "ほ")));
        Assert.IsFalse(check.Complete);
        Assert.IsFalse(check.Accepts(1, false, new(true, "ほ")));

        check = new Balance();
        Assert.IsTrue(check.Accepts(2, true, new(true)));
        Assert.IsFalse(check.Accepts(2, false, new(true)));
    }

    private struct Balance
    {
        private int held;
        private int unspent;
        internal readonly bool Complete => held == 0 && unspent == 0;

        internal bool Accepts(int key, bool down, Decision decision)
        {
            int bit = 1 << key;
            if (decision.Consumed != (down || (held & bit) != 0)) return false;
            if (down && (held & bit) == 0)
            {
                held |= bit;
                unspent |= bit;
            }
            if (!Use(decision.First) || !Use(decision.Second)) return false;
            if (down) return true;
            held &= ~bit;
            return (unspent & bit) == 0;
        }

        private bool Use(string? output)
        {
            int cost = output switch
            {
                null => 0,
                "い" => 1,
                "の" => 2,
                "ー" => 4,
                "ほ" => 3,
                "ふぁ" => 5,
                _ => -1
            };
            if ((unspent & cost) != cost) return false;
            unspent &= ~cost;
            return true;
        }
    }
}
