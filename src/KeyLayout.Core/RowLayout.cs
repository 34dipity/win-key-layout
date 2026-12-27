using System.Globalization;
using System.Text;
using System.Text.Json;

namespace KeyLayout.Core;

public static class RowLayout
{
    public static Layout Read(string name, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Create(name, text.Trim().ReplaceLineEndings("\n").Split('\n'), null);
    }

    public static Layout ReadDof(string json)
    {
        var data = CatalogJson.Parse(json);
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("name", out var name)
            || !data.TryGetProperty("layers", out var layers) || layers.ValueKind != JsonValueKind.Object
            || !layers.TryGetProperty("main", out var main)) throw new JsonException();
        try
        {
            var shift = layers.TryGetProperty("shift", out var alternate) ? Rows(alternate) : null;
            return Create(CatalogJson.Text(name), Rows(main), shift);
        }
        catch (ArgumentException error)
        {
            throw new JsonException("文字キー3段の配列ファイルを選んでください。", error);
        }
    }

    private static string[] Rows(JsonElement element) =>
        element.ValueKind == JsonValueKind.Array && element.GetArrayLength() == 3
            ? element.EnumerateArray().Select(CatalogJson.Text).ToArray() : throw new JsonException();

    private static Layout Create(string name, string[] main, string[]? shift)
    {
        if (main.Length != 3) throw new ArgumentException("文字キーの上段、中段、下段を1行ずつ入力してください。", nameof(main));
        var map = new Dictionary<Gesture, string>();
        for (int i = 0; i < 3; i++)
        {
            int width = AddRow(main[i], i, false, map);
            if (shift != null && AddRow(shift[i], i, true, map) != width)
            {
                throw new ArgumentException("通常とShiftの列数をそろえてください。", nameof(shift));
            }
        }
        return new Layout(name, Script.Text, 60, map);
    }

    private static int AddRow(string row, int index, bool shift, Dictionary<Gesture, string> map)
    {
        var keys = Keyboard.Rows[index + 1];
        string text = row.Trim();
        string[] values = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (values.Length == 1)
        {
            var positions = StringInfo.ParseCombiningCharacters(text);
            values = positions.Select((start, i) => text[start..(i + 1 < positions.Length ? positions[i + 1] : text.Length)]).ToArray();
        }
        if (values.Length < 10 || values.Length > keys.Count)
        {
            throw new ArgumentException($"{index + 1}行目は10～{keys.Count}キーで入力してください。", nameof(row));
        }
        for (int i = 0; i < values.Length; i++)
        {
            string token = values[i];
            if (token is "~" or "∅") continue;
            if (StringInfo.ParseCombiningCharacters(token).Length != 1) throw new ArgumentException("1キーに1文字を指定してください。", nameof(row));
            map.Add(shift ? Gesture.Shift(keys[i]) : new Gesture(keys[i]), token == "␠" ? " " : token);
        }
        return values.Length;
    }
}

public static class CatalogJson
{
    public static JsonElement Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        ValidateSize(json);
        try
        {
            return JsonElement.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false, MaxDepth = 12 });
        }
        catch (InvalidOperationException error)
        {
            throw new JsonException("文字コードを確認してください。", error);
        }
    }

    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal static void ValidateSize(string json, int maxBytes = LayoutFile.MaxBytes)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            if (json.Length > maxBytes || Utf8.GetByteCount(json) > maxBytes) throw new JsonException();
        }
        catch (EncoderFallbackException error)
        {
            throw new JsonException("文字コードを確認してください。", error);
        }
    }

    internal static double Number(JsonElement item, string field, double? fallback = null)
    {
        if (!item.TryGetProperty(field, out var element)) return fallback ?? throw new JsonException();
        return element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var value) && double.IsFinite(value)
            ? value : throw new JsonException();
    }

    internal static string Text(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String) throw new JsonException();
        try { return value.GetString()!; }
        catch (InvalidOperationException error)
        {
            throw new JsonException("文字コードを確認してください。", error);
        }
    }
}
