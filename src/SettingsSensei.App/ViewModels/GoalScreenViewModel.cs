using System.Globalization;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.App.ViewModels;

/// <summary>The "Pick a goal" screen: Frame rate, Middle or Quality (or the not recommended Meta and Highest quality), and an optional own target FPS.</summary>
public sealed class GoalScreenViewModel : ObservableObject
{
    private PlanInput? _base;
    private Goal _goal = Goal.Middle;
    private bool _useCustom;
    private string _customText = "";
    private string? _customError;
    private string _estimateText = "";
    private bool _allowBalanced;

    public string GameName => _base?.GameName ?? "";

    /// <summary>Starts the screen for a game. The goal that fits the game's category is preselected.</summary>
    public void Load(PlanInput input)
    {
        _base = input;
        _useCustom = false;
        _customText = "";
        _allowBalanced = false;
        Goal = PlanEngine.SuggestedGoal(input.Category);
        RaiseAll();
    }

    public Goal SuggestedGoal => PlanEngine.SuggestedGoal(_base?.Category);

    public Goal Goal
    {
        get => _goal;
        set { if (Set(ref _goal, value)) RaiseAll(); }
    }

    public bool IsFrameRate { get => Goal == Goal.FrameRate; set { if (value) Goal = Goal.FrameRate; } }
    public bool IsMiddle { get => Goal == Goal.Middle; set { if (value) Goal = Goal.Middle; } }
    public bool IsQuality { get => Goal == Goal.Quality; set { if (value) Goal = Goal.Quality; } }
    public bool IsMeta { get => Goal == Goal.Meta; set { if (value) Goal = Goal.Meta; } }
    public bool IsHighest { get => Goal == Goal.Highest; set { if (value) Goal = Goal.Highest; } }

    /// <summary>Meta or Highest quality is selected: the screen shows Sensei's warning.</summary>
    public bool IsFixedGoal => PlanEngine.IsFixed(Goal);
    public string? FixedWarning => PlanEngine.FixedWarning(Goal);

    public string FrameRateTarget => TargetLine(Goal.FrameRate);
    public string MiddleTarget => TargetLine(Goal.Middle);
    public string QualityTarget => TargetLine(Goal.Quality);

    public string FrameRateHover => Hover(Goal.FrameRate);
    public string MiddleHover => Hover(Goal.Middle);
    public string QualityHover => Hover(Goal.Quality);
    public string MetaHover => Hover(Goal.Meta);
    public string HighestHover => Hover(Goal.Highest);

    private string Hover(Goal goal)
    {
        var target = _base is null ? PlanEngine.DefaultTarget(goal, 60) : PlanEngine.GoalTarget(_base, goal);
        return PlanEngine.TargetExplanation(goal, target, _base?.RefreshHz ?? 60, _base?.Estimate?.FpsCap,
            "select Use my own target FPS below and type your number in the field.");
    }

    public string MetaTarget => "No FPS target. Not recommended.";
    public string HighestTarget => "No FPS target. Not recommended.";

    private string TargetLine(Goal goal) =>
        $"Target: {(_base is null ? PlanEngine.DefaultTarget(goal, 60) : PlanEngine.GoalTarget(_base, goal))} FPS" + (goal == SuggestedGoal ? "  ·  Sensei's pick" : "");

    public bool UseCustom
    {
        get => _useCustom;
        set { if (Set(ref _useCustom, value)) RaiseAll(); }
    }

    public string CustomText
    {
        get => _customText;
        set { if (Set(ref _customText, value)) RaiseAll(); }
    }

    public string? CustomError { get => _customError; private set => Set(ref _customError, value); }

    public string EstimateText { get => _estimateText; private set => Set(ref _estimateText, value); }

    /// <summary>The user said yes to upscaling Balanced (only asked when the hardware is limited).</summary>
    public bool AllowBalanced
    {
        get => _allowBalanced;
        set { if (Set(ref _allowBalanced, value)) RaiseAll(); }
    }

    public bool CanContinue => CurrentInput() is not null;

    /// <summary>The plan input for the choices on screen, or null when the own target is not a valid number.</summary>
    public PlanInput? CurrentInput()
    {
        if (_base is null) return null;
        int? custom = null;
        if (UseCustom)
        {
            if (!int.TryParse(CustomText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var fps)
                || fps < PlanEngine.MinTarget || fps > PlanEngine.MaxTarget)
                return null;
            custom = fps;
        }
        return _base with { Goal = Goal, CustomTargetFps = custom, AllowBalancedUpscaling = AllowBalanced };
    }

