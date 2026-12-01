using SettingsSensei.Core.Plan;

namespace SettingsSensei.Core.GameData;

/// <summary>
/// Turns the general game plan into the plan of one game: the game's own setting names and options,
/// the values now in its settings file ("Current"), and the file values for Apply.
/// </summary>
public static class GameSettingsAdapter
{
    public const string NotRead = PlanEngine.NotRead;
    public const string NotInFile = "Not in file";
    public const string NotInFileHelp = "This value is not in the settings file. The game uses its default value.";

    public const string DisclaimerTitle = "Sensei will not change this game's files";
    public const string DisclaimerRule =
        "Sensei changes a settings file only when it is sure of the result and the game's publisher permits it. " +
        "Your game plan is still correct: make the changes yourself in the game's own menu.";
    public const string DefaultReason = "Sensei is not sure how this game keeps its settings, so it does not change them.";

    /// <param name="fileValues">The key/values read from the settings file, or null when the file was not found.</param>
    /// <param name="fileName">The settings file name, for the notes.</param>
    /// <param name="waitingForPermission">The user did not click "Read my settings" yet (read-only games).</param>
    public static GamePlan Adapt(GamePlan plan, string gameName, GameSettingsData data,
        IReadOnlyDictionary<string, string>? fileValues, string? fileName, Hardware.GpuVendor? vendor = null,
        bool waitingForPermission = false)
    {
        var notReadHelp = data.Config is null
            ? data.NotReadReason ?? "Sensei does not read this game's settings. Check this value in the game menu."
            : waitingForPermission
                ? "Click \"Read my settings\" above the table. Then Sensei reads this value. He only reads."
                : $"Sensei did not find {fileName ?? "the settings file"}. Start the game once, close it, then open this plan again.";
        var goal = plan.Goal;
        var rows = plan.Rows.Where(r => !data.Drop.Contains(r.Setting)).ToList();

        foreach (var sd in data.Settings)
        {
            if (sd.Vendor is { } only && only != vendor) continue;
            var index = rows.FindIndex(r => r.Setting == sd.Row);
            var generic = index >= 0 ? rows[index] : null;
            var option = ChooseOption(sd, plan, generic);
            if (option is null) continue;

            var current = fileValues is null ? NotRead : CurrentOption(sd, fileValues);
            var currentHelp = current switch
            {
                NotRead when fileValues is null => notReadHelp,
                NotRead => $"Sensei does not know where {gameName} keeps this value. Check it in the game menu.",
                NotInFile => NotInFileHelp,
                _ => null,
            };
            var writes = !sd.ReadOnly && fileValues is not null && sd.Options.TryGetValue(option, out var kv) && kv.Count > 0
                ? kv
                : null;

            string? applyHelp = writes is not null
                ? null
                : data.NoChanges
                    ? $"Sensei does not change {gameName}'s files. The notice above the table says why. Change it in the game menu."
                    : fileValues is null
                        ? notReadHelp
                        : sd.ReadOnly
                            ? "Sensei only reads this line. He is not sure which file value sets this option, so he does not write it. Change it in the game menu."
                            : "Sensei has no file value for this option, so he cannot write it. Change it in the game menu.";

            var gain = sd.Gain ?? generic?.Gain ?? "—";
            if (sd.Gain is null && sd.Levels is not null && PlanEngine.RowWeights.TryGetValue(sd.Row, out var w))
            {
                // The game option may differ from the general level (for example CS2 shadows High for the Frame rate goal).
                var level = sd.Levels.FirstOrDefault(l => l.Value == option).Key;
                if (level is not null && Enum.TryParse<Level>(level, out var lv)) gain = PlanEngine.LevelGain(lv, w.Min, w.Max);
            }

            var row = (generic ?? new PlanRow(sd.Row, current, option, gain, sd.Impact ?? Impact.Low, "—")) with
            {
                Setting = sd.Label ?? sd.Row,
                Current = current,
                Suggested = option,
                Gain = gain,
                Impact = sd.Impact ?? generic?.Impact ?? Impact.Low,
                Flag = sd.Flags is not null && (sd.Flags.TryGetValue(goal, out var f) || sd.Flags.TryGetValue(BaseGoal(goal), out f)) ? f : generic?.Flag,
                Note = sd.Notes is not null && (sd.Notes.TryGetValue(goal, out var n) || sd.Notes.TryGetValue(BaseGoal(goal), out n)) ? n : generic?.Note,
                ApplyValues = writes,
                CurrentHelp = currentHelp,
                ApplyHelp = applyHelp,
            };
            if (index >= 0) rows[index] = row; else rows.Add(row);
        }

        // Lines of the general plan that the game data does not cover stay "Not read".
        for (var i = 0; i < rows.Count; i++)
            if (rows[i].Current == NotRead && !data.Settings.Any(s => (s.Label ?? s.Row) == rows[i].Setting))
                rows[i] = rows[i] with
                {
                    CurrentHelp = fileValues is null && data.Config is null
                        ? notReadHelp
                        : $"Sensei has no data for this line in {gameName} yet. Check it in the game menu.",
                    ApplyHelp = $"Sensei has no data for this line in {gameName} yet, so he cannot change it. Change it in the game menu.",
                };
        var sorted = rows.Select((r, i) => (r, i)).OrderByDescending(x => x.r.Impact).ThenBy(x => x.i).Select(x => x.r).ToList();

        var notes = plan.Notes
            .Where(n => !n.StartsWith("General estimate") && !n.StartsWith("\"Current\""))
            .ToList();
        notes.InsertRange(0, NewNotes(gameName, data, fileValues, fileName, waitingForPermission));

        return plan with { Rows = sorted, Notes = notes, Disclaimer = Disclaimer(data) };
    }

