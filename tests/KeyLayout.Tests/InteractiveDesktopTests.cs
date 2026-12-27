using KeyLayout.Windows;

namespace KeyLayout.Tests;

[TestClass]
[TestCategory("InteractiveDesktop")]
[DoNotParallelize]
public sealed class InteractiveDesktopTests
{
    private static readonly Profile EmptyTarget = new(
        Path.Combine(AppContext.BaseDirectory, "AbsentTarget.exe"), Board.Jis, Presets.Practice);

    [TestMethod]
    public async Task ASecondWorkerCannotStartUntilTheFirstReleasesTheHotkey()
    {
        using var first = new DesktopRemapper();
        using var second = new DesktopRemapper();
        Assert.IsNull(first.Status.Current);
        var trial = await first.BeginAsync(EmptyTarget, 60);
        Assert.IsTrue(trial.IsTrial, trial.Reason.ToString());
        Assert.IsFalse(trial.Attached);
        var rejected = await second.BeginAsync(EmptyTarget, 60);
        Assert.IsNull(rejected.Current);
        Assert.AreEqual(StopReason.ShortcutUnavailable, rejected.Reason);
        var stopped = await first.RestoreAsync();
        Assert.IsNull(stopped.Current);
        var resumed = await second.ResumeAsync(EmptyTarget);
        Assert.AreEqual(EmptyTarget, resumed.Current);
        Assert.IsFalse(resumed.Attached);
        await second.StopAsync();
        Assert.IsNull(second.Status.Current);
    }

    [TestMethod]
    public async Task WorkerStopsAfterTheUserInterfaceStopsResponding()
    {
        using var worker = new DesktopRemapper();
        var trial = await worker.BeginAsync(EmptyTarget, 60);
        Assert.IsTrue(trial.IsTrial);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        while (worker.Status.Current != null) await Task.Delay(50, timeout.Token);
        Assert.AreEqual(StopReason.Disconnected, worker.Status.Reason);
        Assert.IsFalse(worker.Status.Attached);
        Assert.IsNull((await worker.AdoptAsync()).Current);
    }
}
