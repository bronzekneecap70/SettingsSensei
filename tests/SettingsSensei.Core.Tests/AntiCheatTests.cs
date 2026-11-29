using SettingsSensei.Core.AntiCheat;

namespace SettingsSensei.Core.Tests;

public static class AntiCheatTests
{
    private static AntiCheatFile Data() =>
        AntiCheatFile.FromJson(File.ReadAllText(Assert.DataPath("anticheat", "requirements.json")));

    private static readonly SecurityStatus Ready = new()
    {
        WindowsBuild = 26200, WindowsVersion = "25H2", Uefi = true, Tpm20 = true, SecureBoot = true,
        Iommu = true, Vbs = true, Hvci = true,
    };

    private static AntiCheatResult Result(SecurityStatus s, string id) =>
        AntiCheatEvaluator.Evaluate(s, Data().AntiCheats.Single(a => a.Id == id));

    public static void DataLoadsWithLinks()
    {
        var data = Data();
        Assert.Equal(4, data.AntiCheats.Count);
        Assert.True(data.AntiCheats.All(a => a.HelpUrl.StartsWith("https://")), "official links");
    }

    public static void ReadyPcPassesEverything()
    {
        foreach (var r in AntiCheatEvaluator.Evaluate(Ready, Data()))
        {
            Assert.Equal(CheckState.Pass, r.State, r.AntiCheat.Name);
            Assert.True(r.Groups.All(g => g.State == CheckState.Pass), r.AntiCheat.Name + " groups");
        }
    }

    public static void SecureBootOffFailsTheGamesThatNeedIt()
    {
        var pc = Ready with { SecureBoot = false };
        Assert.Equal(CheckState.Fail, Result(pc, "javelin").State);
        Assert.Equal(CheckState.Fail, Result(pc, "faceit").State);
        Assert.Equal(CheckState.Fail, Result(pc, "ricochet").State);
        Assert.Equal(CheckState.Fail, Result(pc, "vanguard").State, "Windows 11 needs Secure Boot for Vanguard");
    }

    public static void VanguardOnWindows10HasNoTpmRule()
    {
        var win10 = Ready with { WindowsBuild = 19045, WindowsVersion = "22H2", Tpm20 = false, SecureBoot = false };
        var r = Result(win10, "vanguard");
        Assert.Equal(CheckState.Pass, r.State, "basic Vanguard on Windows 10");
        Assert.Equal(CheckState.Fail, r.Groups.Single(g => g.Name != "Required").State, "Pre-Check needs 25H2");
        Assert.Equal(CheckState.Fail, Result(win10, "faceit").State, "FACEIT needs Windows 11");
    }

    public static void OptionalModeDoesNotChangeTheOverallResult()
    {
        var noIommu = Ready with { Iommu = false, Hvci = null };
        var r = Result(noIommu, "vanguard");
        Assert.Equal(CheckState.Pass, r.State);
        var pre = r.Groups.Single(g => g.Name.StartsWith("Vanguard Pre-Check"));
        Assert.Equal(CheckState.Fail, pre.State);
        Assert.True(pre.Url?.StartsWith("https://") == true, "Pre-Check link");
    }

    public static void UnreadableValuesSayCheckManually()
    {
        var unknown = new SecurityStatus { WindowsBuild = 26200 };
        var r = Result(unknown, "ricochet");
        Assert.Equal(CheckState.Unknown, r.State);
        Assert.True(r.Groups[0].Results.Any(x => x.Detail.Contains("Check manually")), "manual check text");
        Assert.Equal(CheckState.Fail, Result(new SecurityStatus { WindowsBuild = 22631, Uefi = false }, "javelin").State, "legacy BIOS");
    }

    public static void TpmNotReadyFromDeepCheckFails()
    {
        Assert.Equal(CheckState.Fail, Result(Ready with { TpmReady = false }, "ricochet").State);
    }
}
