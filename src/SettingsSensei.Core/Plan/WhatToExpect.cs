namespace SettingsSensei.Core.Plan;

/// <summary>One line of the "What to expect" card: a small icon and one or two sentences.</summary>
public sealed record ExpectLine(string Icon, string Text);

/// <summary>
/// Tells the user, in plain words, what the plan does to FPS, input lag and the picture.
/// It uses the general plan lines (before a game's own names are added), so it works for every game.
/// </summary>
public static class WhatToExpect
{
    public const string Fps = "\U0001F680";      // rocket
    public const string Feel = "\U0001F3AF";     // target
    public const string Look = "\U0001F441";     // eye
    public const string Same = "✅";         // check mark
    public const string Warn = "⚠";         // warning

    /// <param name="plan">The general plan from <see cref="PlanEngine.Build"/>.</param>
    /// <param name="drop">Lines the game does not have (they are not described).</param>
    public static IReadOnlyList<ExpectLine> Build(GamePlan plan, PlanInput input, IEnumerable<string>? drop = null)
    {
        var skip = new HashSet<string>(drop ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var rows = plan.Rows.Where(r => !skip.Contains(r.Setting)).ToDictionary(r => r.Setting, StringComparer.OrdinalIgnoreCase);
        string? Suggested(string name) => rows.TryGetValue(name, out var r) ? r.Suggested : null;
        bool IsLow(string name) => Suggested(name) is "Low" or "Off";
        var lines = new List<ExpectLine>();

        // FPS
        if (plan.EstimatedFps is not { } fps)
            lines.Add(new(Fps, "Sensei does not know your graphics card, so he cannot estimate your FPS. Try the plan and watch the game's FPS counter."));
        else if (plan.HardwareLimited)
            lines.Add(new(Warn, $"About {fps} FPS. That is the most your PC can do in {input.GameName} with Sensei's rules, under your target of {plan.TargetFps} FPS."));
        else
            lines.Add(new(Fps, $"About {fps} FPS with this plan (your target is {plan.TargetFps} FPS). This is an estimate: the real number changes from map to map."));

        // Feel: input lag
        if (plan.FrameGeneration)
            lines.Add(new(Feel, "Frame generation makes motion look smoother, but the game reacts a little slower to your mouse. Turn it off if aiming feels heavy."));
        else if (PlanEngine.IsFast(input.Goal))
            lines.Add(new(Feel, "Lowest input lag: frame generation and V-Sync stay off, and the latency mode is on. The game reacts faster to your mouse."));
        else if (Suggested("V-Sync") == "Off")
            lines.Add(new(Feel, "V-Sync stays off for lower input lag. If you see the picture tear, turn on G-SYNC or FreeSync on your monitor instead."));

        // Look
        switch (plan.Upscale)
        {
            case Upscale.Quality when rows.ContainsKey("Upscaling"):
                lines.Add(new(Look, "Upscaling Quality: the game draws fewer pixels and rebuilds the picture. It looks almost the same, a little softer in fine details."));
                break;
            case Upscale.Balanced when rows.ContainsKey("Upscaling"):
                lines.Add(new(Look, "Upscaling Balanced: clearly softer details and some shimmer on thin lines, in exchange for more FPS."));
                break;
        }
        if (plan.RayTracing)
            lines.Add(new(Look, "Ray tracing: more realistic light, shadows and reflections. It costs the most FPS of any setting."));

        var lows = new List<string>();
        if (IsLow("Shadows")) lows.Add("softer, simpler shadows");
        if (IsLow("Volumetrics (fog, clouds)")) lows.Add(PlanEngine.IsFast(input.Goal) ? "less fog, so players are easier to see" : "less fog and fewer light rays");
        if (IsLow("Effects and particles")) lows.Add("less smoke, sparks and explosion detail");
        if (IsLow("Foliage and grass")) lows.Add("less grass and fewer bushes");
        if (IsLow("Ambient occlusion")) lows.Add("fewer dark corners, so the picture looks a bit flatter");
        if (IsLow("Reflections")) lows.Add("simpler reflections on water and glass");
        if (lows.Count > 0)
            lines.Add(new(Look, "What looks different: " + string.Join("; ", lows) + "."));

        var clear = new List<string>();
        if (Suggested("Motion blur") == "Off") clear.Add("no motion blur when you turn");
        if (Suggested("Depth of field") == "Off") clear.Add("the background stays sharp");
        if (Suggested("Film grain, chromatic aberration") == "Off") clear.Add("no film grain or color fringes");
        if (clear.Count > 0)
            lines.Add(new(Look, "Clearer picture: " + string.Join(", ", clear) + "."));

        // What does not change
        var same = new List<string> { $"native resolution ({input.Native})" };
        if (rows.TryGetValue("Textures", out var tex) && tex.Suggested is "High" or "Ultra") same.Add("sharp textures");
        lines.Add(new(Same, "What stays: " + string.Join(", ", same) + ". Sensei lowers settings before he lowers resolution."));

        return lines;
    }
}
