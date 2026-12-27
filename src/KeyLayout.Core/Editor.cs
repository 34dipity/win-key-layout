namespace KeyLayout.Core;

public sealed record Change(Gesture Gesture, string? Before, string? After);

public sealed class Editor(Layout original)
{
    private readonly List<Layout> history = [original];
    private int index;

    public Layout Original { get; } = original;
    public Layout Current => history[index];
    public bool CanUndo => index > 0;
    public bool CanRedo => index < history.Count - 1;
    public bool Dirty => Current.Name != Original.Name || Current.Script != Original.Script || Current.WindowMs != Original.WindowMs || Changes.Count > 0;

    public IReadOnlyList<Change> Changes => Original.Bindings.Keys.Union(Current.Bindings.Keys)
        .Select(g => new Change(g, Original.Bindings.GetValueOrDefault(g), Current.Bindings.GetValueOrDefault(g)))
        .Where(change => change.Before != change.After)
        .OrderBy(change => change.Gesture.First).ThenBy(change => change.Gesture.Second).ToArray();

    public IReadOnlyList<Gesture> ImpactedPairs
    {
        get
        {
            var singles = Changes.Where(c => c.Gesture.Kind == GestureKind.Standard && !c.Gesture.IsPair).Select(c => c.Gesture.First).ToHashSet();
            return Current.Bindings.Keys.Where(g => g.IsPair && (singles.Contains(g.First) || singles.Contains(g.Second)))
                .OrderBy(g => g.First).ThenBy(g => g.Second).ToArray();
        }
    }

    public void Swap(Key first, Key second)
    {
        var a = new Gesture(first);
        var b = new Gesture(second);
        var map = Current.Bindings.ToDictionary();
        if (first == second || !map.TryGetValue(a, out var left) || !map.TryGetValue(b, out var right))
        {
            throw new ArgumentException("単打を割り当てたキーを2つ選んでください。");
        }
        (map[a], map[b]) = (right, left);
        map.Remove(Gesture.Shift(first), out var shiftA);
        map.Remove(Gesture.Shift(second), out var shiftB);
        if (shiftA != null) map[Gesture.Shift(second)] = shiftA;
        if (shiftB != null) map[Gesture.Shift(first)] = shiftB;
        Update(map);
    }

    public void Set(Gesture gesture, string output)
    {
        var map = Current.Bindings.ToDictionary();
        map[gesture] = output;
        if (Current.Script == Script.Latin && (gesture.Kind == GestureKind.Shift || !Symbols.IsValid(Script.Latin, gesture, output)))
        {
            if (!Symbols.IsText(output) || map.Any(item => item.Key.Kind == GestureKind.Standard && !item.Key.IsPair
                && item.Key.First is Key.Space or Key.NonConvert or Key.Convert && item.Value == item.Key.First.Label(Board.Jis)))
            {
                throw new ArgumentException("文字が使えないか、単打に変換キーの動作が含まれています。", nameof(output));
            }
            Save(new Layout(Current.Name, Script.Text, Current.WindowMs, map));
            return;
        }
        Update(map);
    }

    public void Remove(Gesture gesture)
    {
        var map = Current.Bindings.ToDictionary();
        if (map.Remove(gesture)) Update(map);
    }

    public void ChangeWindow(int value) => Save(Current.WithWindow(value));
    public void Rename(string value) => Save(Current.Rename(value));
    public void Undo() { if (CanUndo) --index; }
    public void Redo() { if (CanRedo) ++index; }

    private void Update(Dictionary<Gesture, string> map) =>
        Save(new Layout(Current.Name, Current.Script, Current.WindowMs, map));

    private void Save(Layout layout)
    {
        history.RemoveRange(index + 1, history.Count - index - 1);
        if (history.Count >= 101) history.RemoveAt(1);
        history.Add(layout);
        index = history.Count - 1;
    }
}
