using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;

namespace SettingsSensei.Core.Plan;

/// <summary>
/// Builds the game plan from the goal and the hardware, with the owner's rules:
/// native resolution (never under 1080p), quality settings go down before resolution,
/// upscaling Quality first (Balanced only with a yes), no frame generation for the Frame rate goal,
/// frame generation only from a base of 60 FPS, ray tracing only when the target FPS holds.
/// Only in-game graphics settings. Nothing outside the game is suggested.
/// </summary>
public static class PlanEngine
{
    /// <summary>A reached target may be a few FPS under it (for example a 240 Hz G-SYNC + Reflex cap near 225).</summary>
    public const double ReachedShare = 0.94;

    public const int MinTarget = 30;
    public const int MaxTarget = 1000;

    /// <summary>The default target FPS of a goal for this monitor.</summary>
    public static int DefaultTarget(Goal goal, int refreshHz)
    {
        var hz = refreshHz > 0 ? refreshHz : 60;
        var quality = Math.Min(120, hz);
        return goal switch
        {
            Goal.FrameRate or Goal.Meta => hz,
            Goal.Quality or Goal.Highest => quality,
            _ => Math.Min(hz, Math.Max(quality, (int)(Math.Round(hz * 0.66 / 10.0) * 10))),
        };
    }

    /// <summary>
    /// The hover text of a goal: which target Sensei uses for this hardware, why, and how to change it.
    /// </summary>
    public static string TargetExplanation(Goal goal, int target, int refreshHz, int? fpsCap, string changeHint)
    {
        var hz = refreshHz > 0 ? refreshHz : 60;
        var name = goal switch { Goal.FrameRate => "Frame rate", Goal.Quality => "Quality", Goal.Middle => "Middle", Goal.Meta => "Meta", _ => "Highest quality" };
        if (IsFixed(goal))
            return $"{name} uses fixed settings and no FPS target. Sensei does not recommend it. Pick Frame rate, Middle or Quality for a target.";
        var why = fpsCap is { } cap && target >= cap
            ? $"this game works correctly only up to about {cap} FPS"
            : goal switch
            {
                Goal.FrameRate => $"Frame rate uses the full refresh rate of your monitor ({hz} Hz)",
                Goal.Quality => hz > 120 ? "Quality aims for 120 FPS, a smooth picture with room for better graphics" : $"Quality aims for your monitor's refresh rate ({hz} Hz)",
                _ => $"Middle aims for about two thirds of your monitor's refresh rate ({hz} Hz), and at least the Quality target",
            };
        return $"Based on your hardware, Sensei has decided to use a target of {target} FPS for {name}, because {why}. " +
               $"If you want to change the target FPS, {changeHint}";
    }

    /// <summary>Meta and Highest quality use fixed settings and no FPS target. Sensei does not recommend them.</summary>
    public static bool IsFixed(Goal goal) => goal is Goal.Meta or Goal.Highest;

    /// <summary>Goals that use the pro "fast" rules (no frame generation, less clutter).</summary>
    public static bool IsFast(Goal goal) => goal is Goal.FrameRate or Goal.Meta;

    /// <summary>The warning for Meta and Highest quality, or null for the 3 normal goals.</summary>
    public static string? FixedWarning(Goal goal) => goal switch
    {
        Goal.Meta => "Meta uses only the pro settings, whatever your FPS. Sensei does not recommend it: " +
                     "the picture can look flat and your FPS is not checked. Use Frame rate, Middle or Quality instead.",
        Goal.Highest => "Highest quality turns every setting to its maximum, whatever your FPS. Sensei does not recommend it: " +
                        "the game can stutter or run under 60 FPS. Use Frame rate, Middle or Quality instead.",
        _ => null,
    };

    /// <summary>The goal that fits the game's category, used to preselect a goal.</summary>
    public static Goal SuggestedGoal(GameCategory? category) => category switch
    {
        GameCategory.Competitive => Goal.FrameRate,
        GameCategory.Story => Goal.Quality,
        _ => Goal.Middle,
    };

