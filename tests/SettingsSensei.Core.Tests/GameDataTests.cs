using SettingsSensei.Core.GameData;
using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.Core.Tests;

public static class GameDataTests
{
    private const string Cs2Video = "\"VideoConfig\"\n{\n" +
        "\t\"setting.defaultres\"\t\t\"1920\"\n" +
        "\t\"setting.fullscreen\"\t\t\"0\"\n" +
        "\t\"setting.nowindowborder\"\t\t\"1\"\n" +
        "\t\"setting.mat_vsync\"\t\t\"0\"\n" +
        "\t\"setting.msaa_samples\"\t\t\"4\"\n" +
        "\t\"setting.r_csgo_cmaa_enable\"\t\t\"0\"\n" +
        "\t\"setting.videocfg_shadow_quality\"\t\t\"3\"\n" +
        "\t\"setting.videocfg_ao_detail\"\t\t\"3\"\n" +
        "\t\"setting.shaderquality\"\t\t\"1\"\n" +
        "\t\"setting.r_low_latency\"\t\t\"1\"\n" +
        "}\n";

    private static GameSettingsData Cs2() =>
        GameSettingsData.FromJson(File.ReadAllText(Assert.DataPath("games", "settings", "counter-strike-2.json")));

    /// <summary>The app finds a game's data by its id in index.json, so file name, id and index must agree.</summary>
    public static void EverySettingsFileMatchesAGameInTheIndex()
    {
        var index = GameIndex.FromJson(File.ReadAllText(Assert.DataPath("games", "index.json")));
        var folder = Path.GetDirectoryName(Assert.DataPath("games", "settings", "x.json"))!;
        var files = Directory.GetFiles(folder, "*.json");
        Assert.True(files.Length > 0, "settings files exist");
        foreach (var file in files)
        {
            var data = GameSettingsData.Load(Path.GetFileNameWithoutExtension(file), path => File.ReadAllText(Assert.DataPath(path.Split('/'))));
            Assert.Equal(Path.GetFileNameWithoutExtension(file), data.Id, "file name = id");
            Assert.True(index.Games.Any(g => g.Id == data.Id), $"{data.Id} is in index.json");
            foreach (var s in data.Settings)
                foreach (var name in (s.Levels?.Values ?? Enumerable.Empty<string>())
                         .Concat(s.Goals?.Values ?? Enumerable.Empty<string>())
                         .Concat(s.Upscale?.Values ?? Enumerable.Empty<string>()))
                    Assert.True(s.Options.ContainsKey(name), $"{data.Id}: {s.Row} uses unknown option {name}");
        }
    }

    public static void KeyValuesReadAndWriteKeepTheRestOfTheFile()
    {
        var values = ConfigText.Read(Cs2Video, ConfigFormat.KeyValues);
        Assert.Equal("4", values["setting.msaa_samples"]);

        var changed = ConfigText.Write(Cs2Video, ConfigFormat.KeyValues, new Dictionary<string, string>
        {
            ["setting.msaa_samples"] = "0",
            ["setting.new_key"] = "7",
        });
        var after = ConfigText.Read(changed, ConfigFormat.KeyValues);
        Assert.Equal("0", after["setting.msaa_samples"]);
        Assert.Equal("7", after["setting.new_key"], "missing key is added");
        Assert.Equal("1920", after["setting.defaultres"], "other keys stay");
        Assert.True(changed.Contains("\t\"setting.msaa_samples\"\t\t\"0\""), "same layout");
        Assert.True(changed.TrimEnd().EndsWith("}"), "new key goes inside the braces");
        Assert.Equal(Cs2Video.Split('\n').Length + 1, changed.Split('\n').Length, "one line added");
    }

    public static void IniWritesOnlyInTheSection()
    {
        var ini = "[Display]\r\niShadowMapResolution=2048\r\nfShadowDistance=3000.0000\r\n\r\n[Grass]\r\niMinGrassSize=20\r\n";
        var changed = ConfigText.Write(ini, ConfigFormat.Ini, new Dictionary<string, string>
        {
            ["iShadowMapResolution"] = "1024",
            ["bNewKey"] = "1",
        }, "Display");
        var display = ConfigText.Read(changed, ConfigFormat.Ini, "Display");
        Assert.Equal("1024", display["iShadowMapResolution"]);
        Assert.Equal("1", display["bNewKey"], "added in [Display]");
        Assert.Equal("20", ConfigText.Read(changed, ConfigFormat.Ini, "Grass")["iMinGrassSize"], "other section stays");
        Assert.True(changed.Contains("\r\n"), "Windows line ends stay");
    }

