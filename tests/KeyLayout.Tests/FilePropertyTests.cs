using System.Text.Json;

namespace KeyLayout.Tests;

[TestClass]
public sealed class FilePropertyTests
{
    private const string Shape = """{"keyboard_name":"Pair","layouts":{"LAYOUT":{"layout":[{"x":0,"y":0,"matrix":[0,0]},{"x":1,"y":0,"matrix":[0,1]}]}}}""";
    private const string Keymap = """{"layout":"LAYOUT","layers":[["KC_Q","KC_W"]]}""";
    private const string Dof = """{"name":"Letters","layers":{"main":["qwertyuiop","asdfghjkl;","zxcvbnm,./"]}}""";

    [TestMethod]
    public void DamagedLayoutsEitherFailAsJsonOrReopenWithTheSameBindings()
    {
        var sample = new Layout("Letters", Script.Text, 60, new Dictionary<Gesture, string>
        {
            [new(Key.Q)] = "a",
            [new(Key.W)] = "\U0001F600",
            [Gesture.Shift(Key.Q)] = "!",
            [new(Key.Q, Key.W)] = "b",
            [Gesture.Sequence(Key.A, Key.A, Key.Q)] = "e\u0301"
        });
        CheckDamaged(LayoutFile.Write(sample), LayoutFile.Read, CheckLayout);
        CheckDamaged(Dof, RowLayout.ReadDof, CheckLayout);
    }

    [TestMethod]
    public void DamagedBoardsNeverProduceAnUnreadableKeyboard()
    {
        var sample = new PhysicalKeyboard("Pair", Board.Us, [new(Key.Q, null, 0, 0), new(Key.W, null, 2, 0, Angle: 30)]);
        CheckDamaged(KeyboardFile.Write(sample), KeyboardFile.Read, CheckBoard);
        CheckDamaged("""[{"name":"Staggered"},["Q","W"],[{"x":0.25,"w":1.5},"A"]]""",
            json => KleFile.Read(json, "Pair", Board.Us), CheckBoard);
        CheckDamaged(Shape, json => QmkFile.Open(json, "LAYOUT", Board.Us, Keymap).Current, CheckBoard);
        CheckDamaged(Keymap, json => QmkFile.Open(Shape, "LAYOUT", Board.Us, json).Current, CheckBoard);
    }

    [TestMethod]
    public void DamagedSettingsNeverProduceAnUnreadableLibrary()
    {
        var local = new Layout("Test", Script.Text, 60, new Dictionary<Gesture, string> { [new(Key.Q)] = "q" });
        var keyboard = new PhysicalKeyboard("Pair", Board.Us, [new(Key.Q, null, 0, 0)]);
        var source = new Library().Add(local).AddKeyboard(keyboard).Adopt(new("Editor", Board.Us, local))
            .Remember(keyboard).ToggleFavorite(keyboard);
        CheckDamaged(source.Serialize(), Library.Parse, library =>
        {
            var saved = library.Serialize();
            Assert.AreEqual(saved, Library.Parse(saved).Serialize());
        });
    }

    [TestMethod]
    [DataRow("bad name")]
    [DataRow("")]
    [DataRow("../Board")]
    public void VariantDiscoveryAndOpeningEnforceTheSameNames(string name)
    {
        var json = Shape.Replace("LAYOUT", name, StringComparison.Ordinal);
        Assert.Throws<JsonException>(() => QmkFile.Variants(json));
        Assert.Throws<JsonException>(() => QmkFile.Open(json, name, Board.Us));
    }

    [TestMethod]
    public void AVariantLimitDoesNotDependOnWhichEntryTheCallerOpens()
    {
        var valid = Shape.Replace("LAYOUT", "K0", StringComparison.Ordinal);
        string rest = string.Concat(Enumerable.Range(1, 256).Select(i => $",\"K{i}\":{{}}"));
        string json = valid.Insert(valid.Length - 2, rest);
        Assert.Throws<JsonException>(() => QmkFile.Variants(json));
        Assert.Throws<JsonException>(() => QmkFile.Open(json, "K0", Board.Us));
    }

