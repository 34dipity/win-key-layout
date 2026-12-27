using System.Collections.Frozen;
using System.Globalization;

namespace KeyLayout.Core;

public readonly record struct Keycap(Key Key, string? Legend, double X, double Y, double Width = 1, double Height = 1, double Angle = 0)
{
    public const double Gap = 0.11;
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;
    public double Left => CenterX - Extent(Width, Height);
    public double Right => CenterX + Extent(Width, Height);
    public double Top => CenterY - Extent(Height, Width);
    public double Bottom => CenterY + Extent(Height, Width);

    private double Extent(double horizontal, double vertical)
    {
        var (sin, cos) = Math.SinCos(Angle * Math.PI / 180);
        return (horizontal * Math.Abs(cos) + vertical * Math.Abs(sin)) / 2;
    }

    internal bool Overlaps(Keycap other)
    {
        if (Right <= other.Left || Left >= other.Right || Bottom <= other.Top || Top >= other.Bottom) return false;
        return !SeparatedOnAxes(other) && !other.SeparatedOnAxes(this);
    }

    private bool SeparatedOnAxes(Keycap other)
    {
        var (sin, cos) = Math.SinCos(Angle * Math.PI / 180);
        double x = other.CenterX - CenterX;
        double y = other.CenterY - CenterY;
        var relative = other with { Angle = other.Angle - Angle };
        return Math.Abs(x * cos + y * sin) >= (Width - Gap) / 2 + relative.Extent(other.Width - Gap, other.Height - Gap) - 1e-6
            || Math.Abs(y * cos - x * sin) >= (Height - Gap) / 2 + relative.Extent(other.Height - Gap, other.Width - Gap) - 1e-6;
    }

    public string Label(Board board) => Legend ?? Key.Label(board);

    public static Keycap Rotate(Keycap key, double originX, double originY)
    {
        var (sin, cos) = Math.SinCos(key.Angle * Math.PI / 180);
        var x = key.CenterX - originX;
        var y = key.CenterY - originY;
        return key with
        {
            X = originX + x * cos - y * sin - key.Width / 2,
            Y = originY + x * sin + y * cos - key.Height / 2
        };
    }
}

public sealed class PhysicalKeyboard : ICatalogItem
{
    internal const int MaxWidth = 48;
    internal const int MaxHeight = 24;
    internal const int MaxKeys = 256;
    private readonly FrozenSet<Key> visible;
    public string Name { get; }
    public Board Board { get; }
    public string Category { get; }
    public string Source { get; }
    public string Reference { get; }
    public string Keywords { get; }
    public IReadOnlyList<Keycap> Keys { get; }
    public bool HasInputs => visible.Count != 0;
    public double Width { get; }
    public double Height { get; }

    public PhysicalKeyboard(string name, Board board, IEnumerable<Keycap> keys)
        : this(name, board, keys, "マイキーボード", "", "Local", name) { }

    internal PhysicalKeyboard(string name, Board board, IEnumerable<Keycap> keys,
        string category, string aliases, string source, string reference, bool draft = false)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (!CatalogText.ValidLabel(name, 64) || !Enum.IsDefined(board))
        {
            throw new ArgumentException("キーボード名と規格を確認してください。", nameof(name));
        }
        var caps = keys.Take(MaxKeys + 1).ToArray();
        if (caps.Length is 0 or > MaxKeys) throw new ArgumentException("キーを1～256個の範囲で配置してください。", nameof(keys));
        var codes = new HashSet<Key>();
        foreach (var cap in caps)
        {
            if (cap.X is not (>= -128 and <= 128) || cap.Y is not (>= -128 and <= 128)
                || cap.Width is not (>= 0.5 and <= 12) || cap.Height is not (>= 0.5 and <= 12)
                || cap.Angle is not (>= -360 and <= 360)
                || (cap.Legend != null && !CatalogText.ValidLabel(cap.Legend, 16))
                || (cap.Key == Key.None ? cap.Legend == null : !board.HasKey(cap.Key) || !codes.Add(cap.Key)))
            {
                throw new ArgumentException("キーの規格、位置、刻印、重複を確認してください。", nameof(keys));
            }
        }
        if (!draft && codes.Count == 0) throw new ArgumentException("入力キーを1つ以上指定してください。", nameof(keys));
        double left = caps.Min(k => k.Left);
        double top = caps.Min(k => k.Top);
        for (int i = 0; i < caps.Length; i++)
        {
            var cap = caps[i];
            caps[i] = cap with { X = Coordinate(cap.X - left), Y = Coordinate(cap.Y - top) };
            for (int earlier = 0; earlier < i; earlier++)
            {
                if (caps[i].Overlaps(caps[earlier]))
                {
                    throw new ArgumentException($"キー{earlier + 1}とキー{i + 1}が重なっています。位置や角度を調整してください。", nameof(keys));
                }
            }
        }
        Width = Size(caps.Max(k => k.Right) - caps.Min(k => k.Left), MaxWidth);
        Height = Size(caps.Max(k => k.Bottom) - caps.Min(k => k.Top), MaxHeight);

        static double Coordinate(double value)
        {
            double rounded = Math.Round(value, 8);
            return rounded == 0 ? 0 : rounded;
        }

        static double Size(double value, double limit)
        {
            const double precision = 1e-8;
            if (value > limit + precision) throw new ArgumentException("キーの位置が離れすぎています。", nameof(keys));
            return Math.Min(limit, value);
        }

        Name = name.Trim();
        Board = board;
        Category = category;
        Source = source;
        Reference = reference;
        Keys = Array.AsReadOnly(caps);
        visible = codes.ToFrozenSet();
        string standard = board == Board.Us ? "ANSI US" : board.ToString();
        Keywords = CatalogSearch.Normalize($"{name} {category} {aliases} {source} {standard} {caps.Length}キー");
    }

    public bool Covers(Layout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return layout.RequiredKeys.IsSubsetOf(visible);
    }

    public IReadOnlyList<Key> Missing(Layout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return layout.RequiredKeys.Where(key => !visible.Contains(key)).Order().ToArray();
    }

    public override string ToString() => Name;
}

public static class PhysicalCatalog
{
    public static IReadOnlyList<PhysicalKeyboard> All { get; } = CatalogData.Read("Keyboards", 7).Select(Read).ToArray();
    public static PhysicalKeyboard Default => All[0];

    public static PhysicalKeyboard? Suggest(Layout layout, Board preferred)
    {
        ArgumentNullException.ThrowIfNull(layout);
        string prefix = layout.Name + " ·";
        return All.FirstOrDefault(device => device.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && device.Covers(layout))
            ?? All.FirstOrDefault(device => device.Board == preferred && device.Covers(layout))
            ?? All.FirstOrDefault(device => device.Covers(layout));
    }

    private static PhysicalKeyboard Read(string[] fields)
    {
        var caps = fields[6].Split(' ').Select(Parse);
        return new PhysicalKeyboard(fields[0], Enum.Parse<Board>(fields[3]), caps, fields[1], fields[2], fields[4], fields[5]);
    }

    private static Keycap Parse(string token)
    {
        var parts = token.Split(':');
        var position = parts[1].Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        string? legend = parts[0].StartsWith('~') ? parts[0][1..] : null;
        Key code = legend == null ? Enum.Parse<Key>(parts[0]) : Key.None;
        return new(code, legend, position[0], position[1], position.Length > 2 ? position[2] : 1,
            position.Length > 3 ? position[3] : 1, position.ElementAtOrDefault(4));
    }
}
