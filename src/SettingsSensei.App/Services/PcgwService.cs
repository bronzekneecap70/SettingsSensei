using System.Net.Http;
using System.Text.Json;
using SettingsSensei.Core.Games;

namespace SettingsSensei.App.Services;

/// <summary>
/// Asks PCGamingWiki about a game that has no Sensei data. It sends only the game's name.
/// It runs only when Sensei is Online (see Network).
/// </summary>
public static class PcgwService
{
    private const string Api = PcgwInfo.Site + "/w/api.php";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SettingsSensei/1.0");
        return client;
    }

    /// <summary>The wiki's information about the game, or null when the wiki has no page for it.</summary>
    public static async Task<PcgwInfo?> LookUpAsync(string gameName, CancellationToken cancel = default)
    {
        if (Network.WhyOffline is { } why) throw new HttpRequestException(why);
        var title = await FindTitleAsync(gameName, cancel);
        if (title is null) return null;

        var url = $"{Api}?action=parse&format=json&prop=wikitext&redirects=1&page={Uri.EscapeDataString(title)}";
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url, cancel));
        if (!doc.RootElement.TryGetProperty("parse", out var parse)) return null;
        var realTitle = parse.TryGetProperty("title", out var t) ? t.GetString() ?? title : title;
        var wikitext = parse.TryGetProperty("wikitext", out var w) && w.TryGetProperty("*", out var text) ? text.GetString() ?? "" : "";
        return PcgwInfo.Parse(realTitle, wikitext);
    }

    /// <summary>The best page title for the name (the wiki's own search), or null.</summary>
    private static async Task<string?> FindTitleAsync(string gameName, CancellationToken cancel)
    {
        var url = $"{Api}?action=opensearch&format=json&namespace=0&limit=1&search={Uri.EscapeDataString(gameName)}";
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url, cancel));
        // opensearch answers [query, [titles], [descriptions], [urls]].
        return doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 1
               && doc.RootElement[1].GetArrayLength() > 0
            ? doc.RootElement[1][0].GetString()
            : null;
    }

    /// <summary>
    /// Auto-fill: up to 8 wiki games for the typed text, with release year and publisher when the wiki has them.
    /// Empty when Sensei is Offline. Only the typed text is sent.
    /// </summary>
    public static async Task<IReadOnlyList<GameSuggestion>> SuggestAsync(string text, CancellationToken cancel = default)
    {
        if (!Network.CanUse || text.Trim().Length < 2) return Array.Empty<GameSuggestion>();
        var titles = PcgwSearch.ParseTitles(await Http.GetStringAsync(PcgwSearch.TitlesUrl(text.Trim()), cancel));
        if (titles.Count == 0) return Array.Empty<GameSuggestion>();

        IReadOnlyDictionary<string, (int? Year, string? Publisher)> details;
        try { details = PcgwSearch.ParseDetails(await Http.GetStringAsync(PcgwSearch.DetailsUrl(titles), cancel)); }
        catch (HttpRequestException) { details = new Dictionary<string, (int?, string?)>(); } // names still help

        return titles.Select(t => details.TryGetValue(t, out var d)
                ? new GameSuggestion(t, d.Year, d.Publisher, null)
                : new GameSuggestion(t, null, null, null))
            .ToList();
    }
}
