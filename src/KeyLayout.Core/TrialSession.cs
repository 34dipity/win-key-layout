namespace KeyLayout.Core;

public sealed record Profile(string Target, Board Board, Layout Layout)
{
    public bool IsValid => !string.IsNullOrWhiteSpace(Target) && Enum.IsDefined(Board) && Layout.Supports(Board);
}

public enum StopReason
{
    None, Manual, Restored, Expired, Emergency, Disconnected, ShortcutUnavailable, Unsupported,
    Unavailable, SendFailure, TargetClosed, Suspended, SystemError
}

public sealed class TrialSession
{
    public const int HeartbeatTimeoutMs = 3000;
    private Profile? previous;
    private (long Start, int Duration)? trial;
    public Profile? Current { get; private set; }
    public StopReason Reason { get; private set; }
    public bool IsTrial => trial != null;

    public bool Begin(Profile profile, int seconds, long now, bool stopReserved)
    {
        if (IsTrial || !Validate(profile, stopReserved, seconds)) return false;
        previous = Current;
        Current = profile;
        trial = (now, seconds * 1000);
        Reason = StopReason.None;
        return true;
    }

    public bool Resume(Profile profile, bool stopReserved)
    {
        if (IsTrial || !Validate(profile, stopReserved, 60)) return false;
        Current = profile;
        Reason = StopReason.None;
        return true;
    }

    public bool Adopt(long now)
    {
        Expire(now);
        if (!IsTrial) return false;
        trial = null;
        previous = null;
        Reason = StopReason.None;
        return true;
    }

    public void Restore()
    {
        if (IsTrial) Revert(StopReason.Restored);
    }

    public void Stop(StopReason reason)
    {
        Current = previous = null;
        trial = null;
        Reason = reason;
    }

    public void Check(long now, long heartbeat)
    {
        if (Current == null) return;
        if (now - heartbeat >= HeartbeatTimeoutMs) Stop(StopReason.Disconnected);
        else Expire(now);
    }

    public int SecondsLeft(long now) => trial is { } window
        ? (int)Math.Max(0, (window.Duration - (now - window.Start) + 999) / 1000) : 0;

    private void Expire(long now)
    {
        if (trial is { } window && now - window.Start >= window.Duration) Revert(StopReason.Expired);
    }

    private void Revert(StopReason reason)
    {
        Current = previous;
        previous = null;
        trial = null;
        Reason = reason;
    }

    private bool Validate(Profile profile, bool stopReserved, int seconds)
    {
        if (!stopReserved)
        {
            Stop(StopReason.ShortcutUnavailable);
            return false;
        }
        if (!profile.IsValid || seconds is < 60 or > 600)
        {
            Reason = StopReason.Unsupported;
            return false;
        }
        return true;
    }
}