    public static void ColonFormatReadsAndWrites()
    {
        var text = "version:3955\nrenderDistance:12\ngraphicsMode:1\n";
        var changed = ConfigText.Write(text, ConfigFormat.ColonKeyValue, new Dictionary<string, string> { ["renderDistance"] = "16" });
        Assert.Equal("16", ConfigText.Read(changed, ConfigFormat.ColonKeyValue)["renderDistance"]);
        Assert.Equal("1", ConfigText.Read(changed, ConfigFormat.ColonKeyValue)["graphicsMode"]);
    }

    public static void Cs2PlanUsesTheGameNamesAndCurrentValues()
    {
        var plan = PlanEngine.Build(new PlanInput
        {
            Goal = Goal.FrameRate,
            GameName = "Counter-Strike 2",
            Gpu = new GpuModel { Name = "RTX 4080 Super", Vendor = GpuVendor.Nvidia, VramGb = 16, Perf = 80 },
            VramGb = 16,
            Native = new Resolution(2560, 1440),
            RefreshHz = 240,
            Estimate = Cs2().Estimate!.ToEstimate(),
        });
        var values = ConfigText.Read(Cs2Video, ConfigFormat.KeyValues);
        var adapted = GameSettingsAdapter.Adapt(plan, "Counter-Strike 2", Cs2(), values, "cs2_video.txt", GpuVendor.Nvidia);

        PlanRow Row(string name) => Assert.NotNull(adapted.Rows.FirstOrDefault(r => r.Setting == name), name);

        var shadows = Row("Global shadow quality");
        Assert.Equal("Very High", shadows.Current);
        Assert.Equal("High", shadows.Suggested, "CS2 meta: shadows High");
        Assert.True(shadows.CanApply, "can write shadows");
        Assert.Equal("2", shadows.ApplyValues!["setting.videocfg_shadow_quality"]);

        var aa = Row("Multisampling anti-aliasing mode");
        Assert.Equal("4x MSAA", aa.Current);
        Assert.Equal("CMAA2", aa.Suggested);

        Assert.Equal("Fullscreen windowed", Row("Display mode").Current);
        Assert.Equal("Enabled + Boost", Row("NVIDIA Reflex Low Latency").Suggested);
        Assert.True(!Row("Wait for vertical sync").CanApply, "already Disabled: nothing to apply");
        Assert.True(!Row("High dynamic range").CanApply, "read-only line");
        Assert.True(adapted.Rows.All(r => r.Setting != "Ray tracing" && r.Setting != "Foliage and grass"), "lines CS2 does not have are gone");

        var changes = GameSettingsAdapter.Changes(adapted.Rows.Where(r => r.CanApply));
        Assert.Equal("0", changes["setting.msaa_samples"]);
        Assert.Equal("1", changes["setting.r_csgo_cmaa_enable"]);
        Assert.True(!changes.ContainsKey("setting.defaultres"), "never touches the resolution");
    }

    public static void Cs2WithoutFileOrNvidia()
    {
        var plan = PlanEngine.Build(new PlanInput
        {
            Goal = Goal.Quality,
            GameName = "Counter-Strike 2",
            Gpu = new GpuModel { Name = "RX 7800 XT", Vendor = GpuVendor.Amd, VramGb = 16, Perf = 55 },
            VramGb = 16,
            Native = new Resolution(2560, 1440),
            RefreshHz = 165,
        });
        var adapted = GameSettingsAdapter.Adapt(plan, "Counter-Strike 2", Cs2(), null, "cs2_video.txt", GpuVendor.Amd);
        Assert.True(adapted.Rows.All(r => !r.CanApply), "no file: nothing to apply");
        Assert.True(adapted.Rows.All(r => r.Setting != "NVIDIA Reflex Low Latency"), "no Reflex line on AMD");
        Assert.True(adapted.Notes.Any(n => n.Contains("did not find")), "says the file is missing");
    }
}
