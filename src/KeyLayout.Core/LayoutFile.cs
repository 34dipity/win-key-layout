using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

namespace KeyLayout.Core;

public static class LayoutFile
{
    public const int MaxBytes = 512 * 1024;
    private sealed record Entry(string Key, string? Other, string Output,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Kind = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Third = null);
    private sealed record FileData(int Version, string Name, string Script, int WindowMs, Entry[] Bindings);

    internal static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        MaxDepth = 12,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        WriteIndented = true
    };

    private static readonly JsonSerializerOptions Compact = new(Options)
    {
        WriteIndented = false,
        Converters = { new PortableStringConverter() }
    };

    private sealed class PortableStringConverter : JsonConverter<string>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetString();

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            string escaped = value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
            writer.WriteRawValue("\"" + escaped + "\"");
        }
    }

    public static string Write(Layout layout)
    {
        var data = Describe(layout);
        string json = JsonSerializer.Serialize(data, Options);
        if (Encoding.UTF8.GetByteCount(json) <= MaxBytes) return json;
        json = JsonSerializer.Serialize(data, Compact);
        CatalogJson.ValidateSize(json);
        return json;
    }

    internal static JsonElement ToElement(Layout layout) => JsonSerializer.SerializeToElement(Describe(layout), Options);

    private static FileData Describe(Layout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var entries = layout.Bindings.OrderBy(b => b.Key.First).ThenBy(b => b.Key.Second).ThenBy(b => b.Key.Kind).ThenBy(b => b.Key.Third)
            .Select(b => new Entry(b.Key.First.ToString(), b.Key.Second != Key.None ? b.Key.Second.ToString() : null,
                b.Value, b.Key.Kind == GestureKind.Standard ? null : b.Key.Kind.ToString(), b.Key.Third == Key.None ? null : b.Key.Third.ToString()));
        return new FileData(Version(layout), layout.Name, layout.Script.ToString(), layout.WindowMs, entries.ToArray());
    }

    private static int Version(Layout layout) =>
        layout.Script == Script.Text || layout.HasShift || layout.HasSequences ? 2 : 1;

    public static Layout Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        CatalogJson.ValidateSize(json);
        return FromData(JsonSerializer.Deserialize<FileData>(json, Options));
    }

    internal static Layout FromElement(JsonElement element) => FromData(element.Deserialize<FileData>(Options));

    private static Layout FromData(FileData? data)
    {
        if (data is not { Version: 1 or 2, Bindings.Length: > 0 and <= Layout.MaxBindings }) throw new JsonException();
        try
        {
            var script = Parse<Script>(data.Script);
            var entries = new Dictionary<Gesture, string>();
            foreach (var entry in data.Bindings)
            {
                if (entry == null || entry.Other == nameof(Key.None) || entry.Third == nameof(Key.None)
                    || entry.Third != null && entry.Kind != nameof(GestureKind.Sequence)) throw new JsonException();
                var key = Parse<Key>(entry.Key);
                var other = entry.Other == null ? Key.None : Parse<Key>(entry.Other);
                var gesture = entry.Kind switch
                {
                    null => new Gesture(key, other),
                    nameof(GestureKind.Shift) when other == Key.None => Gesture.Shift(key),
                    nameof(GestureKind.Sequence) when other != Key.None => Gesture.Sequence(key, other,
                        entry.Third == null ? Key.None : Parse<Key>(entry.Third)),
                    _ => throw new JsonException()
                };
                entries.Add(gesture, entry.Output);
            }
            var layout = new Layout(data.Name, script, data.WindowMs, entries);
            return Version(layout) == data.Version ? layout : throw new JsonException();
        }
        catch (ArgumentException error)
        {
            throw new JsonException("キーや文字の割り当てを確認してください。", error);
        }
    }

    private static T Parse<T>(string value) where T : struct, Enum =>
        Enum.TryParse<T>(value, out var item) && Enum.GetName(item) == value ? item : throw new JsonException();
}
