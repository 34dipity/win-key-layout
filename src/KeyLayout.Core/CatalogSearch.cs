using System.Net;
using System.Text;

namespace KeyLayout.Core;

public interface ICatalogItem
{
    string Name { get; }
    string Category { get; }
    string Keywords { get; }
}

public static class CatalogSearch
{
    public static IEnumerable<T> Filter<T>(IEnumerable<T> entries, string query) where T : ICatalogItem
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(query);
        if (string.IsNullOrWhiteSpace(query)) return entries;
        string[] words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Normalize).ToArray();
        string full = string.Concat(words);
        if (full.Length == 0) return entries.Where(item => item.Name.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase));
        return entries.Where(item => words.All(word => item.Keywords.Contains(word, StringComparison.Ordinal)))
            .OrderBy(item =>
            {
                var title = Normalize(item.Name);
                if (title == full) return 0;
                if (title.StartsWith(full, StringComparison.Ordinal)) return 1;
                return title.Contains(full, StringComparison.Ordinal) ? 2 : 3;
            });
    }

    internal static string Normalize(string text)
    {
        if (text.Any(char.IsSurrogate)) text = string.Concat(text.EnumerateRunes());
        var result = new StringBuilder(text.Length);
        foreach (char c in text.Normalize(NormalizationForm.FormKD))
        {
            if (char.IsLetterOrDigit(c)) result.Append(char.ToLowerInvariant(c));
            else if (c is '\u3099' or '\u309a') result.Append(c);
            else if (char.IsSurrogate(c)) result.Append(c);
        }
        return result.ToString()
            .Replace("colunm", "column", StringComparison.Ordinal)
            .Replace("ロウスタッガード".Normalize(NormalizationForm.FormKD), "ロースタッガード".Normalize(NormalizationForm.FormKD), StringComparison.Ordinal);
    }
}

internal static class CatalogData
{
    internal static IEnumerable<string[]> Read(string name, int fields)
    {
        using var input = typeof(CatalogData).Assembly.GetManifestResourceStream($"Catalog.{name}.tsv")
            ?? throw new InvalidDataException(name);
        using var reader = new StreamReader(input);
        int line = 0;
        while (reader.ReadLine() is { } text)
        {
            line++;
            if (text.Contains("&#x", StringComparison.Ordinal)) text = WebUtility.HtmlDecode(text);
            var columns = text.Split('\t');
            if (columns.Length != fields) throw new InvalidDataException($"{name}, line {line}.");
            yield return columns;
        }
    }
}
