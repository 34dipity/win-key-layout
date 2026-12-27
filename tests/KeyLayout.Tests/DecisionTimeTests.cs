using System.Diagnostics;

namespace KeyLayout.Tests;

[TestClass]
[DoNotParallelize]
public sealed class DecisionTimeTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ImmediateDecisionsStayBelowOneMillisecondAtTheNinetyNinthPercentile(bool concurrent)
    {
        var engine = new TypingEngine(Presets.Practice);
        var elapsed = new long[10_000];
        for (int step = 0; step < 1024; step++) Process(engine, step);

        using var started = new ManualResetEventSlim();
        using var complete = new ManualResetEventSlim();
        var worker = new Thread(() =>
        {
            var other = new TypingEngine(Presets.Nicola);
            started.Set();
            for (int step = 0; step < 500_000 && !complete.IsSet; step++) Process(other, step);
        })
        { IsBackground = true, Priority = ThreadPriority.BelowNormal };
        if (concurrent)
        {
            worker.Start();
            Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(3)));
        }

        for (int step = 0; step < elapsed.Length; step++)
        {
            long start = Stopwatch.GetTimestamp();
            Process(engine, step);
            elapsed[step] = Stopwatch.GetTimestamp() - start;
        }

        complete.Set();
        if (concurrent) Assert.IsTrue(worker.Join(TimeSpan.FromSeconds(3)));
        Assert.IsTrue(engine.IsIdle);
        Array.Sort(elapsed);
        var p99 = Stopwatch.GetElapsedTime(0, elapsed[9899]);
        Console.WriteLine($"p99={p99.TotalMicroseconds:F2} us, samples={elapsed.Length}, concurrent={concurrent}");
        Assert.IsTrue(p99 < TimeSpan.FromMilliseconds(1));
    }

    private static void Process(TypingEngine engine, int step)
    {
        int now = step * 20;
        switch (step % 8)
        {
            case 0: engine.Down(Key.K, now); break;
            case 1: engine.Down(Key.A, now); break;
            case 2: engine.Up(Key.K, now); break;
            case 3: engine.Up(Key.A, now); break;
            case 4: engine.Down(Key.Q, now); break;
            case 5: engine.Up(Key.Q, now); break;
            case 6: engine.Down(Key.C, now, Modifiers.Control); break;
            case 7: engine.Up(Key.C, now); break;
        }
    }
}
