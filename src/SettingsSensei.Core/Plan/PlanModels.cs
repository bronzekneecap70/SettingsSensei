using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;

namespace SettingsSensei.Core.Plan;

/// <summary>What the user wants from the game. The goal replaces the game's category rules.</summary>
public enum Goal
{
    FrameRate,
    Middle,
    Quality,
    /// <summary>Pro "meta" settings only (visibility first), whatever the FPS. Not recommended.</summary>
    Meta,
    /// <summary>Every setting at its highest, whatever the FPS. Not recommended.</summary>
    Highest,
}

/// <summary>How much a change affects FPS or picture quality.</summary>
public enum Impact { VeryLow = 1, Low = 2, Medium = 3, High = 4, VeryHigh = 5 }

/// <summary>Graphics quality level of one setting.</summary>
public enum Level { Off = 0, Low = 1, Medium = 2, High = 3, Ultra = 4 }

/// <summary>Upscaling mode. Balanced and lower are only used when the user says yes.</summary>
public enum Upscale { Native = 0, Quality = 1, Balanced = 2 }

/// <summary>Everything the engine needs to make a game plan.</summary>
public sealed record PlanInput
{
    public required Goal Goal { get; init; }
    public required string GameName { get; init; }
    public GameCategory? Category { get; init; }

    /// <summary>The graphics card from the catalog, or null when the user typed an unknown card.</summary>
    public GpuModel? Gpu { get; init; }
    public double VramGb { get; init; }
    public required Resolution Native { get; init; }
    public required int RefreshHz { get; init; }

    /// <summary>The user's own target FPS, or null to use the goal's default.</summary>
    public int? CustomTargetFps { get; init; }

    /// <summary>The user said yes to upscaling below Quality (Balanced).</summary>
    public bool AllowBalancedUpscaling { get; init; }

    /// <summary>Game-specific FPS data (from the game database), or null for the general estimate.</summary>
    public GameEstimate? Estimate { get; init; }
}

/// <summary>
/// FPS of the reference PC (RTX 4080 Super, 2560 x 1440, High preset, GPU-limited) in one game,
/// and the highest FPS the game engine reaches.
/// </summary>
public sealed record GameEstimate(double BaseFps, double Ceiling)
{
    /// <summary>The highest FPS the game works correctly at (for example 60 when the physics break above it), or null.</summary>
    public int? FpsCap { get; init; }

    /// <summary>Why the game has the cap, for the plan notes.</summary>
    public string? CapReason { get; init; }

    /// <summary>The game has DLSS / FSR / XeSS upscaling in its menu.</summary>
    public bool Upscaling { get; init; } = true;

    /// <summary>The game has ray tracing.</summary>
    public bool RayTracing { get; init; } = true;

    /// <summary>The game has frame generation.</summary>
    public bool FrameGeneration { get; init; } = true;
}

/// <summary>One line of the game plan table.</summary>
public sealed record PlanRow(string Setting, string Current, string Suggested, string Gain, Impact Impact, string DependsOn)
{
    /// <summary>A short tag: "META" (gives an advantage), "BIG FPS COST" or "BIG LOOK COST" (ask before).</summary>
    public string? Flag { get; init; }

    /// <summary>One short sentence that explains the line.</summary>
    public string? Note { get; init; }

    /// <summary>Why <see cref="Current"/> shows no value (hover help), or null when the value was read.</summary>
    public string? CurrentHelp { get; init; }

    /// <summary>
    /// The file values that set <see cref="Suggested"/>, or null when Sensei cannot write this setting.
    /// Only filled for games with a known settings file.
    /// </summary>
    public IReadOnlyDictionary<string, string>? ApplyValues { get; init; }

    /// <summary>Why Sensei cannot change this line (shown on the "?" icon), or null when he can.</summary>
    public string? ApplyHelp { get; init; }

    /// <summary>Sensei could write this line, but it already has the suggested value.</summary>
    public bool AlreadySet => ApplyValues is { Count: > 0 } && Current == Suggested;

    /// <summary>Sensei can write this change (the file was found and the value differs).</summary>
    public bool CanApply => ApplyValues is { Count: > 0 } && Current != Suggested;

    public string ImpactText => Impact switch
    {
        Impact.VeryHigh => "Very high",
        Impact.High => "High",
        Impact.Medium => "Medium",
        Impact.Low => "Low",
        _ => "Very low",
    };
}

/// <summary>The result: the table plus what the hardware can do.</summary>
public sealed record GamePlan
{
    public required Goal Goal { get; init; }
    public required int TargetFps { get; init; }

    /// <summary>Estimated FPS with the suggested settings, or null when the graphics card is unknown.</summary>
    public int? EstimatedFps { get; init; }

    /// <summary>The highest FPS the hardware can reach in this game within the rules, or null when unknown.</summary>
    public int? MaxReachableFps { get; init; }

    /// <summary>The target is higher than the hardware can reach.</summary>
    public bool HardwareLimited { get; init; }

    public required IReadOnlyList<PlanRow> Rows { get; init; }
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    /// <summary>
    /// The notice for a game whose files Sensei will not change, with the reason, or null.
    /// </summary>
    public string? Disclaimer { get; init; }

    /// <summary>The choices behind the rows (used to fill in game-specific values).</summary>
    public Level Preset { get; init; }
    public Upscale Upscale { get; init; }
    public bool RayTracing { get; init; }
    public bool FrameGeneration { get; init; }
}
