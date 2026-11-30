using System.Text.Json;

namespace SettingsSensei.Core.GameData;

/// <summary>One line that the user applied: the setting name, the value shown, and the file values that set it.</summary>
public sealed record AppliedLine(string Setting, string Value, Dictionary<string, string> FileValues);

/// <summary>
/// What Sensei applied to one game's settings file (Game update watch). Kept on this PC only, until the next
/// Apply (lines are added or replaced) or a Restore (the record is removed).
/// </summary>
public sealed record AppliedGame
{
    public string GameId { get; init; } = "";
    public string GameName { get; init; } = "";

    /// <summary>The settings file that Sensei changed. Stays on this PC; never sent.</summary>
    public string FilePath { get; init; } = "";

    public DateTime AppliedAt { get; init; }
    public List<AppliedLine> Lines { get; init; } = new();

    /// <summary>All file values of all lines (a later line wins).</summary>
    public Dictionary<string, string> AllValues()
    {
        var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in Lines)
            foreach (var (k, v) in line.FileValues) all[k] = v;
        return all;
    }

    /// <summary>
    /// The lines whose values are not in the file now. A missing key counts as changed.
    /// Sensei cannot tell a game patch from a change in the game menu, so this only says "changed".
    /// </summary>
    public IReadOnlyList<AppliedLine> ChangedLines(IReadOnlyDictionary<string, string> fileNow) =>
        Lines.Where(line => line.FileValues.Any(v =>
                !fileNow.TryGetValue(v.Key, out var have) || !GameSettingsAdapter.SameValue(have, v.Value)))
            .ToList();
}

/// <summary>The saved list of applied games (applied.json in Sensei's own folder).</summary>
public sealed class AppliedSettings
{
    public List<AppliedGame> Games { get; init; } = new();

    public AppliedGame? Find(string gameId) =>
        Games.FirstOrDefault(g => string.Equals(g.GameId, gameId, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Remembers an Apply. Lines of the same setting are replaced; other lines of an earlier Apply stay.
    /// A different settings file (for example a new Steam account) starts a new record.
    /// </summary>
    public void Remember(string gameId, string gameName, string filePath, IEnumerable<AppliedLine> lines, DateTime when)
    {
        var old = Find(gameId);
        var keep = old is not null && string.Equals(old.FilePath, filePath, StringComparison.OrdinalIgnoreCase)
            ? old.Lines.ToList()
            : new List<AppliedLine>();
        foreach (var line in lines)
        {
            keep.RemoveAll(l => string.Equals(l.Setting, line.Setting, StringComparison.OrdinalIgnoreCase));
            keep.Add(line with { FileValues = new Dictionary<string, string>(line.FileValues, StringComparer.OrdinalIgnoreCase) });
        }
        if (old is not null) Games.Remove(old);
        if (keep.Count > 0)
            Games.Add(new AppliedGame { GameId = gameId, GameName = gameName, FilePath = filePath, AppliedAt = when, Lines = keep });
    }

    /// <summary>Forgets a game (after Restore, or "Stop watching this game"). Returns true when it was watched.</summary>
    public bool Forget(string gameId) =>
        Games.RemoveAll(g => string.Equals(g.GameId, gameId, StringComparison.OrdinalIgnoreCase)) > 0;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>Reads the saved list. A broken file gives an empty list, never an error.</summary>
    public static AppliedSettings FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new AppliedSettings();
        try
        {
            var read = JsonSerializer.Deserialize<AppliedSettings>(json) ?? new AppliedSettings();
            // Keep only complete records, and make the key lookup ignore case again.
            var games = read.Games
                .Where(g => g.GameId.Length > 0 && g.FilePath.Length > 0 && g.Lines is { Count: > 0 })
                .Select(g => g with
                {
                    Lines = g.Lines.Where(l => l.FileValues is { Count: > 0 })
                        .Select(l => l with { FileValues = new Dictionary<string, string>(l.FileValues, StringComparer.OrdinalIgnoreCase) })
                        .ToList(),
                })
                .Where(g => g.Lines.Count > 0)
                .ToList();
            return new AppliedSettings { Games = games };
        }
        catch (JsonException) { return new AppliedSettings(); }
    }
}
