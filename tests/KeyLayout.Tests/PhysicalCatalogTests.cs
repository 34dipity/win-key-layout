using System.Text.Json;

namespace KeyLayout.Tests;

[TestClass]
public sealed class PhysicalCatalogTests
{
    [TestMethod]
    public void EveryKeyboardHasDistinctGeometryAndValidCodes()
    {
        Assert.IsTrue(PhysicalCatalog.All.Count >= 173);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var shapes = new HashSet<string>();
        foreach (var keyboard in PhysicalCatalog.All)
        {
            Assert.IsTrue(names.Add(keyboard.Name), keyboard.Name);
            Assert.IsFalse(string.IsNullOrWhiteSpace(keyboard.Source));
            Assert.IsFalse(string.IsNullOrWhiteSpace(keyboard.Reference));
            var shape = string.Join(" ", keyboard.Keys.Select(k =>
                FormattableString.Invariant($"{k.X:F2},{k.Y:F2},{k.Width:F2},{k.Height:F2},{k.Angle:F2}")).Order());
            Assert.IsTrue(shapes.Add(shape), keyboard.Name);
            Assert.IsTrue(keyboard.Keys.Count(k => k.Key != Key.None) >= 26, keyboard.Name);
            Assert.IsTrue(keyboard.Keys.Any(k => k.Key == Key.Space), keyboard.Name);
            var unique = new HashSet<Key>();
            foreach (var key in keyboard.Keys)
            {
                Assert.IsTrue(key.Left >= -1e-6 && key.Top >= -1e-6 && key.Right <= keyboard.Width + 1e-6
                    && key.Bottom <= keyboard.Height + 1e-6, keyboard.Name);
                if (key.Key == Key.None) continue;
                Assert.IsTrue(keyboard.Board.HasKey(key.Key) && unique.Add(key.Key), keyboard.Name);
            }
            string json = KeyboardFile.Write(keyboard);
            var copy = KeyboardFile.Read(json);
            Assert.AreEqual(json, KeyboardFile.Write(copy), keyboard.Name);
            Assert.IsTrue(keyboard.Keys.SequenceEqual(copy.Keys), keyboard.Name);
        }
    }

    [TestMethod]
    [DataRow("JIS 109", 109, Board.Jis)]
    [DataRow("ANSI 104", 104, Board.Us)]
    [DataRow("ISO 105", 105, Board.Iso)]
    [DataRow("ABNT2 107", 107, Board.Abnt2)]
    [DataRow("ABNT2 89", 89, Board.Abnt2)]
    [DataRow("Northwest", 42, Board.Programmable)]
    [DataRow("プログラマブル 全文字キー", 63, Board.Programmable)]
    [DataRow("JIS 108", 108, Board.Jis)]
    [DataRow("HHKB 日本語", 69, Board.Jis)]
    [DataRow("ANSI 96%", 100, Board.Us)]
    [DataRow("ISO 1800", 101, Board.Iso)]
    [DataRow("Dactyl-Manuform 5x6", 64, Board.Us)]
    [DataRow("Iris", 56, Board.Us)]
    [DataRow("Atreus", 44, Board.Us)]
    [DataRow("Nyquist", 60, Board.Us)]
    [DataRow("Corne", 42, Board.Us)]
    [DataRow("Lily58", 58, Board.Us)]
    [DataRow("Glove80", 80, Board.Us)]
    [DataRow("Voyager", 52, Board.Us)]
    [DataRow("Ferris", 34, Board.Us)]
    [DataRow("TOTEM", 38, Board.Us)]
    public void SearchFindsKnownBoards(string term, int count, Board board)
    {
        var item = CatalogSearch.Filter(PhysicalCatalog.All, term).First();
        Assert.AreEqual(count, item.Keys.Count, item.Name);
        Assert.AreEqual(board, item.Board);
    }

