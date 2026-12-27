namespace KeyLayout.Core;

public sealed class KeyboardEditor
{
    private readonly List<PhysicalKeyboard> history = [];
    private readonly bool allowUnassigned;

    internal KeyboardEditor(string name, Board board, IEnumerable<Keycap> positions)
    {
        allowUnassigned = true;
        history.Add(new PhysicalKeyboard(name, board, positions, "読み込み・下書き", "", "Draft", name, draft: true));
    }

    public KeyboardEditor(PhysicalKeyboard original)
    {
        ArgumentNullException.ThrowIfNull(original);
        history.Add(original);
    }

    public PhysicalKeyboard Current => history[^1];
    public bool CanUndo => history.Count > 1;

    public void Change(int index, Keycap item)
    {
        if (Current.Keys[index] == item) return;
        var keys = Current.Keys.ToArray();
        keys[index] = item;
        Apply(Current.Board, keys);
    }

    public void ChangeBoard(Board board)
    {
        if (Current.Board == board) return;
        var keys = Current.Keys.Select(item => item.Key == Key.None || board.HasKey(item.Key)
            ? item : item with { Key = Key.None, Legend = item.Label(Current.Board) });
        Apply(board, keys);
    }

    public int Add()
    {
        if (Current.Keys.Count == PhysicalKeyboard.MaxKeys) throw new ArgumentException("キーは256個まで配置できます。");
        Apply(Current.Board, Current.Keys.Append(FreePosition()));
        return Current.Keys.Count - 1;
    }

    private Keycap FreePosition()
    {
        if (Current.Width + 1.25 <= PhysicalKeyboard.MaxWidth) return new(Key.None, "Fn", Current.Width + 0.25, 0);
        if (Current.Height + 1.25 <= PhysicalKeyboard.MaxHeight) return new(Key.None, "Fn", 0, Current.Height + 0.25);
        for (double y = 0; y <= PhysicalKeyboard.MaxHeight - 1; y += 0.25)
        {
            for (double x = 0; x <= PhysicalKeyboard.MaxWidth - 1; x += 0.25)
            {
                var item = new Keycap(Key.None, "Fn", x, y);
                if (!Current.Keys.Any(item.Overlaps)) return item;
            }
        }
        throw new ArgumentException("キーを追加できる空きがありません。");
    }

    public void Remove(int index)
    {
        var keys = Current.Keys.ToList();
        keys.RemoveAt(index);
        Apply(Current.Board, keys);
    }

    public void Undo()
    {
        if (CanUndo) history.RemoveAt(history.Count - 1);
    }

    public PhysicalKeyboard Copy(string name) => new(name, Current.Board, Current.Keys);

    private void Apply(Board board, IEnumerable<Keycap> keys)
    {
        var candidate = allowUnassigned
            ? new PhysicalKeyboard(Current.Name, board, keys, "読み込み・下書き", "", "Draft", Current.Name, draft: true)
            : new PhysicalKeyboard(Current.Name, board, keys);
        if (history.Count >= 101) history.RemoveAt(1);
        history.Add(candidate);
    }
}
