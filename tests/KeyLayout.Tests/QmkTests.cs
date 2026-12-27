using System.Text.Json;

namespace KeyLayout.Tests;

[TestClass]
public sealed class QmkTests
{
    private const string KeyboardData = """
        {
          "keyboard": "example/split",
          "keyboard_name": "Split",
          "layouts": {
            "LAYOUT": {"layout": [
              {"matrix":[0,0],"x":0,"y":0,"label":"A"},
              {"matrix":[0,1],"x":2,"y":0,"h":1.25},
              {"matrix":[1,0],"x":4,"y":0,"w":1.5,"r":90,"rx":4,"ry":0}
            ]},
            "LAYOUT_small": {"layout":[{"x":1,"y":3}]}
          }
        }
        """;

    [TestMethod]
    public void ThePhysicalLayoutAloneDoesNotGuessAssignments()
    {
        var names = QmkFile.Variants(KeyboardData);
        Assert.AreEqual(2, names.Count);
        Assert.AreEqual("LAYOUT", names[0]);
        Assert.AreEqual("LAYOUT_small", names[1]);
        var draft = QmkFile.Open(KeyboardData, "LAYOUT", Board.Us);
        Assert.AreEqual(3, draft.Current.Keys.Count);
        Assert.AreEqual("A", draft.Current.Keys[0].Legend);
        Assert.AreEqual("#2", draft.Current.Keys[1].Legend);
        Assert.AreEqual(1.25, draft.Current.Keys[1].Height);
        Assert.AreEqual(3.5, draft.Current.Keys[2].CenterX, 1e-6);
        Assert.AreEqual(0.75, draft.Current.Keys[2].CenterY, 1e-6);
        Assert.IsFalse(draft.Current.HasInputs);
        Assert.ThrowsExactly<ArgumentException>(() => new Library().AddKeyboard(draft.Current));
        Assert.ThrowsExactly<ArgumentException>(() => KeyboardFile.Write(draft.Current));
        Assert.ThrowsExactly<ArgumentException>(() => draft.Copy("Empty"));
        draft.Change(0, draft.Current.Keys[0] with { Key = Key.Q });
        var copy = draft.Copy("Saved");
        Assert.AreEqual(Key.Q, KeyboardFile.Read(KeyboardFile.Write(copy)).Keys[0].Key);
        draft.Undo();
        Assert.IsFalse(draft.Current.HasInputs);
        Assert.AreEqual(1, QmkFile.Open(KeyboardData, "LAYOUT_small", Board.Jis).Current.Keys.Count);
    }

    [TestMethod]
    public void AKeymapReadsOnlyTheBaseLayerWithoutExecutingFunctions()
    {
        const string map = """
            {"keyboard":"example/split","layout":"LAYOUT","layers":[
              ["KC_W","KC_INT4","LT(1, KC_Q)"],["KC_Z","KC_INT5","KC_C"]
            ]}
            """;
        var draft = QmkFile.Open(KeyboardData, "LAYOUT", Board.Jis, map).Current;
        Assert.AreEqual(Key.W, draft.Keys[0].Key);
        Assert.AreEqual(Key.Convert, draft.Keys[1].Key);
        Assert.AreEqual(Key.None, draft.Keys[2].Key);
        Assert.AreEqual("#3", draft.Keys[2].Legend);
        var iso = QmkFile.Open(KeyboardData, "LAYOUT", Board.Iso, map).Current;
        Assert.AreEqual(Key.None, iso.Keys[1].Key);
        Assert.AreEqual("INT4", iso.Keys[1].Legend);
    }