    public static int TargetFps(PlanInput input)
    {
        var target = input.CustomTargetFps is { } custom
            ? Math.Clamp(custom, MinTarget, MaxTarget)
            : DefaultTarget(input.Goal, input.RefreshHz);
        // A game that only works correctly up to a cap (for example 60 FPS physics) never gets a higher target.
        return input.Estimate?.FpsCap is { } cap ? Math.Min(target, cap) : target;
    }

    /// <summary>The target of a goal for this game and monitor (without the user's own target).</summary>
    public static int GoalTarget(PlanInput input, Goal goal) =>
        TargetFps(input with { Goal = goal, CustomTargetFps = null });

    private sealed record Combo(Level Preset, Upscale Upscale, bool RayTracing, bool FrameGeneration);

    /// <summary>The Current text when Sensei has no value. The row's CurrentHelp says why.</summary>
    public const string NotRead = "Not read";

    public static GamePlan Build(PlanInput input)
    {
        var target = TargetFps(input);
        var candidates = Candidates(input).ToList();
        var notes = new List<string>
        {
            $"General estimate: Sensei has no test data for {input.GameName} yet. FPS numbers are rough.",
            "\"Current\" shows \"Not read\" until Sensei has data for this game. Hover over it to see why.",
        };

        if (input.Estimate?.FpsCap is { } fpsCap)
            notes.Add($"Sensei keeps the target at {fpsCap} FPS or less. " +
                      (input.Estimate.CapReason ?? $"{input.GameName} does not work correctly above {fpsCap} FPS."));

        Combo chosen;
        int? estimate = null, max = null;
        var limited = false;

        if (IsFixed(input.Goal))
        {
            chosen = FixedCombo(input);
            if (input.Gpu is not null)
            {
                estimate = Fps(input, chosen);
                max = estimate;
            }
            notes.Insert(0, FixedWarning(input.Goal)!);
        }
        else if (input.Gpu is null)
        {
            chosen = new Combo(Level.Medium, input.Estimate is { Upscaling: false } ? Upscale.Native : Upscale.Quality, false, false);
            notes.Add("Sensei does not know your graphics card, so he shows no FPS numbers. Start with these settings and adjust.");
        }
        else
        {
            var estimates = candidates.Select(c => (Combo: c, Fps: Fps(input, c))).ToList();
            max = estimates.Max(e => e.Fps);
            var hit = estimates.FirstOrDefault(e => e.Fps >= target * ReachedShare);
            if (hit.Combo is null)
            {
                limited = true;
                hit = estimates.OrderByDescending(e => e.Fps).First();
                notes.Add($"Your hardware can reach about {max} FPS in this game with these rules, under your target of {target} FPS.");
                if (!input.AllowBalancedUpscaling && input.Estimate is not { Upscaling: false })
                    notes.Add("Upscaling Balanced would add about 15% more FPS with a softer picture. Sensei only suggests it when you say yes.");
            }
            chosen = hit.Combo;
            estimate = hit.Fps;
        }

        return new GamePlan
        {
            Goal = input.Goal,
            TargetFps = target,
            EstimatedFps = estimate,
            MaxReachableFps = max,
            HardwareLimited = limited,
            Rows = Rows(input, chosen, target)
                .Select(r => r with
                {
                    CurrentHelp = $"Sensei has no settings data for {input.GameName} yet. Check this value in the game menu.",
                    ApplyHelp = $"Sensei has no settings data for {input.GameName} yet, so he cannot change it. Change it in the game menu.",
                })
                .ToList(),
            Notes = notes,
            Preset = chosen.Preset,
            Upscale = chosen.Upscale,
            RayTracing = chosen.RayTracing,
            FrameGeneration = chosen.FrameGeneration,
        };
    }

    /// <summary>The fixed settings of Meta (all low, native, no extras) and Highest quality (all maximum).</summary>
    private static Combo FixedCombo(PlanInput input) => input.Goal == Goal.Meta
        ? new Combo(Level.Low, Upscale.Native, false, false)
        : new Combo(Level.Ultra, Upscale.Native,
            input.Gpu is { Integrated: false } && input.Estimate is not { RayTracing: false }, false);

    private static int Fps(PlanInput input, Combo c) =>
        FpsEstimator.Estimate(input, c.Preset, c.Upscale, c.RayTracing, c.FrameGeneration) ?? 0;

