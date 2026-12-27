using System.Diagnostics;
using System.Xml.Linq;
using KeyLayout.Mutations;

const string Filter = "TestCategory!=InteractiveDesktop";
string root = Directory.GetCurrentDirectory();
MutationPlan.CheckScope(MutationPlan.Sources(root));
string work = Path.Combine(root, "artifacts", "mutations", Guid.NewGuid().ToString("N"));
string tests = Path.Combine(work, "tests", "KeyLayout.Tests");
string[] files = Require(root, "git", "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--",
    ".config/dotnet-tools.json", ".editorconfig", "Directory.Build.props", "global.json",
    "src/KeyLayout.Core", "src/KeyLayout.Windows", "src/KeyLayoutStudio/*.cs", "src/KeyLayoutStudio/*.xaml",
    "tools/KeyLayout.Probe/*.cs", "tools/KeyLayout.Mutations/*.cs", "tests/KeyLayout.Tests")
    .Split('\0', StringSplitOptions.RemoveEmptyEntries);
foreach (string file in files)
{
    if (Path.GetFileName(file) == "InteractiveDesktopTests.cs") continue;
    string copy = Path.Combine(work, file);
    Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
    File.Copy(Path.Combine(root, file), copy);
}
Console.WriteLine($"Isolated sources and results in {work}");
MutationPlan.CheckScope(MutationPlan.Sources(work));
Require(tests, "dotnet", "tool", "restore");
Require(tests, "dotnet", "restore", "--locked-mode", "--disable-parallel");
foreach (var campaign in MutationPlan.Campaigns)
{
    string output = Path.Combine(work, "reports", campaign.Project);
    Console.WriteLine($"Checking {campaign.Project}.");
    string[] options = [
        "tool", "run", "dotnet-stryker", "--", "--skip-version-check", "--break-on-initial-test-failure",
        "--concurrency", "1", "--configuration", "Release", "--project", campaign.Project + ".csproj",
        "--test-case-filter", Filter, "--mutation-level", "Standard", "--output", output,
        "--reporter", "Html", "--reporter", "Markdown", "--threshold-high", "100", "--threshold-low", "100", "--break-at", "100",
        .. campaign.Files.SelectMany(name => new[] { "--mutate", $"**/{name}.cs" })
    ];
    Require(tests, "dotnet", options);
    string html = Directory.GetFiles(output, "mutation-report.html", SearchOption.AllDirectories).Single();
    var report = MutationReport.Read(File.ReadAllText(html), campaign);
    Console.WriteLine($"Stryker detected {report.Detected} changes and left {report.Pending.Count} for individual checks.");
    int detected = 0;
    foreach (var change in report.Pending)
    {
        string source = Path.Combine(work, "src", campaign.Project, change.File);
        if (File.ReadAllText(source) != change.Source) throw new InvalidDataException($"Source mismatch for {source}.");
        try
        {
            File.WriteAllText(source, change.Apply());
            if (CheckReplacement(tests, change)) detected++;
        }
        finally
        {
            File.WriteAllText(source, change.Source);
        }
    }
    Console.WriteLine($"Tests detected {detected} more changes and the build rejected {report.Pending.Count - detected}.");
    Require(tests, "dotnet", "test", "--no-restore", "-c", "Release", "--filter", Filter);
}

static bool CheckReplacement(string directory, Replacement change)
{
    string name = change.File + "-" + change.Id + ".trx";
    var (code, output) = Run(directory, "dotnet", ["test", "--no-restore", "-c", "Release", "--nologo",
        "--filter", Filter, "--logger", $"trx;LogFileName={name}", "--", "RunConfiguration.TestSessionTimeout=60000"]);
    if (code == 0) throw new InvalidDataException($"Tests missed {change.File} change {change.Id}.");
    if (output.Split('\n').Any(line => line.Contains(change.File + "(", StringComparison.Ordinal)
        && (line.Contains(": error CS", StringComparison.Ordinal) || line.Contains(": error CA", StringComparison.Ordinal))))
    {
        return false;
    }
    string log = Path.Combine(directory, "TestResults", name);
    if (File.Exists(log) && MutationReport.HasTestFailure(XElement.Load(log))) return true;
    throw new InvalidOperationException($"Inconclusive run for {change.File} change {change.Id}.\n{output}");
}

static string Require(string directory, string command, params string[] arguments)
{
    var (code, output) = Run(directory, command, arguments);
    return code == 0 ? output : throw new InvalidOperationException($"{command} exited with {code}.\n{output}");
}

static (int Code, string Output) Run(string directory, string command, string[] arguments)
{
    var info = new ProcessStartInfo(command)
    {
        CreateNoWindow = true,
        UseShellExecute = false,
        RedirectStandardOutput = true,
        WorkingDirectory = directory
    };
    info.Environment["DOTNET_PROCESSOR_COUNT"] = "2";
    info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en-US";
    info.Environment["VSLANG"] = "1033";
    info.Environment["EnableDesktopTests"] = "false";
    foreach (string argument in arguments) info.ArgumentList.Add(argument);
    using var process = Process.Start(info) ?? throw new InvalidOperationException(command);
    string output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return (process.ExitCode, output);
}
