using System.Text.Json;
using System.Xml.Linq;

namespace KeyLayout.Mutations;

internal sealed record Replacement(string Id, string File, string Source, int Start, int End, string Text)
{
    internal string Apply() => string.Concat(Source.AsSpan(0, Start), Text, Source.AsSpan(End));
}

internal sealed record MutationReport(int Detected, IReadOnlyList<Replacement> Pending)
{
    internal static MutationReport Read(string html, Campaign campaign)
    {
        const string marker = "app.report = ";
        string? line = html.Split('\n', StringSplitOptions.TrimEntries)
            .SingleOrDefault(row => row.StartsWith(marker, StringComparison.Ordinal));
        if (line == null || !line.EndsWith(';')) throw new InvalidDataException("Missing Stryker report.");
        using var report = JsonDocument.Parse(line.AsMemory()[marker.Length..^1]);
        var files = report.RootElement.GetProperty("files").EnumerateObject()
            .ToDictionary(f => Path.GetFileName(f.Name), f => f.Value, StringComparer.Ordinal);
        int detected = 0;
        var pending = new List<Replacement>();
        foreach (var name in campaign.Files)
        {
            string file = name + ".cs";
            var entry = files[file];
            var source = entry.GetProperty("source").GetString()!;
            int before = detected;
            foreach (var change in entry.GetProperty("mutants").EnumerateArray())
            {
                var status = change.GetProperty("status").GetString();
                if (status == "Killed")
                {
                    detected++;
                    continue;
                }
                var id = change.GetProperty("id").GetString()!;
                if (status is not ("Ignored" or "CompileError"))
                {
                    throw new InvalidDataException($"{file} change {id} has status {status}.");
                }
                var span = change.GetProperty("location");
                int start = Offset(source, span.GetProperty("start"));
                int end = Offset(source, span.GetProperty("end"));
                if (start > end || string.IsNullOrEmpty(id) || !id.All(char.IsAsciiDigit))
                {
                    throw new InvalidDataException("Invalid replacement.");
                }
                pending.Add(new(id, file, source, start, end, change.GetProperty("replacement").GetString()!));
            }
            if (before == detected) throw new InvalidDataException($"No detected changes for {file}.");
        }
        return new(detected, pending);
    }

    internal static bool HasTestFailure(XElement run)
    {
        var ns = run.Name.Namespace;
        var summary = run.Element(ns + "ResultSummary");
        var counters = summary?.Element(ns + "Counters");
        if ((string?)summary?.Attribute("outcome") != "Failed" || counters == null) return false;
        var results = run.Element(ns + "Results")?.Elements(ns + "UnitTestResult").ToArray() ?? [];
        int failures = results.Count(test => (string?)test.Attribute("outcome") == "Failed");
        return failures > 0 && (int?)counters.Attribute("failed") == failures
            && (int?)counters.Attribute("total") == results.Length && (int?)counters.Attribute("executed") == results.Length
            && results.All(test => (string?)test.Attribute("outcome") is "Passed" or "Failed");
    }

    private static int Offset(string source, JsonElement position)
    {
        int line = position.GetProperty("line").GetInt32();
        int column = position.GetProperty("column").GetInt32();
        if (line < 1 || column < 1) throw new InvalidDataException("Invalid source position.");
        int start = 0;
        for (int i = 1; i < line; i++)
        {
            start = source.IndexOf('\n', start) + 1;
            if (start == 0) throw new InvalidDataException("Invalid source position.");
        }
        int end = source.IndexOf('\n', start);
        if (end == -1) end = source.Length;
        if (end > start && source[end - 1] == '\r') end--;
        if (column - 1 > end - start) throw new InvalidDataException("Invalid source column.");
        return start + column - 1;
    }
}
