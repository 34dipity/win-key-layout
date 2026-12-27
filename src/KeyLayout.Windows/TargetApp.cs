using System.ComponentModel;
using System.Diagnostics;

namespace KeyLayout.Windows;

public sealed record TargetApp(string Path)
{
    public string Name => System.IO.Path.GetFileName(Path);
    public override string ToString() => Name;

    public static IReadOnlyList<TargetApp> Running()
    {
        var apps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id != Environment.ProcessId && process.MainWindowHandle != 0
                        && process.MainModule?.FileName is { } name && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        apps.Add(name);
                    }
                }
                catch (Exception error) when (error is Win32Exception or InvalidOperationException or NotSupportedException)
                {
                    continue;
                }
            }
        }
        return apps.Select(path => new TargetApp(path)).OrderBy(app => app.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal static bool Matches(uint id, string target)
    {
        try
        {
            using var app = Process.GetProcessById((int)id);
            return string.Equals(app.MainModule?.FileName, target, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception error) when (error is Win32Exception or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }
}
