using SettingsSensei.Core.GameData;
using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.Core.Tests;

/// <summary>Part 4 batch 2: Bethesda INI files with several sections, Witcher 3, Minecraft, and FPS caps.</summary>
public static class GameDataBatch2Tests
{
    private const string SkyrimPrefs =
        "[Display]\r\n" +
        "bFull Screen=0\r\n" +
        "bBorderless=1\r\n" +
        "iShadowMapResolution=2048\r\n" +
        "fShadowDistance=4000.0000\r\n" +
        "iSize W=2560\r\n" +
        "\r\n" +
        "[Grass]\r\n" +
        "fGrassStartFadeDistance=7000.0000\r\n" +
        "\r\n" +
        "[Imagespace]\r\n" +
        "bDoDepthOfField=1\r\n";

    private static GameSettingsData Load(string id) =>
        GameSettingsData.FromJson(File.ReadAllText(Assert.DataPath("games", "settings", id + ".json")));

    private static readonly Lazy<GpuCatalog> Catalog = new(() =>
        GpuCatalog.FromJson(File.ReadAllText(Assert.DataPath("hardware", "gpus.json"))));

    public static void IniKeysCanNameTheirSection()
    {
        var values = ConfigText.Read(SkyrimPrefs, ConfigFormat.Ini);
        Assert.Equal("2048", values["[Display]iShadowMapResolution"]);
        Assert.Equal("2048", values["iShadowMapResolution"], "plain key still works");
        Assert.Equal("1", values["[Imagespace]bDoDepthOfField"]);

        var changed = ConfigText.Write(SkyrimPrefs, ConfigFormat.Ini, new Dictionary<string, string>
        {
            ["[Display]iShadowMapResolution"] = "4096",
            ["[Display]bFull Screen"] = "1",
            ["[Grass]fGrassStartFadeDistance"] = "3000.0000",
            ["[Display]iVSyncPresentInterval"] = "1",   // missing: added to [Display]
            ["[Water]bUseWaterReflections"] = "1",      // missing section: added at the end
        });
        var after = ConfigText.Read(changed, ConfigFormat.Ini);
        Assert.Equal("4096", after["[Display]iShadowMapResolution"]);
        Assert.Equal("1", after["[Display]bFull Screen"], "key with a space");
        Assert.Equal("3000.0000", after["[Grass]fGrassStartFadeDistance"]);
        Assert.Equal("1", after["[Display]iVSyncPresentInterval"], "added in its section");
        Assert.Equal("1", after["[Water]bUseWaterReflections"], "new section");
        Assert.Equal("2560", after["[Display]iSize W"], "other lines stay");
        Assert.True(changed.Contains("\r\n") && !changed.Replace("\r\n", "").Contains('\n'), "Windows line ends stay");
        Assert.True(changed.IndexOf("iVSyncPresentInterval") < changed.IndexOf("[Grass]"), "added line is in [Display]");
    }

    public static void SameKeyInTwoSectionsChangesOnlyOne()
    {
        const string text = "[A]\nx=1\n[B]\nx=2\n";
        var changed = ConfigText.Write(text, ConfigFormat.Ini, new Dictionary<string, string> { ["[B]x"] = "9" });
        Assert.Equal("[A]\nx=1\n[B]\nx=9\n", changed);
    }

    public static void SkyrimFileShowsCurrentOptionsAndApplyValues()
    {
        var data = Load("skyrim");
        var values = ConfigText.Read(SkyrimPrefs, ConfigFormat.Ini);
        var shadows = data.Settings.Single(s => s.Row == "Shadows");
        Assert.Equal("High", GameSettingsAdapter.CurrentOption(shadows, values));
        var display = data.Settings.Single(s => s.Row == "Display mode");
        Assert.Equal("Borderless window", GameSettingsAdapter.CurrentOption(display, values));
    }

    public static void FpsCapKeepsTheTargetAndIsNotAHardwareLimit()
    {
        var est = Load("skyrim").Estimate!.ToEstimate();
        var input = new PlanInput
        {
            Goal = Goal.Quality, GameName = "Skyrim", Category = GameCategory.Story,
            Gpu = Catalog.Value.Match("NVIDIA GeForce RTX 3060"), VramGb = 12,
            Native = new Resolution(2560, 1440), RefreshHz = 144, Estimate = est,
        };
        Assert.Equal(60, PlanEngine.TargetFps(input));
        Assert.Equal(60, PlanEngine.TargetFps(input with { CustomTargetFps = 144 }), "own target is capped too");
        var plan = PlanEngine.Build(input);
        Assert.True(!plan.HardwareLimited, "60 FPS is reachable");
        Assert.True(plan.Upscale == Upscale.Native && !plan.RayTracing && !plan.FrameGeneration, "no features the game does not have");
        Assert.True(plan.Notes.Any(n => n.Contains("60 FPS")), "cap note");
    }

    public static void MinecraftOptionsRoundTrip()
    {
        const string text = "version:4435\nrenderDistance:12\nsimulationDistance:12\nenableVsync:true\nparticles:0\nmaxFps:120\n";
        var data = Load("minecraft");
        var values = ConfigText.Read(text, ConfigFormat.ColonKeyValue);
        Assert.Equal("12 chunks", GameSettingsAdapter.CurrentOption(data.Settings.Single(s => s.Row == "View distance"), values));
        var changed = ConfigText.Write(text, ConfigFormat.ColonKeyValue, new Dictionary<string, string> { ["renderDistance"] = "8", ["enableVsync"] = "false" });
        Assert.True(changed.Contains("renderDistance:8\n") && changed.Contains("enableVsync:false\n") && changed.StartsWith("version:4435\n"), "only the two keys change");
    }

    public static void Batch2GamesHaveSettingsFiles()
    {
        foreach (var id in new[] { "skyrim", "fallout-4", "fallout-new-vegas", "the-witcher-3", "minecraft" })
        {
            var data = Load(id);
            Assert.True(data.Config is not null && data.Config.Processes.Count > 0, id + " has a file and a process");
            Assert.True(data.Settings.Any(s => !s.ReadOnly && s.Options.Values.Any(o => o.Count > 0)), id + " has writable lines");
            // Never write the resolution.
            Assert.True(data.Settings.SelectMany(s => s.Options.Values).SelectMany(o => o.Keys)
                .All(k => !k.Contains("iSize", StringComparison.OrdinalIgnoreCase) && !k.Contains("Resolution=", StringComparison.Ordinal)
                          && !string.Equals(ConfigText.SplitKey(k).Key, "Resolution", StringComparison.OrdinalIgnoreCase)), id + " never writes the resolution");
        }
    }
}
