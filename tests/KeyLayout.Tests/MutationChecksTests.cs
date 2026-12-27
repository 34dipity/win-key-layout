using System.Text.Json;
using System.Xml.Linq;
using KeyLayout.Mutations;

namespace KeyLayout.Tests;

[TestClass]
public sealed class MutationChecksTests
{
    [TestMethod]
    public void EverySourceHasACampaignOrAnAlternativeCheck()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")))
        {
            directory = directory.Parent;
        }
        Assert.IsNotNull(directory);
        var files = MutationPlan.Sources(directory.FullName).ToArray();
        MutationPlan.CheckScope(files);
        Assert.ThrowsExactly<InvalidDataException>(() => MutationPlan.CheckScope(files.Append("src/Unclassified.cs")));
        Assert.ThrowsExactly<InvalidDataException>(() => MutationPlan.CheckScope(files.Skip(1)));
    }

    [TestMethod]
    [DataRow("Timeout")]
    [DataRow("Survived")]
    [DataRow("NoCoverage")]
    [DataRow("RuntimeError")]
    [DataRow("Unknown")]
    public void InconclusiveAndUndetectedChangesFailTheCampaign(string status)
    {
        Assert.ThrowsExactly<InvalidDataException>(() => Read(status));
    }

    [TestMethod]
    [DataRow("CompileError")]
    [DataRow("Ignored")]
    public void EachExcludedChangeGetsItsOwnLiteralReplacement(string status)
    {
        var report = Read(status);
        Assert.AreEqual(1, report.Detected);
        var change = report.Pending.Single();
        Assert.AreEqual("Code.cs", change.File);
        Assert.AreEqual("a\r\nXYZ\napp.report = marker", change.Apply());
    }

    [TestMethod]
    public void AReportWithNoChangesOrNoResultCannotPass()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => MutationReport.Read("", new("Test", "Code")));
        Assert.ThrowsExactly<InvalidDataException>(() => Read("Ignored", includeDetection: false));
    }

    [TestMethod]
    [DataRow(0, 1, 2)]
    [DataRow(2, 0, 2)]
    [DataRow(2, 3, 2)]
    [DataRow(2, 1, 4)]
    [DataRow(4, 1, 2)]
    public void InvalidSourceRangesCannotChangeOtherLines(int line, int start, int end)
    {
        Assert.ThrowsExactly<InvalidDataException>(() => Read("Ignored", line: line, start: start, end: end));
    }

    [TestMethod]
    [DataRow("Failed", "Failed", 2, 2, 1, true)]
    [DataRow("Aborted", "Failed", 2, 2, 1, false)]
    [DataRow("Failed", "Timeout", 2, 2, 1, false)]
    [DataRow("Failed", "NotExecuted", 2, 2, 1, false)]
    [DataRow("Failed", "Passed", 2, 2, 0, false)]
    [DataRow("Failed", "Failed", 3, 2, 1, false)]
    [DataRow("Failed", "Failed", 2, 1, 1, false)]
    [DataRow("Failed", "Failed", 2, 2, 2, false)]
    public void OnlyACompletedRunCanDetectAReplacement(string outcome, string result, int total, int executed, int failed, bool detected)
    {
        var xml = XElement.Parse($"""
            <TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
              <Results>
                <UnitTestResult outcome="Passed" />
                <UnitTestResult outcome="{result}" />
              </Results>
              <ResultSummary outcome="{outcome}">
                <Counters total="{total}" executed="{executed}" failed="{failed}" />
              </ResultSummary>
            </TestRun>
            """);
        Assert.AreEqual(detected, MutationReport.HasTestFailure(xml));
    }

    private static MutationReport Read(string status, bool includeDetection = true, int line = 2, int start = 1, int end = 3)
    {
        var first = new
        {
            id = "1",
            status,
            location = new { start = new { line, column = start }, end = new { line, column = end } },
            replacement = "XYZ"
        };
        var changes = new List<object> { first };
        if (includeDetection) changes.Add(new { id = "2", status = "Killed" });
        var files = new Dictionary<string, object> { ["Code.cs"] = new { source = "a\r\nbc\napp.report = marker", mutants = changes } };
        return MutationReport.Read("<script>\n    app.report = " + JsonSerializer.Serialize(new { files }) + ";\r\n</script>", new("Test", "Code"));
    }
}
