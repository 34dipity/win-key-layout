using KeyLayoutStudio;

namespace KeyLayout.Windows;

[TestClass]
public sealed class TrialRequestTests
{
    private static readonly bool[] Overlapping = [true, true, true, false];
    private static readonly bool[] Consecutive = [true, false, true, false];
    private static readonly RuntimeStatus Stopped = new(null, false, 0, StopReason.Manual, false);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ControlsStayBusyUntilBothTheRequestAndStopComplete(bool stopFirst)
    {
        var requests = new TrialRequests();
        var start = new TaskCompletionSource<RuntimeStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stop = new TaskCompletionSource<RuntimeStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        List<bool> states = [];
        void Refresh() => states.Add(requests.Busy);
        var first = requests.RunAsync(() => start.Task, Refresh);
        Assert.IsNull(await requests.RunAsync(() => throw new InvalidOperationException(), Refresh));
        var urgent = requests.RunAsync(() => stop.Task, Refresh, urgent: true);
        (stopFirst ? stop : start).SetResult(Stopped);
        Assert.AreSame(Stopped, await (stopFirst ? urgent : first));
        Assert.IsTrue(requests.Busy);
        (stopFirst ? start : stop).SetResult(Stopped);
        Assert.AreSame(Stopped, await (stopFirst ? first : urgent));
        Assert.IsFalse(requests.Busy);
        CollectionAssert.AreEqual(Overlapping, states);
    }

    [TestMethod]
    public async Task RejectedAndUnchangedRequestsRestoreTheControls()
    {
        var requests = new TrialRequests();
        List<bool> states = [];
        void Refresh() => states.Add(requests.Busy);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            requests.RunAsync(() => Task.FromException<RuntimeStatus>(new InvalidOperationException()), Refresh));
        Assert.IsFalse(requests.Busy);
        Assert.AreSame(Stopped, await requests.RunAsync(() => Task.FromResult(Stopped), Refresh));
        CollectionAssert.AreEqual(Consecutive, states);
    }
}
