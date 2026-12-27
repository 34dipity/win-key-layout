namespace KeyLayout.Core;

public readonly record struct DiagramChange(Key Key, string? Before, string? After, bool WasPrefix, bool IsPrefix);

public readonly record struct DiagramLayer(GestureKind Kind, Key First = Key.None, Key Second = Key.None)
{
    public static DiagramLayer Base => default;
    public static DiagramLayer Shift => new(GestureKind.Shift);

    public static IReadOnlyList<DiagramLayer> Available(Layout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var layers = new List<DiagramLayer> { Base };
        if (layout.Script != Script.Kana) layers.Add(Shift);
        var chords = layout.Bindings.Keys.Where(g => g.IsPair).SelectMany(g => new[] { g.First, g.Second });
        layers.AddRange(chords.GroupBy(key => key).OrderByDescending(group => group.Count()).ThenBy(group => group.Key)
            .Select(group => new DiagramLayer(GestureKind.Standard, group.Key)));
        var sequences = layout.Bindings.Keys.Where(g => g.Kind == GestureKind.Sequence);
        foreach (var group in sequences.GroupBy(g => g.First).OrderBy(group => group.Key))
        {
            layers.Add(new(GestureKind.Sequence, group.Key));
            layers.AddRange(group.Where(g => g.Third != Key.None).Select(g => g.Second).Distinct().Order()
                .Select(key => new DiagramLayer(GestureKind.Sequence, group.Key, key)));
        }
        return layers;
    }

    public string Title(Board board) => Kind switch
    {
        GestureKind.Shift => "Shift",
        GestureKind.Sequence when Second != Key.None => $"{First.Label(board)} → {Second.Label(board)} の後",
        GestureKind.Sequence => $"{First.Label(board)} の後",
        _ when First != Key.None => $"{First.Label(board)} と同時",
        _ => "通常"
    };

    public Gesture? Binding(Key key) => Kind switch
    {
        GestureKind.Shift => Gesture.Shift(key),
        GestureKind.Sequence when Second != Key.None => Gesture.Sequence(First, Second, key),
        GestureKind.Sequence => Gesture.Sequence(First, key),
        _ when key == First => null,
        _ => new Gesture(key, First)
    };

    public bool IsPrefix(Layout layout, Key key)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return this == Base ? layout.IsPrefix(key)
            : Kind == GestureKind.Sequence && Second == Key.None && layout.Continues(Gesture.Sequence(First, key));
    }

    public IReadOnlyList<DiagramChange> Changes(PhysicalKeyboard keyboard, Layout before, Layout after)
    {
        ArgumentNullException.ThrowIfNull(keyboard);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var changes = new List<DiagramChange>();
        foreach (var cap in keyboard.Keys)
        {
            var key = cap.Key;
            if (key == Key.None) continue;
            var oldText = Output(before, key);
            var newText = Output(after, key);
            bool oldPrefix = IsPrefix(before, key);
            bool newPrefix = IsPrefix(after, key);
            if (oldText != newText || oldPrefix != newPrefix)
            {
                changes.Add(new(key, oldText, newText, oldPrefix, newPrefix));
            }
        }
        return changes;
    }

    public string? Output(Layout layout, Key key)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (Binding(key) is not Gesture gesture) return null;
        return layout.Output(gesture) ?? (IsPrefix(layout, key) ? "→" : null);
    }
}
