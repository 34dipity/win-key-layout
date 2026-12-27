using System.Xml.Linq;

namespace KeyLayout.Tests;

[TestClass]
public sealed class InterfaceTests
{
    [TestMethod]
    public void WindowsMarkupProvidesNamesLabelsAndThemeAwareColors()
    {
        var files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Views"), "*.xaml");
        Assert.IsTrue(files.Length >= 3);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            foreach (var element in XDocument.Load(file).Descendants())
            {
                Assert.IsTrue(Suitable(element), $"{file} {element.Name} {element.Attribute("AutomationProperties.AutomationId")}");
                if ((string?)element.Attribute("AutomationProperties.AutomationId") is string id)
                {
                    Assert.IsTrue(ids.Add(id), $"Duplicate automation ID {id}.");
                }
            }
        }
        foreach (string expected in new[] { "PracticePad", "Threshold", "Lookup", "SetBinding", "BeginTrial", "Stop",
            "CatalogSearch", "CatalogFilter", "CatalogList", "CatalogPreview", "ShowChanges", "PreviewLayer" })
        {
            Assert.Contains(expected, ids);
        }
    }

    [TestMethod]
    [DataRow("Light", "#000000", "#FFFFFF")]
    [DataRow("Dark", "#FFFFFF", "#000000")]
    public void SelectionAndNoticeBrushesFollowThePageTheme(string theme, string ink, string paper)
    {
        var resources = PageTheme(theme);
        foreach (string state in new[] { "", "PointerOver", "Pressed" })
        {
            Check($"ToggleButtonBackgroundChecked{state}", ink);
            Check($"ToggleButtonForegroundChecked{state}", paper);
            Check($"ToggleButtonBorderBrushChecked{state}", ink);
            Check($"ListViewItemSelectionIndicator{state}Brush", ink);
            Check($"ListViewItemBackgroundSelected{state}", paper);
            Check($"ListViewItemForegroundSelected{state}", ink);
        }
        foreach (string severity in new[] { "Error", "Informational" })
        {
            Check($"InfoBar{severity}SeverityBackgroundBrush", paper);
            Check($"InfoBar{severity}SeverityIconBackground", ink);
            Check($"InfoBar{severity}SeverityIconForeground", paper);
        }

        void Check(string key, string expected)
        {
            Assert.IsTrue(resources.TryGetValue(key, out var color), $"Missing {theme} brush {key}.");
            Assert.AreEqual(expected, color, $"{theme} brush {key}.");
        }
    }

    [TestMethod]
    public void PageKeepsThePlatformSelectionColorsInContrastThemes() =>
        Assert.IsEmpty(PageTheme("HighContrast"));

    private static Dictionary<string, string> PageTheme(string theme)
    {
        var page = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Views", "MainPage.xaml"));
        XName key = XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml");
        return page.Descendants().Single(node => (string?)node.Attribute(key) == theme)
            .Elements().ToDictionary(node => (string)node.Attribute(key)!, node => (string)node.Attribute("Color")!);
    }

    [TestMethod]
    [DataRow("<Button AutomationProperties.AutomationId='Submit' />")]
    [DataRow("<TextBox AutomationProperties.Name='Search' />")]
    [DataRow("<ToggleButton AutomationProperties.Name='Compare' />")]
    [DataRow("<ListView AutomationProperties.Name='Layouts' />")]
    [DataRow("<ListView AutomationProperties.AutomationId='CatalogList' />")]
    [DataRow("<TextBlock Text='Status' />")]
    [DataRow("<SolidColorBrush Color='#7F7F7F' />")]
    [DataRow("<LinearGradientBrush />")]
    [DataRow("<Setter Property='Foreground' Value='Blue' />")]
    [DataRow("<Border Opacity='0.7' />")]
    public void RejectsInaccessibleOrUnstyledMarkup(string sample) =>
        Assert.IsFalse(Suitable(XElement.Parse(sample)));

    private static bool Suitable(XElement element)
    {
        string type = element.Name.LocalName;
        if (type is "Button" or "ComboBox" or "NumberBox" or "ListView" or "ToggleButton" or "TextBox" or "SelectorBar" or "SelectorBarItem")
        {
            if (string.IsNullOrWhiteSpace((string?)element.Attribute("AutomationProperties.Name"))
                || string.IsNullOrWhiteSpace((string?)element.Attribute("AutomationProperties.AutomationId"))) return false;
        }
        if (type == "TextBlock" && (string?)element.Attribute("TextWrapping") != "Wrap") return false;
        if (type is "LinearGradientBrush" or "RadialGradientBrush" or "AcrylicBrush" or "ThemeShadow") return false;

        foreach (var attr in element.Attributes())
        {
            string? property = type == "Setter" && attr.Name.LocalName == "Value"
                ? (string?)element.Attribute("Property") : attr.Name.LocalName;
            if (property is "Opacity" or "Shadow") return false;
            if (property is "Foreground" or "Background" or "BorderBrush" or "Color" or "Fill" or "Stroke")
            {
                if (attr.Value is not ("#000000" or "#FFFFFF" or "{ThemeResource Paper}" or "{ThemeResource Ink}"
                    or "{ThemeResource SystemColorWindowTextColor}" or "{ThemeResource SystemColorWindowColor}")) return false;
            }
        }
        return true;
    }
}