    /// <summary>All allowed combinations for the goal, best picture first.</summary>
    private static IEnumerable<Combo> Candidates(PlanInput input)
    {
        var presets = input.Goal == Goal.Middle
            ? new[] { Level.High, Level.Medium, Level.Low }
            : new[] { Level.Ultra, Level.High, Level.Medium, Level.Low };
        var game = input.Estimate;
        var upscales = game is { Upscaling: false }
            ? new[] { Upscale.Native }
            : input.AllowBalancedUpscaling
                ? new[] { Upscale.Native, Upscale.Quality, Upscale.Balanced }
                : new[] { Upscale.Native, Upscale.Quality };
        var canFrameGen = input.Goal != Goal.FrameRate && HasFrameGeneration(input.Gpu) && game is not { FrameGeneration: false };
        var canRayTrace = input.Goal == Goal.Quality && input.Gpu is { Integrated: false } && game is not { RayTracing: false };

        foreach (var preset in presets)
            foreach (var rt in canRayTrace && preset >= Level.High ? new[] { true, false } : new[] { false })
                foreach (var up in upscales)
                {
                    yield return new Combo(preset, up, rt, false);
                    // Frame generation only from a base of 60 FPS.
                    if (canFrameGen && (FpsEstimator.Estimate(input, preset, up, rt, false) ?? 0) >= 60)
                        yield return new Combo(preset, up, rt, true);
                }
    }

    // ---------- Names that depend on the graphics card ----------

    public static bool HasFrameGeneration(GpuModel? gpu) =>
        gpu is { Integrated: false } && (gpu.Features.Contains("dlss-fg") || gpu.Vendor == GpuVendor.Amd || gpu.Perf >= 20);

    public static string UpscalerName(GpuModel? gpu) => gpu switch
    {
        { Vendor: GpuVendor.Nvidia } g when g.Features.Contains("dlss") => "DLSS",
        { Vendor: GpuVendor.Amd } g when g.Features.Contains("fsr4") => "FSR 4",
        { Vendor: GpuVendor.Intel } g when g.Features.Contains("xess-xmx") => "XeSS",
        _ => "FSR",
    };

    public static string NativeAaName(GpuModel? gpu) => UpscalerName(gpu) switch
    {
        "DLSS" => "DLAA",
        "XeSS" => "XeSS Native AA",
        var fsr => $"{fsr} Native AA",
    };

    private static string FrameGenName(GpuModel? gpu) =>
        gpu is not null && gpu.Features.Contains("dlss-fg") ? "DLSS Frame Generation" : "FSR Frame Generation";

    private static string LatencyName(GpuModel? gpu) => gpu?.Vendor switch
    {
        GpuVendor.Nvidia => "NVIDIA Reflex",
        GpuVendor.Amd => "AMD Anti-Lag 2",
        GpuVendor.Intel => "Intel XeLL",
        _ => "Low latency mode",
    };

    // ---------- The table ----------

