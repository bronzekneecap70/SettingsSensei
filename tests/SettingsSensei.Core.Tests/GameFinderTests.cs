using SettingsSensei.Core.Games;

namespace SettingsSensei.Core.Tests;

public static class GameFinderTests
{
    private static readonly Lazy<GameIndex> Index = new(() =>
        GameIndex.FromJson(File.ReadAllText(Assert.DataPath("games", "index.json"))));

    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sensei-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static void IndexHas26Games()
    {
        Assert.Equal(26, Index.Value.Games.Count, "game count");
        Assert.Equal(26, Index.Value.Games.Select(g => g.Id).Distinct().Count(), "unique ids");
    }

    public static void VdfParsesNestedAndEscapes()
    {
        var node = VdfNode.Parse("\"libraryfolders\"\n{\n  \"0\" { \"path\" \"C:\\\\Steam\" }\n  // comment\n  \"1\" { \"path\" \"D:\\\\Games\" }\n}");
        var lib = Assert.NotNull(node.Child("libraryfolders"), "libraryfolders");
        Assert.Equal("C:\\Steam", lib.Child("0")?.Get("path"));
        Assert.Equal("D:\\Games", lib.Child("1")?.Get("path"));
    }

    public static void VdfSurvivesBrokenInput()
    {
        var node = VdfNode.Parse("\"AppState\" { \"appid\" \"730\" ");
        Assert.Equal("730", node.Child("AppState")?.Get("appid"));
        VdfNode.Parse("}}}{{{\"");
    }

    public static void SteamReadsAllLibrariesAndSkipsTools()
    {
        var root = TempDir();
        var second = TempDir();
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "steamapps"));
            Directory.CreateDirectory(Path.Combine(second, "steamapps"));
            File.WriteAllText(Path.Combine(root, "steamapps", "libraryfolders.vdf"),
                $"\"libraryfolders\" {{ \"0\" {{ \"path\" \"{Esc(root)}\" }} \"1\" {{ \"path\" \"{Esc(second)}\" }} }}");
            File.WriteAllText(Path.Combine(root, "steamapps", "appmanifest_730.acf"),
                "\"AppState\" { \"appid\" \"730\" \"name\" \"Counter-Strike 2\" \"installdir\" \"Counter-Strike Global Offensive\" }");
            File.WriteAllText(Path.Combine(root, "steamapps", "appmanifest_228980.acf"),
                "\"AppState\" { \"appid\" \"228980\" \"name\" \"Steamworks Common Redistributables\" }");
            File.WriteAllText(Path.Combine(second, "steamapps", "appmanifest_292030.acf"),
                "\"AppState\" { \"appid\" \"292030\" \"name\" \"The Witcher 3: Wild Hunt\" \"installdir\" \"The Witcher 3\" }");
            File.WriteAllText(Path.Combine(second, "steamapps", "appmanifest_1.acf"), "garbage");

            var games = LauncherReaders.ReadSteam(root).ToList();
            Assert.Equal(2, games.Count, "steam games");
            Assert.True(games.Any(g => g.LauncherId == "292030"), "second library read");
            Assert.True(games.All(g => g.LauncherId != "228980"), "tools skipped");
        }
        finally
        {
            Directory.Delete(root, true);
            Directory.Delete(second, true);
        }
    }

    public static void EpicReadsGamesOnly()
    {
        var dir = TempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "a.item"),
                "{\"DisplayName\":\"Fortnite\",\"AppName\":\"Fortnite\",\"InstallLocation\":\"C:\\\\Games\\\\Fortnite\",\"AppCategories\":[\"public\",\"games\",\"applications\"]}");
            File.WriteAllText(Path.Combine(dir, "b.item"),
                "{\"DisplayName\":\"Unreal Engine\",\"AppName\":\"UE_5.4\",\"AppCategories\":[\"engines\"]}");
            File.WriteAllText(Path.Combine(dir, "c.item"),
                "{\"DisplayName\":\"Half Download\",\"AppName\":\"X\",\"bIsIncompleteInstall\":true,\"AppCategories\":[\"games\"]}");
            File.WriteAllText(Path.Combine(dir, "d.item"), "{ broken");

            var games = LauncherReaders.ReadEpic(dir).ToList();
            Assert.Equal(1, games.Count, "epic games");
            Assert.Equal("Fortnite", games[0].LauncherId);
        }
        finally { Directory.Delete(dir, true); }
    }

    public static void UninstallKeepsGamesDropsLaunchers()
    {
        var games = LauncherReaders.ClassifyUninstall(new[]
        {
            new UninstallEntry("Battle.net", "Blizzard Entertainment", @"C:\Battle.net"),
            new UninstallEntry("Call of Duty", "Blizzard Entertainment", @"C:\COD"),
            new UninstallEntry("VALORANT", "Riot Games, Inc", @"C:\Riot Games\VALORANT"),
            new UninstallEntry("Riot Vanguard", "Riot Games, Inc", null),
            new UninstallEntry("Roblox Player for User", "Roblox Corporation", null),
            new UninstallEntry("Minecraft Launcher", "Mojang", null),
            new UninstallEntry("Genshin Impact", "COGNOSPHERE PTE. LTD.", null),
            new UninstallEntry("Google Chrome", "Google LLC", null),
        }).ToList();

        var names = games.Select(g => g.Name).ToList();
        Assert.Equal(5, games.Count, "kept entries: " + string.Join(", ", names));
        Assert.True(names.Contains("Roblox") && names.Contains("Minecraft"), "renamed Roblox and Minecraft");
        Assert.True(!names.Contains("Battle.net") && !names.Contains("Riot Vanguard"), "launchers dropped");
    }

    public static void CombineMatchesDedupesAndSorts()
    {
        var steam = new[]
        {
            new InstalledGame("Counter-Strike 2", Launcher.Steam, null, "730"),
            new InstalledGame("Some Indie Game", Launcher.Steam, null, "999999"),
            new InstalledGame("The Witcher 3: Wild Hunt \u2014 Remastered", Launcher.Steam, null, "292030"),
        };
        var epic = new[] { new InstalledGame("The Witcher 3: Wild Hunt", Launcher.Epic, null, "x") };
        var other = new[] { new InstalledGame("VALORANT", Launcher.Riot, null, null) };

        var all = GameFinder.Combine(Index.Value, steam, epic, other);
        Assert.Equal(4, all.Count, "witcher deduplicated");
        Assert.True(all.Take(3).All(g => g.IsSupported), "supported games first");
        Assert.Equal("Some Indie Game", all[3].DisplayName);
        Assert.Equal(Launcher.Steam, all.First(g => g.Known?.Id == "the-witcher-3").Launcher);
    }

    public static void NameMatchingIgnoresSymbols()
    {
        var g = new InstalledGame("HELLDIVERS\u2122 2", Launcher.Other, null, null);
        Assert.Equal("helldivers-2", Index.Value.Match(g)?.Id);
        Assert.Equal("callofduty", GameIndex.Normalize("Call of Duty\u00ae"));
    }

    private static string Esc(string path) => path.Replace("\\", "\\\\");
}
