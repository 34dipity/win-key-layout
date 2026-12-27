using System.Text.Json;

namespace KeyLayout.Core;

public static class KleFile
{
    public static PhysicalKeyboard Read(string json, string fallbackName, Board board)
    {
        var draft = Open(json, fallbackName, board);
        if (!draft.Current.HasInputs) throw new JsonException();
        return draft.Copy(draft.Current.Name);
    }

    public static KeyboardEditor Open(string json, string fallbackName, Board board)
    {
        var data = CatalogJson.Parse(json);
        if (data.ValueKind != JsonValueKind.Array) throw new JsonException();
        var cursor = new Cursor(board);
        var name = fallbackName;
        int index = 0;
        foreach (var item in data.EnumerateArray())
        {
            if (index++ == 0 && item.ValueKind == JsonValueKind.Object)
            {
                if (item.TryGetProperty("name", out var property) && CatalogJson.Text(property).Trim() is { Length: > 0 } title) name = title;
                continue;
            }
            cursor.ReadRow(item);
        }
        try
        {
            return new KeyboardEditor(CatalogText.Shorten(name, 64), board, cursor.Keys);
        }
        catch (ArgumentException error)
        {
            throw new JsonException("キーの刻印と位置を確認してください。", error);
        }
    }

    private sealed class Cursor(Board board)
    {
        private double x;
        private double y;
        private double originX;
        private double originY;
        private double angle;
        private double width = 1;
        private double height = 1;
        private bool decal;
        public List<Keycap> Keys { get; } = [];

        public void ReadRow(JsonElement row)
        {
            if (row.ValueKind != JsonValueKind.Array) throw new JsonException();
            bool first = true;
            bool pending = false;
            foreach (var item in row.EnumerateArray())
            {
                pending = item.ValueKind == JsonValueKind.Object;
                if (pending) Properties(item, first);
                else AddKey(CatalogJson.Text(item));
                first = false;
            }
            if (pending) throw new JsonException();
            x = originX;
            y++;
        }

        private void Properties(JsonElement item, bool first)
        {
            if (item.TryGetProperty("r", out _) || item.TryGetProperty("rx", out _) || item.TryGetProperty("ry", out _))
            {
                if (!first) throw new JsonException();
                angle = CatalogJson.Number(item, "r", angle);
                if (item.TryGetProperty("rx", out _) || item.TryGetProperty("ry", out _))
                {
                    x = originX = CatalogJson.Number(item, "rx", originX);
                    y = originY = CatalogJson.Number(item, "ry", originY);
                }
            }
            x += CatalogJson.Number(item, "x", 0);
            y += CatalogJson.Number(item, "y", 0);
            width = CatalogJson.Number(item, "w", width);
            height = CatalogJson.Number(item, "h", height);
            if (item.TryGetProperty("d", out var d))
            {
                if (d.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw new JsonException();
                decal = d.GetBoolean();
            }
        }

        private void AddKey(string text)
        {
            if (text.Length > 512) throw new JsonException();
            if (!decal)
            {
                if (Keys.Count >= PhysicalKeyboard.MaxKeys) throw new JsonException();
                var labels = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                Key code = labels.Reverse().Select(label => Position(label, board)).FirstOrDefault(k => k != Key.None);
                if (labels.Length == 0 && width >= 3) code = Key.Space;
                string? legend = code == Key.None ? labels.FirstOrDefault() ?? "·" : null;
                Keys.Add(Keycap.Rotate(new(code, legend, x, y, width, height, angle), originX, originY));
            }
            x += width;
            width = height = 1;
            decal = false;
        }
    }

    private static Key Position(string label, Board board)
    {
        if (board == Board.Jis && label is "ろ" or "Ro") return Key.Ro;
        foreach (var key in Enum.GetValues<Key>())
        {
            if (board.HasKey(key) && (string.Equals(key.ToString(), label, StringComparison.OrdinalIgnoreCase)
                || string.Equals(key.Label(board), label, StringComparison.OrdinalIgnoreCase))) return key;
        }
        return Key.None;
    }
}
