using System.Text.Json;

namespace KeyLayout.Tests;

[TestClass]
public sealed class CustomLayoutTests
{
    [TestMethod]
    public void ThreeRowsAcceptCompactOrDelimitedTextAndExplicitShift()
    {
        var layout = RowLayout.Read("My keys", "qwfpgjluy;\nasdfghjkl'\nzxcvbnm,./");
        Assert.AreEqual("f", layout.Bindings[new(Key.E)]);
        Assert.AreEqual(";", layout.Bindings[new(Key.P)]);
        var fromFile = RowLayout.ReadDof("""
            {
              "name": "Alt",
              "board": "ortho",
              "layers": {
                "main": ["q w e r t y u i o p", "a s d f g h j k l ~", "z x c v b n m , . é"],
                "shift": ["Q W E R T Y U I O P", "A S D F G H J K L ~", "Z X C V B N M < > 2"]
              }
            }
            """);
        Assert.AreEqual("é", fromFile.Bindings[new(Key.Slash)]);
        Assert.AreEqual("2", fromFile.Bindings[Gesture.Shift(Key.Slash)]);
        Assert.IsFalse(fromFile.Bindings.ContainsKey(new(Key.Semicolon)));
        Assert.AreEqual(Script.Text, fromFile.Script);
        Assert.AreEqual("🙂", RowLayout.Read("Faces", "🙂bcdefghij\nklmnopqrst\nuvwxyzabcd").Bindings[new(Key.Q)]);
    }

    [TestMethod]
    public void AmbiguousRowsAndUnknownActionsAreRejected()
    {
        Assert.ThrowsExactly<ArgumentException>(() => RowLayout.Read("Tiny", "abc\nabc\nabc"));
        Assert.ThrowsExactly<ArgumentException>(() => RowLayout.Read("One row", "abcdefghij"));
        Assert.ThrowsExactly<JsonException>(() => RowLayout.ReadDof("""{"layers":{"main":["q w","a s","z x"]}}"""));
        Assert.ThrowsExactly<JsonException>(() => RowLayout.ReadDof("""
            {"name":"Code","layers":{"main":["{BS} w e r t y u i o p","asdfghjkl;","zxcvbnm,./"]}}
            """));
        Assert.ThrowsExactly<JsonException>(() => RowLayout.ReadDof("""
            {"name":"A","name":"B","layers":{"main":["qwertyuiop","asdfghjkl;","zxcvbnm,./"]}}
            """));
    }

    [TestMethod]
    public void KleReadsRowsOffsetsRotationAndMultilineLegends()
    {
        var keys = KleFile.Read("""
            [
              {"name":"Split","author":"Board"},
              ["!\n1", "Q", {"w":1.5}, "Tab", "W"],
              [{"x":0.25}, "A", "S", {"w":4}, ""],
              [{"r":90,"rx":8,"ry":1}, "Z", "X"]
            ]
            """, "Unnamed", Board.Us);
        Assert.AreEqual("Split", keys.Name);
        Assert.AreEqual(9, keys.Keys.Count);
        Assert.AreEqual(Key.D1, keys.Keys[0].Key);
        Assert.AreEqual("Tab", keys.Keys[2].Legend);
        Assert.AreEqual(3.5, keys.Keys[3].X);
        Assert.AreEqual(0.25, keys.Keys[4].X);
        Assert.AreEqual(Key.Space, keys.Keys[6].Key);
        Assert.AreEqual(1, keys.Keys[7].Y, 0.0001);
        Assert.AreEqual(2, keys.Keys[8].Y, 0.0001);
        Assert.AreEqual(7, keys.Keys[8].X, 0.0001);
        Assert.AreEqual(90, keys.Keys[7].Angle);
        var jis = KleFile.Read("""[["無変換","Space","変換","¥","ろ"]]""", "JIS", Board.Jis);
        CollectionAssert.AreEqual(new[] { Key.NonConvert, Key.Space, Key.Convert, Key.Yen, Key.Ro },
            jis.Keys.Select(k => k.Key).ToArray());
    }

    [TestMethod]
    [DataRow("""[["\uD800","A"]]""")]
    [DataRow("""[{"name":"\uDC00"},["A"]]""")]
    [DataRow("""["Q"]""")]
    [DataRow("""[[{"w":4},"Space"],[{"r":90,"rx":4.75,"ry":0},"Z"]]""")]
    [DataRow("""[["Q",{"r":15},"W"]]""")]
    [DataRow("""[[{"w":0},"Q"]]""")]
    [DataRow("""[[{"x":"1"},"Q"]]""")]
    [DataRow("""[["Q","Q"]]""")]
    [DataRow("""[["Q",{"w":1.25}]]""")]
    [DataRow("""[[{"x":0,"x":1},"Q"]]""")]
    [DataRow("""[["Esc","Tab"]]""")]
    public void KleRequiresUsableUnambiguousPhysicalKeys(string json) =>
        Assert.ThrowsExactly<JsonException>(() => KleFile.Read(json, "Unsupported", Board.Us));

    [TestMethod]
    public void ABlankKleBoardCanBeMappedWithoutGuessingFromCoordinates()
    {
        var draft = KleFile.Open("""[["",""],["",""]]""", "Blank", Board.Us);
        Assert.IsFalse(draft.Current.HasInputs);
        Assert.AreEqual(4, draft.Current.Keys.Count);
        draft.Change(1, draft.Current.Keys[1] with { Key = Key.A, Legend = null });
        Assert.AreEqual(Key.A, draft.Copy("Custom").Keys[1].Key);
    }

    [TestMethod]
    public void NamesAndPreviewsPreserveWholeCharacters()
    {
        Assert.AreEqual("A", CatalogText.Shorten("A🙂B", 2));
        Assert.AreEqual("A🙂", CatalogText.Shorten("A🙂B", 3));
        Assert.AreEqual("A", CatalogText.Shorten("Ae\u0301B", 2));
        Assert.ThrowsExactly<ArgumentException>(() => Presets.Dvorak.Rename("Bad\uD83D"));
        Assert.ThrowsExactly<ArgumentException>(() => Presets.Dvorak.Rename("Bad\u202E"));
        var stem = new string('x', 37);
        Assert.AreEqual(stem + " のコピー 1", new Library().CopyName(stem + "🙂"));
    }

    [TestMethod]
    public void MyKeyboardsAndFavoritesSurviveRestartWithoutAnActiveProfile()
    {
        var fresh = Library.Parse("""{"version":1,"saved":[],"profiles":[]}""");
        var keyboard = new PhysicalKeyboard("Own", Board.Us, [new(Key.Q, null, 0, 0)]);
        var updated = fresh.AddKeyboard(keyboard).ToggleFavorite(keyboard).ToggleFavorite(LogicalCatalog.All[1]);
        var restored = Library.Parse(updated.Serialize());
        Assert.AreEqual(1, restored.SavedKeyboards.Count);
        Assert.IsEmpty(fresh.SavedKeyboards);
        Assert.IsTrue(restored.IsFavorite(restored.SavedKeyboards[0]));
        Assert.IsTrue(restored.IsFavorite(LogicalCatalog.All[1]));
        Assert.IsFalse(restored.ToggleFavorite(keyboard).IsFavorite(keyboard));
        Assert.ThrowsExactly<ArgumentException>(() => restored.AddKeyboard(keyboard));
        Assert.IsEmpty(restored.Profiles);
    }
}
