namespace KeyLayout.Probe;

internal static class CompositionCheck
{
    internal static bool Accepts(IEnumerable<string> events, string expected, string? committed)
    {
        bool pending = false, end = false, text = false;
        foreach (string value in events)
        {
            if (value == "release failed" || value == "text direct") return false;
            if (value == expected) pending = true;
            if (value == "end")
            {
                if (!pending) return false;
                end = true;
            }
            if (value.StartsWith("text ", StringComparison.Ordinal))
            {
                if (!pending || committed == null) return false;
                text = value == committed;
            }
        }
        return pending && end && (committed == null || text);
    }
}
