using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using SettingsSensei.Core.GameData;

namespace SettingsSensei.App.Services;

/// <summary>A watched game whose applied settings are not in its file now.</summary>
public sealed record WatchAlert(AppliedGame Game, IReadOnlyList<AppliedLine> Changed)
{
    public string Title => $"{Game.GameName}: {Changed.Count} of your settings changed";

    public string Text =>
        $"Sensei applied these on {Game.AppliedAt:d}, but the settings file has other values now: " +
        string.Join(", ", Changed.Select(l => l.Setting)) + ". " +
        "A game update, cloud saves or a change in the game menu can do this.";
}

/// <summary>
/// Game update watch: remembers what Sensei applied (applied.json in Sensei's own folder) and, when Sensei
/// starts, reads those settings files again to see if the values are still there. It only READS.
/// It writes a game's file only after the user clicks "Apply again" (with the normal Apply rules).
/// Nothing is sent anywhere.
/// </summary>
public static class GameWatch
{
    private static string FilePath => Path.Combine(AppData.Folder, "applied.json");

    private static AppliedSettings? _settings;

    /// <summary>Game ids with changed settings (for the badge in Pick a game).</summary>
    public static IReadOnlySet<string> ChangedIds => _changedIds;

    private static HashSet<string> _changedIds = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Games the user said "Not now" to (this session only).</summary>
    private static readonly HashSet<string> NotNow = new(StringComparer.OrdinalIgnoreCase);

    public static AppliedSettings Settings => _settings ??= Load();

    private static AppliedSettings Load()
    {
        try { return File.Exists(FilePath) ? AppliedSettings.FromJson(File.ReadAllText(FilePath)) : new AppliedSettings(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return new AppliedSettings(); }
    }

    private static void Save()
    {
        try
        {
            if (Settings.Games.Count == 0)
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
                return;
            }
            Directory.CreateDirectory(AppData.Folder);
            File.WriteAllText(FilePath, Settings.ToJson());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* Not critical: the watch starts again at the next Apply. */ }
    }

    /// <summary>Called after a successful Apply.</summary>
    public static void Remember(string gameId, string gameName, string filePath, IEnumerable<AppliedLine> lines)
    {
        Settings.Remember(gameId, gameName, filePath, lines, DateTime.Now);
        _changedIds.Remove(gameId);
        NotNow.Remove(gameId);
        Save();
    }

    /// <summary>Called after Restore and for "Stop watching this game".</summary>
    public static void Forget(string gameId)
    {
        _changedIds.Remove(gameId);
        if (Settings.Forget(gameId)) Save();
    }

    public static void Snooze(string gameId) => NotNow.Add(gameId);

    /// <summary>
    /// Reads every watched settings file and returns the games with changed values (except "Not now" games).
    /// A file that is missing or cannot be read is skipped quietly. Read only.
    /// </summary>
    public static IReadOnlyList<WatchAlert> Check()
    {
        var alerts = new List<WatchAlert>();
        var changedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in Settings.Games.ToList())
        {
            try
            {
                if (GameConfigService.LoadData(game.GameId)?.Config is not { } config) continue;
                if (game.FilePath.StartsWith(GameConfigService.RegistryPrefix) || !File.Exists(game.FilePath)) continue;
                var changed = game.ChangedLines(GameConfigService.Read(game.FilePath, config));
                if (changed.Count == 0) continue;
                changedIds.Add(game.GameId);
                if (!NotNow.Contains(game.GameId)) alerts.Add(new WatchAlert(game, changed));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { }
        }
        _changedIds = changedIds; // swapped in one step: the badge never sees a half-built set
        return alerts;
    }
}

/// <summary>Shows the "Settings changed" badge for a game id that Game update watch found.</summary>
public sealed class ChangedBadgeConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string id && GameWatch.ChangedIds.Contains(id) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
