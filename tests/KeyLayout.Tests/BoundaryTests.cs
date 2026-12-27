using System.Text;
using System.Text.Json;

namespace KeyLayout.Tests;

[TestClass]
public sealed class BoundaryTests
{
    [TestMethod]
    public void ADecalDoesNotHideSubsequentKeys()
    {
        var keyboard = KleFile.Read("""[["Q",{"d":true},"logo","W"],["A"]]""", "Board", Board.Us);
        CollectionAssert.AreEqual(new[] { Key.Q, Key.W, Key.A }, keyboard.Keys.Select(cap => cap.Key).ToArray());
        Assert.AreEqual(2d, keyboard.Keys[1].X);
    }

    [TestMethod]
    public void DecorativeLabelsDoNotCountTowardThePhysicalKeyLimit()
    {
        var rows = Enumerable.Range(0, 16).Select(row => Enumerable.Range(0, 16)
            .Select(col => row == 0 && col == 0 ? "Q" : "Fn").Cast<object>().ToList()).ToArray();
        rows[^1].Add(new { d = true });
        rows[^1].Add("logo");
        Assert.HasCount(256, KleFile.Read(JsonSerializer.Serialize(rows), "Grid", Board.Us).Keys);
        rows[^1].Add("W");
        Assert.Throws<JsonException>(() => KleFile.Read(JsonSerializer.Serialize(rows), "Grid", Board.Us));
    }

    [TestMethod]
    public void AVariantWithAnUnpairedSurrogateIsInvalidJson()
    {
        Assert.ThrowsExactly<JsonException>(() => QmkFile.Variants("""{"layouts":{"\uD800":{}}}"""));
    }

    [TestMethod]
    public void PortableReadersCountBytesAtTheExactUtf8Limit()
    {
        string[] sources = [
            LayoutFile.Write(Presets.Dvorak),
            KeyboardFile.Write(PhysicalCatalog.Default),
            """{"layouts":{"K":{}}}""",
            """{"name":"OK","layers":{"main":["qwertyuiop","asdfghjkl;","zxcvbnm,./"]}}""",
            """[["Q","W"]]"""
        ];
        Action<string>[] read = [
            json => LayoutFile.Read(json), json => KeyboardFile.Read(json), json => QmkFile.Variants(json),
            json => RowLayout.ReadDof(json), json => KleFile.Read(json, "Test", Board.Us)
        ];
        for (int i = 0; i < read.Length; i++)
        {
            string source = sources[i];
            string exact = source + new string(' ', LayoutFile.MaxBytes - Encoding.UTF8.GetByteCount(source));
            Assert.AreEqual(LayoutFile.MaxBytes, Encoding.UTF8.GetByteCount(exact));
            read[i](exact);
            Assert.Throws<JsonException>(() => read[i](exact + " "));
        }

        string large = new('あ', LayoutFile.MaxBytes / 3);
        foreach (int i in new[] { 2, 3, 4 })
        {
            string input = sources[i].Insert(1, i == 4 ? "{\"note\":\"" + large + "\"}," : "\"note\":\"" + large + "\",");
            Assert.IsTrue(input.Length < LayoutFile.MaxBytes);
            Assert.IsTrue(Encoding.UTF8.GetByteCount(input) > LayoutFile.MaxBytes);
            Assert.Throws<JsonException>(() => read[i](input));
        }
    }

    [TestMethod]
    public void InvalidPropertyNamesDoNotEscapeTheImportErrorBoundary()
    {
        const string source = """{"\uD800":false}""";
        Action[] readers = [
            () => Library.Parse(source), () => LayoutFile.Read(source), () => KeyboardFile.Read(source),
            () => RowLayout.ReadDof(source), () => KleFile.Open(source, "Test", Board.Jis)
        ];
        foreach (var reader in readers) Assert.Throws<JsonException>(reader);
    }

    [TestMethod]
    public void AFullPracticeBufferNeverStartsHalfwayThroughATextElement()
    {
        var session = new PracticeSession(new Layout("Text", Script.Text, 60, new Dictionary<Gesture, string>
        {
            [new(Key.E)] = "e\u0301",
            [new(Key.X)] = "x"
        }));
        session.Down(Key.E, 0);
        session.Up(Key.E, 1);
        for (int i = 0; i < 99; i++) session.Down(Key.X, i + 2);
        Assert.AreEqual(new string('x', 99), session.Text);
    }