    /// <summary>Sets the own target to a number (used when the user lowers the target to what the hardware can do).</summary>
    public void SetCustomTarget(int fps)
    {
        _useCustom = true;
        _customText = fps.ToString(CultureInfo.InvariantCulture);
        RaiseAll();
    }

    private void RaiseAll()
    {
        Raise(nameof(Goal));
        Raise(nameof(IsFrameRate));
        Raise(nameof(IsMiddle));
        Raise(nameof(IsQuality));
        Raise(nameof(IsMeta));
        Raise(nameof(IsHighest));
        Raise(nameof(IsFixedGoal));
        Raise(nameof(FixedWarning));
        Raise(nameof(FrameRateTarget));
        Raise(nameof(MiddleTarget));
        Raise(nameof(QualityTarget));
        Raise(nameof(FrameRateHover));
        Raise(nameof(MiddleHover));
        Raise(nameof(QualityHover));
        Raise(nameof(UseCustom));
        Raise(nameof(CustomText));
        Raise(nameof(AllowBalanced));
        Raise(nameof(GameName));

        CustomError = UseCustom && CurrentInput() is null
            ? $"Type a number from {PlanEngine.MinTarget} to {PlanEngine.MaxTarget}."
            : null;

        var input = CurrentInput();
        if (input is null) { EstimateText = ""; }
        else
        {
            var plan = PlanEngine.Build(input);
            EstimateText = PlanEngine.IsFixed(input.Goal)
                ? plan.EstimatedFps is null
                    ? "No FPS target. Sensei does not know your graphics card, so he cannot estimate FPS."
                    : $"No FPS target. Sensei's estimate if all changes are made: ~{plan.EstimatedFps} FPS."
                : plan.EstimatedFps is null
                ? $"Target: {plan.TargetFps} FPS. Sensei does not know your graphics card, so he cannot estimate FPS."
                : plan.HardwareLimited
                    ? $"Target: {plan.TargetFps} FPS. Sensei's estimate if all changes are made: ~{plan.MaxReachableFps} FPS (the most your PC reaches in this game)."
                    : $"Target: {plan.TargetFps} FPS. Sensei's estimate if all changes are made: ~{plan.EstimatedFps} FPS.";
        }
        Raise(nameof(CanContinue));
    }
}

/// <summary>One line of the game plan table, with the select box for Apply.</summary>
public sealed class PlanRowItem : ObservableObject
{
    private bool _isSelected;

    public PlanRowItem(PlanRow row) => Row = row;

    public PlanRow Row { get; }
    public string Setting => Row.Setting;
    public string Current => Row.Current;
    public string Suggested => Row.Suggested;
    public string Gain => Row.Gain;
    public Impact Impact => Row.Impact;
    public string ImpactText => Row.ImpactText;
    public string DependsOn => Row.DependsOn;
    public string? Flag => Row.Flag;
    public string? Note => Row.Note;
    public bool CanApply => Row.CanApply;

    /// <summary>Why Current shows no value (hover help), or null.</summary>
    public string? CurrentHelp => Row.CurrentHelp;

    /// <summary>What the flag means, shown when the user hovers over it.</summary>
    public string? FlagHelp => Flag switch
    {
        "META" => "META: a setting that good players use because it helps them see enemies or react faster, even when the picture looks a bit worse.",
        "BIG FPS COST" => "BIG FPS COST: this costs a lot of FPS. Sensei suggests it only because your PC keeps the target with it. Select it only if you want it.",
        "BIG LOOK COST" => "BIG LOOK COST: this makes the picture clearly worse. Sensei suggests it only to reach your FPS target.",
        null => null,
        var other => other,
    };

    /// <summary>What the impact level means.</summary>
    public string ImpactHelp => $"Impact {ImpactText}: how much this change affects FPS or picture quality. Start with the Very high lines.";

    /// <summary>Help on the select box, or on the "?" icon when Sensei cannot change the line.</summary>
    public string SelectHelp => CanApply
        ? "Select to let Sensei change this setting when you click Apply selected changes."
        : AlreadySet
            ? "This setting already has the suggested value. Nothing to change."
            : Row.ApplyHelp ?? Row.CurrentHelp ?? "Sensei cannot change this line. Change it in the game menu.";

