namespace KeyLayout.Core;

public readonly record struct Focus(nint Window, nint Control, uint Process, uint Thread, nint Language);

public interface IInputPort
{
    Focus? ReadFocus();
    bool TrySend(Focus destination, Profile profile, Decision decision);
}

public sealed class InputRoute
{
    private readonly Profile profile;
    private readonly IInputPort port;
    private readonly TypingEngine engine;
    private Focus? bound;

    public InputRoute(Profile profile, IInputPort port)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(port);
        this.profile = profile;
        this.port = port;
        engine = new TypingEngine(profile.Layout);
    }

    public bool Failed { get; private set; }
    public bool IsIdle => engine.IsIdle;

    public bool KeyEvent(Key key, bool down, long now, Modifiers modifiers = Modifiers.None)
    {
        if (!RefreshFocus()) return false;
        if (!profile.Board.HasKey(key)) key = Key.None;
        var result = down ? engine.Down(key, now, modifiers) : engine.Up(key, now);
        Deliver(result);
        return result.Consumed;
    }

    public void Tick(long now)
    {
        if (!engine.IsIdle && RefreshFocus()) Deliver(engine.Advance(now));
    }

    public void Invalidate()
    {
        bound = null;
        engine.Cancel();
    }

    public bool RefreshFocus()
    {
        if (Failed) return false;
        var focus = port.ReadFocus();
        if (focus != bound)
        {
            engine.Cancel();
            bound = focus;
        }
        return bound != null;
    }

    private void Deliver(Decision result)
    {
        if (result.First == null || bound is not Focus focus) return;
        if (focus != port.ReadFocus())
        {
            Invalidate();
            return;
        }
        if (!port.TrySend(focus, profile, result))
        {
            Failed = true;
            Invalidate();
        }
    }
}
