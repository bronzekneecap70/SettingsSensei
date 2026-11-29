namespace SettingsSensei.Core.Games;

/// <summary>Merges the games from all launchers, removes duplicates, and marks supported games.</summary>
public static class GameFinder
{
    public static IReadOnlyList<InstalledGame> Combine(GameIndex index, params IEnumerable<InstalledGame>[] sources)
    {
        var byKey = new Dictionary<string, InstalledGame>();
        foreach (var game in sources.SelectMany(s => s))
        {
            var known = index.Match(game);
            var withInfo = game with { Known = known };
            // Same database game, or same name: keep one entry (the first launcher wins).
            var key = known?.Id ?? "name:" + GameIndex.Normalize(game.Name);
            byKey.TryAdd(key, withInfo);
        }

        return byKey.Values
            .OrderByDescending(g => g.IsSupported)
            .ThenBy(g => g.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
