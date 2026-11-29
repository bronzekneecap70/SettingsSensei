using System.Text.Json;
using System.Text.Json.Serialization;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.Core.GameData;

/// <summary>
/// The settings data of one game (data/games/settings/&lt;id&gt;.json): where its settings file is,
/// which lines of the game plan it has, what each option writes to the file, and its FPS estimate.
/// </summary>
public sealed record GameSettingsData
{
    public required string Id { get; init; }

    /// <summary>
    /// Name of a shared template (data/games/templates/&lt;name&gt;.json) whose lines, notes and dropped lines
    /// are added to this game's own. Many games of one engine use the same settings file layout.
    /// </summary>
    public string? Template { get; init; }

    /// <summary>Sensei only reads this game's file and never writes it (for example a publisher rule).</summary>
    public bool AllReadOnly { get; init; }

    /// <summary>
    /// Why Sensei does not change this game's files (shown in the notice above the plan).
    /// Used when the game has no settings file entry or <see cref="AllReadOnly"/> is set.
    /// </summary>
    public string? ReadOnlyReason { get; init; }

    /// <summary>Sensei can change none of this game's settings.</summary>
    public bool NoChanges => Config is null || AllReadOnly;

    /// <summary>
    /// Sensei reads this game's settings only after the user clicks "Read my settings" and says yes
    /// (games whose files Sensei will not change).
    /// </summary>
    public bool NeedsReadPermission => Config is not null && AllReadOnly;

    /// <summary>Why the Current column says "Not read" for a game whose settings Sensei cannot read (hover help).</summary>
    public string? NotReadReason { get; init; }

    public EstimateData? Estimate { get; init; }
    public ConfigFileData? Config { get; init; }

    /// <summary>General plan lines that this game does not have (they are removed from its plan).</summary>
    public IReadOnlyList<string> Drop { get; init; } = Array.Empty<string>();

    public IReadOnlyList<SettingData> Settings { get; init; } = Array.Empty<SettingData>();

    /// <summary>Extra notes for the plan, for example about a game's own rules.</summary>
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static GameSettingsData FromJson(string json) =>
        JsonSerializer.Deserialize<GameSettingsData>(json, Json) ?? throw new InvalidDataException("Empty game data.");

    /// <summary>
    /// Loads a game's data with its template. <paramref name="read"/> gets a path inside the data folder
    /// (for example "games/settings/fortnite.json") and returns the text.
    /// </summary>
    public static GameSettingsData Load(string id, Func<string, string> read)
    {
        var data = FromJson(read($"games/settings/{id}.json"));
        if (data.Template is { Length: > 0 } name)
        {
            var template = FromJson(read($"games/templates/{name}.json"));
            var own = data.Settings.Select(s => s.Row).ToHashSet();
            data = data with
            {
                Settings = data.Settings.Concat(template.Settings.Where(s => !own.Contains(s.Row))).ToList(),
                Notes = data.Notes.Concat(template.Notes).ToList(),
                Drop = data.Drop.Concat(template.Drop).Distinct().ToList(),
            };
        }
        if (data.AllReadOnly)
            data = data with { Settings = data.Settings.Select(s => s with { ReadOnly = true }).ToList() };
        data.Config?.Validate();
        return data;
    }
}

public sealed record EstimateData
{
    /// <summary>Reference PC (RTX 4080 Super, 1440p, High, GPU-limited) average FPS in this game.</summary>
    public double BaseFps { get; init; }

    /// <summary>Highest FPS the engine reaches (CPU or engine limit).</summary>
    public double Ceiling { get; init; }

    /// <summary>Where the numbers come from, shown in the plan.</summary>
    public string Source { get; init; } = "";

    /// <summary>The highest FPS the game works correctly at, or null (see <see cref="GameEstimate.FpsCap"/>).</summary>
    public int? FpsCap { get; init; }
    public string? CapReason { get; init; }

    /// <summary>Features of the game's own menu. A missing feature is never suggested.</summary>
    public bool Upscaling { get; init; } = true;
    public bool RayTracing { get; init; } = true;
    public bool FrameGeneration { get; init; } = true;

    public GameEstimate ToEstimate() => new(BaseFps, Ceiling)
    {
        FpsCap = FpsCap,
        CapReason = CapReason,
        Upscaling = Upscaling,
        RayTracing = RayTracing,
        FrameGeneration = FrameGeneration,
    };
}

