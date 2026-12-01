using System.Collections.ObjectModel;
using System.Globalization;
using SettingsSensei.App.Services;
using SettingsSensei.Core.Games;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.App.ViewModels;

/// <summary>One goal on the "Can I run it?" result: green, yellow or red.</summary>
public sealed record GoalRowItem(string Name, string Target, string Fps, FpsColor Color, string Hover)
{
    public string ColorName => Color.ToString();

    public string Meaning => Color switch
    {
        FpsColor.Green => "Reaches the target",
        FpsColor.Yellow => "Smooth (60+), under the target",
        FpsColor.Red => "Under 60 FPS",
        _ => "No estimate",
    };
}

/// <summary>
/// The "Can I run it?" tab: one search box with auto-fill (Sensei's games first, then PCGamingWiki when Online),
/// the user's own target, the result in green, yellow or red, and the hardware to check with (this PC or another one).
/// </summary>
public sealed class CanRunViewModel : ObservableObject
{
    private readonly IReadOnlyList<GameInfo> _all;
    private string _search = "";
    private bool _showSuggestions;
    private bool _busy;
    private bool _online;
    private string _customTargetText = "";
    private CanRunResult? _result;
    private string _source = "";
    private bool _useOtherPc;

    public CanRunViewModel(IEnumerable<GameInfo> games)
    {
        _all = games.Where(g => !g.HasParts).OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
        GpuOptions = Array.Empty<string>();
        foreach (var s in PcSetups.Load()) Setups.Add(s);
    }

    public string Intro => "Check how well a PC runs a game before you buy it.";

    public string IntroDetails =>
        "Type a game and click it in the list (or press Enter). Sensei's own games run offline. " +
        "Other games come from PCGamingWiki when Sensei is Online. It is an estimate, not a promise.";

    // ---------- Search and auto-fill ----------

    public string Search
    {
        get => _search;
        set
        {
            if (!Set(ref _search, value)) return;
            Raise(nameof(CanLookUp));
        }
    }

    public ObservableCollection<GameSuggestion> Suggestions { get; } = new();

    public bool ShowSuggestions { get => _showSuggestions; set => Set(ref _showSuggestions, value); }

