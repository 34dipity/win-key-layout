using System.Xml.Linq;

namespace KeyLayout.Tests;

[TestClass]
public sealed class DiagramTests
{
    [TestMethod]
    public void EveryMappingAppearsOnAnInspectableLayer()
    {
        foreach (var layout in Presets.All)
        {
            var layers = DiagramLayer.Available(layout);
            var assigned = new HashSet<Gesture>();
            foreach (var layer in layers)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(layer.Title(Board.Jis)));
                foreach (var key in Enum.GetValues<Key>().Where(key => key != Key.None))
                {
                    if (layer.Binding(key) is not Gesture g || !layout.Bindings.TryGetValue(g, out var text)) continue;
                    Assert.AreEqual(text, layer.Output(layout, key), layout.Name);
                    assigned.Add(g);
                }
            }
            Assert.AreEqual(layout.Bindings.Count, assigned.Count, layout.Name);
        }
    }

    [TestMethod]
    public void LayersExposeTheNextStepAndShiftFallback()
    {
        var azik = CatalogSearch.Filter(LogicalCatalog.All, "AZIK").First().Layout;
        Assert.AreEqual("→", DiagramLayer.Base.Output(azik, Key.K));
        Assert.AreEqual("→", new DiagramLayer(GestureKind.Sequence, Key.K).Output(azik, Key.Y));
        Assert.AreEqual("きゃ", new DiagramLayer(GestureKind.Sequence, Key.K, Key.Y).Output(azik, Key.A));
        Assert.IsTrue(DiagramLayer.Base.IsPrefix(azik, Key.K));
        Assert.IsTrue(new DiagramLayer(GestureKind.Sequence, Key.K).IsPrefix(azik, Key.Y));
        Assert.IsFalse(new DiagramLayer(GestureKind.Sequence, Key.K, Key.Y).IsPrefix(azik, Key.A));
        Assert.AreEqual("~", Keyboard.Shift("`"));
        Assert.AreEqual("Q", DiagramLayer.Shift.Output(Presets.Qwerty, Key.Q));
        Assert.AreEqual("ほ", new DiagramLayer(GestureKind.Standard, Key.K).Output(Presets.Practice, Key.A));
    }

    [TestMethod]
    [DataRow("Minimak 4", 4)]
    [DataRow("Minimak 8", 8)]
    [DataRow("Minimak 12", 12)]
    public void ComparisonShowsOnlyDifferencesOnTheSelectedKeyboard(string name, int count)
    {
        var source = RowLayout.Read("Letters", "qwertyuiop\nasdfghjkl;\nzxcvbnm,./");
        var target = CatalogSearch.Filter(LogicalCatalog.All, name).First().Layout;
        var changes = DiagramLayer.Base.Changes(PhysicalCatalog.Default, source, target);
        Assert.AreEqual(count, changes.Count);
        Assert.IsTrue(changes.All(delta => delta.Before != null && delta.After != null));
        Assert.AreEqual(count, DiagramLayer.Shift.Changes(PhysicalCatalog.Default, source, target).Count);
        var onlyQ = new PhysicalKeyboard("One", Board.Us, [new(Key.Q, null, 0, 0)]);
        Assert.IsEmpty(DiagramLayer.Base.Changes(onlyQ, source, target));
        Assert.IsEmpty(DiagramLayer.Base.Changes(PhysicalCatalog.Default, target, target));
    }

    [TestMethod]
    public void ASequencePrefixDiffersFromAnArrowCharacter()
    {
        var plain = new Layout("Literal", Script.Text, 60, new Dictionary<Gesture, string> { [new(Key.D)] = "→" });
        var sequence = CatalogSearch.Filter(LogicalCatalog.All, "月2-263").First().Layout;
        var change = DiagramLayer.Base.Changes(PhysicalCatalog.Default, plain, sequence).Single(delta => delta.Key == Key.D);
        Assert.IsTrue(change.IsPrefix);
        Assert.IsFalse(change.WasPrefix);
        Assert.AreEqual(change.Before, change.After);
    }

    [TestMethod]
    public void LargeCatalogsHaveSearchPreviewAndExplicitSelection()
    {
        var view = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Views", "MainPage.xaml"));
        var controls = view.Descendants().Where(e => e.Attribute("AutomationProperties.AutomationId") != null)
            .ToDictionary(e => (string)e.Attribute("AutomationProperties.AutomationId")!, e => e.Name.LocalName);
        foreach (string id in new[] { "Layouts", "Boards", "UseSelection", "DismissCatalog", "Favorite", "NewRows", "ExportKeyboard" })
        {
            Assert.AreEqual("Button", controls[id]);
        }
        foreach (string id in new[] { "EditShape", "ApplyPosition", "AddPosition", "RemovePosition", "UndoPosition" })
        {
            Assert.AreEqual("Button", controls[id]);
        }
        foreach (string id in new[] { "ShapeX", "ShapeY", "ShapeWidth", "ShapeHeight", "ShapeRotation" })
        {
            Assert.AreEqual("NumberBox", controls[id]);
        }
        Assert.AreEqual("ToggleButton", controls["ShowChanges"]);
        Assert.AreEqual("TextBox", controls["CatalogSearch"]);
        Assert.AreEqual("ListView", controls["CatalogList"]);
        Assert.AreEqual("ComboBox", controls["CatalogFilter"]);
        Assert.AreEqual("ComboBox", controls["LayerChoice"]);
        Assert.AreEqual("Canvas", controls["KeyDiagram"]);
        Assert.AreEqual("Canvas", controls["CatalogPreview"]);
    }
}
