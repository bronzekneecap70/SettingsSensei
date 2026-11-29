using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.Core.Tests;

/// <summary>The new "Can I run it?" page: colors, own target, Sensei's mood, auto-fill data.</summary>
public static class CanRunPageTests
{
    private static readonly Lazy<GpuCatalog> Catalog = new(() =>
        GpuCatalog.FromJson(File.ReadAllText(Assert.DataPath("hardware", "gpus.json"))));

    private static PlanInput Input(string gpu) => new()
    {
        Goal = Goal.Middle,
        GameName = "Test Game",
        Gpu = Catalog.Value.Match(gpu),
        VramGb = Catalog.Value.Match(gpu)?.VramGb ?? 8,
        Native = new Resolution(1920, 1080),
        RefreshHz = 144,
    };

    public static void ColorsFollowTargetAnd60()
    {
        Assert.Equal(FpsColor.Green, new GoalCheck(Goal.Middle, 144, 150).Color);
        Assert.Equal(FpsColor.Yellow, new GoalCheck(Goal.Middle, 144, 90).Color);
        Assert.Equal(FpsColor.Yellow, new GoalCheck(Goal.Middle, 144, 60).Color);
        Assert.Equal(FpsColor.Red, new GoalCheck(Goal.Middle, 144, 59).Color);
        Assert.Equal(FpsColor.Unknown, new GoalCheck(Goal.Middle, 144, null).Color);
    }

    public static void OwnTargetIsUsedForEveryGoal()
    {
        var result = CanRun.Check(Input("GeForce RTX 4070"), null, Catalog.Value, 32, customTarget: 90);
        Assert.Equal(90, result.CustomTarget ?? 0);
        Assert.True(result.Goals.All(g => g.TargetFps == 90), "every goal uses 90");
        var normal = CanRun.Check(Input("GeForce RTX 4070"), null, Catalog.Value, 32);
        Assert.True(normal.CustomTarget is null, "no own target");
    }

    public static void MiddleGoalDecidesTheMood()
    {
        var strong = CanRun.Check(Input("GeForce RTX 4090"), null, Catalog.Value, 32);
        Assert.Equal(strong.Goals.First(g => g.Goal == Goal.Middle).Color, strong.Mood);
        var none = CanRun.Check(Input("No such card 123"), null, Catalog.Value, 32);
        Assert.Equal(FpsColor.Unknown, none.Mood);
    }

    public static void LinesFillGameFpsAndTarget()
    {
        foreach (var line in CanRunLines.Green.Concat(CanRunLines.Yellow).Concat(CanRunLines.Red))
        {
            var text = CanRunLines.Fill(line, "Cyberpunk 2077", 88, 144);
            Assert.True(!text.Contains('{'), "no placeholder left: " + line);
        }
        Assert.True(CanRunLines.Green.Length >= 5 && CanRunLines.Yellow.Length >= 5 && CanRunLines.Red.Length >= 5, "five lines each");
    }

    public static void ReadsWikiTitlesAndDetails()
    {
        var titles = PcgwSearch.ParseTitles("""["cyber",["Cyberpunk 2077","Cyberpunk 2020"],["",""],["u1","u2"]]""");
        Assert.Equal(2, titles.Count);
        Assert.Equal("Cyberpunk 2077", titles[0]);

        Assert.Equal(0, PcgwSearch.ParseTitles("not json").Count);
    }

    public static void ReadsYearAndPublisherFromTheInfobox()
    {
        const string wiki = "{{Infobox game\n|developers   = \n{{Infobox game/row/developer|CD Projekt Red}}\n" +
                            "|publishers   = \n{{Infobox game/row/publisher|CD Projekt}}\n|release dates= \n" +
                            "{{Infobox game/row/date|PlayStation 4|1 Jan 2019}}\n{{Infobox game/row/date|Windows|December 10, 2020}}\n}}";
        var (year, publisher) = PcgwSearch.FromWikitext(wiki);
        Assert.Equal(2020, year ?? 0);
        Assert.Equal("CD Projekt", publisher ?? "");

        // No publisher: the developer. Answer in the API format.
        var json = """{"query":{"pages":{"1":{"title":"Cyber Agent","revisions":[{"slots":{"main":{"*":"{{Infobox game/row/developer|BambuseaeGames}}\n|publishers   = \n{{Infobox game/row/date|Windows|9 Jun 2020}}"}}}]}}}}""";
        var parsed = PcgwSearch.ParseInfobox(json);
        Assert.Equal(2020, parsed.Year ?? 0);
        Assert.Equal("BambuseaeGames", parsed.Publisher ?? "");
        Assert.True(PcgwSearch.ParseInfobox("{}").Year is null, "empty answer");
    }

    public static void InfoboxUrlSendsOnlyTheTitle()
    {
        var url = PcgwSearch.InfoboxUrl("Cyberpunk 2077");
        Assert.True(url.StartsWith(PcgwInfo.Site), "only PCGamingWiki");
        Assert.True(url.Contains("Cyberpunk%202077") && url.Contains("rvsection=0") && !url.Contains("cargo"), "one page, section 0, no Cargo");
    }

    public static void WildcardFindsParts()
    {
        var gpus = new[] { "NVIDIA GeForce RTX 4070 (12 GB)", "NVIDIA GeForce GTX 1080 Ti (11 GB)", "NVIDIA GeForce GTX 1080 (8 GB)", "AMD Radeon RX 7800 XT (16 GB)" };
        var hits = SettingsSensei.Core.Support.OptionSearch.Filter(gpus, "1080");
        Assert.Equal(2, hits.Count);
        Assert.Equal("NVIDIA GeForce GTX 1080 (8 GB)", hits[0]);
        Assert.Equal("AMD Radeon RX 7800 XT (16 GB)", SettingsSensei.Core.Support.OptionSearch.Filter(gpus, "7800xt")[0]);
        Assert.Equal("NVIDIA GeForce RTX 4070 (12 GB)", SettingsSensei.Core.Support.OptionSearch.Filter(gpus, "rtx 70")[0]);
        Assert.Equal(0, SettingsSensei.Core.Support.OptionSearch.Filter(gpus, "voodoo").Count);
        Assert.Equal("144 Hz", SettingsSensei.Core.Support.OptionSearch.Filter(new[] { "60 Hz", "144 Hz", "240 Hz" }, "144")[0]);
    }

    public static void EveryGameHasYearAndPublisher()
    {
        var index = GameIndex.FromJson(File.ReadAllText(Assert.DataPath("games", "index.json")));
        foreach (var g in index.Games.Where(g => !g.HasParts))
        {
            Assert.True(g.Year is >= 1990 and <= 2030, g.Id + " year");
            Assert.True(!string.IsNullOrWhiteSpace(g.Publisher), g.Id + " publisher");
        }
    }
}
