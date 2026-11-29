namespace SettingsSensei.Core.Plan;

/// <summary>
/// What Master RAMen says on the "Can I run it?" tab. A tech sensei: RAM, frames, cores, scrolls of data.
/// {game} is the game name, {fps} the Middle estimate, {target} the Middle target.
/// </summary>
public static class CanRunLines
{
    public static readonly string[] Arrive =
    {
        "Before you spend your gold, ask Sensei. Type a game.",
        "Sensei's visor is ready. Which game do you want to test?",
        "Name the game, young one. Sensei will read your hardware like an old scroll.",
        "A wise player checks the frames before the purchase. Type a game.",
    };

    public static readonly string[] Thinking =
    {
        "Hmm. Sensei consults the scrolls...",
        "Sensei is counting your frames...",
        "One moment. The RAM stick is warming up...",
    };

    public static readonly string[] Green =
    {
        "Yes! {game} runs at about {fps} FPS. Your rig is strong, young one!",
        "Excellent! About {fps} FPS, over your target of {target}. Your graphics card has trained well.",
        "The frames flow like water. {game} will run smooth: about {fps} FPS.",
        "Sensei approves! {fps} FPS. Buy it, and play with honor.",
        "Your hardware passes the trial. {game}: about {fps} FPS.",
    };

    public static readonly string[] Yellow =
    {
        "Yes... mostly. About {fps} FPS. Playable, but under your target of {target}.",
        "{game} runs at about {fps} FPS. Smooth enough, but not the peak of the mountain.",
        "Your rig can do it, young one. About {fps} FPS. Lower a few settings to reach {target}.",
        "A good student, not yet a master. About {fps} FPS in {game}.",
        "It runs. {fps} FPS. Sensei's game plan can help you climb to {target}.",
    };

    public static readonly string[] Red =
    {
        "Sensei is sorry. {game} gives only about {fps} FPS. It will not run well on this PC.",
        "Hmm... about {fps} FPS. Under 60. Your graphics card is not ready for this battle.",
        "The frames are weak here, young one. About {fps} FPS. Sensei does not recommend this purchase.",
        "Even a master cannot make frames from nothing. About {fps} FPS in {game}.",
        "This trial is too hard for your hardware. About {fps} FPS. Maybe after an upgrade.",
    };

    public static readonly string[] Unknown =
    {
        "Sensei does not know your graphics card, so he cannot count the frames. Check Change detected hardware.",
        "No graphics card, no frames. Tell Sensei your hardware first.",
    };

    public static string[] For(FpsColor mood) => mood switch
    {
        FpsColor.Green => Green,
        FpsColor.Yellow => Yellow,
        FpsColor.Red => Red,
        _ => Unknown,
    };

    /// <summary>One line for the result, filled with the game, the Middle estimate and its target.</summary>
    public static string Pick(CanRunResult result, Random random)
    {
        var lines = For(result.Mood);
        var middle = result.Goals.FirstOrDefault(g => g.Goal == Goal.Middle);
        return Fill(lines[random.Next(lines.Length)], result.GameName, middle?.EstimatedFps, middle?.TargetFps);
    }

    public static string Fill(string line, string game, int? fps, int? target) =>
        line.Replace("{game}", game).Replace("{fps}", fps?.ToString() ?? "?").Replace("{target}", target?.ToString() ?? "?");
}