    /// <summary>Sensei's own games that match the text (starts-with first), at most 6.</summary>
    public IReadOnlyList<GameSuggestion> LocalMatches(string text)
    {
        var key = GameIndex.Normalize(text);
        if (key.Length == 0) return Array.Empty<GameSuggestion>();
        return _all
            .Select(g => (Game: g, Names: g.Aliases.Prepend(g.Name).Select(GameIndex.Normalize).ToList()))
            .Where(x => x.Names.Any(n => n.Contains(key)))
            .OrderBy(x => x.Names.Any(n => n.StartsWith(key)) ? 0 : 1)
            .ThenBy(x => x.Game.Name, StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .Select(x => new GameSuggestion(x.Game.Name, x.Game.Year, x.Game.Publisher, x.Game.Id))
            .ToList();
    }

    /// <summary>Shows Sensei's matches, then the wiki matches that are not Sensei's games.</summary>
    public void SetSuggestions(IReadOnlyList<GameSuggestion> local, IReadOnlyList<GameSuggestion> wiki)
    {
        Suggestions.Clear();
        foreach (var s in local) Suggestions.Add(s);
        var known = local.Select(s => GameIndex.Normalize(s.Name)).ToHashSet();
        foreach (var s in wiki.Where(w => !known.Contains(GameIndex.Normalize(w.Name)) && FindGame(w.Name) is null).Take(8))
            Suggestions.Add(s);
        ShowSuggestions = Suggestions.Count > 0;
    }

    /// <summary>Sensei's game with this exact name or alias, or null.</summary>
    public GameInfo? FindGame(string name)
    {
        var key = GameIndex.Normalize(name);
        return key.Length == 0 ? null
            : _all.FirstOrDefault(g => GameIndex.Normalize(g.Name) == key || g.Aliases.Any(a => GameIndex.Normalize(a) == key));
    }

    public GameInfo? Game(string id) => _all.FirstOrDefault(g => g.Id == id);

    /// <summary>The static "Look up on PCGamingWiki" button: for a typed game that is not Sensei's.</summary>
    public bool CanLookUp => !_busy && _online && _search.Trim().Length >= 2 && FindGame(_search) is null;

    public bool Busy
    {
        get => _busy;
        set { if (Set(ref _busy, value)) Raise(nameof(CanLookUp)); }
    }

    public bool Online
    {
        get => _online;
        set
        {
            if (!Set(ref _online, value)) return;
            Raise(nameof(CanLookUp));
            Raise(nameof(SearchHint));
        }
    }

    public string SearchHint => _online
        ? "Type any game, then click it in the list. Sensei's games show first, then PCGamingWiki."
        : "Sensei is Offline: only Sensei's own games show. Click Offline at the top left to go online.";

    // ---------- Own target ----------

    /// <summary>The "Make your own target" box. Empty: each goal uses its own target.</summary>
    public string CustomTargetText
    {
        get => _customTargetText;
        set
        {
            var digits = new string((value ?? "").Where(char.IsDigit).Take(4).ToArray());
            if (Set(ref _customTargetText, digits)) CustomTargetChanged?.Invoke();
            else if (digits != value) Raise(nameof(CustomTargetText));
        }
    }

    public event Action? CustomTargetChanged;

    public int? CustomTarget =>
        int.TryParse(_customTargetText, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= PlanEngine.MinTarget
            ? Math.Min(n, PlanEngine.MaxTarget)
            : null;

    // ---------- Result ----------

    private int _refreshHz = 60;
    private int? _fpsCap;

    public void Show(CanRunResult? result, string source, int refreshHz = 60, int? fpsCap = null)
    {
        _result = result;
        _source = source;
        _refreshHz = refreshHz;
        _fpsCap = fpsCap;
        foreach (var name in new[] { nameof(HasResult), nameof(Headline), nameof(Source), nameof(GoalRows), nameof(Lines), nameof(TargetNote) })
            Raise(name);
    }

    public void Clear() => Show(null, "");

    public CanRunResult? Result => _result;
    public bool HasResult => _result is not null;
    public string Headline => _result?.Headline ?? "";
    public string Source => _source;

    public string TargetNote => _result?.CustomTarget is { } t
        ? $"Your own target: {t} FPS for every goal."
        : "Each goal uses its own target. Type your own target to change it.";

    public IReadOnlyList<GoalRowItem> GoalRows => _result?.Goals.Select(g => new GoalRowItem(
        g.Goal switch { Goal.FrameRate => "Frame rate", Goal.Quality => "Quality", _ => "Middle" },
        $"{g.TargetFps} FPS",
        g.EstimatedFps is { } f ? $"~{f} FPS" : "no estimate",
        g.Color,
        _result.CustomTarget is { } own
            ? $"You set your own target: {own} FPS. Sensei checks every goal against it. Empty the Make your own target field to use Sensei's targets again."
            : PlanEngine.TargetExplanation(g.Goal, g.TargetFps, _refreshHz, _fpsCap,
                "type your number in the Make your own target field."))).ToList() ?? new List<GoalRowItem>();

    public IReadOnlyList<string> Lines => _result?.Lines ?? Array.Empty<string>();

    // ---------- Hardware: this PC or another PC ----------

    /// <summary>False: "Detected hardware" (this PC). True: "Change detected hardware".</summary>
    public bool UseOtherPc
    {
        get => _useOtherPc;
        set
        {
            if (!Set(ref _useOtherPc, value)) return;
            Raise(nameof(UseThisPc));
            HardwareChanged?.Invoke();
        }
    }

    public bool UseThisPc
    {
        get => !_useOtherPc;
        set => UseOtherPc = !value;
    }

    public event Action? HardwareChanged;

    private IReadOnlyList<string> _detectedLines = Array.Empty<string>();
    public IReadOnlyList<string> DetectedLines { get => _detectedLines; set => Set(ref _detectedLines, value); }

    public IReadOnlyList<string> GpuOptions { get; set; }
    public IReadOnlyList<string> CpuOptions { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> RamOptions => HardwareScreenViewModel.RamOptions;
    public IReadOnlyList<string> ResolutionOptions => HardwareScreenViewModel.CommonResolutions;
    public IReadOnlyList<string> RefreshOptions => HardwareScreenViewModel.RefreshOptions;

    private string _gpu = "", _cpu = "", _ram = "", _resolution = "", _refresh = "";
    public string OtherGpu { get => _gpu; set { if (Set(ref _gpu, value ?? "")) HardwareChanged?.Invoke(); } }
    public string OtherCpu { get => _cpu; set => Set(ref _cpu, value ?? ""); }
    public string OtherRam { get => _ram; set { if (Set(ref _ram, value ?? "")) HardwareChanged?.Invoke(); } }
    public string OtherResolution { get => _resolution; set { if (Set(ref _resolution, value ?? "")) HardwareChanged?.Invoke(); } }
    public string OtherRefresh { get => _refresh; set { if (Set(ref _refresh, value ?? "")) HardwareChanged?.Invoke(); } }

    /// <summary>Fills every empty part with the scanned value. Unchanged parts always use the scan.</summary>
    public void FillEmptyFrom(string gpu, string cpu, string ram, string resolution, string refresh, bool all = false)
    {
        if (all || _gpu.Length == 0) _gpu = gpu;
        if (all || _cpu.Length == 0) _cpu = cpu;
        if (all || _ram.Length == 0) _ram = ram;
        if (all || _resolution.Length == 0) _resolution = resolution;
        if (all || _refresh.Length == 0) _refresh = refresh;
        foreach (var n in new[] { nameof(OtherGpu), nameof(OtherCpu), nameof(OtherRam), nameof(OtherResolution), nameof(OtherRefresh) })
            Raise(n);
        HardwareChanged?.Invoke();
    }

    private string _setupName = "";
    public string SetupName { get => _setupName; set => Set(ref _setupName, value ?? ""); }

    public ObservableCollection<PcSetup> Setups { get; } = new();

    private PcSetup? _selectedSetup;
    public PcSetup? SelectedSetup
    {
        get => _selectedSetup;
        set
        {
            if (!Set(ref _selectedSetup, value) || value is null) return;
            _gpu = value.Gpu ?? ""; _cpu = value.Cpu ?? ""; _ram = value.Ram ?? "";
            _resolution = value.Resolution ?? ""; _refresh = value.Refresh ?? "";
            _setupName = value.Name;
            foreach (var n in new[] { nameof(OtherGpu), nameof(OtherCpu), nameof(OtherRam), nameof(OtherResolution), nameof(OtherRefresh), nameof(SetupName) })
                Raise(n);
            HardwareChanged?.Invoke();
        }
    }

    public bool HasSetups => Setups.Count > 0;

    /// <summary>Saves (or replaces) the setup with the typed name. Returns a message for the user.</summary>
    public string SaveSetup()
    {
        var name = _setupName.Trim();
        if (name.Length == 0) return "Type a name for this PC first (for example \"Alex's PC\").";
        if (name.Length > 40) name = name[..40];
        var setup = new PcSetup { Name = name, Gpu = _gpu, Cpu = _cpu, Ram = _ram, Resolution = _resolution, Refresh = _refresh };
        var old = Setups.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        if (old is not null) Setups[Setups.IndexOf(old)] = setup; else Setups.Add(setup);
        Raise(nameof(HasSetups));
        _selectedSetup = setup;
        Raise(nameof(SelectedSetup));
        return PcSetups.Save(Setups) ? $"Saved \"{name}\" on this computer." : "Windows did not let Sensei save the file.";
    }

    public string DeleteSetup()
    {
        if (_selectedSetup is not { } s) return "Select a saved PC first.";
        Setups.Remove(s);
        _selectedSetup = null;
        Raise(nameof(SelectedSetup));
        Raise(nameof(HasSetups));
        return PcSetups.Save(Setups) ? $"Deleted \"{s.Name}\"." : "Windows did not let Sensei save the file.";
    }
}