    [TestMethod]
    public void CompactBoardsHaveBothEnglishAndJapaneseChoices()
    {
        var devices = CatalogSearch.Filter(PhysicalCatalog.All, "QAZ").ToArray();
        var compact = CatalogSearch.Filter(LogicalCatalog.All, "26キー QAZ").ToArray();
        Assert.HasCount(3, devices);
        Assert.HasCount(3, compact);
        foreach (var shape in devices)
        {
            Assert.AreEqual(Key.Q, shape.Keys[0].Key);
            Assert.AreEqual(Key.A, shape.Keys[10].Key);
            Assert.AreEqual(Key.Z, shape.Keys[20].Key);
            foreach (var entry in compact)
            {
                Assert.HasCount(26, entry.Layout.RequiredKeys);
                Assert.IsTrue(shape.Covers(entry.Layout), entry.Name);
            }
        }
        var kana = compact.Single(entry => entry.Layout.Script == Script.Kana).Layout;
        Assert.AreEqual("きゃ", kana.Output(Gesture.Sequence(Key.K, Key.Y, Key.A)));
        Assert.AreEqual("ん", kana.Output(Gesture.Sequence(Key.N, Key.N)));
        var alphabet = compact.Single(entry => entry.Name.StartsWith("ABC", StringComparison.Ordinal)).Layout;
        Assert.AreEqual("a", alphabet.Output(new(Key.Q)));
        Assert.AreEqual("z", alphabet.Output(new(Key.M)));
    }

