using System.Text.Json;

namespace SettingsSensei.Core.Games;

/// <summary>
/// Reads the launchers' own files to list installed games. Read-only.
/// Every reader skips files it cannot read instead of failing.
/// </summary>
public static class LauncherReaders
{
    // Steam apps that are tools, not games.
    private static readonly HashSet<string> SteamNonGames = new()
    {
        "228980",  // Steamworks Common Redistributables
        "250820",  // SteamVR
        "431960",  // Wallpaper Engine
        "480",     // Spacewar
        "1070560", "1391110", "1628350", "1826330", // Steam Linux Runtime
        "1493710", "2180100", "2348590", // Proton
        "223850",  // 3DMark
    };

    // ---------- Steam ----------

    /// <summary>Lists games in every Steam library. <paramref name="steamRoot"/> is the Steam install folder.</summary>
    public static IEnumerable<InstalledGame> ReadSteam(string steamRoot)
    {
        var libraries = new List<string> { steamRoot };
        var vdfPath = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        var vdf = ReadText(vdfPath);
        if (vdf is not null)
        {
            var root = VdfNode.Parse(vdf).Child("libraryfolders");
            if (root is not null)
            {
                foreach (var lib in root.Children.Values)
                    if (lib.Get("path") is { Length: > 0 } p) libraries.Add(p);
                // Very old format: "1" "D:\\SteamLibrary"
                foreach (var (key, value) in root.Values)
                    if (int.TryParse(key, out _) && value.Length > 2) libraries.Add(value);
            }
        }

        var seen = new HashSet<string>();
        foreach (var lib in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var apps = Path.Combine(lib, "steamapps");
            foreach (var manifest in SafeFiles(apps, "appmanifest_*.acf"))
            {
                var acf = ReadText(manifest);
                if (acf is null) continue;
                var state = VdfNode.Parse(acf).Child("AppState");
                var appId = state?.Get("appid");
                var name = state?.Get("name");
                if (appId is null || string.IsNullOrWhiteSpace(name)) continue;
                if (SteamNonGames.Contains(appId) || !seen.Add(appId)) continue;
                if (name.StartsWith("Proton ", StringComparison.OrdinalIgnoreCase)) continue;
                var dir = state!.Get("installdir");
                yield return new InstalledGame(name.Trim(), Launcher.Steam,
                    dir is null ? null : Path.Combine(apps, "common", dir), appId);
            }
        }
    }

    // ---------- Epic ----------

    /// <summary>Reads Epic's install manifests (*.item, JSON) from its Manifests folder.</summary>
    public static IEnumerable<InstalledGame> ReadEpic(string manifestsFolder)
    {
        foreach (var file in SafeFiles(manifestsFolder, "*.item"))
        {
            var text = ReadText(file);
            if (text is null) continue;
            InstalledGame? game = null;
            try
            {
                using var doc = JsonDocument.Parse(text);
                var r = doc.RootElement;
                var name = Str(r, "DisplayName");
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (r.TryGetProperty("bIsIncompleteInstall", out var inc) && inc.ValueKind == JsonValueKind.True) continue;
                if (r.TryGetProperty("AppCategories", out var cats) && cats.ValueKind == JsonValueKind.Array)
                {
                    var list = cats.EnumerateArray().Select(c => c.GetString() ?? "").ToList();
                    if (list.Count > 0 && !list.Contains("games", StringComparer.OrdinalIgnoreCase)) continue;
                }
                game = new InstalledGame(name.Trim(), Launcher.Epic, Str(r, "InstallLocation"), Str(r, "AppName"));
            }
            catch (JsonException) { }
            if (game is not null) yield return game;
        }
    }

    // ---------- Windows installed-programs list ----------

    private static readonly (string Publisher, Launcher Launcher)[] Publishers =
    {
        ("Blizzard Entertainment", Launcher.BattleNet),
        ("Activision", Launcher.BattleNet),
        ("Riot Games", Launcher.Riot),
        ("Electronic Arts", Launcher.EA),
        ("Ubisoft", Launcher.Ubisoft),
        ("COGNOSPHERE", Launcher.HoYoPlay),
        ("miHoYo", Launcher.HoYoPlay),
        ("HoYoverse", Launcher.HoYoPlay),
        ("Roblox Corporation", Launcher.Roblox),
        ("Mojang", Launcher.Minecraft),
    };

    // Launchers, anti-cheat and helpers that are not games.
    private static readonly string[] NotGames =
    {
        "battle.net", "ea app", "origin", "ubisoft connect", "uplay", "riot client", "riot vanguard",
        "hoyoplay", "launcher", "redistributable", "anti-cheat", "anticheat", "easy anti", "battleye",
        "roblox studio", "touchup", "ea sports fc\u2122 anti", "directx", "visual c++",
    };

    /// <summary>Keeps entries from game publishers and drops launchers and helper programs.</summary>
    public static IEnumerable<InstalledGame> ClassifyUninstall(IEnumerable<UninstallEntry> entries)
    {
        foreach (var e in entries)
        {
            if (string.IsNullOrWhiteSpace(e.DisplayName)) continue;
            var name = e.DisplayName.ToLowerInvariant();
            if (NotGames.Any(name.Contains) && !name.Contains("minecraft")) continue;

            var match = Publishers.FirstOrDefault(p =>
                e.Publisher?.Contains(p.Publisher, StringComparison.OrdinalIgnoreCase) == true);
            if (match.Publisher is null) continue;

            var display = e.DisplayName.Trim();
            if (match.Launcher == Launcher.Roblox) display = "Roblox";
            if (match.Launcher == Launcher.Minecraft && name.Contains("launcher")) display = "Minecraft";
            yield return new InstalledGame(display, match.Launcher,
                string.IsNullOrWhiteSpace(e.InstallLocation) ? null : e.InstallLocation, null);
        }
    }

    // ---------- helpers ----------

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static string? ReadText(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private static IEnumerable<string> SafeFiles(string folder, string pattern)
    {
        try { return Directory.Exists(folder) ? Directory.GetFiles(folder, pattern) : Array.Empty<string>(); }
        catch (IOException) { return Array.Empty<string>(); }
        catch (UnauthorizedAccessException) { return Array.Empty<string>(); }
    }
}
