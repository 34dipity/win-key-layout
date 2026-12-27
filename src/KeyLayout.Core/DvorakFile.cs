using System.Text;

namespace KeyLayout.Core;

public sealed record DecodedSource(string EncodingName, string Text);
public sealed record ImportError(int Line, string Message);
public sealed record ImportResult(Layout? Layout, IReadOnlyList<ImportError> Errors);

public static class DvorakFile
{
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);
    private static readonly Encoding Japanese = CodePagesEncodingProvider.Instance.GetEncoding(
        932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)!;

    public static IReadOnlyList<DecodedSource> Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is 0 or > LayoutFile.MaxBytes) return [];
        bool signature = bytes.StartsWith(Encoding.UTF8.Preamble);
        if (signature) bytes = bytes[Encoding.UTF8.Preamble.Length..];
        List<DecodedSource> choices = [];
        foreach (var encoding in new[] { StrictUtf8, Japanese })
        {
            if (signature && encoding != StrictUtf8) continue;
            try
            {
                string text = encoding.GetString(bytes);
                if (!choices.Any(c => c.Text == text)) choices.Add(new(encoding.WebName, text));
            }
            catch (DecoderFallbackException)
            {
                continue;
            }
        }
        return choices;
    }

    public static ImportResult Parse(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length > LayoutFile.MaxBytes)
        {
            return new(null, [new(1, "512 KB以下の定義ファイルを選んでください。")]);
        }
        return new Parser().Read(source);
    }

    private sealed class Parser
    {
        private readonly Dictionary<Gesture, string> bindings = [];
        private readonly HashSet<Key> tables = [];
        private readonly List<ImportError> errors = [];
        private sealed record Layer(Key Modifier, bool Supported);
        private Layer? table;
        private int line;
        private int row;
        private int comment;
        private bool header;

        public ImportResult Read(string source)
        {
            foreach (string raw in source.TrimStart('\ufeff').ReplaceLineEndings("\n").Split('\n'))
            {
                line++;
                string text = StripComments(raw).Trim();
                if (text.Length == 0) continue;
                if (!header)
                {
                    if (text != "同時に打鍵する配列")
                    {
                        Report("順に打つ配列や不明な形式には対応していません。NICOLAの同時打鍵用ファイルを選んでください。");
                        return new(null, errors);
                    }
                    header = true;
                }
                else if (table == null)
                {
                    Start(text);
                }
                else if (text == "]")
                {
                    if (row != (table is { Supported: true, Modifier: not Key.None } ? 5 : 4)) Report("表の行数が一致しません。文字キーの4行と親指キーの単打を確認してください。");
                    table = null;
                }
                else
                {
                    Row(text, table);
                    row++;
                }
            }
            if (comment != 0) Report("コメントの終わりを確認してください。", comment);
            if (table != null) Report("表の終わりに ] が必要です。");
            if (tables.Count != 3) Report("単打、無変換、変換の3つの表が必要です。");
            if (errors.Count != 0) return new(null, errors);
            try
            {
                return new(new Layout("NICOLA（読み込み）", Script.Kana, 60, bindings), errors);
            }
            catch (ArgumentException)
            {
                Report("組み合わせに使った文字キーの単打がありません。元の表を確認してください。");
                return new(null, errors);
            }
        }

        private void Start(string text)
        {
            table = text switch
            {
                "[" => new(Key.None, true),
                "-muhenkan[" => new(Key.NonConvert, true),
                "-henkan[" => new(Key.Convert, true),
                _ => null
            };
            row = 0;
            if (table == null)
            {
                Report("無変換と変換以外の指定には対応していません。");
                if (text.EndsWith('['))
                {
                    var modifier = text is ['-', _, _, '['] && byte.TryParse(text.AsSpan(1, 2),
                        System.Globalization.NumberStyles.HexNumber, null, out byte scan)
                        ? Keyboard.Position(scan) : Key.None;
                    table = new(modifier, false);
                }
                return;
            }
            if (!tables.Add(table.Modifier)) Report("同じ種類の表が重複しています。");
        }

        private void Row(string text, Layer layer)
        {
            var thumb = layer.Modifier;
            if (row == 4 && layer.Supported && thumb != Key.None)
            {
                string name = thumb.Label(Board.Jis);
                if (text != "{" + name + "}|") Report($"{name}の単打には元のキーを指定してください。");
                else Add(new(thumb), name, true);
                return;
            }
            if (row >= 4 || !text.EndsWith('|'))
            {
                Report("行数と行末の区切り記号を確認してください。");
                return;
            }
            var keys = Keyboard.Rows[row];
            var fields = text[..^1].Split('|');
            if (fields.Length != keys.Count)
            {
                Report($"キーの数が合いません。区切り記号を{keys.Count}個にしてください。");
                return;
            }
            for (int i = 0; i < fields.Length; i++)
            {
                string output = fields[i].Trim();
                if (output.Length > 0) Add(new(keys[i], thumb == keys[i] ? Key.None : thumb), output, layer.Supported);
            }
        }

        private void Add(Gesture gesture, string output, bool supported)
        {
            if (!Symbols.IsValid(Script.Kana, gesture, output))
            {
                string action = output.Contains("{ENTER}", StringComparison.OrdinalIgnoreCase)
                    ? "確定（ENTER）やカーソル移動を含む編集命令"
                    : output == "{BS}" ? "文字を消す命令（BS）" : "未対応の文字や命令";
                Report($"{gesture.Label(Board.Jis)}に{action}があります。編集命令は実行できません。");
            }
            else if (supported && !bindings.TryAdd(gesture, output))
            {
                Report($"{gesture.Label(Board.Jis)}の割り当てが重複しています。");
            }
        }

        private string StripComments(string raw)
        {
            if (comment == 0 && !raw.Contains("/*", StringComparison.Ordinal)) return raw;
            var result = new StringBuilder();
            int index = 0;
            while (index < raw.Length)
            {
                if (comment != 0)
                {
                    int end = raw.IndexOf("*/", index, StringComparison.Ordinal);
                    if (end < 0) break;
                    index = end + 2;
                    comment = 0;
                }
                else
                {
                    int start = raw.IndexOf("/*", index, StringComparison.Ordinal);
                    if (start < 0)
                    {
                        result.Append(raw.AsSpan(index));
                        break;
                    }
                    result.Append(raw.AsSpan(index, start - index));
                    comment = line;
                    index = start + 2;
                }
            }
            return result.ToString();
        }

        private void Report(string message, int? atLine = null)
        {
            if (errors.Count < 100) errors.Add(new(atLine ?? line, message));
        }
    }
}
