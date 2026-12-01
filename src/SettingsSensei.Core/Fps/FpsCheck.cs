using System.Text.Json;

namespace SettingsSensei.Core.Fps;

/// <summary>Average FPS and 1% low of one test run.</summary>
/// <param name="Frames">Frames counted (pauses of more than 1 second are left out).</param>
/// <param name="Seconds">Time with frames, in seconds.</param>
/// <param name="AverageFps">Frames divided by time.</param>
/// <param name="OnePercentLowFps">The FPS of the slowest 1% of frames (their average frame time).</param>
public sealed record FrameStats(int Frames, double Seconds, double AverageFps, double OnePercentLowFps)
{
    /// <summary>A frame time longer than this is a pause (alt-tab, loading, menu in the background): it is not counted.</summary>
    public const double PauseMs = 1000;

    /// <summary>Fewer frames than this are not a test (Sensei says "too short").</summary>
    public const int MinFrames = 60;

    public static FrameStats? FromFrameTimes(IEnumerable<double> frameTimesMs)
    {
        var times = frameTimesMs.Where(t => t > 0 && t <= PauseMs).ToList();
        if (times.Count < MinFrames) return null;
        var totalMs = times.Sum();
        var slowest = times.OrderByDescending(t => t).Take(Math.Max(1, times.Count / 100)).ToList();
        return new FrameStats(
            times.Count,
            Math.Round(totalMs / 1000, 1),
            Math.Round(times.Count * 1000 / totalMs, 1),
            Math.Round(1000 / slowest.Average(), 1));
    }

    /// <summary>Frame times in milliseconds from the timestamps of the presents (raw ticks and ticks per second).</summary>
    public static List<double> FrameTimes(IReadOnlyList<long> ticks, long ticksPerSecond)
    {
        var list = new List<double>(Math.Max(0, ticks.Count - 1));
        for (var i = 1; i < ticks.Count; i++)
            list.Add((ticks[i] - ticks[i - 1]) * 1000.0 / ticksPerSecond);
        return list;
    }
}

/// <summary>One program that showed frames during the test.</summary>
public sealed record CapturedProcess
{
    public int Pid { get; init; }
    public string Name { get; init; } = "";
    /// <summary>"DXGI", "D3D9" or "DxgKrnl" (the Windows log the frames came from).</summary>
    public string Source { get; init; } = "";
    public List<double> FrameTimesMs { get; init; } = new();
}

/// <summary>What the capture copy (with admin rights) writes when the test stops.</summary>
public sealed record CaptureResult
{
    public List<CapturedProcess> Processes { get; init; } = new();

    /// <summary>A short reason when the capture could not run, or null.</summary>
    public string? Error { get; init; }

    public string ToJson() => JsonSerializer.Serialize(this);

    public static CaptureResult? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<CaptureResult>(json); }
        catch (JsonException) { return null; }
    }

    /// <summary>Programs that are never the game (Windows, launchers, browsers, chat, recording, Sensei).</summary>
    private static readonly HashSet<string> NotGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "dwm", "explorer", "SettingsSensei", "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "TextInputHost",
        "ApplicationFrameHost", "SystemSettings", "steam", "steamwebhelper", "EpicGamesLauncher", "EpicWebHelper",
        "Battle.net", "RiotClientServices", "RiotClientUx", "EADesktop", "UbisoftConnect", "upc", "GalaxyClient",
        "chrome", "msedge", "msedgewebview2", "firefox", "opera", "brave", "Discord", "obs64", "obs32", "Spotify",
        "NVIDIA Overlay", "NVIDIA app", "RadeonSoftware", "GameBar", "XboxGameBarWidgets", "Teams", "ms-teams", "Slack",
    };

    /// <summary>
    /// The game among the captured programs: a program with one of the game's process names, otherwise
    /// the program with the most frames that is not on the "never a game" list. Null when nothing fits.
    /// </summary>
    public CapturedProcess? PickGame(IEnumerable<string>? processNames)
    {
        var names = (processNames ?? Array.Empty<string>())
            .Select(n => n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n[..^4] : n)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var known = Processes.Where(p => names.Contains(p.Name)).OrderByDescending(p => p.FrameTimesMs.Count).FirstOrDefault();
        return known ?? Processes
            .Where(p => !NotGames.Contains(p.Name) && p.FrameTimesMs.Count >= FrameStats.MinFrames)
            .OrderByDescending(p => p.FrameTimesMs.Count)
            .FirstOrDefault();
    }
}

/// <summary>A saved run of one game.</summary>
public sealed record FpsRun(DateTime When, string Program, FrameStats Stats);

/// <summary>The last "before" and "after" run of each game (fps-results.json in Sensei's own folder; never sent).</summary>
public sealed class FpsResults
{
    public Dictionary<string, FpsRun> Before { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, FpsRun> After { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public void Save(string game, bool after, FpsRun run) => (after ? After : Before)[game] = run;

    public void Clear(string game)
    {
        Before.Remove(game);
        After.Remove(game);
    }

    /// <summary>Change in percent from before to after (for example +12.5), or null without both runs.</summary>
    public static double? Change(double before, double after) =>
        before > 0 ? Math.Round((after - before) * 100 / before, 1) : null;

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });

    public static FpsResults FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new FpsResults();
        try
        {
            var read = JsonSerializer.Deserialize<FpsResults>(json);
            if (read is null) return new FpsResults();
            return new FpsResults
            {
                Before = new Dictionary<string, FpsRun>(read.Before.Where(kv => kv.Value?.Stats is not null), StringComparer.OrdinalIgnoreCase),
                After = new Dictionary<string, FpsRun>(read.After.Where(kv => kv.Value?.Stats is not null), StringComparer.OrdinalIgnoreCase),
            };
        }
        catch (JsonException) { return new FpsResults(); }
    }
}
