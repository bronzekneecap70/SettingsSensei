using System.Text.Json;
using SettingsSensei.Core.Dojo;

namespace SettingsSensei.Core.Tests;

public static class DojoTests
{
    private static string Root()
    {
        var dir = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(dir, "data", "games", "templates"))) dir = Path.GetDirectoryName(dir)!;
        return dir;
    }

    private static SettingDojo Load() => SettingDojo.FromJson(File.ReadAllText(Path.Combine(Root(), "data", "games", "templates", "setting-dojo.json")));

    public static void EveryGameRowHasALesson()
    {
        var dojo = Load();
        foreach (var file in Directory.GetFiles(Path.Combine(Root(), "data", "games", "settings"), "*.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            if (!doc.RootElement.TryGetProperty("settings", out var settings)) continue;
            foreach (var s in settings.EnumerateArray())
            {
                var row = s.GetProperty("row").GetString()!;
                Assert.True(dojo.Find(row) is not null, $"no Dojo lesson for '{row}' ({Path.GetFileName(file)})");
            }
        }
    }

    public static void EveryPlanRowHasALesson()
    {
        var dojo = Load();
        foreach (var row in new[] { "Resolution", "Upscaling", "Frame generation", "Ray tracing", "Latency mode", "V-Sync",
                     "Frame rate limit", "Display mode", "HDR (in game)", "Brightness and contrast", "Motion blur" })
            Assert.True(dojo.Find(row) is not null, "no Dojo lesson for " + row);
    }

    public static void LessonsAreComplete()
    {
        var costs = new[] { "Very high", "High", "Medium", "Low", "Very low" };
        foreach (var e in Load().Entries)
        {
            Assert.True(e.What.Length > 10 && e.Low.Length > 3 && e.High.Length > 3 && e.Tip.Length > 10, "short text in " + e.Row);
            Assert.True(costs.Contains(e.Cost), $"cost '{e.Cost}' in {e.Row}");
            Assert.True(e.Scene.Length > 0, "scene in " + e.Row);
        }
    }

    public static void FindsAliasAndHead()
    {
        var dojo = Load();
        Assert.Equal("Shadows", dojo.Find("Dynamic shadows")?.Row, "alias");
        Assert.Equal("Shadows", dojo.Find("Shadows (sun)")?.Row, "head");
        Assert.True(dojo.Find("Something new") is null, "unknown");
    }
}
