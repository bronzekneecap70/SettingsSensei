using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.Core.Tests;

public static class PlanTests
{
    private static readonly Lazy<GpuCatalog> Catalog = new(() =>
        GpuCatalog.FromJson(File.ReadAllText(Assert.DataPath("hardware", "gpus.json"))));

    private static PlanInput Input(Goal goal, string gpu, int w, int h, int hz, GameCategory? cat, int? target = null) => new()
    {
        Goal = goal,
        GameName = "Test Game",
        Category = cat,
        Gpu = Catalog.Value.Match(gpu),
        VramGb = Catalog.Value.Match(gpu)?.VramGb ?? 8,
        Native = new Resolution(w, h),
        RefreshHz = hz,
        CustomTargetFps = target,
    };

    private static PlanRow Row(GamePlan plan, string name) =>
        Assert.NotNull(plan.Rows.FirstOrDefault(r => r.Setting == name), "row " + name);

    public static void DefaultTargetsFollowTheRules()
    {
        Assert.Equal(240, PlanEngine.DefaultTarget(Goal.FrameRate, 240));
        Assert.Equal(120, PlanEngine.DefaultTarget(Goal.Quality, 240), "quality: 120 FPS");
        Assert.Equal(160, PlanEngine.DefaultTarget(Goal.Middle, 240));
        Assert.Equal(120, PlanEngine.DefaultTarget(Goal.Middle, 144));
        Assert.Equal(60, PlanEngine.DefaultTarget(Goal.Quality, 60), "quality: monitor Hz when lower");
        Assert.Equal(60, PlanEngine.DefaultTarget(Goal.Middle, 60));
    }

    public static void GoalFromCategory()
    {
        Assert.Equal(Goal.FrameRate, PlanEngine.SuggestedGoal(GameCategory.Competitive));
        Assert.Equal(Goal.Quality, PlanEngine.SuggestedGoal(GameCategory.Story));
        Assert.Equal(Goal.Middle, PlanEngine.SuggestedGoal(null));
    }

    public static void StrongPcReachesFrameRateGoalWithoutFrameGeneration()
    {
        var plan = PlanEngine.Build(Input(Goal.FrameRate, "NVIDIA GeForce RTX 4080 SUPER", 2560, 1440, 240, GameCategory.Competitive));
        Assert.True(!plan.HardwareLimited, "should reach the target");
        Assert.True(plan.EstimatedFps >= 225, "near 240 FPS: " + plan.EstimatedFps);
        Assert.Equal("Off", Row(plan, "Frame generation").Suggested);
        Assert.Equal("Off", Row(plan, "Ray tracing").Suggested);
        Assert.Equal("META", Row(plan, "Foliage and grass").Flag);
        Assert.True(Row(plan, "Latency mode").Suggested.Contains("Boost"), "Reflex Boost on NVIDIA");
        Assert.Equal("2560 x 1440 (native)", Row(plan, "Resolution").Suggested);
    }

    public static void QualityGoalUsesRayTracingAndFrameGenerationOnlyWhenTheTargetHolds()
    {
        var plan = PlanEngine.Build(Input(Goal.Quality, "NVIDIA GeForce RTX 4080 SUPER", 2560, 1440, 240, GameCategory.Story));
        Assert.Equal(120, plan.TargetFps);
        Assert.True(plan.EstimatedFps >= 113, "keeps about 120 FPS: " + plan.EstimatedFps);
        var fg = Row(plan, "Frame generation");
        if (fg.Suggested.Contains("On")) Assert.Equal("Upscaling", fg.DependsOn, "DLSS frame generation needs DLSS");
        if (Row(plan, "Ray tracing").Suggested == "On") Assert.Equal("BIG FPS COST", Row(plan, "Ray tracing").Flag);
    }

    public static void WeakPcIsHardwareLimitedAndGetsAReachableNumber()
    {
        var plan = PlanEngine.Build(Input(Goal.Quality, "NVIDIA GeForce GTX 1060", 1920, 1080, 144, GameCategory.Story));
        Assert.True(plan.HardwareLimited, "a GTX 1060 cannot hold 120 FPS in a heavy story game");
        Assert.True(plan.MaxReachableFps is > 0 and < 120, "reachable: " + plan.MaxReachableFps);
        Assert.Equal("Off", Row(plan, "Ray tracing").Suggested);
        Assert.True(plan.Notes.Any(n => n.Contains("Balanced")), "offers Balanced only as a question");
        Assert.True(!Row(plan, "Upscaling").Suggested.Contains("Balanced"), "no Balanced without a yes");
    }

    public static void FrameRateGoalNeverUsesFrameGeneration()
    {
        var plan = PlanEngine.Build(Input(Goal.FrameRate, "NVIDIA GeForce RTX 4060", 2560, 1440, 360, GameCategory.Story));
        Assert.Equal("Off", Row(plan, "Frame generation").Suggested);
    }

    public static void CustomTargetIsUsedAndClamped()
    {
        Assert.Equal(90, PlanEngine.Build(Input(Goal.Middle, "RTX 4070", 2560, 1440, 165, null, 90)).TargetFps);
        Assert.Equal(PlanEngine.MinTarget, PlanEngine.Build(Input(Goal.Middle, "RTX 4070", 2560, 1440, 165, null, 5)).TargetFps);
    }

    public static void UnknownGpuStillGivesAPlanWithoutNumbers()
    {
        var plan = PlanEngine.Build(Input(Goal.Middle, "Mystery GPU 9000", 1920, 1080, 60, null));
        Assert.True(plan.EstimatedFps is null, "no estimate");
        Assert.True(plan.Rows.Count > 10, "rows");
    }

    public static void RowsAreSortedByImpact()
    {
        var plan = PlanEngine.Build(Input(Goal.Middle, "RTX 4070", 2560, 1440, 165, null));
        for (var i = 1; i < plan.Rows.Count; i++)
            Assert.True(plan.Rows[i - 1].Impact >= plan.Rows[i].Impact, "sorted at " + i);
        Assert.True(plan.Rows.All(r => r.Current == "Not read" && r.CurrentHelp is { Length: > 0 }), "no data: Not read, with the reason");
    }

    public static void UpscalerNamesFollowTheCard()
    {
        Assert.Equal("DLSS", PlanEngine.UpscalerName(Catalog.Value.Match("RTX 4070")));
        Assert.Equal("FSR 4", PlanEngine.UpscalerName(Catalog.Value.Match("AMD Radeon RX 9070 XT")));
        Assert.Equal("FSR", PlanEngine.UpscalerName(Catalog.Value.Match("AMD Radeon RX 6600")));
        Assert.Equal("DLAA", PlanEngine.NativeAaName(Catalog.Value.Match("RTX 4070")));
    }
}
