using System.Text.Json;

namespace KeyLayout.Core;

public static class QmkFile
{
    public static IReadOnlyList<string> Variants(string json) =>
        Layouts(CatalogJson.Parse(json)).EnumerateObject().Select(item => item.Name).ToArray();

    public static KeyboardEditor Open(string json, string variant, Board board, string? keymap = null)
    {
        var data = CatalogJson.Parse(json);
        if (!Layouts(data).TryGetProperty(variant, out var choice) || choice.ValueKind != JsonValueKind.Object
            || !choice.TryGetProperty("layout", out var positions) || positions.ValueKind != JsonValueKind.Array
            || positions.GetArrayLength() is 0 or > PhysicalKeyboard.MaxKeys) throw new JsonException();
        string name = data.TryGetProperty("keyboard_name", out var title) ? CatalogJson.Text(title) : "QMK";
        var codes = keymap == null ? null : BaseLayer(CatalogJson.Parse(keymap), data, variant, positions.GetArrayLength());
        var keys = new List<Keycap>();
        var assigned = new HashSet<Key>();
        var matrix = new HashSet<(byte, byte)>();
        foreach (var position in positions.EnumerateArray())
        {
            if (position.ValueKind != JsonValueKind.Object) throw new JsonException();
            if (position.TryGetProperty("matrix", out var cell))
            {
                if (cell.ValueKind != JsonValueKind.Array || cell.GetArrayLength() != 2
                    || cell[0].ValueKind != JsonValueKind.Number || !cell[0].TryGetByte(out byte row)
                    || cell[1].ValueKind != JsonValueKind.Number || !cell[1].TryGetByte(out byte column)
                    || !matrix.Add((row, column))) throw new JsonException();
            }
            double x = CatalogJson.Number(position, "x");
            double y = CatalogJson.Number(position, "y");
            double width = CatalogJson.Number(position, "w", 1);
            double height = CatalogJson.Number(position, "h", 1);
            double angle = CatalogJson.Number(position, "r", 0);
            string label = position.TryGetProperty("label", out var text) ? CatalogJson.Text(text).Trim() : "";
            Key code = codes == null ? Key.None : BasicCode(codes[keys.Count]);
            if (!board.HasKey(code) || !assigned.Add(code)) code = Key.None;
            string? legend = code == Key.None ? Legend(label, codes?[keys.Count], keys.Count) : null;
            var cap = new Keycap(code, legend, x, y, width, height, angle);
            keys.Add(Keycap.Rotate(cap, CatalogJson.Number(position, "rx", x), CatalogJson.Number(position, "ry", y)));
        }
        try
        {
            return new KeyboardEditor(name, board, keys);
        }
        catch (ArgumentException error)
        {
            throw new JsonException("QMKのキー位置、寸法、または名前を確認してください。", error);
        }
    }

    private static JsonElement Layouts(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("layouts", out var layouts)
            || layouts.ValueKind != JsonValueKind.Object) throw new JsonException();
        int count = 0;
        foreach (var item in layouts.EnumerateObject())
        {
            if (++count > 256 || item.Name.Length is 0 or > 128
                || item.Name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_')) throw new JsonException();
        }
        return count > 0 ? layouts : throw new JsonException();
    }

    private static string[] BaseLayer(JsonElement map, JsonElement data, string variant, int count)
    {
        if (map.ValueKind != JsonValueKind.Object || !map.TryGetProperty("layout", out var name)
            || CatalogJson.Text(name) != variant
            || data.TryGetProperty("keyboard", out var model) && map.TryGetProperty("keyboard", out var target)
                && CatalogJson.Text(model) != CatalogJson.Text(target)
            || !map.TryGetProperty("layers", out var layers) || layers.ValueKind != JsonValueKind.Array
            || layers.GetArrayLength() == 0 || layers[0].ValueKind != JsonValueKind.Array
            || layers[0].GetArrayLength() != count) throw new JsonException();
        return layers[0].EnumerateArray().Select(CatalogJson.Text).ToArray();
    }

    private static string Legend(string label, string? assigned, int index)
    {
        if (assigned != null && assigned.StartsWith("KC_", StringComparison.Ordinal)
            && assigned.Length is > 3 and <= 19 && assigned.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
        {
            return assigned[3..];
        }
        return CatalogText.ValidLabel(label, 16) ? label : $"#{index + 1}";
    }

    private static Key BasicCode(string code)
    {
        if (!code.StartsWith("KC_", StringComparison.Ordinal)) return Key.None;
        string name = code[3..];
        if (name.Length == 1 && name[0] is >= 'A' and <= 'Z') return Enum.Parse<Key>(name);
        if (name.Length == 1 && char.IsAsciiDigit(name[0])) return Enum.Parse<Key>("D" + name);
        return name switch
        {
            "SPACE" or "SPC" => Key.Space,
            "MINUS" or "MINS" => Key.Minus,
            "EQUAL" or "EQL" => Key.Equal,
            "LEFT_BRACKET" or "LBRC" => Key.OpenBracket,
            "RIGHT_BRACKET" or "RBRC" => Key.CloseBracket,
            "BACKSLASH" or "BSLS" or "NONUS_HASH" or "NUHS" => Key.Backslash,
            "SEMICOLON" or "SCLN" => Key.Semicolon,
            "QUOTE" or "QUOT" => Key.Quote,
            "GRAVE" or "GRV" => Key.Backquote,
            "COMMA" or "COMM" => Key.Comma,
            "DOT" => Key.Period,
            "SLASH" or "SLSH" => Key.Slash,
            "NONUS_BACKSLASH" or "NUBS" => Key.IntlBackslash,
            "INTERNATIONAL_1" or "INT1" => Key.Ro,
            "INTERNATIONAL_3" or "INT3" => Key.Yen,
            "INTERNATIONAL_4" or "INT4" => Key.Convert,
            "INTERNATIONAL_5" or "INT5" => Key.NonConvert,
            _ => Key.None
        };
    }
}
