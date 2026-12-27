namespace KeyLayout.Mutations;

internal sealed record Campaign(string Project, params string[] Files);

internal static class MutationPlan
{
    internal static readonly Campaign[] Campaigns =
    [
        new("KeyLayout.Core", "InputRoute", "PracticeSession", "TrialSession", "TypingEngine"),
        new("KeyLayout.Windows", "KeySender")
    ];

    private static readonly string[] CatalogAndFileTests =
    [
        "CatalogSearch", "CatalogText", "DiagramLayer", "DvorakFile", "Editor", "Keyboard",
        "KeyboardEditor", "KeyboardFile", "KleFile", "KlfFile", "Layout", "LayoutFile", "Library",
        "LogicalCatalog", "PhysicalKeyboard", "Presets", "QmkFile", "RowLayout", "Symbols"
    ];

    private static readonly string[] ViewTests =
    [
        "App.xaml", "CatalogPicker", "KeyDiagram", "KeyNavigation", "KeyboardCanvas", "LayoutEditor",
        "LayoutFiles", "MainPage.xaml", "MainWindow.xaml", "Practice", "ShapeForm", "Trial", "TrialRequests"
    ];

    internal static void CheckScope(IEnumerable<string> files)
    {
        var known = new HashSet<string>(StringComparer.Ordinal);
        void Register(string folder, IEnumerable<string> names)
        {
            foreach (var name in names)
            {
                if (!known.Add($"{folder}/{name}.cs")) throw new InvalidDataException($"Duplicate entry for {name}.");
            }
        }
        foreach (var campaign in Campaigns) Register("src/" + campaign.Project, campaign.Files);
        Register("src/KeyLayout.Core", CatalogAndFileTests);
        Register("src/KeyLayout.Windows", ["DesktopRemapper", "Foreground", "Native", "TargetApp", "WindowsMessages"]);
        Register("src/KeyLayoutStudio", ViewTests);
        Register("tools/KeyLayout.Probe", ["CompositionCheck", "ImeProbe", "Program"]);
        known.SymmetricExceptWith(files);
        if (known.Count != 0) throw new InvalidDataException($"Review the mutation scope for {string.Join(", ", known)}.");
    }

    internal static IEnumerable<string> Sources(string root)
    {
        return List("src").Concat(List("tools/KeyLayout.Probe"));

        IEnumerable<string> List(string folder)
        {
            string path = Path.Combine(root, folder);
            foreach (var file in Directory.EnumerateFiles(path, "*.cs"))
            {
                yield return folder + "/" + Path.GetFileName(file);
            }
            foreach (var directory in Directory.EnumerateDirectories(path))
            {
                var name = Path.GetFileName(directory);
                if (name is "bin" or "obj" or "AppPackages" or "BundleArtifacts") continue;
                if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint)) continue;
                foreach (var file in List(folder + "/" + name)) yield return file;
            }
        }
    }
}
