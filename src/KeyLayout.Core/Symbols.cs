using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace KeyLayout.Core;

public static class Symbols
{
    private static readonly FrozenDictionary<string, string> Ime = BuildTable();
    private const string Latin = "abcdefghijklmnopqrstuvwxyz1234567890-=[]\\;',./";

    public static bool IsValid(Script script, Gesture gesture, string? output)
    {
        if (string.IsNullOrEmpty(output)) return false;
        if (script == Script.Text) return IsText(output);
        if (gesture.Kind == GestureKind.Shift && script == Script.Kana) return false;
        if (gesture.Kind == GestureKind.Standard && !gesture.IsPair && gesture.First is Key.NonConvert or Key.Convert or Key.Space)
        {
            return output == gesture.First.Label(Board.Jis);
        }
        if (script == Script.Kana && gesture.Kind == GestureKind.Standard && !gesture.IsPair && output == " ") return true;
        return script == Script.Latin
            ? output.Length == 1 && Latin.Contains(output, StringComparison.Ordinal)
            : ImeKeys(output) != null || IsLiteralMark(output);
    }

    public static bool IsLiteralMark(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        const string marks = "゛゜，．￥％－｛［］｝’＊／＋＾｜～！）？”＃＄＆＞＜＝＿（−〜";
        return value is "──" or "……" || value.Length == 1 && marks.Contains(value, StringComparison.Ordinal);
    }

    public static bool IsText(string? value)
    {
        if (value is not { Length: > 0 and <= 8 } || (value.Length > 1 && value.AsSpan().IndexOfAny('{', '}') >= 0)) return false;
        foreach (var rune in value.EnumerateRunes())
        {
            if (rune == Rune.ReplacementChar || Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control
                or UnicodeCategory.Format or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned
                or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator) return false;
        }
        return true;
    }

    public static string? ImeKeys(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (Ime.TryGetValue(output, out var known)) return known;
        if (output.Length is < 2 or > 8) return null;
        var letters = new StringBuilder(16);
        foreach (char kana in output)
        {
            if (!Ime.TryGetValue(kana.ToString(), out var sequence) || letters.Length + sequence.Length > 16) return null;
            letters.Append(sequence);
        }
        return letters.ToString();
    }

    private static FrozenDictionary<string, string> BuildTable()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        void Add(string kana, string letters)
        {
            var sequences = letters.Split(' ');
            for (int i = 0; i < kana.Length; ++i) result.Add(kana[i].ToString(), sequences[i]);
        }
        Add("あいうえお", "a i u e o");
        Add("かきくけこがぎぐげご", "ka ki ku ke ko ga gi gu ge go");
        Add("さしすせそざじずぜぞ", "sa si su se so za zi zu ze zo");
        Add("たちつてとだぢづでど", "ta ti tu te to da di du de do");
        Add("なにぬねの", "na ni nu ne no");
        Add("はひふへほばびぶべぼぱぴぷぺぽ", "ha hi hu he ho ba bi bu be bo pa pi pu pe po");
        Add("まみむめもやゆよらりるれろ", "ma mi mu me mo ya yu yo ra ri ru re ro");
        Add("わをんヴっぁぃぅぇぉゃゅょゎ", "wa wo nn vu xtu xa xi xu xe xo xya xyu xyo xwa");
        Add("ー、。・「」", "- , . / [ ]");
        Add("１２３４５６７８９０", "1 2 3 4 5 6 7 8 9 0");
        foreach (char start in "きしちにひみりぎじびぴ")
        {
            foreach (char end in "ゃゅょ")
            {
                result[$"{start}{end}"] = result[start.ToString()] + result[end.ToString()];
            }
        }
        foreach (string extra in new[] { "ふぁ", "ふぃ", "ふぇ", "ふぉ", "うぃ", "うぇ", "うぉ", "てぃ", "でぃ", "しぇ", "じぇ", "ちぇ" })
        {
            result.Add(extra, result[extra[..1]] + result[extra[1..]]);
        }
        return result.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
