using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.Core.Tests;

/// <summary>Version 1.1.0: Meta and Highest quality goals, reasons on lines Sensei cannot change.</summary>
public static class Update11Tests
{
    private static readonly Lazy<GpuCatalog> Catalog = new(() =>
        GpuCatalog.FromJson(File.ReadAllText(Assert.DataPath("hardware", "gpus.json"))));

    private static PlanInput Input(Goal goal, string gpu) => new()
    {
        Goal = goal,
        GameName = "Test Game",
        Gpu = Catalog.Value.Match(gpu),
        VramGb = Catalog.Value.Match(gpu)?.VramGb ?? 8,
        Native = new Resolution(2560, 1440),
        RefreshHz = 240,
    };

    private static PlanRow Row(GamePlan plan, string name) =>
        Assert.NotNull(plan.Rows.FirstOrDefault(r => r.Setting == name), "row " + name);

    public static void MetaUsesProSettingsWithoutTarget()
    {
        var plan = PlanEngine.Build(Input(Goal.Meta, "NVIDIA GeForce GTX 1650"));
        Assert.True(!plan.HardwareLimited, "Meta never asks to lower a target");
        Assert.Equal("Low", Row(plan, "Shadows").Suggested);
        Assert.Equal("Off", Row(plan, "Frame generation").Suggested);
        Assert.Equal("Off (native)", Row(plan, "Upscaling").Suggested);
        Assert.True(plan.Notes[0].Contains("does not recommend"), "warning first");
    }

    public static void HighestUsesEverythingAtMaximum()
    {
        var plan = PlanEngine.Build(Input(Goal.Highest, "NVIDIA GeForce GTX 1650"));
        Assert.True(!plan.HardwareLimited, "Highest never asks to lower a target");
        Assert.Equal("Ultra", Row(plan, "Shadows").Suggested);
        Assert.Equal("Ultra", Row(plan, "Textures").Suggested);
        Assert.True(Row(plan, "Upscaling").Suggested.Contains("Native AA"), "native anti-aliasing, no upscaling");
        Assert.True(plan.Notes[0].Contains("does not recommend"), "warning first");
        Assert.True(PlanEngine.FixedWarning(Goal.Quality) is null, "normal goals have no warning");
    }

    public static void LinesWithoutDataSayWhySenseiCannotChangeThem()
    {
        var plan = PlanEngine.Build(Input(Goal.Middle, "NVIDIA GeForce RTX 4080 SUPER"));
        Assert.True(plan.Rows.All(r => !r.CanApply && r.ApplyHelp is { Length: > 0 }), "every line has a reason");
    }
}
