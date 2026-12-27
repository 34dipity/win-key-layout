using System.Text.Json;

namespace KeyLayout.Tests;

[TestClass]
public sealed class CatalogTests
{
    [TestMethod]
    public void CatalogHasUniqueNamesAndDistinctDefinitions()
    {
        Assert.IsTrue(LogicalCatalog.All.Count >= 1003);
        Assert.IsTrue(LogicalCatalog.All.Count(e => e.Source == "CLDR") >= 300);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in LogicalCatalog.All)
        {
            Assert.IsTrue(names.Add(item.Name), item.Name);
            Assert.IsFalse(string.IsNullOrWhiteSpace(item.Source), item.Name);
            Assert.IsFalse(string.IsNullOrWhiteSpace(item.Reference), item.Name);
            var signature = LayoutFile.Write(item.Layout.Rename("Same"));
            Assert.IsTrue(signatures.Add(signature), item.Name);
        }
    }

    [TestMethod]
    [DataRow("Programmer Dvorak", ";,.pyfgcrl")]
    [DataRow("Carpalx", "qgmlwyfub;")]
    [DataRow("Asset", "qwjfgypul;")]
    [DataRow("Minimak 4", "qwdrkyuiop")]
    [DataRow("Minimak 8", "qwdrkyuilp")]
    [DataRow("Minimak 12", "qwdfkyuil;")]
    [DataRow("QWPR", "qwprfyukl;")]
    [DataRow("Colemak", "qwfpgjluy;")]
    [DataRow("Colemak-DH", "qwfpbjluy;")]
    [DataRow("Workman", "qdrwbjfup;")]
    [DataRow("Graphite", "bldwz'fouj")]
    [DataRow("Canary", "wlypkzxou;")]
    [DataRow("Gallium v2", "bldcvjyou,")]
    [DataRow("BÉPO", "bépo*jvdlm")]
    [DataRow("AZERTY · French", "azertyuiop")]
    [DataRow("QWERTZ · German", "qwertzuiop")]
    [DataRow("Russian", "\u0439\u0446\u0443\u043A\u0435\u043D\u0433\u0448\u0449\u0437")]
    [DataRow("Arabic (101)", "\u0636\u0635\u062B\u0642\u0641\u063A\u0639\u0647\u062E\u062D")]
    [DataRow("Hebrew", "/'\u05E7\u05E8\u05D0\u05D8\u05D5\u05DF\u05DD\u05E4")]
    [DataRow("Thai Kedmanee", "\u0E46\u0E44\u0E33\u0E1E\u0E30\u0E31\u0E35\u0E23\u0E19\u0E22")]
    public void CharacterPositionsMatchPublishedRows(string name, string row)
    {
        var layout = LogicalCatalog.All.Single(item => item.Name == name).Layout;
        Assert.AreEqual(row, string.Concat(Keyboard.Rows[1].Take(10).Select(key => layout.Bindings[new(key)])));
    }

    [TestMethod]
    public void ProgrammerDvorakHasShiftedNumbersAboveProgrammingSymbols()
    {
        var layout = CatalogSearch.Filter(LogicalCatalog.All, "Programmer Dvorak").First().Layout;
        Assert.AreEqual("&[{}(=*)+]!#",
            string.Concat(Keyboard.Rows[0].Take(12).Select(k => layout.Bindings[new(k)])));
        Assert.AreEqual("%7531902468`",
            string.Concat(Keyboard.Rows[0].Take(12).Select(k => layout.Bindings[Gesture.Shift(k)])));
    }

    [TestMethod]
    public void SearchMatchesNamesAliasesAndPositionsWithoutBreakingWordOrder()
    {
        var all = LogicalCatalog.All;
        Assert.AreEqual("Colemak-DH", CatalogSearch.Filter(all, "ｃｏｌｅｍａｋ ｄｈ").First().Name);
        Assert.IsTrue(CatalogSearch.Filter(all, "qwfpg").Any(x => x.Name == "Colemak"));
        Assert.IsTrue(CatalogSearch.Filter(all, "フランス語").Any(x => x.Name == "AZERTY · French"));
        Assert.IsTrue(CatalogSearch.Filter(all, "bepo").Any(x => x.Name == "BÉPO"));
        Assert.IsTrue(CatalogSearch.Filter(all, "しんげた").Any(x => x.Layout == Presets.Practice));
        Assert.IsTrue(CatalogSearch.Filter(all, "\u043A\u0442\u043D\u04321").Any(x => x.Name == "Ktnv1"));
        Assert.IsEmpty(CatalogSearch.Filter(all, "UnknownLayoutNoMatches"));
        Assert.AreEqual(all.Count, CatalogSearch.Filter(all, "").Count());
    }

    [TestMethod]
    public void CoverageIncludesEveryLayerAcrossAllCombinations()
    {
        foreach (var keyboard in PhysicalCatalog.All)
        {
            Assert.IsTrue(Presets.All.Any(keyboard.Covers), keyboard.Name);
            var positions = keyboard.Keys.Select(cap => cap.Key).ToHashSet();
            foreach (var layout in Presets.All)
            {
                bool fits = layout.Bindings.Keys.All(g => positions.Contains(g.First)
                    && (g.Second == Key.None || positions.Contains(g.Second))
                    && (g.Third == Key.None || positions.Contains(g.Third)));
                Assert.AreEqual(fits, keyboard.Covers(layout), $"{keyboard.Name} / {layout.Name}");
            }
        }
    }

    [TestMethod]
    public void SavedCopiesFromBeforeTheExpansionKeepTheirNames()
    {
        var existing = new Library().Add(Presets.Dvorak.Rename("Personal"));
        string legacy = existing.Serialize().Replace("Personal", "Colemak", StringComparison.Ordinal);
        var saved = Library.Parse(legacy).Saved.Single();
        Assert.AreEqual("Colemak", saved.Name);
        Assert.AreEqual("'", saved.Bindings[new(Key.Q)]);
        Assert.Throws<JsonException>(() => Library.Parse(existing.Serialize().Replace("Personal", "NICOLA", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void FrenchNumbersAreOnTheShiftLayer()
    {
        var french = LogicalCatalog.All.Single(e => e.Name == "AZERTY · French").Layout;
        var engine = new TypingEngine(french);
        Assert.AreEqual("é", engine.Down(Key.D2, 0).Text);
        engine.Up(Key.D2, 10);
        Assert.AreEqual("2", engine.Down(Key.D2, 30, Modifiers.Shift).Text);
    }

    [TestMethod]
    public void PunctuationSearchUsesLiteralNamesAndPreservesDisplayLabels()
    {
        var plain = new LayoutEntry(Presets.Qwerty, "Latin", "Local", "", "");
        var named = new LayoutEntry(Presets.Qwerty.Rename("Q-W"), "Latin", "Local", "", "");
        var found = CatalogSearch.Filter([plain, named], " - ").Single();
        Assert.AreSame(named, found);
        Assert.AreEqual("Q-W", found.ToString());
        Assert.AreEqual("Q-W", found.Layout.ToString());
        Assert.AreEqual(PhysicalCatalog.Default.Name, PhysicalCatalog.Default.ToString());
    }
}
