using SettingsSensei.Core.GameData;
using SettingsSensei.Core.Games;

namespace SettingsSensei.Core.Tests;

/// <summary>Part 4 batch 4: Rocket League and the games that Sensei can only show a plan for.</summary>
public static class GameDataBatch4Tests
{
    private static GameSettingsData Load(string id) =>
        GameSettingsData.Load(id, path => File.ReadAllText(Assert.DataPath(path.Split('/'))));

    public static void EveryGameInTheIndexHasData()
    {
        var index = GameIndex.FromJson(File.ReadAllText(Assert.DataPath("games", "index.json")));
        foreach (var game in index.Games)
            Assert.True(File.Exists(Assert.DataPath("games", "settings", game.Id + ".json")), game.Id + " has a data file");
    }

    public static void RocketLeagueChangesOnlySystemSettingsToggles()
    {
        const string ini = "[SystemSettings]\r\nDynamicShadows=True\r\nBloom=True\r\nUseVsync=True\r\nResX=2560\r\nResY=1440\r\n";
        var data = Load("rocket-league");
        var values = ConfigText.Read(ini, ConfigFormat.Ini);
        Assert.Equal("On", GameSettingsAdapter.CurrentOption(data.Settings.Single(s => s.Row == "V-Sync"), values));
        var changed = ConfigText.Write(ini, ConfigFormat.Ini, new Dictionary<string, string>
        {
            ["[SystemSettings]UseVsync"] = "False",
            ["[SystemSettings]Bloom"] = "False",
        });
        var after = ConfigText.Read(changed, ConfigFormat.Ini);
        Assert.Equal("False", after["UseVsync"]);
        Assert.Equal("2560", after["ResX"], "resolution stays");
        var keys = data.Settings.SelectMany(s => s.Options.Values).SelectMany(o => o.Keys).Select(k => ConfigText.SplitKey(k).Key);
        Assert.True(keys.All(k => k is not ("ResX" or "ResY")), "never writes the resolution");
    }

    public static void GamesWithoutAFileOnlyShowThePlan()
    {
        foreach (var id in new[] { "valorant", "call-of-duty", "helldivers-2", "thehunter-call-of-the-wild", "mafia",
                                   "genshin-impact", "zenless-zone-zero" })
        {
            var data = Load(id);
            Assert.True(data.Config is null, id + " has no settings file");
            Assert.True(!string.IsNullOrWhiteSpace(data.NotReadReason), id + " says why it is not read");
            Assert.True(data.Settings.All(s => s.ReadOnly), id + " lines are read-only");
            Assert.True(data.Estimate is not null, id + " has an estimate");
        }
        Assert.Equal(60, Load("genshin-impact").Estimate!.FpsCap);

        // Read only, after the user says yes: League of Legends, WoW, Roblox, Honkai: Star Rail (and WARDOGS).
        foreach (var id in new[] { "league-of-legends", "world-of-warcraft", "roblox", "honkai-star-rail", "wardogs" })
        {
            var data = Load(id);
            Assert.True(data.NeedsReadPermission, id + " asks before it reads");
            Assert.True(data.Settings.All(s => s.ReadOnly), id + " lines are read-only");
        }
    }