    [TestMethod]
    [DataRow("KC_MINUS", "KC_EQUAL", "KC_RIGHT_BRACKET", Board.Us, Key.Minus, Key.Equal, Key.CloseBracket)]
    [DataRow("KC_MINS", "KC_EQL", "KC_RBRC", Board.Us, Key.Minus, Key.Equal, Key.CloseBracket)]
    [DataRow("KC_SEMICOLON", "KC_COMMA", "KC_SLASH", Board.Us, Key.Semicolon, Key.Comma, Key.Slash)]
    [DataRow("KC_SCLN", "KC_COMM", "KC_SLSH", Board.Us, Key.Semicolon, Key.Comma, Key.Slash)]
    [DataRow("KC_LEFT_BRACKET", "KC_DOT", "KC_BACKSLASH", Board.Us, Key.OpenBracket, Key.Period, Key.Backslash)]
    [DataRow("KC_GRAVE", "KC_QUOT", "KC_NONUS_HASH", Board.Iso, Key.Backquote, Key.Quote, Key.Backslash)]
    [DataRow("KC_NONUS_BACKSLASH", "KC_NUHS", "KC_INT2", Board.Iso, Key.IntlBackslash, Key.Backslash, Key.None)]
    [DataRow("KC_INTERNATIONAL_1", "KC_INTERNATIONAL_3", "KC_INTERNATIONAL_4", Board.Jis, Key.Ro, Key.Yen, Key.Convert)]
    [DataRow("KC_INTERNATIONAL_5", "KC_INT4", "KC_INT5", Board.Jis, Key.NonConvert, Key.Convert, Key.None)]
    [DataRow("KC_0", "KC_Z", "KC_NUBS", Board.Iso, Key.D0, Key.Z, Key.IntlBackslash)]
    [DataRow("KC_INT1", "KC_INT3", "KC_INT5", Board.Jis, Key.Ro, Key.Yen, Key.NonConvert)]
    [DataRow("KC_BSLS", "KC_SPACE", "KC_SPC", Board.Us, Key.Backslash, Key.Space, Key.None)]
    [DataRow("KC_LBRC", "KC_QUOTE", "KC_GRV", Board.Us, Key.OpenBracket, Key.Quote, Key.Backquote)]
    public void KeyCodesRespectTheStandard(string first, string second, string third, Board board, Key a, Key b, Key c)
    {
        var map = JsonSerializer.Serialize(new { layout = "LAYOUT", layers = new[] { new[] { first, second, third } } });
        var keys = QmkFile.Open(KeyboardData, "LAYOUT", board, map).Current.Keys;
        CollectionAssert.AreEqual(new[] { a, b, c }, keys.Select(k => k.Key).ToArray());
    }

    [TestMethod]
    [DataRow("""{"layout":"OTHER","layers":[["KC_A","KC_B","KC_C"]]}""")]
    [DataRow("""{"layout":"LAYOUT","keyboard":"other","layers":[["KC_A","KC_B","KC_C"]]}""")]
    [DataRow("""{"layout":"LAYOUT","layers":[["KC_A"]]}""")]
    [DataRow("""{"layout":"LAYOUT","layers":[["KC_A",null,"KC_C"]]}""")]
    [DataRow("""{"layout":"LAYOUT","layers":[]}""")]
    public void MismatchedKeymapsFailAsAUnit(string input) =>
        Assert.ThrowsExactly<JsonException>(() => QmkFile.Open(KeyboardData, "LAYOUT", Board.Us, input));

    [TestMethod]
    public void InvalidCoordinatesAndDuplicateMatrixPositionsAreRejected()
    {
        foreach (string layout in new[] { "[{}]", "[null]", "[]", """[{"x":2,"y":"3"}]""",
            """[{"x":0,"y":0},{"x":0,"y":0}]""", """[{"x":0,"y":0,"matrix":[0,0]},{"x":1,"y":0,"matrix":[0,0]}]""" })
        {
            string json = "{\"layouts\":{\"L\":{\"layout\":" + layout + "}}}";
            Assert.ThrowsExactly<JsonException>(() => QmkFile.Open(json, "L", Board.Us));
        }
        Assert.ThrowsExactly<JsonException>(() => QmkFile.Variants("""{"layouts":{}}"""));
        Assert.ThrowsExactly<JsonException>(() => QmkFile.Open(KeyboardData, "UNKNOWN", Board.Us));
    }
}
