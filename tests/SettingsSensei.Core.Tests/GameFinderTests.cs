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

    public static void IndexHas41Games()
    {
        Assert.Equal(41, Index.Value.Games.Count, "game count");
        Assert.Equal(41, Index.Value.Games.Select(g => g.Id).Distinct().Count(), "unique ids");
        foreach (var part in Index.Value.Games.SelectMany(g => g.Parts))
            Assert.True(Index.Value.Find(part) is { HasParts: false }, "part " + part + " is in the index");
    }

    public static void CallOfDutyHqShowsEachTitle()
    {
        var hq = new InstalledGame("Call of Duty", Launcher.Steam, @"C:\Steam\steamapps\common\Call of Duty HQ", "1938090");
        var games = GameFinder.Combine(Index.Value, new[] { hq });
        Assert.Equal(6, games.Count, "six titles");
        Assert.True(games.Any(g => g.DisplayName == "Call of Duty: Black Ops 7" && g.Known?.Id == "cod-black-ops-7"), "BO7");
        Assert.True(games.All(g => g.Launcher == Launcher.Steam && g.IsSupported), "same launcher, supported");
    }

    public static void RainbowSixSiegeIsPlanOnly()
    {
        var game = Assert.NotNull(Index.Value.Find("rainbow-six-siege"), "siege in index");
        Assert.Equal("Rainbow Six Siege X", game.Name);
        var siege = SettingsSensei.Core.GameData.GameSettingsData.Load("rainbow-six-siege", path => File.ReadAllText(Assert.DataPath(path.Split('/'))));
        Assert.True(siege.Config is null && siege.NoChanges, "Sensei never opens the Ubisoft account folder");
        Assert.True(siege.Settings.Count >= 10, "plan lines");
        Assert.True(siege.Settings.All(s => s.ReadOnly), "every line is read only");
    }

    public static void CodSettingsLinesAreRead()
    {
        var text = "// Texture quality level, high to low ( higher number means lower resolution )\n" +
                   "TextureQuality@0;61129;7712 = 1 // 0 to 3\n" +
                   "TextureFilter:0.0 = \"2\" // 0 to 2\n";
        var values = SettingsSensei.Core.GameData.ConfigText.Read(text, SettingsSensei.Core.GameData.ConfigFormat.CodCst);
        Assert.Equal("1", values["TextureQuality"]);
        Assert.Equal("2", values["TextureFilter"]);
        var threw = false;
        try { SettingsSensei.Core.GameData.ConfigText.Write(text, SettingsSensei.Core.GameData.ConfigFormat.CodCst, new Dictionary<string, string>()); }
        catch (NotSupportedException) { threw = true; }
        Assert.True(threw, "Call of Duty files are never written");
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
