using System.Text.Json;

namespace KeyLayout.Core;

public static class KeyboardFile
{
    private sealed record Cap(string Key, string? Legend, double X, double Y, double Width = 1, double Height = 1, double Angle = 0);
    private sealed record Data(int Version, string Keyboard, string Board, Cap[] Keys);

    public static string Write(PhysicalKeyboard keyboard)
    {
        ArgumentNullException.ThrowIfNull(keyboard);
        if (!keyboard.HasInputs) throw new ArgumentException("入力キーを1つ以上指定してください。", nameof(keyboard));
        var keys = keyboard.Keys.Select(k => new Cap(k.Key.ToString(), k.Legend, k.X, k.Y, k.Width, k.Height, k.Angle));
        return JsonSerializer.Serialize(new Data(1, keyboard.Name, keyboard.Board.ToString(), keys.ToArray()), LayoutFile.Options);
    }

    public static PhysicalKeyboard Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        CatalogJson.ValidateSize(json);
        var data = JsonSerializer.Deserialize<Data>(json, LayoutFile.Options);
        if (data is not { Version: 1, Keys.Length: >= 1 and <= PhysicalKeyboard.MaxKeys }
            || !Enum.TryParse<Board>(data.Board, out var board) || Enum.GetName(board) != data.Board) throw new JsonException();
        var keys = data.Keys.Select(cap =>
        {
            if (cap == null || !Enum.TryParse<Key>(cap.Key, out var key) || Enum.GetName(key) != cap.Key) throw new JsonException();
            return new Keycap(key, cap.Legend, cap.X, cap.Y, cap.Width, cap.Height, cap.Angle);
        });
        try
        {
            return new PhysicalKeyboard(data.Keyboard, board, keys);
        }
        catch (ArgumentException error)
        {
            throw new JsonException("キーボードのキーと座標を確認してください。", error);
        }
    }
}
