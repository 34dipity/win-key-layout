using System.Globalization;

namespace KeyLayout.Core;

public sealed record Stroke(Key Key, long Start, long End, Modifiers Modifiers = Modifiers.None)
{
    public long Length => End - Start;
}

public sealed record PressPair(Stroke First, Stroke Second, bool HeldAtSecond)
{
    public long Gap => Second.Start - First.Start;
    public long Overlap => Math.Max(0, Math.Min(First.End, Second.End) - Second.Start);
    public long Length => Math.Max(First.End, Second.End) - First.Start;

    public static PressPair Example { get; } = new(new(Key.K, 0, 100), new(Key.A, 80, 160), true);

    public (string Text, Resolution Reason) Replay(Layout layout)
    {
        var engine = new TypingEngine(layout);
        string result = engine.Down(First.Key, First.Start, First.Modifiers).Text;
        if (!HeldAtSecond) result += engine.Up(First.Key, First.End).Text;
        var second = engine.Down(Second.Key, Second.Start, Second.Modifiers);
        result += second.Text + engine.Interrupt().Text;
        var reason = second.Reason is Resolution.Chord or Resolution.Sequence ? second.Reason
            : !HeldAtSecond ? Resolution.Released
            : Gap >= layout.WindowMs ? Resolution.Deadline : Resolution.Interrupted;
        return (result, reason);
    }
}

public sealed class PracticeSession(Layout layout)
{
    private readonly TypingEngine engine = new(layout);
    private Stroke? first;
    private Stroke? second;
    private bool overlap;

    public string Text { get; private set; } = "";
    public Layout Layout => engine.Layout;
    public bool IsIdle => engine.IsIdle;
    public bool Waiting => engine.Waiting;
    public Key Prefix => engine.Prefix;
    public Key Continuation => engine.Continuation;
    public PressPair? LastPair { get; private set; }
    public Resolution LastReason { get; private set; }

    public bool Down(Key key, long now, Modifiers modifiers = Modifiers.None)
    {
        var decision = engine.Down(key, now, modifiers);
        Apply(decision);
        if (!decision.Consumed)
        {
            first = second = null;
            return false;
        }

        if ((first?.Key == key && first.End == -1) || (second?.Key == key && second.End == -1)) return true;
        var down = new Stroke(key, now, -1, modifiers);
        if (first == null || second != null || first.Key == key || now - first.Start > 1500)
        {
            first = down;
            second = null;
            LastPair = null;
        }
        else
        {
            overlap = first.End == -1;
            second = down;
        }
        return true;
    }

    public bool Up(Key key, long now)
    {
        var decision = engine.Up(key, now);
        Apply(decision);
        if (first?.Key == key && first.End == -1) first = first with { End = now };
        if (second?.Key == key && second.End == -1) second = second with { End = now };
        if (first?.End >= 0 && second?.End >= 0)
        {
            LastPair = new(first, second, overlap);
            first = second = null;
        }
        return decision.Consumed;
    }

    public void Advance(long now) => Apply(engine.Advance(now));

    public void Backspace()
    {
        bool composing = Waiting || Prefix != Key.None;
        Blur();
        if (!composing && Text.Length > 0) Text = Text[..StringInfo.ParseCombiningCharacters(Text)[^1]];
    }

    public void Blur()
    {
        first = second = null;
        engine.Cancel();
    }

    public void Clear()
    {
        Blur();
        Text = "";
        LastPair = null;
        LastReason = Resolution.None;
    }

    private void Apply(Decision decision)
    {
        if (decision.First == null) return;
        LastReason = decision.Reason;
        const int limit = 100;
        string buffer = Text + decision.Text;
        int start = StringInfo.ParseCombiningCharacters(buffer)
            .FirstOrDefault(index => index >= buffer.Length - limit, buffer.Length);
        Text = buffer[start..];
    }
}
