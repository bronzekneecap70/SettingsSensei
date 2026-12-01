using SettingsSensei.Core.Fps;

namespace SettingsSensei.Core.Tests;

public static class FpsCheckTests
{
    public static void SteadyFramesGiveExactFps()
    {
        var stats = FrameStats.FromFrameTimes(Enumerable.Repeat(10.0, 1000))!; // 100 FPS
        Assert.Equal(100.0, stats.AverageFps);
        Assert.Equal(100.0, stats.OnePercentLowFps);
        Assert.Equal(10.0, stats.Seconds);
    }

    public static void OnePercentLowUsesTheSlowestFrames()
    {
        var times = Enumerable.Repeat(10.0, 990).Concat(Enumerable.Repeat(50.0, 10)).ToList(); // 10 slow frames of 1000
        var stats = FrameStats.FromFrameTimes(times)!;
        Assert.Equal(20.0, stats.OnePercentLowFps);
        Assert.Equal(Math.Round(1000 * 1000 / 10400.0, 1), stats.AverageFps);
    }

    public static void PausesAreNotCounted()
    {
        var times = Enumerable.Repeat(10.0, 500).Append(5000.0).Concat(Enumerable.Repeat(10.0, 500));
        var stats = FrameStats.FromFrameTimes(times)!;
        Assert.Equal(1000, stats.Frames);
        Assert.Equal(100.0, stats.AverageFps);
    }

    public static void TooFewFramesIsNoResult()
    {
        Assert.True(FrameStats.FromFrameTimes(Enumerable.Repeat(10.0, 20)) is null, "20 frames");
    }

    public static void FrameTimesFromTicks()
    {
        var ms = FrameStats.FrameTimes(new long[] { 0, 10_000, 30_000 }, 1_000_000);
        Assert.Equal(2, ms.Count);
        Assert.Equal(10.0, ms[0]);
        Assert.Equal(20.0, ms[1]);
    }

    private static CapturedProcess P(string name, int frames) =>
        new() { Pid = name.Length, Name = name, Source = "DXGI", FrameTimesMs = Enumerable.Repeat(10.0, frames).ToList() };

    public static void PicksTheGameByProcessName()
    {
        var result = new CaptureResult { Processes = { P("chrome", 5000), P("cs2", 200), P("dwm", 9000) } };
        Assert.Equal("cs2", result.PickGame(new[] { "cs2.exe" })!.Name);
    }

    public static void WithoutNamesPicksTheBusiestNonSystemProgram()
    {
        var result = new CaptureResult { Processes = { P("dwm", 9000), P("Discord", 3000), P("Game-Win64-Shipping", 2000), P("tool", 100) } };
        Assert.Equal("Game-Win64-Shipping", result.PickGame(null)!.Name);
        Assert.True(new CaptureResult { Processes = { P("dwm", 9000) } }.PickGame(null) is null, "only Windows");
    }

    public static void ResultsSaveAndReadBack()
    {
        var results = new FpsResults();
        results.Save("Counter-Strike 2", false, new FpsRun(new DateTime(2026, 12, 1), "cs2", new FrameStats(1000, 10, 100, 60)));
        results.Save("Counter-Strike 2", true, new FpsRun(new DateTime(2026, 12, 1), "cs2", new FrameStats(1200, 10, 120, 75)));
        var back = FpsResults.FromJson(results.ToJson());
        Assert.Equal(100.0, back.Before["counter-strike 2"].Stats.AverageFps);
        Assert.Equal(120.0, back.After["Counter-Strike 2"].Stats.AverageFps);
        Assert.Equal(20.0, FpsResults.Change(100, 120));
        Assert.Equal(0, FpsResults.FromJson("broken").Before.Count);
    }
}
