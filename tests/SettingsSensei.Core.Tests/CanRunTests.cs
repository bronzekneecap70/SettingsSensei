using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.Core.Tests;

public static class CanRunTests
{
    private static readonly Lazy<GpuCatalog> Catalog = new(() =>
        GpuCatalog.FromJson(File.ReadAllText(Assert.DataPath("hardware", "gpus.json"))));

    private const string Page = """
        {{System requirements
        |OSfamily = Windows
        |minOS    = 10
        |minRAM   = 8 GB
        |minGPU   = [[Nvidia]] GeForce GTX 1060
        |minGPU2  = AMD Radeon RX 580
        |recRAM   = 16 GB
        |recGPU   = Nvidia GeForce RTX 2070
        |recGPU2  = AMD Radeon RX 5700 XT
        }}
        {{System requirements
        |OSfamily = OS X
        |minGPU   = Apple M1
        }}
        """;

    private static PlanInput Input(string gpu) => new()
    {
        Goal = Goal.Middle,
        GameName = "Test Game",
        Gpu = Catalog.Value.Match(gpu),
        VramGb = Catalog.Value.Match(gpu)?.VramGb ?? 8,
        Native = new Resolution(1920, 1080),
        RefreshHz = 144,
    };

    public static void ReadsWindowsRequirements()
    {
        var req = Assert.NotNull(SystemRequirements.Parse(Page), "requirements");
        Assert.Equal("GeForce GTX 1060", req.MinGpus[0].Replace("Nvidia ", ""));
        Assert.Equal(2, req.RecGpus.Count);
        Assert.Equal(8.0, req.MinRamGb ?? 0);
        Assert.Equal(16.0, req.RecRamGb ?? 0);
        Assert.True(SystemRequirements.Parse("no template here") is null, "no requirements");
    }

    public static void StrongPcMeetsRecommended()
    {
        var result = CanRun.Check(Input("NVIDIA GeForce RTX 4080 SUPER"), SystemRequirements.Parse(Page), Catalog.Value, 32);
        Assert.True(result.Verdict is RunVerdict.RunsWell or RunVerdict.Good, "verdict " + result.Verdict);
        Assert.True(result.Lines.Any(l => l.Contains("meets the recommended")), "recommended line");
        Assert.True(result.Lines.Last() == CanRun.NotAPromise, "not a promise");
        Assert.Equal(3, result.Goals.Count);
    }

    public static void WeakPcIsUnderMinimum()
    {
        var result = CanRun.Check(Input("NVIDIA GeForce GTX 1050 Ti"), SystemRequirements.Parse(Page), Catalog.Value, 4);
        Assert.Equal(RunVerdict.TooWeak, result.Verdict);
        Assert.True(result.Lines.Any(l => l.Contains("under the minimum")), "gpu line");
        Assert.True(result.Lines.Any(l => l.Contains("needs at least 8 GB")), "ram line");
    }

    public static void UnknownCardGivesNoVerdict()
    {
        var result = CanRun.Check(Input("Mystery GPU 9000"), null, Catalog.Value, 16);
        Assert.Equal(RunVerdict.Unknown, result.Verdict);
    }
}
