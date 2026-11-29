using System.IO;
using Microsoft.Win32;
using SettingsSensei.Core.Games;

namespace SettingsSensei.App.Games;

/// <summary>
/// Finds the launchers' folders and the Windows installed-programs list, then lets the
/// core readers list the games. Read-only: nothing is changed.
/// </summary>
public static class WindowsGameScanner
{
    public static IReadOnlyList<InstalledGame> Scan(GameIndex index) =>
        GameFinder.Combine(index,
            Safe(() => SteamRoot() is { } root ? LauncherReaders.ReadSteam(root).ToList() : null),
            Safe(() => LauncherReaders.ReadEpic(EpicManifests()).ToList()),
            Safe(() => LauncherReaders.ClassifyUninstall(UninstallEntries()).ToList()),
            Safe(GogGames));

    private static IEnumerable<InstalledGame> Safe(Func<IEnumerable<InstalledGame>?> read)
    {
        try { return read() ?? Enumerable.Empty<InstalledGame>(); }
        catch { return Enumerable.Empty<InstalledGame>(); }
    }

    internal static string? SteamRoot()
    {
        using var user = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        if (user?.GetValue("SteamPath") is string p && Directory.Exists(p)) return Path.GetFullPath(p);
        using var machine = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
        return machine?.GetValue("InstallPath") is string m && Directory.Exists(m) ? m : null;
    }

    private static string EpicManifests() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "Epic", "EpicGamesLauncher", "Data", "Manifests");

    private static IEnumerable<UninstallEntry> UninstallEntries()
    {
        const string path = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        var roots = new[]
        {
            (Registry.LocalMachine, path),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.CurrentUser, path),
        };
        var list = new List<UninstallEntry>();
        foreach (var (hive, subPath) in roots)
        {
            using var key = hive.OpenSubKey(subPath);
            if (key is null) continue;
            foreach (var name in key.GetSubKeyNames())
            {
                try
                {
                    using var app = key.OpenSubKey(name);
                    if (app?.GetValue("DisplayName") is not string display) continue;
                    list.Add(new UninstallEntry(display, app.GetValue("Publisher") as string, app.GetValue("InstallLocation") as string));
                }
                catch (System.Security.SecurityException) { }
                catch (IOException) { }
            }
        }
        return list;
    }

    private static IEnumerable<InstalledGame> GogGames()
    {
        var list = new List<InstalledGame>();
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
        if (key is null) return list;
        foreach (var id in key.GetSubKeyNames())
        {
            using var game = key.OpenSubKey(id);
            if (game?.GetValue("gameName") is string name && !string.IsNullOrWhiteSpace(name))
                list.Add(new InstalledGame(name.Trim(), Launcher.Gog, game.GetValue("path") as string, id));
        }
        return list;
    }
}