    private static IReadOnlyList<PlanRow> Rows(PlanInput input, Combo c, int target)
    {
        var goal = input.Goal;
        var fast = IsFast(goal);
        var qualityLike = goal is Goal.Quality or Goal.Highest;
        var up = UpscalerName(input.Gpu);
        var rows = new List<PlanRow>();
        const string check = NotRead;

        // Resolution and display
        var nativeOk = input.Native.Height >= 1080;
        rows.Add(new PlanRow("Resolution", check, $"{input.Native} (native)", "Sharpest picture", Impact.VeryHigh, "—")
        {
            Note = nativeOk
                ? "Sensei keeps native resolution. Settings go down before resolution does."
                : "Your monitor is under 1080p. Sensei keeps its native resolution.",
        });
        rows.Add(new PlanRow("Display mode", check, "Fullscreen", "Lower input lag", fast ? Impact.Medium : Impact.Low, "—"));

        // Upscaling and anti-aliasing
        var upscaleRow = c.Upscale switch
        {
            Upscale.Quality => new PlanRow("Upscaling", check, $"{up} Quality", "+25–40% FPS", Impact.VeryHigh, "—"),
            Upscale.Balanced => new PlanRow("Upscaling", check, $"{up} Balanced", "+40–55% FPS, softer picture", Impact.VeryHigh, "—")
            { Flag = "BIG LOOK COST", Note = "You said yes to Balanced." },
            _ when fast => new PlanRow("Upscaling", check, "Off (native)", "Sharpest picture at full FPS", Impact.Medium, "—"),
            _ => new PlanRow("Upscaling", check, NativeAaName(input.Gpu), "Cleanest edges, costs 5–10% FPS", Impact.Medium, "—"),
        };
        rows.Add(upscaleRow);
        rows.Add(fast && c.Upscale == Upscale.Native
            ? new PlanRow("Anti-aliasing", check, "Low (TAA or similar)", "+2–6% FPS", Impact.Low, "—")
            : new PlanRow("Anti-aliasing", check, $"Set by {up}", "—", Impact.VeryLow, "Upscaling"));

        // Frame generation and latency
        if (c.FrameGeneration)
        {
            var dependsOnUpscaler = FrameGenName(input.Gpu).StartsWith("DLSS") ? "Upscaling" : "—";
            rows.Add(new PlanRow("Frame generation", check, $"{FrameGenName(input.Gpu)}: On", "+50–80% shown FPS, a bit more input lag",
                Impact.VeryHigh, dependsOnUpscaler) { Note = "Base FPS stays at 60 or more." });
        }
        else
        {
            rows.Add(new PlanRow("Frame generation", check, "Off", "Lowest input lag", fast ? Impact.High : Impact.Low, "—")
            { Note = fast ? "No frame generation for the Frame rate goal." : null });
        }
        var latency = LatencyName(input.Gpu);
        rows.Add(new PlanRow("Latency mode", check, fast && input.Gpu?.Vendor == GpuVendor.Nvidia ? $"{latency}: On + Boost" : $"{latency}: On",
            "Up to 30–50% less input lag", fast ? Impact.High : Impact.Medium, "—")
        { Note = fast && input.Gpu?.Vendor == GpuVendor.Nvidia ? "Boost needs Reflex On." : "If the game has it." });
        rows.Add(new PlanRow("V-Sync", check, "Off", "Less input lag", Impact.Medium, "—"));
        rows.Add(new PlanRow("Frame rate limit", check,
            fast ? "Unlimited" : $"{Math.Max(target, Math.Min(input.RefreshHz, 1000)) - 3} FPS",
            fast ? "Highest FPS" : "Smoother frame times", Impact.Low, fast ? "Latency mode" : "—")
        { Note = fast ? "Reflex keeps frame times smooth." : "A few FPS under the monitor's refresh rate." });

        // Quality settings
        var p = c.Preset;
        rows.Add(LevelRow("Shadows", p, 10, 25, goal));
        rows.Add(LevelRow("Textures", goal == Goal.Highest ? Level.Ultra : TextureLevel(input), 0, 3, goal) with
        {
            Gain = "Almost no FPS change while VRAM is enough",
            Impact = Impact.Low,
            Note = goal == Goal.Highest
                ? (TextureLevel(input) < Level.Ultra ? "Highest quality: more than your video memory may hold. Expect stutter." : null)
                : input.VramGb > 0 ? $"Based on your {input.VramGb:0} GB of video memory." : null,
        });
        rows.Add(LevelRow("Ambient occlusion", p, 5, 12, goal));
        rows.Add(LevelRow("Reflections", p, 4, 12, goal));
        rows.Add(fast
            ? LevelRow("Volumetrics (fog, clouds)", Level.Low, 8, 20, goal) with { Flag = "META", Note = "Less fog makes players easier to see." }
            : LevelRow("Volumetrics (fog, clouds)", p, 8, 20, goal));
        rows.Add(fast
            ? LevelRow("Effects and particles", Level.Low, 3, 10, goal) with { Flag = "META", Note = "Less smoke and flash clutter." }
            : LevelRow("Effects and particles", p, 3, 10, goal));
        rows.Add(fast
            ? LevelRow("Foliage and grass", Level.Low, 4, 12, goal) with { Flag = "META", Note = "Fewer places to hide." }
            : LevelRow("Foliage and grass", p, 4, 12, goal));
        rows.Add(fast && p < Level.High
            ? LevelRow("View distance", Level.High, 3, 10, goal) with { Flag = "META", Note = "See players far away. Small FPS cost." }
            : LevelRow("View distance", p, 3, 10, goal));

        // Ray tracing
        if (c.RayTracing)
            rows.Add(new PlanRow("Ray tracing", check, "On", "Best lighting, costs 25–45% FPS", Impact.VeryHigh, "—")
            { Flag = "BIG FPS COST", Note = $"Your PC stays at about {target} FPS or more with it." });
        else
            rows.Add(new PlanRow("Ray tracing", check, "Off", "+25–45% FPS vs On", Impact.High, "—")
            {
                Note = goal switch
                {
                    Goal.Quality => $"On would drop under {target} FPS.",
                    Goal.Highest => "Your graphics card or this game has no ray tracing.",
                    _ => null,
                },
            });

        // Post-processing and HDR
        rows.Add(new PlanRow("Motion blur", check, "Off", "Clearer motion", Impact.VeryLow, "—") { Flag = fast ? "META" : null });
        rows.Add(new PlanRow("Depth of field", check, fast ? "Off" : "On", fast ? "Clearer background" : "Cinematic look", Impact.VeryLow, "—")
        { Flag = fast ? "META" : null });
        rows.Add(new PlanRow("Film grain, chromatic aberration", check, "Off", "Cleaner picture", Impact.VeryLow, "—"));
        rows.Add(fast
            ? new PlanRow("HDR (in game)", check, "Off", "Consistent colors", Impact.Low, "—")
            : new PlanRow("HDR (in game)", check, "On, if your monitor and the game support it", "Brighter highlights, richer color", Impact.Medium, "—")
            { Note = "Some games need Windows HDR on. Sensei does not change Windows." });
        if (qualityLike)
            rows.Add(new PlanRow("Brightness and contrast", check, "Use the game's calibration screen", "Best visible picture", Impact.Low, "—"));

        // Biggest impact first; the order above stays for equal impact.
        return rows.Select((r, i) => (r, i)).OrderByDescending(x => x.r.Impact).ThenBy(x => x.i).Select(x => x.r).ToList();
    }

