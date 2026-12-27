using System.Globalization;

namespace KeyLayout.Core;

public enum Key
{
    None = 0,
    D1 = 0x02, D2, D3, D4, D5, D6, D7, D8, D9, D0, Minus, Equal,
    Q = 0x10, W, E, R, T, Y, U, I, O, P, OpenBracket, CloseBracket,
    A = 0x1e, S, D, F, G, H, J, K, L, Semicolon, Quote,
    Backquote = 0x29, Backslash = 0x2b,
    Z = 0x2c, X, C, V, B, N, M, Comma, Period, Slash,
    Space = 0x39, IntlBackslash = 0x56, Ro = 0x73, Convert = 0x79, NonConvert = 0x7b, Yen = 0x7d
}

public enum Board { Jis, Us, Iso, Abnt2, Programmable }
public enum Script { Kana, Latin, Text }
public enum GestureKind { Standard, Shift, Sequence }

[Flags]
public enum Modifiers { None = 0, Shift = 1, Control = 2, Alt = 4, Windows = 8 }

public static class Keyboard
{
    public static IReadOnlyList<IReadOnlyList<Key>> Rows { get; } =
    [
        [Key.D1, Key.D2, Key.D3, Key.D4, Key.D5, Key.D6, Key.D7, Key.D8, Key.D9, Key.D0, Key.Minus, Key.Equal, Key.Yen],
        [Key.Q, Key.W, Key.E, Key.R, Key.T, Key.Y, Key.U, Key.I, Key.O, Key.P, Key.OpenBracket, Key.CloseBracket],
        [Key.A, Key.S, Key.D, Key.F, Key.G, Key.H, Key.J, Key.K, Key.L, Key.Semicolon, Key.Quote, Key.Backslash],
        [Key.Z, Key.X, Key.C, Key.V, Key.B, Key.N, Key.M, Key.Comma, Key.Period, Key.Slash, Key.Ro],
        [Key.NonConvert, Key.Space, Key.Convert]
    ];

    public static Key Position(uint scanCode, bool extended = false)
        => !extended && scanCode is > 0 and <= 0x7d && Enum.IsDefined((Key)scanCode) ? (Key)scanCode : Key.None;

    public static bool HasKey(this Board board, Key key) =>
        Enum.IsDefined(board) && key != Key.None && Enum.IsDefined(key)
        && (board == Board.Programmable || key switch
        {
            Key.NonConvert or Key.Convert or Key.Yen => board == Board.Jis,
            Key.Ro => board is Board.Jis or Board.Abnt2,
            Key.IntlBackslash => board is Board.Iso or Board.Abnt2,
            Key.Backquote => board != Board.Jis,
            _ => true
        });

    public static string Label(this Key key, Board board) => key switch
    {
        Key.None => "単打",
        >= Key.D1 and <= Key.D0 => key.ToString()[1..],
        Key.Backquote when board == Board.Abnt2 => "'",
        Key.OpenBracket when board == Board.Abnt2 => "´",
        Key.CloseBracket when board == Board.Abnt2 => "[",
        Key.Semicolon when board == Board.Abnt2 => "Ç",
        Key.Quote when board == Board.Abnt2 => "~",
        Key.Backslash when board == Board.Abnt2 => "]",
        Key.IntlBackslash when board == Board.Abnt2 => @"\",
        Key.Slash when board == Board.Abnt2 => ";",
        Key.Ro when board == Board.Abnt2 => "/",
        Key.Ro when board == Board.Programmable => "ろ",
        Key.Backquote => "`",
        Key.IntlBackslash => "ISO",
        Key.Minus => "-",
        Key.Equal => board == Board.Jis ? "^" : "=",
        Key.Yen => "¥",
        Key.OpenBracket => board == Board.Jis ? "@" : "[",
        Key.CloseBracket => board == Board.Jis ? "[" : "]",
        Key.Semicolon => ";",
        Key.Quote => board == Board.Jis ? ":" : "'",
        Key.Backslash => board == Board.Jis ? "]" : @"\",
        Key.Ro => @"\",
        Key.Comma => ",",
        Key.Period => ".",
        Key.Slash => "/",
        Key.NonConvert => "無変換",
        Key.Convert => "変換",
        _ => key.ToString()
    };

    public static string Shift(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0 || value.Length > 1 && StringInfo.GetNextTextElementLength(value) != value.Length) return value;
        const string plain = "`1234567890-=[]\\;',./";
        const string shifted = "~!@#$%^&*()_+{}|:\"<>?";
        int index = plain.IndexOf(value, StringComparison.Ordinal);
        return index < 0 ? value.ToUpperInvariant() : shifted[index].ToString();
    }
}

public readonly record struct Gesture
{
    public Gesture(Key key, Key other = Key.None) : this(key, other, GestureKind.Standard) { }

    private Gesture(Key key, Key other, GestureKind kind, Key third = Key.None)
    {
        Kind = kind;
        Third = third;
        if (key == Key.None || !Enum.IsDefined(third) || !Enum.IsDefined(key) || !Enum.IsDefined(other) || (kind != GestureKind.Sequence && key == other)
            || (kind == GestureKind.Sequence && other == Key.None))
        {
            throw new ArgumentException("異なるキーを選んでください。");
        }
        (First, Second) = kind == GestureKind.Standard && other != Key.None && other < key ? (other, key) : (key, other);
    }

    public static Gesture Shift(Key key) => new(key, Key.None, GestureKind.Shift);
    public static Gesture Sequence(Key prefix, Key next, Key third = Key.None) => new(prefix, next, GestureKind.Sequence, third);
    public GestureKind Kind { get; }
    public Key First { get; }
    public Key Second { get; }
    public Key Third { get; }
    public bool IsPair => Kind == GestureKind.Standard && Second != Key.None;
    public bool Includes(Key key) => key != Key.None && (First == key || Second == key || Third == key);

    public string Label(Board board) => Kind switch
    {
        GestureKind.Shift => $"Shift + {First.Label(board)}",
        GestureKind.Sequence when Third != Key.None => $"{First.Label(board)} → {Second.Label(board)} → {Third.Label(board)}",
        GestureKind.Sequence => $"{First.Label(board)} → {Second.Label(board)}",
        _ when IsPair => $"{First.Label(board)} + {Second.Label(board)}",
        _ => First.Label(board)
    };
}
