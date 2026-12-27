using System.Reflection;

[assembly: DoNotParallelize]

namespace KeyLayout.Windows;

[TestClass]
public sealed class DispatchTests
{
    private static readonly Profile Writing = new("Writer", Board.Us, Presets.Qwerty);
    private static readonly Profile Kana = new("writer", Board.Jis, Presets.Practice);

    private static SimulatedDesktop Desktop => Native.Desktop;

    [AssemblyInitialize]
    public static void RequireSimulatedInput(TestContext context)
    {
        var assembly = typeof(DispatchTests).Assembly;
        Assert.AreSame(assembly, typeof(DesktopRemapper).Assembly);
        Assert.IsFalse(assembly.GetReferencedAssemblies().Any(a => a.Name == "KeyLayout.Windows"));
        const BindingFlags methods = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        foreach (var type in assembly.GetTypes())
        {
            foreach (var method in type.GetMethods(methods | BindingFlags.DeclaredOnly))
            {
                Assert.IsFalse(method.Attributes.HasFlag(MethodAttributes.PinvokeImpl), method.Name);
            }
        }
    }

    [TestInitialize]
    public void Reset() => Native.Desktop = new();

    [TestCleanup]
    public void CheckCleanup()
    {
        Assert.IsFalse(Desktop.Worker?.IsAlive == true);
        Assert.IsEmpty(Desktop.Held);
    }

    [TestMethod]
    [DataRow(Resource.Shortcut, StopReason.ShortcutUnavailable, 0)]
    [DataRow(Resource.Power, StopReason.Unavailable, 1)]
    [DataRow(Resource.Timer, StopReason.Unavailable, 2)]
    [DataRow(Resource.Focus, StopReason.Unavailable, 3)]
    [DataRow(Resource.Keyboard, StopReason.Unavailable, 4)]
    public async Task PartialSetupReleasesEveryAcquiredResource(Resource failure, StopReason expected, int count)
    {
        Desktop.Failure = failure;
        using var worker = new DesktopRemapper();
        var stopped = await worker.BeginAsync(Kana, 60);
        Assert.IsNull(stopped.Current);
        Assert.IsFalse(stopped.Attached);
        Assert.IsFalse(stopped.IsTrial);
        Assert.AreEqual(expected, stopped.Reason);
        Assert.IsEmpty(Desktop.Held);
        Assert.AreEqual(count, Desktop.Released.Distinct().Count());
        Desktop.Failure = null;
        var active = await worker.ResumeAsync(Writing);
        Assert.IsTrue(active.Attached);
        Assert.HasCount(5, Desktop.Held);
    }

    [TestMethod]
    [DataRow(Resource.Shortcut)]
    [DataRow(Resource.Power)]
    [DataRow(Resource.Timer)]
    [DataRow(Resource.Focus)]
    [DataRow(Resource.Keyboard)]
    public async Task AReleaseErrorStillAttemptsAllRemainingCleanup(Resource failure)
    {
        using var worker = new DesktopRemapper();
        Assert.IsTrue((await worker.ResumeAsync(Writing)).Attached);
        Desktop.ReleaseError = failure;
        var status = await worker.StopAsync();
        Assert.IsNull(status.Current);
        Assert.IsFalse(status.Attached);
        Assert.AreEqual(StopReason.SystemError, status.Reason);
        CollectionAssert.AreEquivalent(Enum.GetValues<Resource>(), Desktop.Released);
    }

