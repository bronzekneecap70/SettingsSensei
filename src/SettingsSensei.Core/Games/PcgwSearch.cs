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
/// PCGamingWiki auto-fill: the wiki's title search, then its game table for the release year and publisher.
/// Only the typed text is sent.
/// </summary>
public static partial class PcgwSearch
{
    public const string Api = PcgwInfo.Site + "/w/api.php";

    public static string TitlesUrl(string text, int limit = 8) =>
        $"{Api}?action=opensearch&format=json&namespace=0&limit={limit}&search={Uri.EscapeDataString(text)}";

    public static string DetailsUrl(IEnumerable<string> titles)
    {
        var list = string.Join(",", titles.Where(t => !t.Contains('"')).Select(t => $"\"{t}\""));
        return $"{Api}?action=cargoquery&format=json&limit=20&tables=Infobox_game" +
               "&fields=Infobox_game._pageName%3DPage,Infobox_game.Released,Infobox_game.Publishers" +
               "&where=" + Uri.EscapeDataString($"Infobox_game._pageName IN ({list})");
    }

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

    /// <summary>Year and publisher per page title, from a cargoquery answer.</summary>
    public static IReadOnlyDictionary<string, (int? Year, string? Publisher)> ParseDetails(string json)
    {
        var result = new Dictionary<string, (int?, string?)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("cargoquery", out var rows) || rows.ValueKind != JsonValueKind.Array)
                return result;
            foreach (var row in rows.EnumerateArray())
            {
                if (!row.TryGetProperty("title", out var t)) continue;
                var page = Text(t, "Page");
                if (string.IsNullOrWhiteSpace(page)) continue;
                result[page] = (FirstYear(Text(t, "Released")), FirstPublisher(Text(t, "Publishers")));
            }
        }
        catch (JsonException) { }
        return result;
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>The earliest year in a release text such as "2020-12-10;2022-02-15".</summary>
    public static int? FirstYear(string? released)
    {
        if (string.IsNullOrWhiteSpace(released)) return null;
        var years = YearPattern().Matches(released).Select(m => int.Parse(m.Value)).ToList();
        return years.Count == 0 ? null : years.Min();
    }

    /// <summary>The first publisher of "Company:CD Projekt,Company:...".</summary>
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
