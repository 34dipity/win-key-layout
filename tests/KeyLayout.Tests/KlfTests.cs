namespace KeyLayout.Tests;

[TestClass]
public sealed class KlfTests
{
    private const string Plain = """
        # Sample
        rowstag
        ~ q w e r t   y u i o p \
        ~ a s d f g   h j k l ; '
        ~ z x c v b   n m , . / ~

              ~ ~ ~   _ ~ ~
        """;

    [TestMethod]
    [DataRow("rowstag")]
    [DataRow("anglemod")]
    [DataRow("colstag")]
    [DataRow("ortho")]
    public void MainRowsAreIndependentOfTheKeyboardType(string type)
    {
        var layout = KlfFile.Read("Letters", Plain.Replace("rowstag", type, StringComparison.Ordinal));
        Assert.AreEqual(Script.Latin, layout.Script);
        Assert.AreEqual("q", layout.Output(new(Key.Q)));
        Assert.AreEqual("<", layout.Output(Gesture.Shift(Key.Comma)));
        Assert.AreEqual(@"\", layout.Output(new(Key.Backslash)));
        Assert.AreEqual("'", layout.Output(new(Key.Quote)));
        Assert.IsNull(layout.Output(new(Key.Space)));
        Assert.HasCount(32, layout.Bindings);
    }

    [TestMethod]
    public void MultibyteCommentsCountTowardTheImportLimit()
    {
        string text = "#" + new string('あ', LayoutFile.MaxBytes / 3) + "\n" + Plain;
        Assert.IsTrue(text.Length < LayoutFile.MaxBytes);
        Assert.Throws<ArgumentException>(() => KlfFile.Read("Layout", text));
    }

    [TestMethod]
    public void AnIsolatedOuterThumbUsesTheFirstFreePosition()
    {
        var input = Plain.Replace("~ ~ ~   _ ~ ~", "~ ~ ~   _ ~ 1", StringComparison.Ordinal);
        var layout = KlfFile.Read("Thumb", input);
        Assert.AreEqual("1", layout.Output(new(Key.Equal)));
        Assert.IsNull(layout.Output(new(Key.D0)));
    }

    [TestMethod]
    public void ThumbAndOuterAssignmentsAgreeWithTheCatalog()
    {
        const string input = """
            colstag
            ~ b l m p w   \ u o y - `
            ~ n r t d f   = e a i h ,
            q x z v c g   ~ / ; . k j
                  ~ ~ s   _ ' ~
            """;
        var preset = Presets.All.Single(layout => layout.Name == "Northwest");
        var imported = KlfFile.Read("Northwest", input);
        Assert.AreEqual(LayoutFile.Write(preset), LayoutFile.Write(imported));
    }

    [TestMethod]
    public void ARegularSpacePositionProducesText()
    {
        var layout = KlfFile.Read("Space", Plain.Replace("_ ~ ~", "~ ~ ~", StringComparison.Ordinal)
            .Replace("m ,", "m _", StringComparison.Ordinal));
        Assert.AreEqual(" ", layout.Output(new(Key.Comma)));
        var dusk = Presets.All.Single(entry => entry.Name == "Dusk");
        Assert.AreEqual(" ", dusk.Output(new(Key.Comma)));
    }

    [TestMethod]
    public void EscapedCharactersAndAllThumbPositionsStayDistinct()
    {
        var input = Plain.Replace("~ ~ ~   _ ~ ~", "~~ ## __ 1 2 3", StringComparison.Ordinal);
        var layout = KlfFile.Read("Symbols", input);
        Assert.AreEqual(Script.Text, layout.Script);
        Assert.AreEqual("~", layout.Output(new(Key.D9)));
        Assert.AreEqual("#", layout.Output(new(Key.Minus)));
        Assert.AreEqual("_", layout.Output(new(Key.NonConvert)));
        Assert.AreEqual("1", layout.Output(new(Key.Convert)));
        Assert.AreEqual("2", layout.Output(new(Key.Equal)));
        Assert.AreEqual("3", layout.Output(new(Key.D0)));
        Assert.HasCount(38, layout.Bindings);
    }

    [TestMethod]
    [DataRow("rowstag", "unspecified")]
    [DataRow("q w", "w")]
    [DataRow("q w", "q q")]
    [DataRow("q w", "{ENTER} w")]
    [DataRow("_ ~ ~", "_ _ ~")]
    [DataRow("_ ~ ~", "_ ~")]
    [DataRow("_ ~ ~", "_ ~ ~\nextra")]
    public void InvalidStructureOrDuplicateOutputFailsBeforeUse(string find, string replace)
    {
        string input = Plain.Replace(find, replace, StringComparison.Ordinal);
        Assert.ThrowsExactly<ArgumentException>(() => KlfFile.Read("Invalid", input));
    }
}
