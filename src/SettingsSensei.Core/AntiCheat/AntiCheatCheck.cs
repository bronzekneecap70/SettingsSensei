using System.Text.Json;
using System.Text.Json.Serialization;

namespace SettingsSensei.Core.AntiCheat;

/// <summary>A Windows security feature that an anti-cheat can require.</summary>
public enum SecurityCheck { Windows11, WindowsBuild, Tpm20, SecureBoot, Iommu, Vbs, Hvci }

/// <summary>Result of one check. Unknown: Windows did not let Sensei read it ("check manually").</summary>
public enum CheckState { Pass, Fail, Unknown }

/// <summary>
/// What Sensei read from this PC. Null means "could not read". Sensei only reads these values;
/// he never changes Windows, BIOS or driver settings.
/// </summary>
public sealed record SecurityStatus
{
    public int? WindowsBuild { get; init; }
    public string? WindowsVersion { get; init; }
    public bool? Uefi { get; init; }
    public bool? Tpm20 { get; init; }
    public bool? SecureBoot { get; init; }
    public bool? Iommu { get; init; }
    public bool? Vbs { get; init; }
    public bool? Hvci { get; init; }

    /// <summary>TPM enabled and activated (only the admin Deep check can read this).</summary>
    public bool? TpmReady { get; init; }

    public bool IsWindows11 => WindowsBuild >= 22000;
}

public sealed record RequirementData
{
    public SecurityCheck Check { get; init; }
    public int? MinBuild { get; init; }
    public string Group { get; init; } = "Required";
    public bool OnlyOnWindows11 { get; init; }
    public string? Note { get; init; }
}

public sealed record AntiCheatData
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string Games { get; init; } = "";
    public string HelpUrl { get; init; } = "";
    public IReadOnlyList<RequirementData> Requirements { get; init; } = Array.Empty<RequirementData>();
    public Dictionary<string, string> GroupUrls { get; init; } = new();
}

public sealed record AntiCheatFile
{
    public string Checked { get; init; } = "";
    public IReadOnlyList<AntiCheatData> AntiCheats { get; init; } = Array.Empty<AntiCheatData>();

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    public static AntiCheatFile FromJson(string json) =>
        JsonSerializer.Deserialize<AntiCheatFile>(json, Json) ?? new AntiCheatFile();
}

/// <summary>One requirement line on the Anti-cheat tab.</summary>
public sealed record RequirementResult(string Label, CheckState State, string Detail, string? Note);

/// <summary>A group of requirements ("Required", or an optional mode) with its own result.</summary>
public sealed record RequirementGroup(string Name, CheckState State, IReadOnlyList<RequirementResult> Results, string? Url);

/// <summary>The result for one anti-cheat.</summary>
public sealed record AntiCheatResult(AntiCheatData AntiCheat, CheckState State, IReadOnlyList<RequirementGroup> Groups);

/// <summary>Compares what Sensei read with each anti-cheat's requirements. Report only.</summary>
public static class AntiCheatEvaluator
{
    public static string Label(SecurityCheck check, int? minBuild = null) => check switch
    {
        SecurityCheck.Windows11 => "Windows 11",
        SecurityCheck.WindowsBuild => minBuild switch
        {
            >= 26200 => "Windows 11 version 25H2 or newer",
            >= 22000 => $"Windows 11 (build {minBuild} or newer)",
            19045 => "Windows 10 version 22H2 or newer",
            _ => $"Windows build {minBuild} or newer",
        },
        SecurityCheck.Tpm20 => "TPM 2.0",
        SecurityCheck.SecureBoot => "Secure Boot",
        SecurityCheck.Iommu => "IOMMU (Intel VT-d / AMD-Vi)",
        SecurityCheck.Vbs => "Virtualization-Based Security (VBS)",
        SecurityCheck.Hvci => "Memory integrity (HVCI)",
        _ => check.ToString(),
    };

    /// <summary>The state and a short text of what Sensei read, for one check.</summary>
    public static (CheckState State, string Detail) Evaluate(SecurityStatus s, SecurityCheck check, int? minBuild = null)
    {
        static (CheckState, string) Flag(bool? value, string on, string off) => value switch
        {
            true => (CheckState.Pass, on),
            false => (CheckState.Fail, off),
            _ => (CheckState.Unknown, "Windows did not let Sensei read this. Check manually."),
        };

        switch (check)
        {
            case SecurityCheck.Windows11:
            case SecurityCheck.WindowsBuild:
                if (s.WindowsBuild is not { } build) return (CheckState.Unknown, "Sensei could not read the Windows version.");
                var need = check == SecurityCheck.Windows11 ? 22000 : minBuild ?? 0;
                var have = s.WindowsVersion is { Length: > 0 } v ? $"{v} (build {build})" : $"build {build}";
                return build >= need ? (CheckState.Pass, $"You have {have}.") : (CheckState.Fail, $"You have {have}.");
            case SecurityCheck.Tpm20:
                if (s.TpmReady == false) return (CheckState.Fail, "A TPM is present, but it is not enabled and activated.");
                return Flag(s.Tpm20, "TPM 2.0 found.", "No TPM 2.0 found (missing, off, or version 1.2).");
            case SecurityCheck.SecureBoot:
                if (s.SecureBoot is null && s.Uefi == false) return (CheckState.Fail, "Windows starts in legacy BIOS mode, so Secure Boot is off.");
                return Flag(s.SecureBoot, "Secure Boot is on.", "Secure Boot is off.");
            case SecurityCheck.Iommu:
                return Flag(s.Iommu, "IOMMU is on.", "Sensei found no IOMMU. It is usually off in the BIOS.");
            case SecurityCheck.Vbs:
                return Flag(s.Vbs, "VBS is running.", "VBS is not running.");
            case SecurityCheck.Hvci:
                return Flag(s.Hvci, "Memory integrity is running.", "Memory integrity is not running.");
            default:
                return (CheckState.Unknown, "");
        }
    }

    public static IReadOnlyList<AntiCheatResult> Evaluate(SecurityStatus status, AntiCheatFile file) =>
        file.AntiCheats.Select(ac => Evaluate(status, ac)).ToList();

    public static AntiCheatResult Evaluate(SecurityStatus status, AntiCheatData ac)
    {
        var groups = ac.Requirements
            .Where(r => !r.OnlyOnWindows11 || status.WindowsBuild is null || status.IsWindows11)
            .GroupBy(r => r.Group)
            .Select(g =>
            {
                var results = g.Select(r =>
                {
                    var (state, detail) = Evaluate(status, r.Check, r.MinBuild);
                    return new RequirementResult(Label(r.Check, r.MinBuild), state, detail, r.Note);
                }).ToList();
                return new RequirementGroup(g.Key, Combine(results.Select(x => x.State)), results,
                    ac.GroupUrls.TryGetValue(g.Key, out var url) ? url : null);
            })
            .ToList();

        // The overall result counts only the required group; optional modes are shown on their own.
        var required = groups.Where(g => g.Name == "Required").Select(g => g.State).ToList();
        var overall = required.Count == 0 ? CheckState.Pass : Combine(required);
        return new AntiCheatResult(ac, overall, groups);
    }

    private static CheckState Combine(IEnumerable<CheckState> states)
    {
        var list = states.ToList();
        if (list.Contains(CheckState.Fail)) return CheckState.Fail;
        if (list.Contains(CheckState.Unknown)) return CheckState.Unknown;
        return CheckState.Pass;
    }
}
