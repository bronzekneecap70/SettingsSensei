using SettingsSensei.Core.Games;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.App.ViewModels;

/// <summary>The "Can I run it?" tab: pick a game from Sensei's list, or look up any game on PCGamingWiki.</summary>
public sealed class CanRunViewModel : ObservableObject
{
    private readonly IReadOnlyList<GameInfo> _all;
    private string _search = "";
    private GameInfo? _selected;
    private CanRunResult? _result;
    private string _source = "";
    private bool _busy;

    public CanRunViewModel(IEnumerable<GameInfo> games) =>
        _all = games.Where(g => !g.HasParts).OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();

    public string Intro =>
        "Check how well your PC runs a game before you buy it. Sensei uses the hardware from step 1 of Game plan. " +
        "Pick one of Sensei's games, or type any game and look it up on PCGamingWiki.";

    public string Search
    {
        get => _search;
        set
        {
            if (!Set(ref _search, value)) return;
            Raise(nameof(Visible));
            Raise(nameof(CanLookUp));
            Raise(nameof(LookUpText));
        }
    }

    public IReadOnlyList<GameInfo> Visible
    {
        get
        {
            var key = GameIndex.Normalize(_search);
            return key.Length == 0
                ? _all
                : _all.Where(g => GameIndex.Normalize(g.Name).Contains(key)
                                  || g.Aliases.Any(a => GameIndex.Normalize(a).Contains(key))).ToList();
        }
    }

    public GameInfo? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    /// <summary>The typed name is not one of Sensei's games: offer the PCGamingWiki lookup.</summary>
    public bool CanLookUp => !_busy && _search.Trim().Length >= 2 &&
                             !_all.Any(g => GameIndex.Normalize(g.Name) == GameIndex.Normalize(_search));

    public string LookUpText => $"Look up \"{_search.Trim()}\" on PCGamingWiki";

    public bool Busy
    {
        get => _busy;
        set { if (Set(ref _busy, value)) Raise(nameof(CanLookUp)); }
    }

    public void Show(CanRunResult result, string source)
    {
        _result = result;
        _source = source;
        Raise(nameof(HasResult));
        Raise(nameof(Headline));
        Raise(nameof(Icon));
        Raise(nameof(Source));
        Raise(nameof(GoalLines));
        Raise(nameof(Lines));
    }

    public bool HasResult => _result is not null;
    public string Headline => _result?.Headline ?? "";
    public string Source => _source;

    public string Icon => _result?.Verdict switch
    {
        RunVerdict.RunsWell => "✅",
        RunVerdict.Good => "\U0001F44D",
        RunVerdict.Playable => "⚠",
        RunVerdict.TooWeak => "❌",
        _ => "❔",
    };

    public IReadOnlyList<string> GoalLines => _result?.Goals.Select(g =>
    {
        var name = g.Goal switch { Goal.FrameRate => "⚡ Frame rate", Goal.Quality => "\U0001F3A8 Quality", _ => "⚖ Middle" };
        var fps = g.EstimatedFps is { } f ? $"about {f} FPS" : "no estimate";
        return $"{name} (target {g.TargetFps} FPS): {fps}{(g.Reached ? "  ✔" : "")}";
    }).ToList() ?? new List<string>();

    public IReadOnlyList<string> Lines => _result?.Lines ?? Array.Empty<string>();
}
