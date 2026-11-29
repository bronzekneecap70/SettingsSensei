using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;

namespace SettingsSensei.Core.Plan;

/// <summary>
/// General FPS estimate, used until a game has its own benchmark data.
/// Reference point: RTX 4080 Super (catalog perf 80) at 2560 x 1440 on the High preset, GPU-limited.
/// These are rough numbers. The plan always marks them as a general estimate.
/// </summary>
public static class FpsEstimator
{
    private const double ReferencePerf = 80;
    private const double ReferencePixels = 2560.0 * 1440;

    // Average FPS of the reference PC on High, without ray tracing or upscaling.
    private const double CompetitiveBaseFps = 320;
    private const double StoryBaseFps = 115;
    private const double UnknownBaseFps = 160;

    // A CPU and engine limit that no graphics setting can pass.
    private const double CompetitiveCeiling = 600;
    private const double StoryCeiling = 240;

    /// <summary>The general reference FPS of a game category (used when a game has no own numbers).</summary>
    public static double GeneralBase(GameCategory? category) => category switch
    {
        GameCategory.Competitive => CompetitiveBaseFps,
        GameCategory.Story => StoryBaseFps,
        _ => UnknownBaseFps,
    };

    /// <summary>The general FPS ceiling of a game category.</summary>
    public static double GeneralCeiling(GameCategory? category) =>
        category == GameCategory.Competitive ? CompetitiveCeiling : StoryCeiling;

    public static double PresetFactor(Level preset) => preset switch
    {
        Level.Ultra => 0.80,
        Level.High => 1.00,
        Level.Medium => 1.28,
        _ => 1.55, // Low
    };

    public static double UpscaleFactor(Upscale upscale) => upscale switch
    {
        Upscale.Quality => 1.35,
        Upscale.Balanced => 1.55,
        _ => 1.0,
    };

    public const double RayTracingFactor = 0.65;
    public const double FrameGenerationFactor = 1.7;

    /// <summary>Estimated average FPS, or null when the graphics card is unknown.</summary>
    public static int? Estimate(PlanInput input, Level preset, Upscale upscale, bool rayTracing, bool frameGeneration)
    {
        if (input.Gpu is not { Perf: > 0 } gpu) return null;

        var baseFps = input.Estimate?.BaseFps ?? input.Category switch
        {
            GameCategory.Competitive => CompetitiveBaseFps,
            GameCategory.Story => StoryBaseFps,
            _ => UnknownBaseFps,
        };
        var ceiling = input.Estimate?.Ceiling ?? (input.Category == GameCategory.Competitive ? CompetitiveCeiling : StoryCeiling);

        var pixels = Math.Max(1, (double)input.Native.Width * input.Native.Height);
        var resolution = Math.Pow(ReferencePixels / pixels, 0.75);

        var fps = baseFps * (gpu.Perf / ReferencePerf) * resolution
                  * PresetFactor(preset) * UpscaleFactor(upscale);
        if (rayTracing) fps *= RayTracingFactor;
        fps = Math.Min(fps, ceiling);
        if (frameGeneration) fps *= FrameGenerationFactor; // shown FPS, not the base FPS
        return (int)Math.Round(fps);
    }
}
