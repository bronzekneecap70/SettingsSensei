using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.Core.Tests;

/// <summary>"What to expect" and the PCGamingWiki tips for games without data.</summary>
public static class Part5Tests
{
    private const string Wikitext = """
        {{Infobox game}}
        ===Video===
        {{Video
        |wsgf link       = 
        |widescreen resolution = true
        |upscaling       = true
        |upscaling tech  = [[DLSS]] 3, {{term|FSR}} 2.2
        |upscaling notes = See [[Glossary:Upscaling|upscaling]].
        |vsync           = true
        |60 fps          = true
        |120 fps         = false
        |120 fps notes   = Capped at 60 FPS.
        |hdr             = unknown
        |ray tracing     = false
        }}
        """;

    public static void PcgwVideoTemplateIsRead()
    {
        var info = PcgwInfo.Parse("Some Game", Wikitext);
        Assert.Equal(true, info.Upscaling);
        Assert.Equal(false, info.RayTracing);
        Assert.Equal(60, info.FpsCap);
        Assert.True(info.Hdr is null, "unknown is not a yes or no");
        Assert.Equal("DLSS 3, FSR 2.2", info.UpscalingTech, "tech");
        Assert.Equal("https://www.pcgamingwiki.com/wiki/Some_Game", info.PageUrl);

        var estimate = info.ToEstimate(GameCategory.Story);
        Assert.True(!estimate.RayTracing && estimate.Upscaling, "flags");
        Assert.Equal(60, estimate.FpsCap);
        Assert.True(info.Notes().Any(n => n.Contains("can be wrong")), "says the wiki can be wrong");
    }

    public static void PcgwWithoutAVideoTemplateGivesNoFlags()
    {
        var info = PcgwInfo.Parse("Empty", "No template here.");
        Assert.True(info.Upscaling is null && info.FpsCap is null, "nothing known");
        var e = info.ToEstimate(null);
        Assert.True(e.Upscaling && e.RayTracing && e.FpsCap is null, "unknown keeps the general plan");
    }

    public static void WhatToExpectDescribesThePlan()
    {
        var catalog = GpuCatalog.FromJson(File.ReadAllText(Assert.DataPath("hardware", "gpus.json")));
        var input = new PlanInput
        {
            Goal = Goal.FrameRate, GameName = "Test", Category = GameCategory.Competitive,
            Gpu = catalog.Match("RTX 4070"), VramGb = 12, Native = new Resolution(2560, 1440), RefreshHz = 240,
        };
        var plan = PlanEngine.Build(input);
        var lines = WhatToExpect.Build(plan, input);
        Assert.True(lines[0].Text.Contains("FPS"), "starts with FPS");
        Assert.True(lines.Any(l => l.Text.Contains("input lag")), "frame rate goal: input lag line");
        Assert.True(lines.Any(l => l.Text.Contains("less fog")), "META fog line");
        Assert.True(lines.Last().Text.Contains("native resolution"), "ends with what stays");

        var noGpu = WhatToExpect.Build(PlanEngine.Build(input with { Gpu = null }), input with { Gpu = null });
        Assert.True(noGpu[0].Text.Contains("cannot estimate"), "no GPU: no number");

        var dropped = WhatToExpect.Build(plan, input, new[] { "Volumetrics (fog, clouds)" });
        Assert.True(!dropped.Any(l => l.Text.Contains("fog")), "dropped lines are not described");
    }
}