/// <summary>
/// Settings file formats. WtfSet, XmlNamed and Json are read-only: Sensei never writes them.
/// </summary>
/// <summary>
/// Settings file formats. WtfSet, XmlNamed, Json and CodCst are read only: Sensei never writes them.
/// CodCst: Call of Duty "Key@0;hash;hash = value // comment" (and older "Key:0.0 = \"value\"") lines.
/// </summary>
public enum ConfigFormat { KeyValues, Ini, ColonKeyValue, WtfSet, XmlNamed, Json, CodCst }

public sealed record ConfigFileData
{
    public ConfigFormat Format { get; init; }

    /// <summary>
    /// Where the file is. Start: "steam-userdata" (Steam\userdata\&lt;each account&gt;),
    /// "documents", "localappdata", "appdata", "install" (the game's install folder)
    /// or "registry" (HKEY_CURRENT_USER; Path is the key, <see cref="RegistryValue"/> the value; read only).
    /// </summary>
    public string Location { get; init; } = "documents";

    /// <summary>
    /// Path inside the location, with forward slashes. Several paths are separated with "|"
    /// (for example a DX11 and a DX12 file); the newest file is used.
    /// </summary>
    public string Path { get; init; } = "";

    /// <summary>
    /// INI section of the settings (for Ini files), or null for keys in any section.
    /// A key can also name its own section: "[Display]iShadowMapResolution".
    /// </summary>
    public string? Section { get; init; }

    /// <summary>Process names of the game (without .exe). Sensei only writes when none of them runs.</summary>
    public IReadOnlyList<string> Processes { get; init; } = Array.Empty<string>();

    /// <summary>Name of a cloud service that can overwrite the file (for a warning), or null.</summary>
    public string? Cloud { get; init; }

    /// <summary>For "registry": the start of the value name (the game adds a number to it).</summary>
    public string? RegistryValue { get; init; }

    public static readonly IReadOnlySet<string> Locations =
        new HashSet<string> { "steam-userdata", "documents", "localappdata", "appdata", "install", "registry" };

    /// <summary>
    /// Stops a bad data file (for example a damaged update) from pointing Sensei outside the game's own folder:
    /// a known location, and a relative path without "..", drive letters or wildcards.
    /// </summary>
    public void Validate()
    {
        if (!Locations.Contains(Location)) throw new InvalidDataException($"Unknown settings location: {Location}");
        foreach (var path in Path.Split('|', StringSplitOptions.TrimEntries))
        {
            var parts = path.Split('/');
            if (path.Length == 0 || path.StartsWith('/') || path.Contains('\\') || path.Contains(':') || path.IndexOfAny(new[] { '*', '?', '"', '<', '>' }) >= 0
                || parts.Any(p => p.Length == 0 || p == "." || p == ".."))
                throw new InvalidDataException($"Unsafe settings path: {path}");
        }
        if (Location == "registry" && string.IsNullOrWhiteSpace(RegistryValue))
            throw new InvalidDataException("A registry location needs a value name.");
    }
}

/// <summary>One line of a game's plan.</summary>
public sealed record SettingData
{
    /// <summary>The general plan line this replaces (for example "Shadows"), or a new line name.</summary>
    public required string Row { get; init; }

    /// <summary>The name the game uses in its menu.</summary>
    public string? Label { get; init; }

    /// <summary>Option name in the game menu -> file keys and values. Empty values: Sensei cannot write it.</summary>
    public Dictionary<string, Dictionary<string, string>> Options { get; init; } = new();

    /// <summary>General level (Off, Low, Medium, High, Ultra) -> option name.</summary>
    public Dictionary<string, string>? Levels { get; init; }

    /// <summary>Goal -> option name. Wins over Levels.</summary>
    public Dictionary<Goal, string>? Goals { get; init; }

    /// <summary>Upscaling choice (Native, Quality, Balanced) -> option name, for the upscaling line.</summary>
    public Dictionary<Upscale, string>? Upscale { get; init; }

    public Dictionary<Goal, string>? Flags { get; init; }
    public Dictionary<Goal, string>? Notes { get; init; }

    /// <summary>For new lines (or to replace the general text).</summary>
    public Impact? Impact { get; init; }
    public string? Gain { get; init; }

    /// <summary>Show this line, but never write it (the file value is not known for sure).</summary>
    public bool ReadOnly { get; init; }

    /// <summary>Only for this graphics card maker (for example NVIDIA Reflex), or null for all.</summary>
    public SettingsSensei.Core.Hardware.GpuVendor? Vendor { get; init; }
}
