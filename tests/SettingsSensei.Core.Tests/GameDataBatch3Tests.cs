using SettingsSensei.Core.GameData;

namespace SettingsSensei.Core.Tests;

/// <summary>Part 4 batch 3: Unreal Engine GameUserSettings.ini games.</summary>
public static class GameDataBatch3Tests
{
    private static readonly string[] Ids =
        { "fortnite", "arc-raiders", "the-finals", "palworld", "grounded", "insurgency-sandstorm", "deadzone-rogue", "wardogs" };

    private const string Ini =
        "[/Script/Engine.GameUserSettings]\r\n" +
        "bUseVSync=True\r\n" +
        "ResolutionSizeX=2560\r\n" +
        "FullscreenMode=1\r\n" +
        "LastConfirmedFullscreenMode=1\r\n" +
        "PreferredFullscreenMode=1\r\n" +
        "\r\n" +
        "[ScalabilityGroups]\r\n" +
        "sg.ResolutionQuality=100.000000\r\n" +
        "sg.ShadowQuality=3\r\n" +
        "sg.FoliageQuality=2\r\n";

    private static GameSettingsData Load(string id) =>
        GameSettingsData.Load(id, path => File.ReadAllText(Assert.DataPath(path.Split('/'))));

    public static void UnrealFilesReadTheScalabilityGroups()
    {
        var data = Load("fortnite");
        var values = ConfigText.Read(Ini, ConfigFormat.Ini);
        Assert.Equal("Epic", GameSettingsAdapter.CurrentOption(data.Settings.Single(s => s.Row == "Shadows"), values));
        Assert.Equal("High", GameSettingsAdapter.CurrentOption(data.Settings.Single(s => s.Row == "Foliage and grass"), values));
        Assert.Equal("Windowed fullscreen", GameSettingsAdapter.CurrentOption(data.Settings.Single(s => s.Row == "Display mode"), values));
        Assert.Equal("On", GameSettingsAdapter.CurrentOption(data.Settings.Single(s => s.Row == "V-Sync"), values));
    }

    public static void UnrealWriteChangesOnlyTheGivenKeys()
    {
        var changed = ConfigText.Write(Ini, ConfigFormat.Ini, new Dictionary<string, string>
        {
            ["[ScalabilityGroups]sg.ShadowQuality"] = "1",
            ["bUseVSync"] = "False",
            ["[ScalabilityGroups]sg.TextureQuality"] = "2",
        });
        var after = ConfigText.Read(changed, ConfigFormat.Ini);
        Assert.Equal("1", after["[ScalabilityGroups]sg.ShadowQuality"]);
        Assert.Equal("False", after["bUseVSync"]);
        Assert.Equal("2", after["[ScalabilityGroups]sg.TextureQuality"], "missing key added to its section");
        Assert.Equal("100.000000", after["[ScalabilityGroups]sg.ResolutionQuality"], "resolution scale stays");
        Assert.Equal("2560", after["ResolutionSizeX"], "resolution stays");
    }

    public static void Batch3NeverWritesResolutionAndWardogsIsReadOnly()
    {
        foreach (var id in Ids)
        {
            var data = Load(id);
            Assert.True(data.Config is { Format: ConfigFormat.Ini, Location: "localappdata" } && data.Config.Processes.Count > 0, id + " file and processes");
            var keys = data.Settings.SelectMany(s => s.Options.Values).SelectMany(o => o.Keys).Select(k => ConfigText.SplitKey(k).Key).ToList();
            Assert.True(keys.All(k => !k.Contains("Resolution", StringComparison.OrdinalIgnoreCase)), id + " never writes resolution or resolution scale");
            var writable = data.Settings.Any(s => !s.ReadOnly && s.Options.Values.Any(o => o.Count > 0));
            Assert.True(id == "wardogs" ? !writable : writable, id + (id == "wardogs" ? " is read-only (publisher rule)" : " has writable lines"));
        }
    }
}