    /// <summary>Sensei could change the line, but it already has the suggested value (a check mark shows).</summary>
    public bool AlreadySet => Row.AlreadySet;

    /// <summary>Sensei cannot read or change this line: a "?" icon shows the reason.</summary>
    public bool ShowWhy => !CanApply && !AlreadySet;

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value && CanApply);
    }
}

/// <summary>The "Your game plan" screen.</summary>
public sealed class PlanScreenViewModel : ObservableObject
{
    private GamePlan? _plan;
    private string _summary = "";
    private string _fileStatus = "";
    private bool _canRestore;

    public GamePlan? Plan
    {
        get => _plan;
        private set => Set(ref _plan, value);
    }

    public System.Collections.ObjectModel.ObservableCollection<PlanRowItem> Items { get; } = new();
    public IReadOnlyList<string> Notes => Plan?.Notes ?? Array.Empty<string>();
    public string DisclaimerTitle => SettingsSensei.Core.GameData.GameSettingsAdapter.DisclaimerTitle;
    public string Disclaimer => Plan?.Disclaimer ?? "";
    public bool HasDisclaimer => Plan?.Disclaimer is not null;
    public string Summary { get => _summary; private set => Set(ref _summary, value); }

    /// <summary>One line about the settings file: found, not found, or not supported.</summary>
    public string FileStatus { get => _fileStatus; private set => Set(ref _fileStatus, value); }

    public bool HasApplyLines => Items.Any(i => i.CanApply);
    public int SelectedCount => Items.Count(i => i.IsSelected);
    public bool CanApplySelected => SelectedCount > 0;
    public string ApplyText => SelectedCount == 0 ? "Apply selected changes" : $"Apply {SelectedCount} change{(SelectedCount == 1 ? "" : "s")}";

    public bool CanRestore { get => _canRestore; set => Set(ref _canRestore, value); }

    private bool _canAskToRead;

    /// <summary>A read-only game whose settings the user did not let Sensei read yet ("Read my settings" button).</summary>
    public bool CanAskToRead { get => _canAskToRead; set => Set(ref _canAskToRead, value); }

    private bool _canAskPcgw;

    /// <summary>A game without Sensei data whose PCGamingWiki tips were not asked for yet.</summary>
    public bool CanAskPcgw { get => _canAskPcgw; set => Set(ref _canAskPcgw, value); }

    private IReadOnlyList<ExpectLine> _expectations = Array.Empty<ExpectLine>();

    /// <summary>The "What to expect" lines: FPS, input lag and what the picture looks like.</summary>
    public IReadOnlyList<ExpectLine> Expectations { get => _expectations; set => Set(ref _expectations, value); }

    public void Show(string gameName, GamePlan plan, string fileStatus)
    {
        Plan = plan;
        var goal = plan.Goal switch { Goal.FrameRate => "Frame rate", Goal.Quality => "Quality", _ => "Middle" };
        var estimate = plan.EstimatedFps is { } e ? $"  ·  Estimate: about {e} FPS" : "";
        Summary = $"{gameName}  ·  Goal: {goal}  ·  Target: {plan.TargetFps} FPS{estimate}";
        FileStatus = fileStatus;

        foreach (var old in Items) old.PropertyChanged -= OnItemChanged;
        Items.Clear();
        foreach (var row in plan.Rows)
        {
            var item = new PlanRowItem(row);
            item.PropertyChanged += OnItemChanged;
            Items.Add(item);
        }
        Raise(nameof(Notes));
        Raise(nameof(Disclaimer));
        Raise(nameof(HasDisclaimer));
        RaiseTicks();
    }

    public void SelectAll()
    {
        var all = Items.Where(i => i.CanApply).All(i => i.IsSelected);
        foreach (var item in Items.Where(i => i.CanApply)) item.IsSelected = !all;
    }

    public IReadOnlyList<PlanRow> SelectedRows => Items.Where(i => i.IsSelected).Select(i => i.Row).ToList();

    private void OnItemChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlanRowItem.IsSelected)) RaiseTicks();
    }

    private void RaiseTicks()
    {
        Raise(nameof(HasApplyLines));
        Raise(nameof(SelectedCount));
        Raise(nameof(CanApplySelected));
        Raise(nameof(ApplyText));
    }
}
