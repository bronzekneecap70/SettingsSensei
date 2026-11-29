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

        var details = PcgwSearch.ParseDetails("""
            {"cargoquery":[{"title":{"Page":"Cyberpunk 2077","Released":"2020-12-10;2023-09-26","Publishers":"Company:CD Projekt,Company:Other"}},
                           {"title":{"Page":"No Data","Released":"","Publishers":""}}]}
            """);
        Assert.Equal(2020, details["Cyberpunk 2077"].Year ?? 0);
        Assert.Equal("CD Projekt", details["Cyberpunk 2077"].Publisher ?? "");
        Assert.True(details["No Data"].Year is null && details["No Data"].Publisher is null, "empty fields");
        Assert.Equal(0, PcgwSearch.ParseTitles("not json").Count);
        Assert.Equal(0, PcgwSearch.ParseDetails("{\"error\":1}").Count);
    }

    public static void DetailsUrlSendsOnlyTitles()
    {
        var url = PcgwSearch.DetailsUrl(new[] { "Cyberpunk 2077", "Bad \"Title\"" });
        Assert.True(url.StartsWith(PcgwInfo.Site), "only PCGamingWiki");
        Assert.True(url.Contains("Cyberpunk%202077") && !url.Contains("Bad"), "titles with quotes are left out");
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
