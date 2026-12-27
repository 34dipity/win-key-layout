namespace KeyLayout.Core;

public enum Resolution { None, Direct, Chord, Released, Deadline, Interrupted, Repeated, Sequence }

public readonly record struct Decision(bool Consumed, string? First = null, string? Second = null, Resolution Reason = Resolution.None)
{
    public string Text => string.Concat(First, Second);
}

public sealed class TypingEngine
{
    private enum Press { Free, Native, Suppressed, Repeatable }
    private readonly Press[] held = new Press[128];
    private Key pending;
    private string? pendingOutput;
    private long pendingAt;

    public TypingEngine(Layout layout) => Layout = layout ?? throw new ArgumentNullException(nameof(layout));
    public Layout Layout { get; }
    public Key Prefix { get; private set; }
    public Key Continuation { get; private set; }
    public bool IsIdle => Prefix == Key.None && pending == Key.None && !held.AsSpan().ContainsAnyExcept(Press.Free);
    public bool Waiting => pending != Key.None;

    public Decision Down(Key key, long now, Modifiers modifiers = Modifiers.None)
    {
        var elapsed = Advance(now);
        if (key == Key.None || !Enum.IsDefined(key)) return InterruptIfNeeded(elapsed);

        ref var press = ref held[(int)key];
        bool bypass = modifiers > Modifiers.Shift || (Layout.Script == Script.Kana && modifiers != Modifiers.None);
        if (press == Press.Native) return InterruptIfNeeded(elapsed);
        if (press == Press.Suppressed) return elapsed with { Consumed = true };
        if (modifiers == Modifiers.None && press == Press.Free)
        {
            if (Prefix != Key.None)
            {
                var next = Continuation == Key.None
                    ? Gesture.Sequence(Prefix, key) : Gesture.Sequence(Prefix, Continuation, key);
                if (Layout.Continues(next))
                {
                    Continuation = key;
                    press = Press.Suppressed;
                    return new(true);
                }
                if (Layout.Bindings.TryGetValue(next, out var sequence))
                {
                    Prefix = Continuation = Key.None;
                    press = Press.Suppressed;
                    return new(true, sequence, Reason: Resolution.Sequence);
                }
            }
            if (Layout.IsPrefix(key))
            {
                var prior = InterruptIfNeeded(elapsed);
                Prefix = key;
                press = Press.Suppressed;
                return prior with { Consumed = true };
            }
        }
        bool customShift = modifiers == Modifiers.Shift && Layout.Bindings.ContainsKey(Gesture.Shift(key));
        var gesture = customShift ? Gesture.Shift(key) : new Gesture(key);
        if (bypass || !Layout.Bindings.TryGetValue(gesture, out string? single))
        {
            if (press == Press.Repeatable) return elapsed with { Consumed = true };
            press = Press.Native;
            return InterruptIfNeeded(elapsed);
        }

        if (Waiting && Layout.Bindings.TryGetValue(new(pending, key), out string? chord))
        {
            press = Press.Suppressed;
            ClearPending();
            return new(true, modifiers == Modifiers.Shift ? Keyboard.Shift(chord) : chord, Reason: Resolution.Chord);
        }
        string value = !customShift && modifiers == Modifiers.Shift ? Keyboard.Shift(single) : single;
        var previous = InterruptIfNeeded(elapsed);
        if (Layout.IsCandidate(key))
        {
            pendingAt = now;
            pending = key;
            pendingOutput = value;
            press = Press.Suppressed;
            return previous with { Consumed = true };
        }
        var reason = press == Press.Repeatable ? Resolution.Repeated : Resolution.Direct;
        press = Layout.Script == Script.Kana ? Press.Suppressed : Press.Repeatable;
        return previous.First == null
            ? new(true, value, Reason: reason)
            : previous with { Consumed = true, Second = value };
    }

    public Decision Up(Key key, long now)
    {
        var result = Advance(now);
        if (key == Key.None || !Enum.IsDefined(key)) return result;
        bool consumed = held[(int)key] is Press.Suppressed or Press.Repeatable;
        held[(int)key] = Press.Free;
        if (pending == key) result = Flush(Resolution.Released);
        return result with { Consumed = consumed };
    }

    public Decision Advance(long now) =>
        Waiting && now - pendingAt >= Layout.WindowMs ? Flush(Resolution.Deadline) : default;

    public Decision Interrupt()
    {
        Prefix = Continuation = Key.None;
        return Waiting ? Flush(Resolution.Interrupted) : default;
    }

    public void Cancel()
    {
        Prefix = Continuation = Key.None;
        Array.Clear(held);
        ClearPending();
    }

    private Decision InterruptIfNeeded(Decision elapsed) => Waiting || Prefix != Key.None ? Interrupt() : elapsed;

    private Decision Flush(Resolution reason)
    {
        var result = new Decision(false, pendingOutput, Reason: reason);
        ClearPending();
        return result;
    }

    private void ClearPending()
    {
        pending = Key.None;
        pendingOutput = null;
        pendingAt = 0;
    }
}