    /// <summary>The notice text for a game whose files Sensei will not change, or null.</summary>
    public static string? Disclaimer(GameSettingsData data) =>
        data.NoChanges ? (data.ReadOnlyReason is { Length: > 0 } r ? r : DefaultReason) + " " + DisclaimerRule : null;

    private static IEnumerable<string> NewNotes(string gameName, GameSettingsData data,
        IReadOnlyDictionary<string, string>? fileValues, string? fileName, bool waitingForPermission)
    {
        yield return data.Estimate is { } e
            ? $"FPS estimate for {gameName}: {e.Source}"
            : $"General estimate: Sensei has no test data for {gameName} yet. FPS numbers are rough.";

        if (data.Config is null)
            yield return "Sensei cannot read this game's settings, so \"Current\" shows \"Not read\". Hover over it to see why.";
        else if (fileValues is null && waitingForPermission)
            yield return "Click \"Read my settings\" to fill the \"Current\" column. Sensei only reads. Nothing is changed or sent.";
        else if (fileValues is null)
            yield return $"Sensei did not find {fileName ?? "the settings file"}. Start the game once, close it, then open this plan again.";
        else if (data.AllReadOnly)
            yield return $"Sensei read your settings file ({fileName}) to show \"Current\". It does not change this file.";
        else
            yield return $"Sensei read your settings file ({fileName}). Select a change and click Apply selected changes, or make it in the game yourself.";

        if (data.Config?.Cloud is { } cloud)
            yield return $"{cloud} can put an older settings file back. If a change does not stay, change it in the game.";

        foreach (var n in data.Notes) yield return n;
    }

    /// <summary>Game data has values for the 3 normal goals: Meta uses Frame rate's, Highest quality uses Quality's.</summary>
    public static Goal BaseGoal(Goal goal) => goal switch { Goal.Meta => Goal.FrameRate, Goal.Highest => Goal.Quality, _ => goal };

    private static string? ChooseOption(SettingData sd, GamePlan plan, PlanRow? generic)
    {
        if (sd.Goals is not null && (sd.Goals.TryGetValue(plan.Goal, out var byGoal) || sd.Goals.TryGetValue(BaseGoal(plan.Goal), out byGoal)))
            return byGoal;
        if (sd.Upscale is not null) return sd.Upscale.TryGetValue(plan.Upscale, out var byUpscale) ? byUpscale : null;
        if (sd.Levels is null) return null;
        if (generic is not null && Enum.TryParse<Level>(generic.Suggested, out var level) && sd.Levels.TryGetValue(level.ToString(), out var byRow))
            return byRow;
        return sd.Levels.TryGetValue(plan.Preset.ToString(), out var byPreset) ? byPreset : null;
    }

    /// <summary>The option whose file values all match the file, or a short text when none matches.</summary>
    public static string CurrentOption(SettingData sd, IReadOnlyDictionary<string, string> fileValues)
    {
        var keys = sd.Options.Values.SelectMany(o => o.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (keys.Count == 0) return NotRead;
        if (!keys.Any(fileValues.ContainsKey)) return NotInFile;

        foreach (var (name, values) in sd.Options)
        {
            if (values.Count > 0 && values.All(v => fileValues.TryGetValue(v.Key, out var have) && SameValue(have, v.Value)))
                return name;
        }
        return "Custom (" + string.Join(", ", keys.Where(fileValues.ContainsKey).Select(k => fileValues[k])) + ")";
    }

    /// <summary>The file value and the wanted value are the same (no case, no spaces, same number).</summary>
    public static bool SameValue(string have, string want) =>
        string.Equals(have.Trim(), want.Trim(), StringComparison.OrdinalIgnoreCase)
        || (double.TryParse(have, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var a)
            && double.TryParse(want, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var b)
            && Math.Abs(a - b) < 1e-6);

    /// <summary>All file changes of the selected rows, in one set.</summary>
    public static IReadOnlyDictionary<string, string> Changes(IEnumerable<PlanRow> selected)
    {
        var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in selected)
            if (row.ApplyValues is { } values)
                foreach (var (k, v) in values) all[k] = v;
        return all;
    }
}
