using SettingsSensei.Core.AntiCheat;

namespace SettingsSensei.App.ViewModels;

/// <summary>One line with a result icon (Your PC, or a requirement of an anti-cheat).</summary>
public sealed record CheckLine(string Icon, string Label, string Detail, string? Note)
{
    public static string IconOf(CheckState state) => state switch
    {
        CheckState.Pass => "✅",
        CheckState.Fail => "❌",
        _ => "\U0001F50D",
    };
}

public sealed record CheckGroup(string Name, string Icon, IReadOnlyList<CheckLine> Lines, string? Url)
{
    public bool HasUrl => Url is not null;
}

public sealed record AntiCheatCard(string Name, string Games, string Icon, string Verdict, IReadOnlyList<CheckGroup> Groups, string HelpUrl);

/// <summary>The Anti-cheat tab. Report only: Sensei reads and compares, and changes nothing.</summary>
public sealed class AntiCheatViewModel : ObservableObject
{
    private readonly AntiCheatFile _data;
    private SecurityStatus _status = new();
    private IReadOnlyList<CheckLine> _pc = Array.Empty<CheckLine>();
    private IReadOnlyList<AntiCheatCard> _cards = Array.Empty<AntiCheatCard>();
    private bool _deepDone;

    public AntiCheatViewModel(AntiCheatFile data) => _data = data;

    public string Intro => "Does this PC meet each anti-cheat's Windows requirements?";

    public string IntroDetails =>
        "Sensei reads your Windows security settings and compares them with the official requirements of each anti-cheat. " +
        "He only reports. He changes nothing in Windows or the BIOS. Each anti-cheat has a link to its official help page. " +
        $"Requirements checked on {_data.Checked}.";

    public IReadOnlyList<CheckLine> PcLines { get => _pc; private set => Set(ref _pc, value); }
    public IReadOnlyList<AntiCheatCard> Cards { get => _cards; private set => Set(ref _cards, value); }
    public bool DeepDone { get => _deepDone; private set => Set(ref _deepDone, value); }
    public bool HasScan { get; private set; }

    public void Show(SecurityStatus status, bool deep)
    {
        _status = status;
        HasScan = true;
        DeepDone = deep;

        static string YesNo(bool? v, string yes, string no) => v switch { true => yes, false => no, _ => "Could not read. Check manually." };
        static string Icon(bool? v) => CheckLine.IconOf(v switch { true => CheckState.Pass, false => CheckState.Fail, _ => CheckState.Unknown });

        var lines = new List<CheckLine>
        {
            new(status.WindowsBuild is null ? CheckLine.IconOf(CheckState.Unknown) : "\U0001FA9F", "Windows",
                status.WindowsBuild is { } b ? $"{status.WindowsVersion} (build {b})" : "Could not read.", null),
            new(Icon(status.Uefi), "Start mode", YesNo(status.Uefi, "UEFI", "Legacy BIOS (Secure Boot needs UEFI)"), null),
            new(Icon(status.Tpm20), "TPM 2.0", YesNo(status.Tpm20, "Found", "Not found"), null),
            new(deep ? Icon(status.TpmReady) : CheckLine.IconOf(CheckState.Unknown), "TPM enabled and activated",
                deep ? YesNo(status.TpmReady, "Yes", "No") : "Only the Deep check (admin) can read this.", null),
            new(Icon(status.SecureBoot), "Secure Boot", YesNo(status.SecureBoot, "On", "Off"), null),
            new(Icon(status.Iommu), "IOMMU (VT-d / AMD-Vi)", YesNo(status.Iommu, "On", "Not found"), null),
            new(Icon(status.Vbs), "Virtualization-Based Security", YesNo(status.Vbs, "Running", "Not running"), null),
            new(Icon(status.Hvci), "Memory integrity (HVCI)", YesNo(status.Hvci, "Running", "Not running"), null),
        };
        PcLines = lines;

        Cards = AntiCheatEvaluator.Evaluate(status, _data).Select(r => new AntiCheatCard(
            r.AntiCheat.Name,
            r.AntiCheat.Games,
            CheckLine.IconOf(r.State),
            r.State switch
            {
                CheckState.Pass => "Your PC meets the requirements.",
                CheckState.Fail => "Your PC does not meet the requirements. See the official help page.",
                _ => "Some items need a manual check.",
            },
            r.Groups.Select(g => new CheckGroup(g.Name, CheckLine.IconOf(g.State),
                g.Results.Select(x => new CheckLine(CheckLine.IconOf(x.State), x.Label, x.Detail, x.Note)).ToList(),
                g.Url)).ToList(),
            r.AntiCheat.HelpUrl)).ToList();
    }

    /// <summary>Keeps the normal values and adds what only the Deep check can read.</summary>
    public void AddDeep(SecurityStatus deep) =>
        Show(_status with { TpmReady = deep.TpmReady, Tpm20 = deep.Tpm20 ?? _status.Tpm20 }, deep: true);
}
