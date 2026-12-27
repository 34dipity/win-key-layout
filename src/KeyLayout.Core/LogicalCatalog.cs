namespace KeyLayout.Core;

public sealed record LayoutEntry(Layout Layout, string Category, string Source, string Reference, string Aliases) : ICatalogItem
{
    public string Name => Layout.Name;
    public string Keywords { get; } = CatalogSearch.Normalize($"{Layout.Name} {Category} {Aliases} {Source} {Row(Layout, 1)} {Row(Layout, 2)} {Row(Layout, 3)}");

    public static string Row(Layout layout, int index)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return string.Concat(Keyboard.Rows[index].Take(10).Select(key => layout.Bindings.GetValueOrDefault(new(key), "·")));
    }

    public override string ToString() => Name;
}

public static class LogicalCatalog
{
    private static readonly Key[] Positions =
    [
        Key.Backquote, .. Keyboard.Rows[0], .. Keyboard.Rows[1], .. Keyboard.Rows[2],
        Key.IntlBackslash, .. Keyboard.Rows[3], .. Keyboard.Rows[4]
    ];

    public static IReadOnlyList<LayoutEntry> All { get; } = Load();
    internal static IReadOnlyList<Layout> Layouts { get; } = All.Select(item => item.Layout).ToArray();

    private static List<LayoutEntry> Load()
    {
        List<LayoutEntry> entries =
        [
            new(Presets.Practice, "日本語", "DvorakJ", "新下駄配列", "しんげた 新下駄 同時打鍵"),
            new(Presets.Nicola, "日本語", "DvorakJ", "NICOLA", "親指シフト 無変換 変換 ニコラ"),
            new(Presets.Dvorak, "英字・研究配列", "US", "Dvorak", "ドボラック"),
            new(Presets.Qwerty, "英字・研究配列", "US", "QWERTY", "標準")
        ];
        entries.Add(ThumbShift(Key.Space, Key.Convert));
        entries.Add(ThumbShift(Key.NonConvert, Key.Space));
        foreach (var row in CatalogData.Read("Japanese", 6))
        {
            var map = row[5].Split(' ').Select(token => token.Split('=', 2))
                .ToDictionary(pair => ReadGesture(pair[0]), pair => pair[1].Replace('␠', ' '));
            var layout = new Layout(row[0], Enum.Parse<Script>(row[1]), 60, map);
            entries.Add(new(layout, "日本語", row[2], row[3], row[4]));
        }
        foreach (string group in new[] { "Alternatives", "International" })
        {
            foreach (var row in CatalogData.Read(group, 7))
            {
                var map = new Dictionary<Gesture, string>();
                Decode(row[5], false, map);
                if (row[6] != "*") Decode(row[6], true, map);
                var script = Enum.Parse<Script>(row[1]);
                var layout = new Layout(row[0], script, 60, map);
                string category = group == "International" ? "各国・地域" : "英字・研究配列";
                entries.Add(new(layout, category, row[2], row[3], row[4]));
            }
        }
        return entries;
    }

    private static Gesture ReadGesture(string token)
    {
        if (token.StartsWith('^')) return Gesture.Shift(Enum.Parse<Key>(token[1..]));
        Key[] keys = token.Split('+', '>').Select(Enum.Parse<Key>).ToArray();
        return keys switch
        {
            [var key] => new Gesture(key),
            [var left, var right] when token.Contains('+') => new(left, right),
            [var first, var second] => Gesture.Sequence(first, second),
            [var first, var second, var third] => Gesture.Sequence(first, second, third),
            _ => throw new InvalidDataException(token)
        };
    }

    private static LayoutEntry ThumbShift(Key left, Key right)
    {
        Key Move(Key key) => key switch { Key.NonConvert => left, Key.Convert => right, _ => key };
        string name = $"NICOLA · {left.Label(Board.Jis)}・{right.Label(Board.Jis)}";
        var map = Presets.Nicola.Bindings.ToDictionary(
            entry => new Gesture(Move(entry.Key.First), Move(entry.Key.Second)),
            entry => !entry.Key.IsPair && entry.Key.First is Key.NonConvert or Key.Convert
                ? Move(entry.Key.First).Label(Board.Jis) : entry.Value);
        return new(new Layout(name, Script.Kana, 60, map), "日本語", "DvorakJ", "NICOLA", "親指シフト スペース 同時打鍵");
    }

    private static void Decode(string data, bool shifted, Dictionary<Gesture, string> map)
    {
        string[] cells = data.Split(' ');
        if (cells.Length != Positions.Length) throw new InvalidDataException("Unknown layout width.");
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] == "∅") continue;
            var key = Positions[i];
            map.Add(shifted ? Gesture.Shift(key) : new Gesture(key), cells[i].Replace('␠', ' '));
        }
    }
}
