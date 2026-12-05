using System.IO;
using System.Text.Json;
using System.Windows;
using SettingsSensei.App.Services;
using SettingsSensei.Core.Support;

namespace SettingsSensei.App;

/// <summary>
/// The "What's New" pop-up: after each update, one time, the changes since the version the user had before.
/// Not at the very first start on a PC (then everything is new), and not in the screenshot run.
/// The pop-up does not block the window. The text comes from changelog.json, built into the program.
/// </summary>
public static class WhatsNew
{
    private static string SettingsFile => Path.Combine(AppData.Folder, "version.json");

    /// <summary>The longest list in the pop-up. The full list is on the GitHub page.</summary>
    private const int MaxLines = 8;

    private static bool _usedBefore;

    /// <summary>
    /// Call at start, before Sensei writes anything (logs too): an existing Sensei folder means that an older
    /// version was used on this PC.
    /// </summary>
    public static void NoteStart() => _usedBefore = Directory.Exists(AppData.Folder);

    /// <summary>Shows the pop-up when this is the first start of a new version, and remembers the version.</summary>
    public static void ShowIfNew(Window owner)
    {
        var current = AppInfo.Version;
        var lastSeen = ReadLastSeen();
        if (lastSeen == current) return;
        SaveLastSeen(current);

        // No record yet: the first start on this PC, or an update from 1.6.0 or older (they did not keep one).
        if (lastSeen is null && !_usedBefore && !ProgramUpdate.JustUpdated) return;
        if (lastSeen is not null && !Versions.IsNewer(current, lastSeen)) return; // an older copy was started

        var lines = Entries()
            .Where(e => Versions.Compare(e.Version, current) <= 0
                        && (lastSeen is null ? e.Version == current : Versions.IsNewer(e.Version, lastSeen)))
            .SelectMany(e => e.Changes)
            .ToList();
        if (lines.Count == 0) return;

        var shown = lines.Take(MaxLines).Select(l => "• " + l);
        var more = lines.Count > MaxLines ? $"\n\n…and {lines.Count - MaxLines} more." : "";
        Log.Info("app", $"What's New shown ({lines.Count} line(s))");
        SenseiDialog.ShowLater(owner, $"What's New in Settings Sensei {current}",
            string.Join("\n\n", shown) + more + "\n\nThe full list is in CHANGELOG.md on the Settings Sensei GitHub page.");
    }

    private static IReadOnlyList<ChangeEntry> Entries()
    {
        try { return Changelog.FromJson(AppData.ReadBuiltIn("changelog.json")); }
        catch (Exception ex) when (ex is FileNotFoundException or JsonException) { return Array.Empty<ChangeEntry>(); }
    }

    private static string? ReadLastSeen()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(SettingsFile));
            return doc.RootElement.TryGetProperty("lastSeen", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private static void SaveLastSeen(string version)
    {
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(new { lastSeen = version }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* then it shows again next start */ }
    }
}
