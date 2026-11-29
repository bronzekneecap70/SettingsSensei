using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SettingsSensei.Core.Games;

public enum GameCategory { Competitive, Story }

/// <summary>A game in the Settings Sensei database (data/games/index.json).</summary>
public sealed record GameInfo
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public GameCategory Category { get; init; }
    public IReadOnlyList<string> Aliases { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> SteamAppIds { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> EpicAppNames { get; init; } = Array.Empty<string>();

    /// <summary>First release year on PC, for the auto-fill list.</summary>
    public int? Year { get; init; }

    /// <summary>The publisher, for the auto-fill list.</summary>
    public string? Publisher { get; init; }

    /// <summary>
    /// Games inside this one (for example the titles inside the Call of Duty app). The game list shows each part
    /// as its own game, and not this entry.
    /// </summary>
    public IReadOnlyList<string> Parts { get; init; } = Array.Empty<string>();

    public bool HasParts => Parts.Count > 0;
}

/// <summary>Finds which database game an installed game is.</summary>
public sealed class GameIndex
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly Dictionary<string, GameInfo> _bySteamId = new();
    private readonly Dictionary<string, GameInfo> _byEpicName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GameInfo> _byName = new();

    public IReadOnlyList<GameInfo> Games { get; }

    public GameIndex(IEnumerable<GameInfo> games)
    {
        Games = games.ToList();
        foreach (var g in Games)
        {
            foreach (var id in g.SteamAppIds) _bySteamId[id] = g;
            foreach (var e in g.EpicAppNames) _byEpicName[e] = g;
            foreach (var n in g.Aliases.Prepend(g.Name)) _byName[Normalize(n)] = g;
        }
    }

    public static GameIndex FromJson(string json) =>
        new(JsonSerializer.Deserialize<List<GameInfo>>(json, JsonOptions) ?? new List<GameInfo>());

    public GameInfo? Find(string id) => Games.FirstOrDefault(g => g.Id == id);

    public GameInfo? Match(InstalledGame game)
    {
        if (game.LauncherId is { } id)
        {
            if (game.Launcher == Launcher.Steam && _bySteamId.TryGetValue(id, out var s)) return s;
            if (game.Launcher == Launcher.Epic && _byEpicName.TryGetValue(id, out var e)) return e;
        }
        return _byName.TryGetValue(Normalize(game.Name), out var n) ? n : null;
    }

    /// <summary>Lower case, letters and digits only, roman numerals kept: "The Witcher® 3: Wild Hunt" -> "thewitcher3wildhunt".</summary>
    public static string Normalize(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (var c in name.ToLowerInvariant())
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }
}
