using System.Collections.Frozen;
using System.Text.Json;

namespace KeyLayout.Core;

public sealed class Library
{
    private sealed record SavedProfile(string Target, string Board, JsonElement Layout);
    private sealed record Selection(string? Layout = null, string? Keyboard = null);
    private sealed record Settings(int Version, JsonElement[] Saved, SavedProfile[] Profiles,
        JsonElement[]? Keyboards = null, string[]? Favorites = null, Selection? Selected = null);
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    public IReadOnlyList<Layout> Saved { get; }
    public IReadOnlyList<Layout> Layouts { get; }
    public IReadOnlyList<PhysicalKeyboard> SavedKeyboards { get; }
    private FrozenSet<string> Favorites { get; }
    private Selection Selected { get; }
    public Layout OpeningLayout => Saved.FirstOrDefault(l => Names.Equals(Selected.Layout, LocalId(l)))
        ?? LogicalCatalog.All.FirstOrDefault(item => Names.Equals(Selected.Layout, CatalogId(item)))?.Layout
        ?? Presets.Practice;
    public PhysicalKeyboard OpeningKeyboard => SavedKeyboards.Concat(PhysicalCatalog.All)
        .FirstOrDefault(item => Names.Equals(Selected.Keyboard, CatalogId(item))) ?? PhysicalCatalog.Default;
    public FrozenDictionary<string, Profile> Profiles { get; }

    public Library() : this([], [], [], []) { }

    private Library(IReadOnlyList<Layout> saved, IEnumerable<Profile> profiles,
        IReadOnlyList<PhysicalKeyboard> keyboards, IEnumerable<string> favorites, Selection? selected = null)
    {
        Selected = selected ?? new();
        Saved = saved;
        SavedKeyboards = keyboards;
        Favorites = favorites.ToFrozenSet(Names);
        Layouts = [.. Presets.All, .. saved];
        Profiles = profiles.ToFrozenDictionary(p => p.Target, Names);
    }

    public bool ContainsName(string name) => Layouts.Any(layout => Names.Equals(layout.Name, name));

    public string CopyName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string stem = CatalogText.Shorten(name, 38);
        for (int i = 1; ; i++)
        {
            string candidate = $"{stem} のコピー {i}";
            if (!ContainsName(candidate)) return candidate;
        }
    }

    public Library Add(Layout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (ContainsName(layout.Name))
        {
            throw new ArgumentException("同じ名前の配列があります。別の名前を入力してください。", nameof(layout));
        }
        return new Library([.. Saved, layout], Profiles.Values, SavedKeyboards, Favorites,
            Selected with { Layout = LocalId(layout) });
    }

    public bool ContainsKeyboard(string name) =>
        PhysicalCatalog.All.Concat(SavedKeyboards).Any(item => Names.Equals(name, item.Name));

    public Library AddKeyboard(PhysicalKeyboard keyboard)
    {
        ArgumentNullException.ThrowIfNull(keyboard);
        if (!keyboard.HasInputs) throw new ArgumentException("入力キーを1つ以上指定してください。", nameof(keyboard));
        if (ContainsKeyboard(keyboard.Name))
        {
            throw new ArgumentException("同じ名前のキーボードが登録されています。別の名前を入力してください。", nameof(keyboard));
        }
        return new Library(Saved, Profiles.Values, [.. SavedKeyboards, keyboard], Favorites,
            Selected with { Keyboard = CatalogId(keyboard) });
    }

    public Library Remember(ICatalogItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is LayoutEntry { Source: "Draft" }) return this;
        var updated = item is PhysicalKeyboard
            ? Selected with { Keyboard = CatalogId(item) }
            : Selected with { Layout = CatalogId(item) };
        return updated == Selected ? this : new Library(Saved, Profiles.Values, SavedKeyboards, Favorites, updated);
    }

    private static string LocalId(Layout layout) => $"layout/Local/{layout.Name}";

    private static string CatalogId(ICatalogItem item) => item switch
    {
        PhysicalKeyboard keyboard => $"physical/{keyboard.Source}/{keyboard.Name}",
        LayoutEntry entry => $"layout/{entry.Source}/{entry.Name}",
        _ => throw new ArgumentException("配列を選んでください。", nameof(item))
    };

    public bool IsFavorite(ICatalogItem item) => Favorites.Contains(CatalogId(item));

    public Library ToggleFavorite(ICatalogItem item)
    {
        string id = CatalogId(item);
        var favorites = Favorites.ToHashSet(Names);
        if (!favorites.Add(id)) favorites.Remove(id);
        return new Library(Saved, Profiles.Values, SavedKeyboards, favorites, Selected);
    }

    public Library Adopt(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.IsValid) throw new ArgumentException("配列とキーボードの種類を確認してください。", nameof(profile));
        return new Library(Saved, Profiles.Values.Where(p => !Names.Equals(p.Target, profile.Target)).Append(profile),
            SavedKeyboards, Favorites, Selected);
    }

    public string Serialize()
    {
        var profiles = Profiles.Values.OrderBy(p => p.Target, Names)
            .Select(p => new SavedProfile(p.Target, p.Board.ToString(), LayoutFile.ToElement(p.Layout)));
        var keyboards = SavedKeyboards.Select(k => JsonSerializer.Deserialize<JsonElement>(KeyboardFile.Write(k)));
        return JsonSerializer.Serialize(new Settings(1, Saved.Select(LayoutFile.ToElement).ToArray(), profiles.ToArray(),
            keyboards.ToArray(), Favorites.Order(Names).ToArray(), Selected), LayoutFile.Options);
    }

    public static Library Parse(string json)
    {
        CatalogJson.ValidateSize(json, int.MaxValue);
        var settings = JsonSerializer.Deserialize<Settings>(json, LayoutFile.Options);
        if (settings is not { Version: 1 }) throw new JsonException();
        var library = new Library();
        try
        {
            var names = Presets.Defaults.Select(layout => layout.Name).ToHashSet(Names);
            var saved = settings.Saved.Select(LayoutFile.FromElement).ToArray();
            if (saved.Any(layout => !names.Add(layout.Name))) throw new JsonException();
            var keyboards = (settings.Keyboards ?? []).Select(entry => KeyboardFile.Read(entry.GetRawText())).ToArray();
            var favorites = settings.Favorites ?? [];
            if (keyboards.DistinctBy(keyboard => keyboard.Name, Names).Count() != keyboards.Length
                || favorites.Any(value => string.IsNullOrWhiteSpace(value) || value.Length > 160)) throw new JsonException();
            if (settings.Selected?.Layout?.Length > 160 || settings.Selected?.Keyboard?.Length > 160) throw new JsonException();
            library = new Library(saved, [], keyboards, favorites, settings.Selected);
            foreach (var profile in settings.Profiles)
            {
                if (profile == null || library.Profiles.ContainsKey(profile.Target)
                    || !Enum.TryParse<Board>(profile.Board, out var board) || Enum.GetName(board) != profile.Board)
                {
                    throw new JsonException();
                }
                library = library.Adopt(new(profile.Target, board, LayoutFile.FromElement(profile.Layout)));
            }
            return library;
        }
        catch (ArgumentException error)
        {
            throw new JsonException("保存した設定を読み込めません。", error);
        }
    }
}
