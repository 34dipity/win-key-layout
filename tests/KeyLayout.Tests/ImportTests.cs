using System.Text;
using System.Text.Json;

namespace KeyLayout.Tests;

[TestClass]
public sealed class ImportTests
{
    private static readonly string EmptyRow = "|||||||||||||";
    private static string Table(string output) => $"{EmptyRow}\n||||||||||||\n{output}||||||||||||\n|||||||||||\n";
    private static string Source =>
        "同時に打鍵する配列\n/* sample */\n[\n" + Table("う") + "]\n" +
        "-muhenkan[\n" + Table("を") + "{無変換}|\n]\n" +
        "-henkan[\n" + Table("ヴ") + "{変換}|\n]\n";

    [TestMethod]
    public void ImportKeepsThumbSinglesAcrossEncodingsAndLineEndings()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        foreach (var encoding in new[] { Encoding.UTF8, Encoding.GetEncoding(932) })
        {
            foreach (string newline in new[] { "\n", "\r\n" })
            {
                var bytes = encoding.GetBytes(Source.Replace("\n", newline, StringComparison.Ordinal));
                var choices = DvorakFile.Decode(bytes);
                Assert.IsNotEmpty(choices);
                var result = DvorakFile.Parse(choices.Single(c => c.EncodingName == encoding.WebName).Text);
                Assert.IsEmpty(result.Errors);
                Assert.IsNotNull(result.Layout);
                var map = result.Layout.Bindings;
                Assert.AreEqual("う", map[new(Key.A)]);
                Assert.AreEqual("を", map[new(Key.A, Key.NonConvert)]);
                Assert.AreEqual("ヴ", map[new(Key.A, Key.Convert)]);
                Assert.AreEqual("無変換", map[new(Key.NonConvert)]);
                Assert.AreEqual("変換", map[new(Key.Convert)]);
            }
        }
    }

    [TestMethod]
    public void EveryJapanesePositionKeepsBothThumbAssignments()
    {
        string[] positions = [
            "D1 D2 D3 D4 D5 D6 D7 D8 D9 D0 Minus Equal Yen",
            "Q W E R T Y U I O P OpenBracket CloseBracket",
            "A S D F G H J K L Semicolon Quote Backslash",
            "Z X C V B N M Comma Period Slash Ro"
        ];
        var rows = positions.Select(row => row.Split(' ')).ToArray();
        var japanese = CodePagesEncodingProvider.Instance.GetEncoding(932)!;
        for (int row = 0; row < rows.Length; row++)
        {
            for (int column = 0; column < rows[row].Length; column++)
            {
                var key = Enum.Parse<Key>(rows[row][column]);
                string Layer(string value) => string.Join("\n", rows.Select((keys, i) =>
                    string.Concat(keys.Select((_, j) => i == row && j == column ? " /* x */ " + value + " |" : "|"))));
                string source = "同時に打鍵する配列\n[\n" + Layer("あ") + "\n]\n"
                    + "-muhenkan[\n" + Layer("きゃ") + "\n{無変換}|\n]\n"
                    + "-henkan[\n" + Layer("ん") + "\n{変換}|\n]\n";
                foreach (var encoding in new[] { Encoding.UTF8, japanese })
                {
                    var bytes = encoding.GetBytes(source);
                    var input = DvorakFile.Decode(bytes).Single(c => c.EncodingName == encoding.WebName);
                    var result = DvorakFile.Parse(input.Text);
                    Assert.IsEmpty(result.Errors, key.ToString());
                    Assert.IsNotNull(result.Layout);
                    Assert.HasCount(5, result.Layout.Bindings);
                    Assert.AreEqual("あ", result.Layout.Output(new(key)));
                    Assert.AreEqual("きゃ", result.Layout.Output(new(key, Key.NonConvert)));
                    Assert.AreEqual("ん", result.Layout.Output(new(key, Key.Convert)));
                }
            }
        }
    }

    [TestMethod]
    public void ATruncatedDefinitionNeverReturnsAPartialLayout()
    {
        string source = Source.TrimEnd();
        for (int length = 0; length < source.Length; length++)
        {
            var result = DvorakFile.Parse(source[..length]);
            Assert.IsNull(result.Layout, $"Prefix of length {length}");
            Assert.IsNotEmpty(result.Errors);
            Assert.IsTrue(result.Errors.All(error => error.Line >= 1));
        }
    }

    [TestMethod]
    public void AnUnclosedCommentRespectsTheDiagnosticLimitAndItsOpeningLine()
    {
        var comment = DvorakFile.Parse(Source + "/*\nbody");
        Assert.IsNull(comment.Layout);
        Assert.AreEqual(Source.Count(c => c == '\n') + 1, comment.Errors.Single().Line);
        var many = DvorakFile.Parse("同時に打鍵する配列\n" + string.Concat(Enumerable.Repeat("bad\n", 120)) + "/*");
        Assert.IsNull(many.Layout);
        Assert.HasCount(100, many.Errors);
    }

    [TestMethod]
    public void AmbiguousAsciiHasOneInterpretationAndOverlongDefinitionsAreRejected()
    {
        var source = DvorakFile.Decode("hello"u8);
        Assert.AreEqual("hello", source.Single().Text);
        Assert.IsEmpty(DvorakFile.Decode([]));
        var oversized = DvorakFile.Parse(Source + new string(' ', LayoutFile.MaxBytes));
        Assert.IsNull(oversized.Layout);
        Assert.AreEqual(1, oversized.Errors.Single().Line);
    }

    [TestMethod]
    public void AByteOrderMarkDisallowsFallbackToAnotherEncoding()
    {
        byte[] bytes = [.. Encoding.UTF8.Preamble, 0x82, 0xa0];
        Assert.IsEmpty(DvorakFile.Decode(bytes));
        Assert.AreEqual("あ", DvorakFile.Decode(bytes.AsSpan(3)).Single().Text);
        Assert.IsEmpty(DvorakFile.Decode([0x81]));
        Assert.IsEmpty(DvorakFile.Decode(new byte[LayoutFile.MaxBytes + 1]));
    }

    [TestMethod]
    public void ImportReportsEveryUnsupportedActionWithoutAPartialLayout()
    {
        string bad = Source.Replace("う|", "「」{ENTER}{←}|", StringComparison.Ordinal)
            .Replace("を|", "{BS}|", StringComparison.Ordinal);
        var result = DvorakFile.Parse(bad);
        Assert.IsNull(result.Layout);
        Assert.IsTrue(result.Errors.Any(e => e.Line == 6 && e.Message.Contains("ENTER", StringComparison.Ordinal)));
        Assert.IsTrue(result.Errors.Any(e => e.Line == 12 && e.Message.Contains("BS", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void UnsupportedLayersCannotPolluteTheBaseTableOrHideLaterActions()
    {
        string layer = "-20[\n" + Table("か") + "]\n";
        string edit = "-21[\n" + Table("||||「」{ENTER}{←}").Replace("←}||||||||||||", "←}||||||||", StringComparison.Ordinal) + "]\n";
        var result = DvorakFile.Parse(Source + string.Concat(Enumerable.Repeat(layer, 55)) + edit);
        Assert.IsNull(result.Layout);
        Assert.IsFalse(result.Errors.Any(e => e.Message.Contains("重複", StringComparison.Ordinal)));
        Assert.IsTrue(result.Errors.Any(e => e.Message.Contains("F + G", StringComparison.Ordinal)
            && e.Message.Contains("ENTER", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void SequentialMappingsAndBrokenTablesAreNeverReinterpreted()
    {
        foreach (string bad in new[]
        {
            Source.Replace("同時に", "順に", StringComparison.Ordinal),
            Source.Replace("う|", "う", StringComparison.Ordinal),
            Source.Replace("{変換}", "{無変換}", StringComparison.Ordinal),
            Source.Replace("-henkan", "-muhenkan", StringComparison.Ordinal),
            Source.Replace("を|", "A|", StringComparison.Ordinal),
            Source.Replace("う|", "|", StringComparison.Ordinal),
            Source.Replace("*/", "", StringComparison.Ordinal),
            Source + "Run program",
            Source.TrimEnd().TrimEnd(']')
        })
        {
            var result = DvorakFile.Parse(bad);
            Assert.IsNull(result.Layout, bad);
            Assert.IsNotEmpty(result.Errors);
        }
        Assert.IsEmpty(DvorakFile.Decode([0x81]));
    }

    [TestMethod]
    public void LayoutExportRoundTripsOnlyPortableFields()
    {
        foreach (var layout in Presets.All)
        {
            string json = LayoutFile.Write(layout);
            Assert.IsFalse(json.Contains("target", StringComparison.OrdinalIgnoreCase));
            var restored = LayoutFile.Read(json);
            Assert.AreEqual(json, LayoutFile.Write(restored));
            Assert.AreEqual(layout.WindowMs, restored.WindowMs);
            Assert.AreEqual(layout.Script, restored.Script);
            foreach (var (gesture, expected) in layout.Bindings)
            {
                Assert.AreEqual(expected, restored.Bindings[gesture]);
            }
        }
    }

    [TestMethod]
    public void RejectDuplicateKeysCommandsAndUnrecognizedFields()
    {
        string json = LayoutFile.Write(Presets.Nicola);
        foreach (string invalid in new[]
        {
            json.Insert(1, "\"app\":\"other.exe\","),
            json.Insert(1, "\"version\":1,"),
            json.Replace("\"version\": 1", "\"version\": 2", StringComparison.Ordinal),
            json.Replace("\"key\": \"A\"", "\"key\": \"30\"", StringComparison.Ordinal),
            json.Replace("\"key\": \"A\"", "\"key\": \"Esc\"", StringComparison.Ordinal),
            json.Replace("\"key\": \"A\"", "\"key\": \"S\"", StringComparison.Ordinal),
            json.Replace("\"windowMs\": 60", "\"windowMs\": -1", StringComparison.Ordinal),
            json.Replace("う", "{ENTER}", StringComparison.Ordinal),
            json.Replace("\"う\"", "null", StringComparison.Ordinal),
            "{}",
            "null"
        })
        {
            Assert.AreNotEqual(json, invalid);
            Assert.Throws<JsonException>(() => LayoutFile.Read(invalid));
        }
    }
}
