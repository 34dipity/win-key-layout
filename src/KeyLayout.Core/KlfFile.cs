using System.Globalization;
using System.Text;

namespace KeyLayout.Core;

public static class KlfFile
{
    private static readonly Key[] Left = [Key.CloseBracket, Key.Backslash, Key.IntlBackslash];
    private static readonly Key[] Right = [Key.OpenBracket, Key.Quote, Key.Ro];

    public static Layout Read(string name, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > LayoutFile.MaxBytes || Encoding.UTF8.GetByteCount(text) > LayoutFile.MaxBytes) throw new ArgumentException("ファイルが大きすぎます。", nameof(text));
        string[] lines = text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(line => !line.StartsWith('#')).ToArray();
        if (lines.Length != 5 || lines[0].ToLowerInvariant() is not ("rowstag" or "anglemod" or "ortho" or "colstag"))
        {
            throw new ArgumentException("Keycraftの種類と4行のキーを確認してください。", nameof(text));
        }

        var rows = lines.Skip(1).Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToArray();
        if (rows[3].Length != 6 || rows.Take(3).Any(keys => keys.Length != 12))
        {
            throw new ArgumentException("上段から12、12、12、6キーを指定してください。", nameof(text));
        }
        var used = new HashSet<string>(StringComparer.Ordinal);
        var map = new Dictionary<Gesture, string>();
        for (int row = 0; row < rows.Length; row++)
        {
            for (int column = 0; column < rows[row].Length; column++)
            {
                string token = rows[row][column];
                if (token == "~") continue;
                string output = token switch { "_" => " ", "__" => "_", "~~" => "~", "##" => "#", _ => token };
                if (StringInfo.ParseCombiningCharacters(output).Length != 1 || !used.Add(output))
                {
                    throw new ArgumentException("文字の重複や1キーの文字数を確認してください。", nameof(text));
                }
                if (row == 3 && output == " ") continue;
                Key key = row switch
                {
                    3 => Thumb(column, map),
                    _ when column is 0 or 11 && output == @"\" && rows[1][0] == "~" => Key.Backslash,
                    _ when column == 0 => Left[row],
                    _ when column == 11 => Right[row],
                    _ => Keyboard.Rows[row + 1][column - 1]
                };
                map.Add(new Gesture(key), output);
            }
        }
        var script = map.All(pair => Symbols.IsValid(Script.Latin, pair.Key, pair.Value)) ? Script.Latin : Script.Text;
        return new Layout(name, script, 60, map);
    }

    private static Key Thumb(int column, Dictionary<Gesture, string> map) => column switch
    {
        0 => Key.D9,
        1 => Key.Minus,
        2 => Key.NonConvert,
        3 => Key.Convert,
        4 when !map.ContainsKey(new(Key.Convert)) => Key.Convert,
        4 => Key.Equal,
        _ => map.ContainsKey(new(Key.Equal)) ? Key.D0 : Key.Equal
    };
}