    [TestMethod]
    [DataRow("e\u0301", "E\u0301")]
    [DataRow("\U00010428", "\U00010400")]
    [DataRow("ab", "ab")]
    [DataRow("Space", "Space")]
    public void ShiftAppliesToASingleTextElement(string source, string expected)
    {
        Assert.AreEqual(expected, Keyboard.Shift(source));
    }

    [TestMethod]
    public void BackspaceCancelsAnUncommittedChordWithoutErasingEarlierText()
    {
        var session = new PracticeSession(Presets.Practice);
        session.Down(Key.A, 0);
        session.Up(Key.A, 1);
        session.Down(Key.K, 2);
        Assert.IsTrue(session.Waiting);
        session.Backspace();
        session.Up(Key.K, 3);
        session.Advance(99);
        Assert.AreEqual("の", session.Text);
        Assert.IsTrue(session.IsIdle);
    }

    [TestMethod]
    public void NestedSettingsCanReopenEveryAcceptedLargeLayout()
    {
        var layout = DenseLayout(4096);
        var library = new Library().Add(layout).Adopt(new Profile("test.exe", Board.Programmable, layout));
        var restored = Library.Parse(library.Serialize());
        Assert.AreEqual(layout.Bindings.Count, restored.OpeningLayout.Bindings.Count);
        Assert.AreEqual(library.Serialize(), restored.Serialize());
    }

    [TestMethod]
    public void PortableExportFitsItsReaderEvenWhenIndentationWouldOverflow()
    {
        var layout = DenseLayout(3500);
        string json = LayoutFile.Write(layout);
        Assert.IsTrue(Encoding.UTF8.GetByteCount(json) <= LayoutFile.MaxBytes);
        Assert.AreEqual(json, LayoutFile.Write(LayoutFile.Read(json)));
    }

    [TestMethod]
    public void AFullLayoutWithLongKeyNamesAndSupplementaryCharactersRemainsPortable()
    {
        var longest = Enum.GetValues<Key>().Where(key => key != Key.None && key != Key.A)
            .OrderByDescending(key => key.ToString().Length).Take(16).ToArray();
        var map = new Dictionary<Gesture, string> { [new(Key.A)] = "a" };
        foreach (var first in longest)
        {
            foreach (var second in longest)
            {
                foreach (var third in longest)
                {
                    if (map.Count < Layout.MaxBindings)
                    {
                        map.Add(Gesture.Sequence(first, second, third), "\U0001F642\U0001F642\U0001F642\U0001F642");
                    }
                }
            }
        }
        Assert.HasCount(4096, map);
        map[new(Key.A)] = "\"\\uD800";
        map[Gesture.Sequence(longest[0], longest[1], longest[2])] = "\\\"<>&+";
        var layout = new Layout("Dense \"A\" \\ test", Script.Text, 60, map);
        var json = LayoutFile.Write(layout);
        Assert.IsTrue(Encoding.UTF8.GetByteCount(json) <= LayoutFile.MaxBytes);
        var restored = LayoutFile.Read(json);
        Assert.HasCount(map.Count, restored.Bindings);
        Assert.AreEqual(layout.Name, restored.Name);
        foreach (var entry in map) Assert.AreEqual(entry.Value, restored.Bindings[entry.Key]);
        Assert.AreEqual(json, LayoutFile.Write(restored));
    }

    [TestMethod]
    public void ALayoutCannotExceedTheLimitOfTheSettingsReader()
    {
        Assert.ThrowsExactly<ArgumentException>(() => DenseLayout(4097));
    }

    private static Layout DenseLayout(int count)
    {
        var keys = Enum.GetValues<Key>().Where(k => k != Key.None).ToArray();
        var map = new Dictionary<Gesture, string> { [new(Key.A)] = "a" };
        foreach (var first in new[] { Key.Q, Key.W })
        {
            foreach (var second in keys)
            {
                foreach (var third in keys)
                {
                    map.Add(Gesture.Sequence(first, second, third), "\U0001F642\U0001F642\U0001F642\U0001F642");
                    if (map.Count == count) return new Layout("Large", Script.Text, 60, map);
                }
            }
        }
        throw new ArgumentOutOfRangeException(nameof(count));
    }
}
