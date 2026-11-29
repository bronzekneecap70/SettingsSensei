using System.Text.Json;
using System.Text.RegularExpressions;

namespace SettingsSensei.Core.Games;

/// <summary>One auto-fill suggestion: the game name, its release year and its publisher (when known).</summary>
public sealed record GameSuggestion(string Name, int? Year, string? Publisher, string? SenseiId)
{
    /// <summary>One of Sensei's own games (runs offline).</summary>
    public bool InSensei => SenseiId is not null;

    public string Title => Year is { } y ? $"{Name} ({y})" : Name;
}

/// <summary>
/// PCGamingWiki auto-fill: the wiki's title search, then the infobox at the top of each page for the release year and publisher.
/// Only the typed text is sent.
/// </summary>
public static partial class PcgwSearch
{
    public const string Api = PcgwInfo.Site + "/w/api.php";

    public static string TitlesUrl(string text, int limit = 8) =>
        $"{Api}?action=opensearch&format=json&namespace=0&limit={limit}&search={Uri.EscapeDataString(text)}";

    /// <summary>The top of one wiki page (section 0, with the game infobox). PCGamingWiki does not allow Cargo queries.</summary>
    public static string InfoboxUrl(string title) =>
        $"{Api}?action=query&format=json&prop=revisions&rvprop=content&rvslots=main&rvsection=0&redirects=1&titles={Uri.EscapeDataString(title)}";

    /// <summary>The titles from an opensearch answer: [query, [titles], [descriptions], [urls]].</summary>
    public static IReadOnlyList<string> ParseTitles(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() < 2 || root[1].ValueKind != JsonValueKind.Array)
                return Array.Empty<string>();
            return root[1].EnumerateArray().Select(e => e.GetString()).Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t!).ToList();
        }
        catch (JsonException) { return Array.Empty<string>(); }
    }

    /// <summary>Year and publisher from a page answer of <see cref="InfoboxUrl"/>.</summary>
    public static (int? Year, string? Publisher) ParseInfobox(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("query", out var q) || !q.TryGetProperty("pages", out var pages))
                return (null, null);
            foreach (var page in pages.EnumerateObject())
            {
                if (!page.Value.TryGetProperty("revisions", out var revs) || revs.GetArrayLength() == 0) continue;
                var rev = revs[0];
                var text = rev.TryGetProperty("slots", out var slots) && slots.TryGetProperty("main", out var main)
                           && main.TryGetProperty("*", out var t1) ? t1.GetString()
                    : rev.TryGetProperty("*", out var t2) ? t2.GetString() : null;
                if (text is not null) return FromWikitext(text);
            }
        }
        catch (JsonException) { }
        return (null, null);
    }

    /// <summary>
    /// Reads the infobox rows: {{Infobox game/row/date|Windows|9 Jun 2020}} and {{Infobox game/row/publisher|CD Projekt}}.
    /// The year is the first Windows release (or the first release); the publisher falls back to the developer.
    /// </summary>
    public static (int? Year, string? Publisher) FromWikitext(string wikitext)
    {
        var dates = DateRow().Matches(wikitext).Select(m => (Platform: m.Groups[1].Value.Trim(), Year: FirstYear(m.Groups[2].Value))).ToList();
        var year = dates.Where(d => d.Platform.Equals("Windows", StringComparison.OrdinalIgnoreCase) && d.Year is not null)
                       .Select(d => d.Year).FirstOrDefault()
                   ?? dates.Select(d => d.Year).FirstOrDefault(y => y is not null);
        var publisher = Clean(PublisherRow().Match(wikitext)) ?? Clean(DeveloperRow().Match(wikitext));
        return (year, publisher);
    }

    private static string? Clean(Match m)
    {
        if (!m.Success) return null;
        var name = m.Groups[1].Value.Split('|')[0].Replace("[[", "").Replace("]]", "").Trim();
        return name.Length == 0 ? null : name;
    }

    [GeneratedRegex(@"\{\{Infobox game/row/date\|([^|}]*)\|([^|}]*)", RegexOptions.IgnoreCase)]
    private static partial Regex DateRow();

    [GeneratedRegex(@"\{\{Infobox game/row/publisher\|([^}]*)\}\}", RegexOptions.IgnoreCase)]
    private static partial Regex PublisherRow();

    [GeneratedRegex(@"\{\{Infobox game/row/developer\|([^}]*)\}\}", RegexOptions.IgnoreCase)]
    private static partial Regex DeveloperRow();

    /// <summary>The earliest year in a release text such as "2020-12-10;2022-02-15".</summary>
    public static int? FirstYear(string? released)
    {
        if (string.IsNullOrWhiteSpace(released)) return null;
        var years = YearPattern().Matches(released).Select(m => int.Parse(m.Value)).ToList();
        return years.Count == 0 ? null : years.Min();
    }

    /// <summary>The first name of "Company:CD Projekt,Company:..." (kept for older data).</summary>
    public static string? FirstPublisher(string? publishers)
    {
        if (string.IsNullOrWhiteSpace(publishers)) return null;
        var first = publishers.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        if (first is null) return null;
        var colon = first.IndexOf(':');
        var name = (colon >= 0 ? first[(colon + 1)..] : first).Trim();
        return name.Length == 0 ? null : name;
    }

    [GeneratedRegex(@"\b(19[7-9]\d|20\d\d)\b")]
    private static partial Regex YearPattern();
}