    public static void ReadOnlyFormatsReadTheCurrentValues()
    {
        var wtf = ConfigText.Read("SET graphicsShadowQuality \"3\"\r\nSET graphicsViewDistance \"6\"\r\n", ConfigFormat.WtfSet);
        Assert.Equal("High", GameSettingsAdapter.CurrentOption(Load("world-of-warcraft").Settings.Single(s => s.Row == "Shadows"), wtf));
        Assert.Equal("7", GameSettingsAdapter.CurrentOption(Load("world-of-warcraft").Settings.Single(s => s.Row == "View distance"), wtf));

        var xml = ConfigText.Read("<roblox><Item class=\"UserGameSettings\"><Properties><token name=\"SavedQualityLevel\">5</token>" +
                                  "<int name=\"FramerateCap\">240</int></Properties></Item></roblox>", ConfigFormat.XmlNamed);
        var roblox = Load("roblox");
        Assert.Equal("5", GameSettingsAdapter.CurrentOption(roblox.Settings.Single(s => s.Row == "Graphics quality"), xml));
        Assert.Equal("240", GameSettingsAdapter.CurrentOption(roblox.Settings.Single(s => s.Row == "Frame rate limit"), xml));

        var json = ConfigText.Read("{\"FPS\":60,\"EnableVSync\":false,\"RenderScale\":1.0}\0", ConfigFormat.Json);
        Assert.Equal("60", GameSettingsAdapter.CurrentOption(Load("honkai-star-rail").Settings.Single(s => s.Row == "Frame rate limit"), json));

        var cfg = ConfigText.Read("[General]\r\nWaitForVerticalSync=0\r\n[Performance]\r\nShadowQuality=4\r\nEffectsQuality=1\r\n", ConfigFormat.Ini);
        var lol = Load("league-of-legends");
        Assert.Equal("Very High", GameSettingsAdapter.CurrentOption(lol.Settings.Single(s => s.Row == "Shadows"), cfg));
        Assert.Equal("Off", GameSettingsAdapter.CurrentOption(lol.Settings.Single(s => s.Row == "V-Sync"), cfg));

        var threw = false;
        try { ConfigText.Write("SET a \"1\"", ConfigFormat.WtfSet, new Dictionary<string, string> { ["a"] = "2" }); }
        catch (NotSupportedException) { threw = true; }
        Assert.True(threw, "read-only formats are never written");
    }

    public static void NotReadLinesSayWhy()
    {
        var plan = new SettingsSensei.Core.Plan.GamePlan { Goal = SettingsSensei.Core.Plan.Goal.Middle, TargetFps = 60, Rows = [] };
        var valorant = GameSettingsAdapter.Adapt(plan, "VALORANT", Load("valorant"), null, null);
        Assert.True(valorant.Rows.All(r => r.Current == "Not read" && r.CurrentHelp == Load("valorant").NotReadReason), "VALORANT: reason on each line");
        var wow = GameSettingsAdapter.Adapt(plan, "World of Warcraft", Load("world-of-warcraft"), null, "Config.wtf", waitingForPermission: true);
        Assert.True(wow.Rows.All(r => r.CurrentHelp!.Contains("Read my settings")), "WoW: asks to click Read my settings");
    }

    public static void GamesSenseiWillNotChangeShowANoticeWithTheReason()
    {
        var noChange = new[] { "valorant", "league-of-legends", "call-of-duty", "roblox", "helldivers-2",
                               "thehunter-call-of-the-wild", "mafia", "world-of-warcraft", "genshin-impact",
                               "honkai-star-rail", "zenless-zone-zero", "wardogs",
                               // 1.1.0
                               "smite", "starfield", "morrowind", "fallout-76", "skyrim-legendary",
                               "cod-modern-warfare-4", "cod-black-ops-7", "cod-black-ops-6", "cod-warzone", "cod-modern-warfare-3", "cod-modern-warfare-2",
                               "rainbow-six-siege", "cyberpunk-2077", "crimson-desert" };
        foreach (var id in noChange)
        {
            var data = Load(id);
            Assert.True(data.NoChanges, id + " is a no-change game");
            Assert.True(!string.IsNullOrWhiteSpace(data.ReadOnlyReason), id + " has its own reason");
            var text = GameSettingsAdapter.Disclaimer(data)!;
            Assert.True(text.StartsWith(data.ReadOnlyReason!) && text.EndsWith(GameSettingsAdapter.DisclaimerRule), id + " notice text");
            Assert.True(!data.Notes.Any(n => data.ReadOnlyReason!.Contains(n) || n.Contains(data.ReadOnlyReason!)), id + " reason is not repeated in the notes");
        }

        var index = GameIndex.FromJson(File.ReadAllText(Assert.DataPath("games", "index.json")));
        foreach (var game in index.Games.Where(g => !noChange.Contains(g.Id)))
            Assert.True(GameSettingsAdapter.Disclaimer(Load(game.Id)) is null, game.Id + " has no notice");

        var plan = new SettingsSensei.Core.Plan.GamePlan { Goal = SettingsSensei.Core.Plan.Goal.Middle, TargetFps = 60, Rows = [] };
        var adapted = GameSettingsAdapter.Adapt(plan, "VALORANT", Load("valorant"), null, null);
        Assert.True(adapted.Disclaimer is not null && adapted.Disclaimer.Contains("Riot"), "plan carries the notice");
    }
}
