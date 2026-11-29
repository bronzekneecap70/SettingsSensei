using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;

namespace SettingsSensei.Core.Plan;

public enum RunVerdict { RunsWell, Good, Playable, TooWeak, Unknown }

/// <summary>Green: the target is reached. Yellow: 60 FPS or more, under the target. Red: under 60 FPS.</summary>
public enum FpsColor { Green, Yellow, Red, Unknown }

/// <summary>Sensei's estimate for one goal: the target and the FPS the PC can reach.</summary>
public sealed record GoalCheck(Goal Goal, int TargetFps, int? EstimatedFps)
{
    public const int SmoothFps = 60;

    public bool Reached => EstimatedFps is { } fps && fps >= TargetFps * PlanEngine.ReachedShare;

    public FpsColor Color => EstimatedFps is not { } fps ? FpsColor.Unknown
        : Reached ? FpsColor.Green
        : fps >= SmoothFps ? FpsColor.Yellow
        : FpsColor.Red;
}

/// <summary>The answer of "Can I run it?". Always an estimate, never a promise.</summary>
public sealed record CanRunResult(
    string GameName, RunVerdict Verdict, string Headline, IReadOnlyList<GoalCheck> Goals, IReadOnlyList<string> Lines)
{
    /// <summary>The user's own target, or null when each goal uses its own target.</summary>
    public int? CustomTarget { get; init; }

    /// <summary>Sensei's mood: the Middle goal decides (with the user's own target when one is typed).</summary>
    public FpsColor Mood => Goals.FirstOrDefault(g => g.Goal == Goal.Middle)?.Color ?? FpsColor.Unknown;
}

/// <summary>Estimates how well this PC runs a game that may not be installed yet.</summary>
public static class CanRun
{
    public const string NotAPromise = "This is Sensei's estimate, not a promise. Drivers, patches and maps change the real FPS.";

    /// <param name="input">The hardware and the game (name, category, game estimate). The goal is ignored.</param>
    /// <param name="requirements">The game's minimum and recommended requirements (from PCGamingWiki), or null.</param>
    /// <param name="catalog">The graphics card list, to compare the required cards with the user's card.</param>
    /// <param name="ramGb">The PC's memory, or null when not known.</param>
    /// <param name="customTarget">The user's own target FPS for every goal, or null for each goal's own target.</param>
    public static CanRunResult Check(PlanInput input, SystemRequirements? requirements, GpuCatalog catalog, double? ramGb,
        int? customTarget = null)
    {
        var goals = new[] { Goal.FrameRate, Goal.Middle, Goal.Quality }
            .Select(g =>
            {
                var plan = PlanEngine.Build(input with { Goal = g, CustomTargetFps = customTarget });
                return new GoalCheck(g, plan.TargetFps, plan.HardwareLimited ? plan.MaxReachableFps : plan.EstimatedFps);
            })
            .ToList();
        var lines = new List<string>();

        var verdict = RunVerdict.Unknown;
        var middle = goals.First(g => g.Goal == Goal.Middle);
        if (input.Gpu is null)
            lines.Add("Sensei does not know your graphics card, so he cannot estimate FPS. Check it on the Your hardware page.");
        else if (middle.EstimatedFps is { } fps)
            verdict = middle.Reached ? RunVerdict.RunsWell : fps >= 60 ? RunVerdict.Good : fps >= 30 ? RunVerdict.Playable : RunVerdict.TooWeak;

        // The game's own requirements, when known.
        if (requirements is not null)
        {
            var min = BestMatch(requirements.MinGpus, catalog);
            var rec = BestMatch(requirements.RecGpus, catalog);
            var user = input.Gpu;
            if (user is not null && min is not null && user.Perf < min.Perf * 0.95)
            {
                lines.Add($"Your graphics card is under the minimum card ({min.Name}).");
                verdict = RunVerdict.TooWeak;
            }
            else if (user is not null && rec is not null && user.Perf >= rec.Perf * 0.95)
                lines.Add($"Your graphics card meets the recommended card ({rec.Name}).");
            else if (user is not null && min is not null)
                lines.Add($"Your graphics card meets the minimum card ({min.Name})" +
                          (rec is not null ? $", but not the recommended card ({rec.Name})." : "."));
            else if (requirements.MinGpus.Count + requirements.RecGpus.Count > 0)
                lines.Add("Sensei does not know the graphics cards in the game's requirements, so he cannot compare them: " +
                          string.Join(" / ", requirements.RecGpus.Count > 0 ? requirements.RecGpus : requirements.MinGpus) + ".");

            if (ramGb is { } ram)
            {
                if (requirements.MinRamGb is { } minRam && ram < minRam - 0.5)
                {
                    lines.Add($"Your PC has {ram:0} GB of memory. The game needs at least {minRam:0} GB.");
                    verdict = RunVerdict.TooWeak;
                }
                else if (requirements.RecRamGb is { } recRam && ram < recRam - 0.5)
                    lines.Add($"Your PC has {ram:0} GB of memory. The game recommends {recRam:0} GB.");
                else if (requirements.MinRamGb is not null || requirements.RecRamGb is not null)
                    lines.Add($"Your {ram:0} GB of memory is enough.");
            }
        }

        lines.Add(NotAPromise);
        return new CanRunResult(input.GameName, verdict, Headline(verdict, input.GameName), goals, lines) { CustomTarget = customTarget };
    }

    /// <summary>The slowest known card among the alternatives (they are usually of the same class), so the check is fair.</summary>
    private static GpuModel? BestMatch(IEnumerable<string> names, GpuCatalog catalog) =>
        names.Select(n => catalog.Match(n)).Where(g => g is not null).OrderBy(g => g!.Perf).FirstOrDefault();

    public static string Headline(RunVerdict verdict, string game) => verdict switch
    {
        RunVerdict.RunsWell => $"Your PC runs {game} well.",
        RunVerdict.Good => $"Your PC runs {game} at 60 FPS or more.",
        RunVerdict.Playable => $"{game} is playable, with lower settings.",
        RunVerdict.TooWeak => $"Your PC is probably too weak for {game}.",
        _ => $"Sensei cannot say how well your PC runs {game}.",
    };
}