    private static Level TextureLevel(PlanInput input)
    {
        var vram = input.VramGb;
        var above1080 = (long)input.Native.Width * input.Native.Height > 1920L * 1080;
        if (vram <= 0) return Level.Medium;
        if (vram >= 12) return Level.Ultra;
        if (vram >= 10) return Level.High;
        if (vram >= 8) return above1080 ? Level.Medium : Level.High;
        if (vram >= 6) return Level.Medium;
        return Level.Low;
    }

    /// <summary>FPS gain range (percent) of each quality line, from Ultra to Low.</summary>
    public static readonly IReadOnlyDictionary<string, (int Min, int Max)> RowWeights = new Dictionary<string, (int, int)>
    {
        ["Shadows"] = (10, 25),
        ["Textures"] = (0, 3),
        ["Ambient occlusion"] = (5, 12),
        ["Reflections"] = (4, 12),
        ["Volumetrics (fog, clouds)"] = (8, 20),
        ["Effects and particles"] = (3, 10),
        ["Foliage and grass"] = (4, 12),
        ["View distance"] = (3, 10),
    };

    /// <summary>The gain text of a quality line at a level, shown against Ultra.</summary>
    public static string LevelGain(Level level, int min, int max)
    {
        double share = level switch { Level.High => 0.3, Level.Medium => 0.6, Level.Low => 1.0, Level.Off => 1.1, _ => 0 };
        return share == 0
            ? "Best look"
            : $"+{Math.Max(1, (int)Math.Round(min * share))}–{Math.Max(1, (int)Math.Round(max * share))}% FPS vs Ultra";
    }

    /// <summary>A quality setting at a level. The gain is shown against Ultra.</summary>
    private static PlanRow LevelRow(string name, Level level, int min, int max, Goal goal)
    {
        var gain = LevelGain(level, min, max);
        var impact = max >= 20 ? Impact.VeryHigh : max >= 12 ? Impact.High : max >= 8 ? Impact.Medium : max >= 4 ? Impact.Low : Impact.VeryLow;
        return new PlanRow(name, NotRead, level.ToString(), gain, impact, "—")
        {
            Flag = goal == Goal.Quality && level <= Level.Low && max >= 8 ? "BIG LOOK COST" : null,
        };
    }
}
