using System.Text.Json;

namespace KeyLayout.Tests;

[TestClass]
public sealed class LibraryTests
{
    [TestMethod]
    public void LayoutAndAdoptedProfilesRoundTripWithoutRunningState()
    {
        var library = new Library();
        var custom = Presets.Practice.Rename("自分の配列").WithWindow(92);
        var data = library.Add(custom).Adopt(new Profile("notes.exe", Board.Jis, custom))
            .Adopt(new Profile("code.exe", Board.Us, Presets.Dvorak));
        var loaded = Library.Parse(data.Serialize());
        Assert.AreEqual(1, loaded.Saved.Count);
        Assert.AreEqual(2, loaded.Profiles.Count);
        Assert.AreEqual(92, loaded.Profiles["NOTES.EXE"].Layout.WindowMs);
        Assert.AreEqual(Board.Us, loaded.Profiles["code.exe"].Board);
        CollectionAssert.AreEqual(Presets.All.ToArray(), library.Layouts.ToArray());
        Assert.IsTrue(library.Layouts.Count > 900);
        Assert.IsEmpty(library.Profiles);
        var changed = loaded.Adopt(new("NOTES.exe", Board.Jis, Presets.Nicola));
        Assert.AreEqual(2, changed.Profiles.Count);
        Assert.AreEqual("NICOLA", changed.Profiles["notes.exe"].Layout.Name);
        Assert.IsFalse(changed.Serialize().Contains("active", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void TheLastExplicitPairRestoresPracticeOnly()
    {
        var board = CatalogSearch.Filter(PhysicalCatalog.All, "Corne").First();
        var entry = CatalogSearch.Filter(LogicalCatalog.All, "Colemak-DH").First();
        var selected = new Library().Remember(board).Remember(entry).ToggleFavorite(entry);
        var restored = Library.Parse(selected.Serialize());
        Assert.AreSame(board, restored.OpeningKeyboard);
        Assert.AreSame(entry.Layout, restored.OpeningLayout);
        Assert.IsTrue(restored.IsFavorite(entry));
        Assert.IsEmpty(restored.Profiles);
        var draft = new LayoutEntry(Presets.Nicola, "Draft", "Draft", "Preview", "");
        Assert.AreSame(restored, restored.Remember(draft));

        var saved = selected.AddKeyboard(new KeyboardEditor(board).Copy("Home")).Add(entry.Layout.Rename("Writing"));
        var reopened = Library.Parse(saved.Serialize());
        Assert.AreSame(reopened.Saved.Single(), reopened.OpeningLayout);
        Assert.AreSame(reopened.SavedKeyboards.Single(), reopened.OpeningKeyboard);
        Assert.IsEmpty(reopened.Profiles);
    }

    [TestMethod]
    public void ARemovedCatalogEntryFallsBackToPractice()
    {
        var library = Library.Parse("""
            {"version":1,"saved":[],"profiles":[],"selected":{"layout":"absent","keyboard":"unknown"}}
            """);
        Assert.AreSame(Presets.Practice, library.OpeningLayout);
        Assert.AreSame(PhysicalCatalog.Default, library.OpeningKeyboard);
    }

    [TestMethod]
    public void CorruptSettingsNeverReplaceAnExistingLayout()
    {
        var current = new Library().Add(Presets.Practice.Rename("作業用"));
        string previous = current.Serialize();
        Assert.Throws<JsonException>(() => Library.Parse(previous.Replace("作業用", "NICOLA", StringComparison.Ordinal)));
        Assert.Throws<JsonException>(() => Library.Parse("{}"));
        Assert.Throws<JsonException>(() => Library.Parse(previous.Insert(1, "\"autoStart\":true,")));
        Assert.Throws<ArgumentException>(() => current.Add(Presets.Practice));
        Assert.AreEqual(previous, current.Serialize());
    }

    [TestMethod]
    public void SavingRequiresAnUnusedNameAndReadingPreservesTheOriginalBytes()
    {
        var library = new Library();
        Assert.AreNotEqual(Presets.Nicola.Name, library.CopyName(Presets.Nicola.Name));
        var copy = Presets.Nicola.Rename(library.CopyName(Presets.Nicola.Name));
        var next = library.Add(copy);
        Assert.AreNotEqual(copy.Name, next.CopyName(Presets.Nicola.Name));
        Assert.Throws<ArgumentException>(() => next.Add(copy));
        Assert.IsEmpty(library.Saved);
    }

    [TestMethod]
    public void InvalidMetadataRejectsTheWholeSettingsFile()
    {
        string tooLong = new('a', 161);
        string[] entries = [
            "\"favorites\":[\"valid\",\" \"]",
            $"\"favorites\":[\"valid\",\"{tooLong}\"]",
            $"\"selected\":{{\"keyboard\":\"{tooLong}\"}}",
            $"\"selected\":{{\"layout\":\"{tooLong}\"}}"
        ];
        foreach (var item in entries)
        {
            string json = "{\"version\":1,\"saved\":[],\"profiles\":[]," + item + "}";
            Assert.Throws<JsonException>(() => Library.Parse(json));
        }
        var keyboard = new PhysicalKeyboard("Part", Board.Us, [new(Key.A, null, 0, 0)]);
        string encoded = KeyboardFile.Write(keyboard);
        string duplicate = "{\"version\":1,\"saved\":[],\"profiles\":[],\"keyboards\":[" + encoded + "," + encoded + "]}";
        Assert.Throws<JsonException>(() => Library.Parse(duplicate));
        Assert.Throws<JsonException>(() => Library.Parse("null"));
    }

    [TestMethod]
    public void IncompatibleProfilesCannotBeAdoptedOrRestored()
    {
        var library = new Library();
        var candidate = new Profile("Writer", Board.Jis, Presets.Nicola);
        Assert.Throws<ArgumentException>(() => library.Adopt(candidate with { Board = Board.Us }));
        string json = library.Adopt(candidate).Serialize();
        Assert.Throws<JsonException>(() => Library.Parse(json.Replace("\"Jis\"", "\"Us\"", StringComparison.Ordinal)));
        Assert.IsEmpty(library.Profiles);
    }

    [TestMethod]
    public void UnknownItemsCannotBecomeFavoritesOrAnOpeningSelection()
    {
        var library = new Library();
        var item = new UnknownItem();
        Assert.Throws<ArgumentException>(() => library.Remember(item));
        Assert.Throws<ArgumentException>(() => library.ToggleFavorite(item));
        Assert.AreSame(Presets.Practice, library.OpeningLayout);
    }

    private sealed class UnknownItem : ICatalogItem
    {
        public string Name => "Unknown";
        public string Category => "Unknown";
        public string Keywords => "unknown";
    }
}