    [TestMethod]
    public void MismatchedShiftWidthCannotBeOpenedAsAThreeRowLayout()
    {
        const string mismatched = """
            {"name":"Letters","layers":{"main":["qwertyuiop","asdfghjkl;","zxcvbnm,./"],
            "shift":["QWERTYUIOP[","ASDFGHJKL:","ZXCVBNM<>?"]}}
            """;
        Assert.Throws<JsonException>(() => RowLayout.ReadDof(mismatched));
    }

    [TestMethod]
    public void KleMetadataMustMatchTheDeclaredShape()
    {
        Assert.Throws<JsonException>(() => KleFile.Open("null", "Board", Board.Us));
        Assert.Throws<JsonException>(() => KleFile.Open("""[["Q",{"d":1},"W"]]""", "Board", Board.Us));
        string oversized = JsonSerializer.Serialize(new[] { new[] { "Q", new string('x', 513) } });
        Assert.Throws<JsonException>(() => KleFile.Open(oversized, "Board", Board.Us));
        var board = KleFile.Read("""[["A"],[{"ry":3,"d":false},"Q"]]""", "Board", Board.Us);
        Assert.AreEqual(3d, board.Keys[1].Y);
    }

    [TestMethod]
    public void EscapesAndInvalidCodeUnitsCannotBypassTheJsonErrorBoundary()
    {
        foreach (var invalid in new[] { "\\uD800", "\\uDFFF", "\ud800", "\udfff" })
        {
            var bad = "{\"" + invalid + "\":1}";
            Action[] readers = [
                () => Library.Parse(bad), () => LayoutFile.Read(bad), () => KeyboardFile.Read(bad),
                () => QmkFile.Variants(bad), () => KleFile.Open(bad, "Board", Board.Us), () => RowLayout.ReadDof(bad)
            ];
            foreach (var reader in readers) Assert.Throws<JsonException>(reader);
        }
    }

    private static void CheckDamaged<T>(string source, Func<string, T> read, Action<T> check)
    {
        check(read(source));
        string[] inserts = ["", "null", ":", "\"", ",", "0", "1e309", "[]", "{}", "\\uD800", "\\u0000", "\"A\"", " ", "あ"];
        int rejected = 0;
        for (int seed = 0; seed < 512; seed++)
        {
            var random = new Random(seed);
            int index = random.Next(source.Length);
            int length = random.Next(Math.Min(source.Length - index, 12) + 1);
            string part = inserts[random.Next(inserts.Length)];
            string damaged = (seed % 5) switch
            {
                0 => source[..index],
                1 => source.Insert(index, part),
                2 => source.Remove(index, length),
                3 => source.Insert(index, source.Substring(index, length)),
                _ => source.Remove(index, length).Insert(index, part)
            };
            try
            {
                T item;
                try { item = read(damaged); }
                catch (JsonException) { rejected++; continue; }
                check(item);
            }
            catch (Exception error)
            {
                Assert.Fail($"{typeof(T).Name}, seed {seed}, offset {index}, length {length}.\n{error}");
            }
        }
        Assert.IsTrue(rejected is > 0 and < 512);
    }

    private static void CheckLayout(Layout layout)
    {
        string json = LayoutFile.Write(layout);
        var restored = LayoutFile.Read(json);
        Assert.AreEqual(json, LayoutFile.Write(restored));
        Assert.AreEqual(layout.Bindings.Count, restored.Bindings.Count);
        foreach (var pair in layout.Bindings) Assert.AreEqual(pair.Value, restored.Bindings[pair.Key]);
    }

    private static void CheckBoard(PhysicalKeyboard board)
    {
        if (!board.HasInputs) return;
        string json = KeyboardFile.Write(board);
        var restored = KeyboardFile.Read(json);
        Assert.AreEqual(json, KeyboardFile.Write(restored));
        CollectionAssert.AreEqual(board.Keys.ToArray(), restored.Keys.ToArray());
    }
}
