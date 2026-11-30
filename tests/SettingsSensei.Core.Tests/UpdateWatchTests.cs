using SettingsSensei.Core.GameData;

namespace SettingsSensei.Core.Tests;

public static class UpdateWatchTests
{
    private static AppliedLine Line(string setting, string value, params (string Key, string Value)[] values) =>
        new(setting, value, values.ToDictionary(v => v.Key, v => v.Value));

    private static AppliedSettings OneGame()
    {
        var s = new AppliedSettings();
        s.Remember("cs2", "Counter-Strike 2", @"C:\game\video.txt", new[]
        {
            Line("Shadows", "Low", ("shadow_quality", "0")),
            Line("Anti-aliasing", "4x", ("msaa_samples", "4"), ("msaa_mode", "1")),
        }, new DateTime(2026, 11, 30));
        return s;
    }

    public static void NothingChangedGivesNoLines()
    {
        var game = OneGame().Find("CS2")!;
        var file = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            { ["SHADOW_QUALITY"] = " 0 ", ["msaa_samples"] = "4.0", ["msaa_mode"] = "1", ["other"] = "9" };
        Assert.Equal(0, game.ChangedLines(file).Count);
    }

    public static void ChangedOrMissingValueIsFound()
    {
        var game = OneGame().Find("cs2")!;
        var file = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["shadow_quality"] = "2", ["msaa_samples"] = "4" };
        var changed = game.ChangedLines(file);
        Assert.Equal(2, changed.Count);
        Assert.Equal("Shadows", changed[0].Setting);
        Assert.Equal("Anti-aliasing", changed[1].Setting, "missing msaa_mode counts as changed");
    }

    public static void NextApplyReplacesTheSameSettingAndKeepsOthers()
    {
        var s = OneGame();
        s.Remember("cs2", "Counter-Strike 2", @"C:\game\video.txt", new[] { Line("Shadows", "High", ("shadow_quality", "3")) }, DateTime.Now);
        var game = s.Find("cs2")!;
        Assert.Equal(2, game.Lines.Count);
        Assert.Equal("3", game.AllValues()["shadow_quality"]);
        Assert.Equal(1, s.Games.Count);
    }

    public static void OtherFileStartsANewRecord()
    {
        var s = OneGame();
        s.Remember("cs2", "Counter-Strike 2", @"D:\other\video.txt", new[] { Line("Shadows", "High", ("shadow_quality", "3")) }, DateTime.Now);
        Assert.Equal(1, s.Find("cs2")!.Lines.Count);
    }

    public static void ForgetRemovesTheGame()
    {
        var s = OneGame();
        Assert.True(s.Forget("CS2"), "forget");
        Assert.True(s.Find("cs2") is null, "gone");
        Assert.True(!s.Forget("cs2"), "forget twice");
    }

    public static void SavesAndReadsBack()
    {
        var back = AppliedSettings.FromJson(OneGame().ToJson());
        var game = back.Find("cs2")!;
        Assert.Equal(2, game.Lines.Count);
        Assert.Equal("4", game.AllValues()["MSAA_SAMPLES"], "keys ignore case after reading");
    }

    public static void BrokenFileGivesEmptyList()
    {
        Assert.Equal(0, AppliedSettings.FromJson("{ not json").Games.Count);
        Assert.Equal(0, AppliedSettings.FromJson(null).Games.Count);
        Assert.Equal(0, AppliedSettings.FromJson("{\"Games\":[{\"GameId\":\"x\",\"FilePath\":\"\",\"Lines\":[]}]}").Games.Count);
    }
}