    [TestMethod]
    public async Task TrialSwitchesDiscardPendingInputAndRestoreTheSavedProfile()
    {
        using var worker = new DesktopRemapper();
        var active = await worker.ResumeAsync(Writing);
        Assert.IsTrue(active.Attached);
        Assert.AreEqual((0x4003u, 0x79u), Desktop.Shortcut);
        var trial = await worker.BeginAsync(Kana, 60);
        Assert.IsTrue(trial.IsTrial);
        Assert.AreEqual(60, trial.SecondsLeft);
        Assert.IsTrue(await Desktop.Press(Key.K));
        var restored = await worker.RestoreAsync();
        Assert.AreSame(Writing, restored.Current);
        Assert.AreEqual(StopReason.Restored, restored.Reason);
        Desktop.Now += 100;
        await Desktop.Dispatch();
        Assert.IsEmpty(Desktop.Sent);
        Assert.IsTrue(await Desktop.Press(Key.A));
        Assert.IsTrue(await Desktop.Press(Key.A, down: false));
        Assert.AreEqual((ushort)'A', Desktop.Sent.Single()[0].VirtualKey);
        await worker.BeginAsync(Kana, 60);
        var adopted = await worker.AdoptAsync();
        Assert.IsFalse(adopted.IsTrial);
        Assert.AreSame(Kana, adopted.Current);
        Assert.AreEqual(StopReason.None, adopted.Reason);
    }

