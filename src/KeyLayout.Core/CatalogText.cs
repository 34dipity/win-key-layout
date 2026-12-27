using System.Globalization;
using System.Text;

namespace KeyLayout.Core;

public static class CatalogText
{
    internal static bool ValidLabel(string? value, int limit)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > limit) return false;
        foreach (var rune in value.EnumerateRunes())
        {
            if (rune == Rune.ReplacementChar || Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control
                or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator) return false;
        }
        return true;
    }

    public static string Shorten(string text, int limit)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        if (text.Length <= limit) return text;
        int length = 0;
        while (length < limit)
        {
            int next = length + StringInfo.GetNextTextElementLength(text, length);
            if (next > limit) break;
            length = next;
        }
        return text[..length].TrimEnd();
    }
}