    [TestMethod]
    public void BrazilianBoardsHaveBothExtraPositionsAndTheirOwnLegends()
    {
        var layout = Presets.All.Single(entry => entry.Name == "Portuguese (Brazil ABNT)");
        var shape = PhysicalCatalog.Suggest(layout, Board.Jis);
        Assert.IsNotNull(shape);
        Assert.AreEqual(Board.Abnt2, shape.Board);
        Assert.IsEmpty(shape.Missing(layout));
        Assert.IsFalse(Board.Abnt2.HasKey(Key.Convert));
        Assert.IsFalse(Board.Abnt2.HasKey(Key.Yen));
        Assert.AreEqual("Ç", Key.Semicolon.Label(shape.Board));
        Assert.AreEqual(@"\", Key.IntlBackslash.Label(shape.Board));
        Assert.AreEqual("/", Key.Ro.Label(shape.Board));
        Assert.AreEqual("/", layout.Output(new(Keyboard.Position(0x73))));
        Assert.AreEqual("?", layout.Output(Gesture.Shift(Key.Ro)));
        Assert.AreEqual(@"\", layout.Output(new(Keyboard.Position(0x56))));
        Assert.AreEqual("'", layout.Output(new(Keyboard.Position(0x29))));
    }

    [TestMethod]
    public void CrossStandardThumbLayoutsNeedAllLetterPositions()
    {
        var layout = Presets.All.Single(entry => entry.Name == "Northwest");
        Assert.IsFalse(layout.Supports(Board.Jis));
        Assert.IsFalse(layout.Supports(Board.Abnt2));
        Assert.IsTrue(layout.Supports(Board.Programmable));
        var shape = PhysicalCatalog.Suggest(layout, Board.Jis);
        Assert.IsNotNull(shape);
        StringAssert.StartsWith(shape.Name, "Northwest");
        Assert.IsTrue(shape.Covers(layout));
        Assert.IsEmpty(shape.Missing(layout));
        Assert.AreEqual("q", layout.Output(new(Key.IntlBackslash)));
        Assert.AreEqual("j", layout.Output(new(Key.Ro)));
        Assert.AreEqual("s", layout.Output(new(Key.NonConvert)));
        Assert.AreEqual("'", layout.Output(new(Key.Convert)));
        var universal = PhysicalCatalog.All.Single(board => board.Name.StartsWith("プログラマブル", StringComparison.Ordinal));
        Assert.IsTrue(Enum.GetValues<Key>().Where(key => key != Key.None).All(key => universal.Keys.Any(cap => cap.Key == key)));
        Assert.IsFalse(Board.Programmable.HasKey((Key)999));
        Assert.IsFalse(((Board)999).HasKey(Key.Q));
    }

    [TestMethod]
    public void PositionsFollowTheChosenShapeWithoutChangingOutput()
    {
        static Keycap Cap(PhysicalKeyboard keyboard, Key key) => keyboard.Keys.Single(k => k.Key == key);
        var all = PhysicalCatalog.All;
        var standard = PhysicalCatalog.Default;
        var split = CatalogSearch.Filter(all, "Corne").First();
        var grid = CatalogSearch.Filter(all, "Planck").First();
        Assert.AreEqual(Board.Jis, standard.Board);
        Assert.IsTrue(Cap(standard, Key.A).X > Cap(standard, Key.Q).X);
        Assert.AreEqual(Cap(grid, Key.Q).X, Cap(grid, Key.A).X);
        Assert.AreEqual(Cap(grid, Key.Q).Y, Cap(grid, Key.W).Y);
        Assert.IsTrue(Cap(split, Key.E).Y < Cap(split, Key.Q).Y);
        Assert.IsTrue(Cap(split, Key.Y).X - Cap(split, Key.T).X > 2);
        Assert.IsTrue(split.Keys.Any(key => key.Angle != 0));
        Assert.IsTrue(CatalogSearch.Filter(all, "column staggered").Contains(split));
        Assert.IsTrue(CatalogSearch.Filter(all, "格子").Contains(grid));
        Assert.IsTrue(CatalogSearch.Filter(all, "colunm staggered").Contains(split));
        Assert.IsTrue(CatalogSearch.Filter(all, "オーソリニア").Contains(grid));
        Assert.IsTrue(CatalogSearch.Filter(all, "ロウスタッガード").Contains(standard));
        Assert.IsTrue(CatalogSearch.Filter(all, "row staggered").Contains(standard));
        Assert.AreEqual(0, standard.Missing(Presets.Nicola).Count);
        Assert.IsTrue(split.Missing(Presets.Nicola).Contains(Key.Convert));
        Assert.AreEqual(Presets.Dvorak.Bindings[new(Cap(standard, Key.Q).Key)],
            Presets.Dvorak.Bindings[new(Cap(split, Key.Q).Key)]);
    }

    [TestMethod]
    public void RotatedCapsIncludeAllFourCornersInTheBounds()
    {
        var cap = new Keycap(Key.A, null, -1, -1, 2, 1, 90);
        var board = new PhysicalKeyboard("Vertical", Board.Us, [cap]);
        Assert.AreEqual(1, board.Width, 1e-6);
        Assert.AreEqual(2, board.Height, 1e-6);
        Assert.AreEqual(0, board.Keys[0].Left, 1e-6);
        Assert.AreEqual(0, board.Keys[0].Top, 1e-6);
    }

    [TestMethod]
    public void UnsafeOrAmbiguousPhysicalDataFailsBeforeUse()
    {
        var single = new Keycap(Key.A, null, 0, 0);
        foreach (var invalid in new[]
        {
            single with { X = 3 }, single with { Key = Key.X },
            single with { Key = Key.None, Legend = null, X = 3 },
            single with { Key = Key.NonConvert, X = 3 }, single with { Key = Key.D, X = double.NaN },
            single with { Key = Key.D, X = 3, Angle = 361 }, single with { Key = Key.D, X = 3, Width = 0 }
        })
        {
            Assert.ThrowsExactly<ArgumentException>(() => new PhysicalKeyboard("Invalid", Board.Us, [single, invalid]));
        }
        Assert.ThrowsExactly<JsonException>(() => KeyboardFile.Read("{}"));
        Assert.ThrowsExactly<JsonException>(() => KeyboardFile.Read("""{"version":1,"version":2}"""));
        var valid = KeyboardFile.Write(new PhysicalKeyboard("Test", Board.Jis, [single]));
        Assert.ThrowsExactly<JsonException>(() => KeyboardFile.Read(valid.Replace("\"A\"", "\"300\"", StringComparison.Ordinal)));
        Assert.ThrowsExactly<JsonException>(() => KeyboardFile.Read(valid.Replace("\"A\"", "\"Z\", \"command\":\"x\"", StringComparison.Ordinal)));
    }
}