    [TestMethod]
    public async Task EmergencyStopDiscardsBothProfilesAndPendingInput()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        await worker.BeginAsync(Kana, 60);
        Assert.IsTrue(await Desktop.Press(Key.K));
        await Desktop.Dispatch(Native.HotKey, 1);
        Assert.IsTrue(worker.Status.IsTrial);
        await Desktop.Dispatch(Native.HotKey, (nuint)Desktop.ShortcutId);
        Assert.IsNull(worker.Status.Current);
        Assert.AreEqual(StopReason.Emergency, worker.Status.Reason);
        Assert.IsEmpty(Desktop.Held);
        Assert.IsEmpty(Desktop.Sent);
        Assert.IsNull((await worker.RestoreAsync()).Current);
    }

    [TestMethod]
    public async Task ErrorReadingMessagesIsDifferentFromOrderlyShutdown()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        Assert.IsTrue(Desktop.EndLoop(-1));
        Assert.AreEqual(StopReason.SystemError, worker.Status.Reason);
        Assert.IsNull(worker.Status.Current);
        Assert.IsEmpty(Desktop.Held);
    }

    [TestMethod]
    public async Task ConcurrentCommandsEachReceiveTheirOwnResult()
    {
        using var worker = new DesktopRemapper();
        var profiles = Enumerable.Range(0, 64).Select(i => Writing with { Target = $"Writer-{i}" }).ToArray();
        var tasks = profiles.Select(profile => Task.Run(() => worker.ResumeAsync(profile))).ToArray();
        var results = await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(5));
        for (int i = 0; i < profiles.Length; i++)
        {
            Assert.AreSame(profiles[i], results[i].Current);
            Assert.IsFalse(results[i].Attached);
        }
        Assert.IsNull((await worker.StopAsync()).Current);
        Assert.IsEmpty(Desktop.Held);
        Assert.IsTrue((await worker.BeginAsync(Kana, 60)).Attached);
    }

    [TestMethod]
    public async Task AStartupErrorUnblocksTheFirstRequest()
    {
        Desktop.Fault = Fault.Start;
        using var worker = new DesktopRemapper();
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => worker.ResumeAsync(Writing).WaitAsync(TimeSpan.FromSeconds(2)));
        Assert.IsTrue(Desktop.Worker!.Join(TimeSpan.FromSeconds(2)));
        Assert.AreEqual(StopReason.SystemError, worker.Status.Reason);
    }

    [TestMethod]
    public async Task OrderlyExitCompletesPendingRequestsAndRejectsNewOnes()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        Task<RuntimeStatus>? pending = null;
        Assert.IsTrue(Desktop.EndLoop(0, () => pending = worker.BeginAsync(Kana, 60)));
        var stopped = await pending!.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.IsNull(stopped.Current);
        Assert.AreEqual(StopReason.Manual, stopped.Reason);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(worker.AdoptAsync);
    }

    [TestMethod]
    public async Task ALookupExceptionReleasesTheTimerAndAllowsANewRequest()
    {
        Desktop.Fault = Fault.Lookup;
        using var worker = new DesktopRemapper();
        var failed = await worker.BeginAsync(Kana, 60);
        Assert.AreEqual(StopReason.SystemError, failed.Reason);
        Assert.IsNull(failed.Current);
        Assert.IsEmpty(Desktop.Held);
        Desktop.Fault = null;
        Assert.IsTrue((await worker.ResumeAsync(Writing)).Attached);
    }

    [TestMethod]
    public async Task ATransportExceptionStopsTheSessionAndPassesThePhysicalKey()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        Desktop.Fault = Fault.Send;
        Assert.IsFalse(await Desktop.Press(Key.A));
        Assert.AreEqual(StopReason.SystemError, worker.Status.Reason);
        Assert.IsNull(worker.Status.Current);
        Assert.IsEmpty(Desktop.Sent);
        Assert.IsEmpty(Desktop.Held);
    }

    [TestMethod]
    public async Task AFailedTimerDeliveryStopsWithoutRetryingTheText()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Kana);
        Assert.IsTrue(await Desktop.Press(Key.K));
        Desktop.Now += 60;
        Desktop.SendLimit = 0;
        await Desktop.Dispatch();
        Assert.AreEqual(StopReason.SendFailure, worker.Status.Reason);
        Assert.IsEmpty(Desktop.Held);
        await Desktop.Dispatch();
        Assert.HasCount(1, Desktop.Sent);
    }

    [TestMethod]
    public async Task AnEarlierClockReadingCannotOverwriteANewerHeartbeat()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        Desktop.AfterClockRead = () =>
        {
            Desktop.Now += 2000;
            worker.Pulse();
        };
        worker.Pulse();
        Desktop.Now += 1000;
        await Desktop.Dispatch();
        Assert.IsTrue(worker.Status.Attached);
        Desktop.Now += 2000;
        await Desktop.Dispatch();
        Assert.AreEqual(StopReason.Disconnected, worker.Status.Reason);
    }

    [TestMethod]
    public async Task OnlyCommandsIssuedAfterAManualStopCanResumeInput()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        List<Task<RuntimeStatus>> calls = [];
        await Desktop.Dispatch(deliver: () =>
        {
            calls.Add(worker.BeginAsync(Kana, 60));
            calls.Add(worker.AdoptAsync());
            calls.Add(worker.StopAsync());
            calls.Add(worker.ResumeAsync(Writing));
        });
        var results = await Task.WhenAll(calls).WaitAsync(TimeSpan.FromSeconds(3));
        foreach (var result in results.Take(3))
        {
            Assert.IsNull(result.Current);
            Assert.AreEqual(StopReason.Manual, result.Reason);
        }
        Assert.AreSame(Writing, results[3].Current);
        Assert.IsTrue(results[3].Attached);
    }

    [TestMethod]
    public async Task AdoptionAfterADisconnectCannotRestoreThePriorProfile()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        await worker.BeginAsync(Kana, 60);
        Desktop.Now += 3000;
        var stopped = await worker.AdoptAsync();
        Assert.IsNull(stopped.Current);
        Assert.AreEqual(StopReason.Disconnected, stopped.Reason);
        Assert.IsNull((await worker.RestoreAsync()).Current);
        Assert.IsTrue((await worker.ResumeAsync(Writing)).Attached);
    }

    [TestMethod]
    public void DeliveryChecksTheDestinationOneLastTime()
    {
        bool permitted = true;
        var foreground = new Foreground(Writing.Target, () => permitted);
        Assert.IsNull(foreground.ReadFocus());
        foreground.Refresh();
        var focus = foreground.ReadFocus()!.Value;
        var decision = new Decision(true, "a");
        Desktop.Control++;
        Assert.IsFalse(foreground.TrySend(focus, Writing, decision));
        Desktop.Control--;
        permitted = false;
        Assert.IsFalse(foreground.TrySend(focus, Writing, decision));
        Assert.IsEmpty(Desktop.Sent);
    }

    [TestMethod]
    public async Task ARejectedStopStillBlocksNewInputBeforeTheNextTimer()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        Desktop.RejectPost = true;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(worker.StopAsync);
        Desktop.RejectPost = false;
        Assert.IsFalse(await Desktop.Press(Key.A));
        Assert.IsEmpty(Desktop.Sent);
        Assert.IsNull(worker.Status.Current);
        Assert.IsEmpty(Desktop.Held);
        Assert.IsTrue((await worker.ResumeAsync(Writing)).Attached);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ATrialBoundaryClearsPendingKeysEvenForTheSameProfile(bool restoring)
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Kana);
        if (restoring) await worker.BeginAsync(Kana, 60);
        Assert.IsTrue(await Desktop.Press(Key.K));
        Desktop.Now += 61;
        var status = restoring ? await worker.RestoreAsync() : await worker.BeginAsync(Kana, 60);
        Assert.AreEqual(!restoring, status.IsTrial);
        Assert.IsTrue(status.Attached);
        Assert.IsEmpty(Desktop.Sent);
    }

    [TestMethod]
    public async Task ImmediateResumeAfterAFailedPostCannotCompleteAnEarlierChord()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Kana);
        Assert.IsTrue(await Desktop.Press(Key.K));
        Desktop.RejectPost = true;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(worker.StopAsync);
        Desktop.RejectPost = false;
        Desktop.Now += 61;
        Assert.IsTrue((await worker.ResumeAsync(Kana)).Attached);
        Assert.IsEmpty(Desktop.Sent);
    }

    [TestMethod]
    [DataRow(StopReason.Emergency)]
    [DataRow(StopReason.Suspended)]
    public async Task AQueuedRequestCannotRestartAfterAnUrgentStop(StopReason reason)
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        Task<RuntimeStatus>? pending = null;
        await Desktop.Dispatch(reason == StopReason.Emergency ? Native.HotKey : Native.Timer, (nuint)Desktop.ShortcutId, () =>
        {
            pending = worker.BeginAsync(Kana, 60);
            if (reason == StopReason.Suspended) Desktop.Power!(0, 4, 0);
        });
        var result = await pending!.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.IsNull(result.Current);
        Assert.AreEqual(reason, result.Reason);
        Assert.IsEmpty(Desktop.Held);
        Assert.IsTrue((await worker.ResumeAsync(Writing)).Attached);
    }

    [TestMethod]
    public async Task AFailedPostCannotConsumeTheNextRequest()
    {
        using var worker = new DesktopRemapper();
        Desktop.RejectPost = true;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => worker.BeginAsync(Kana, 60));
        Desktop.RejectPost = false;
        var status = await worker.ResumeAsync(Writing).WaitAsync(TimeSpan.FromSeconds(2));
        Assert.AreSame(Writing, status.Current);
        Assert.IsFalse(status.IsTrial);
        Assert.IsTrue(status.Attached);
    }

    [TestMethod]
    public async Task AReusedWindowHandleMustFollowTheReplacementProcess()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Kana);
        Assert.IsTrue(await Desktop.Press(Key.K));
        uint prior = Desktop.Process;
        Desktop.Process++;
        Desktop.Now += 60;
        await Desktop.Dispatch();
        Assert.IsTrue(worker.Status.Attached);
        CollectionAssert.AreEqual(new[] { prior, Desktop.Process }, Desktop.ObservedProcesses);
        Assert.IsEmpty(Desktop.Sent);
    }

    [TestMethod]
    public async Task TheWorkerOnlyAttachesWhileTheTargetIsInFront()
    {
        Desktop.Target = "Elsewhere";
        using var worker = new DesktopRemapper();
        Assert.IsFalse((await worker.ResumeAsync(Kana)).Attached);
        Assert.IsNull(Desktop.Keyboard);
        Desktop.Target = "Writer";
        Desktop.Window = 5;
        await Desktop.Dispatch();
        Assert.IsTrue(worker.Status.Attached);
        Assert.IsTrue(await Desktop.Press(Key.K));
        Desktop.Window = 0;
        await Desktop.Dispatch();
        Assert.IsFalse(worker.Status.Attached);
        Assert.IsNull(Desktop.Keyboard);
        Assert.IsEmpty(Desktop.Sent);
        Desktop.Window = 5;
        Desktop.Process = (uint)Environment.ProcessId;
        await Desktop.Dispatch();
        Assert.IsFalse(worker.Status.Attached);
    }

    [TestMethod]
    [DataRow("control")]
    [DataRow("active")]
    [DataRow("menu")]
    [DataRow("move")]
    [DataRow("thread")]
    [DataRow("process")]
    [DataRow("window")]
    [DataRow("layout")]
    [DataRow("gui")]
    public async Task InvalidFocusCannotCaptureOrFlushAQueuedPress(string failure)
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Kana);
        Assert.IsTrue(await Desktop.Press(Key.K));
        switch (failure)
        {
            case "control": Desktop.Control = 0; break;
            case "active": Desktop.Active = 7; break;
            case "menu": Desktop.MenuOwner = 7; break;
            case "move": Desktop.MoveSize = 7; break;
            case "thread": Desktop.InputThread = 0; break;
            case "process": Desktop.ChildProcess = 1; break;
            case "window": Desktop.WindowThread = 0; break;
            case "layout": Desktop.Layout = 0; break;
            case "gui": Desktop.GuiUnavailable = true; break;
            default: throw new InvalidOperationException();
        }
        Desktop.Now += 100;
        Assert.IsFalse(await Desktop.Press(Key.A));
        Assert.IsFalse(worker.Status.Attached);
        Assert.IsEmpty(Desktop.Sent);
    }

    [TestMethod]
    public async Task FocusEventsCancelAnUnexpiredChordEvenIfTheControlReturns()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Kana);
        Assert.IsTrue(await Desktop.Press(Key.K));
        await Desktop.Dispatch(deliver: () => Desktop.Focus!(42, Native.FocusEvent, 1, 0, 0, 12, 0));
        Desktop.Now += 80;
        await Desktop.Dispatch();
        Assert.IsEmpty(Desktop.Sent);
        Assert.IsFalse(await Desktop.Press(Key.K, down: false));
    }

    [TestMethod]
    public async Task TheTimerReleasesOnlyTheSingleThatHasReachedItsDeadline()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Kana);
        Assert.IsTrue(await Desktop.Press(Key.K));
        Desktop.Now += 59;
        await Desktop.Dispatch();
        Assert.IsEmpty(Desktop.Sent);
        Desktop.Now++;
        await Desktop.Dispatch();
        Assert.AreEqual((ushort)'I', Desktop.Sent.Single()[0].VirtualKey);
        Assert.IsTrue(await Desktop.Press(Key.K, down: false));
        Assert.HasCount(1, Desktop.Sent);
    }

    [TestMethod]
    public async Task InjectedExtendedAndShortcutEventsCannotStartMappings()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        Assert.IsFalse(await Desktop.Press(Key.A, flags: Native.Injected));
        Assert.IsFalse(await Desktop.Press(Key.A, flags: 1));
        Assert.IsFalse(await Desktop.Press(Key.A, code: -1));
        foreach (int modifier in new[] { 0x11, 0x12, 0x5b, 0x5c })
        {
            Desktop.Modifier = modifier;
            Assert.IsFalse(await Desktop.Press(Key.A, system: true));
            Desktop.Modifier = 0;
            Assert.IsFalse(await Desktop.Press(Key.A, down: false));
        }
        Assert.IsEmpty(Desktop.Sent);
        Assert.IsTrue(await Desktop.Press(Key.A, system: true));
        Assert.HasCount(1, Desktop.Sent);
    }

    [TestMethod]
    public async Task PartialDeliveryStopsAndReleasesTheOutstandingKey()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        Desktop.SendLimit = 1;
        Assert.IsTrue(await Desktop.Press(Key.A));
        Assert.AreEqual(StopReason.SendFailure, worker.Status.Reason);
        Assert.IsNull(worker.Status.Current);
        Assert.IsEmpty(Desktop.Held);
        Assert.HasCount(2, Desktop.Sent);
        Assert.AreEqual(Desktop.Sent[0][1], Desktop.Sent[1].Single());
    }

    [TestMethod]
    public async Task PowerNotificationDiscardsTheTrialAndItsPreviousProfile()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        await worker.BeginAsync(Kana, 60);
        Assert.IsTrue(await Desktop.Press(Key.K));
        await Desktop.Dispatch(deliver: () => Desktop.Power!(0, 4, 0));
        Assert.AreEqual(StopReason.Suspended, worker.Status.Reason);
        Assert.IsNull(worker.Status.Current);
        Assert.IsEmpty(Desktop.Sent);
        Assert.IsEmpty(Desktop.Held);
        Assert.IsNull((await worker.RestoreAsync()).Current);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ADelayedHeartbeatCannotReviveAStaleSession(bool latePulse)
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        Desktop.Now += 2999;
        await Desktop.Dispatch();
        Assert.IsTrue(worker.Status.Attached);
        Desktop.Now++;
        if (latePulse) worker.Pulse();
        Assert.IsFalse(await Desktop.Press(Key.A));
        Assert.AreEqual(StopReason.Disconnected, worker.Status.Reason);
        Assert.IsNull(worker.Status.Current);
        Assert.IsEmpty(Desktop.Held);
        Assert.IsEmpty(Desktop.Sent);
    }

    [TestMethod]
    public async Task ExpiryCannotSendBetweenTheDeadlineAndTheNextTimer()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Writing);
        await worker.BeginAsync(Kana, 60);
        for (int i = 0; i < 60; i++)
        {
            Desktop.Now += 1000;
            worker.Pulse();
        }
        Assert.IsFalse(await Desktop.Press(Key.K));
        Assert.AreEqual(StopReason.Expired, worker.Status.Reason);
        Assert.AreSame(Writing, worker.Status.Current);
        Assert.IsEmpty(Desktop.Sent);
    }

    [TestMethod]
    public async Task ARejectedShutdownWaitsForCleanupAndKeepsTheErrorStatus()
    {
        var worker = new DesktopRemapper();
        try
        {
            await worker.ResumeAsync(Writing);
            Desktop.RejectShutdown = true;
        }
        finally
        {
            worker.Dispose();
        }
        Assert.IsTrue(Desktop.Worker!.Join(TimeSpan.FromSeconds(2)));
        Assert.AreEqual(StopReason.SystemError, worker.Status.Reason);
        Assert.IsFalse(worker.Status.Attached);
        Assert.IsEmpty(Desktop.Held);
    }

    [TestMethod]
    public async Task AnUnrelatedFocusHookCannotDiscardAChord()
    {
        using var worker = new DesktopRemapper();
        await worker.ResumeAsync(Kana);
        Desktop.Modifier = 0x10;
        Assert.IsFalse(await Desktop.Press(Key.K));
        Assert.IsFalse(await Desktop.Press(Key.K, down: false));
        Desktop.Modifier = 0;
        Assert.IsTrue(await Desktop.Press(Key.K));
        await Desktop.Dispatch(deliver: () => Desktop.Focus!(73, Native.FocusEvent, 1, 0, 0, 12, 0));
        Desktop.Now += 60;
        await Desktop.Dispatch();
        Assert.AreEqual((ushort)'I', Desktop.Sent.Single()[0].VirtualKey);
    }

    [TestMethod]
    public async Task DisposalStopsTheThreadAndRejectsLaterRequests()
    {
        var worker = new DesktopRemapper();
        try
        {
            await worker.ResumeAsync(Writing);
        }
        finally
        {
            worker.Dispose();
        }
        worker.Dispose();
        Assert.IsEmpty(Desktop.Held);
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(worker.StopAsync);
    }
}
