using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using SettingsSensei.App.Games;
using SettingsSensei.App.Hardware;
using SettingsSensei.App.Services;
using SettingsSensei.App.ViewModels;
using SettingsSensei.Core;
using SettingsSensei.Core.GameData;
using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;
using SettingsSensei.Core.Plan;
using SettingsSensei.Core.Support;
using SettingsSensei.App.Controls;
using SettingsSensei.App.Fps;
using SettingsSensei.Core.Fps;

namespace SettingsSensei.App;

public partial class MainWindow : Window
{
    private enum Step { Hardware = 1, Game = 2, Goal = 3, Plan = 4 }

    private readonly HardwareInterpreter _interpreter;
    private readonly HardwareScreenViewModel _hardware;
    private readonly GameIndex _gameIndex;
    private readonly GameScreenViewModel _games = new();
    private readonly GoalScreenViewModel _goal = new();
    private readonly PlanScreenViewModel _plan = new();
    private readonly GpuCatalog _catalog;
    private readonly SenseiQuotes _quotes = new();
    private readonly AntiCheatViewModel _antiCheat = new(AppData.LoadAntiCheat());
    private bool _onAntiCheat;
    private bool _onCanRun;
    private bool _onFps;
    private readonly CanRunViewModel _canRun;
    private bool _antiCheatBusy;

    private Step _step = Step.Hardware;
    private bool _gamesScanned;
    private IReadOnlyList<MonitorInfo> _monitors = Array.Empty<MonitorInfo>();
    private bool _identifying;

    // The selected game's settings data and file (part 4). Null when the game has none yet.
    private InstalledGame? _selectedGame;
    private GameSettingsData? _gameData;
    private string? _configPath;
    private IReadOnlyDictionary<string, string>? _fileValues;

    /// <summary>Games whose settings the user let Sensei read (this session only; read-only games).</summary>
    private readonly HashSet<string> _readAllowed = new(StringComparer.OrdinalIgnoreCase);

    private bool WaitingForReadPermission => _gameData is { NeedsReadPermission: true } d && !_readAllowed.Contains(d.Id);
    private GamePlan? _basePlan;
    private PlanInput? _planInput;

    // PCGamingWiki tips for games without Sensei data (part 5). Only when Sensei is Online.
    private readonly Dictionary<string, PcgwInfo?> _pcgw = new(StringComparer.OrdinalIgnoreCase);

    private PcgwInfo? PcgwFor(string game) => _gameData is null && _pcgw.TryGetValue(game, out var info) ? info : null;

    public MainWindow()
    {
        InitializeComponent();

        var catalog = AppData.LoadGpuCatalog();
        _catalog = catalog;
        _interpreter = new HardwareInterpreter(catalog);
        _hardware = new HardwareScreenViewModel(catalog, AppData.LoadCpuNames(), AppData.LoadOverrides(), AppData.SaveOverrides);
        _gameIndex = AppData.LoadGameIndex();
        _canRun = new CanRunViewModel(_gameIndex.Games);

        RowList.ItemsSource = _hardware.Rows;
        GamePanel.DataContext = _games;
        GoalPanel.DataContext = _goal;
        PlanPanel.DataContext = _plan;
        ApplyButton.DataContext = _plan;
        AntiCheatPanel.DataContext = _antiCheat;
        CanRunPanel.DataContext = _canRun;
        _goal.PropertyChanged += (_, _) => { if (_step == Step.Goal) RefreshFooter(); };
        _hardware.PropertyChanged += (_, _) => { RefreshFooter(); RefreshMonitorMap(); };
        _games.PropertyChanged += OnGamesChanged;
        MonitorMap.UseRequested += m => _hardware.UseMonitor(m);
        MonitorMap.IdentifyRequested += async m => await IdentifyAsync(m);

        VersionText.Text = $"Version {AppInfo.Version}" +
                           (AppData.CurrentManifest is { } data ? $"  ·  data {data.Version}" : "");

        AddSuggestButtons();
        SetUpCanRun();
        Network.Changed += RefreshNetworkButton;
        RefreshNetworkButton();
        ShowStep(Step.Hardware);
        SourceInitialized += (_, _) => UseDarkTitleBar();
        Theme.Changed += OnThemeChanged;
        RefreshThemeButton();
        HolidayCostume.Changed += RefreshCostumeButton;
        RefreshCostumeButton();
        FitToScreen();
        Loaded += async (_, _) =>
        {
            if (ScreenshotFolder is { } shots)
            {
                await ScanHardwareAsync();
                await ScanGamesAsync();
                await TakeScreenshotsAsync(shots);
                return;
            }
            await ScanHardwareAsync();
            // No pop-up at start (it would lock the window): Sensei says it in his bubble.
            if (ProgramUpdate.JustUpdated)
                Say($"Update installed. Sensei is now version {AppInfo.Version}, and the old version is closed. New belt, same student.");
            WhatsNew.ShowIfNew(this); // does not block the window
            await CheckWatchedGamesAsync(sayIt: true);
            await QuietUpdateCheckAsync();
        };
    }

    // ---------- Steps ----------

    private static Visibility Vis(bool show) => show ? Visibility.Visible : Visibility.Collapsed;

    private void ShowStep(Step step)
    {
        if (step != _step || !IsLoaded) Log.Info("page", step.ToString());
        _step = step;
        if (_onAntiCheat || _onCanRun || _onFps) { _onAntiCheat = false; _onCanRun = false; _onFps = false; PlanTab.IsChecked = true; }
        AntiCheatPanel.Visibility = Visibility.Collapsed;
        FpsPanel.Visibility = Visibility.Collapsed;
        CanRunPanel.Visibility = Visibility.Collapsed;
        PathList.Visibility = Visibility.Visible;

        HardwarePanel.Visibility = Vis(step == Step.Hardware);
        GamePanel.Visibility = Vis(step == Step.Game);
        GoalPanel.Visibility = Vis(step == Step.Goal);
        PlanPanel.Visibility = Vis(step == Step.Plan);
        BackButton.Visibility = Vis(step != Step.Hardware);
        RescanButton.Visibility = Vis(step is Step.Hardware or Step.Game);
        RescanButton.Content = step == Step.Hardware ? "Scan again" : "Find games again";
        ContinueButton.Visibility = Vis(step != Step.Plan);
        ApplyButton.Visibility = Vis(step == Step.Plan);
        ContinueButton.Content = step == Step.Goal ? "Show my plan  ›" : "Continue  ›";

        var stepBorders = new[] { Step1, Step2, Step3, Step4 };
        var stepTexts = new[] { StepText1, StepText2, StepText3, StepText4 };
        for (var i = 0; i < stepBorders.Length; i++)
        {
            var number = i + 1;
            var active = number == (int)step;
            var done = number < (int)step;
            if (active) stepBorders[i].SetResourceReference(Border.BackgroundProperty, "CardBrush");
            else stepBorders[i].Background = Brushes.Transparent;
            stepBorders[i].BorderThickness = new Thickness(active ? 3 : 0, 0, 0, 0);
            stepBorders[i].Opacity = active || done ? 1 : 0.45;
            stepTexts[i].SetResourceReference(TextBlock.ForegroundProperty, done ? "GreenBrush" : "TextBrush");
        }

        Say(step switch
        {
            Step.Game => "Now choose your battlefield. One game at a time, young one.",
            Step.Goal => "Speed, balance or beauty? Sensei marked the path that fits this game. The choice is yours.",
            Step.Plan => _plan.Plan is { HardwareLimited: true }
                ? "Your PC has limits, young one. Sensei made the best plan it can reach. Start at the top."
                : "Here is your game plan. The biggest changes come first. Select what you want: Sensei moves only when you say so.",
            _ => HardwareLine(),
        });
        RefreshFooter();
    }

    private async void Continue_Click(object sender, RoutedEventArgs e)
    {
        switch (_step)
        {
            case Step.Hardware:
                ShowStep(Step.Game);
                if (!_gamesScanned) await ScanGamesAsync();
                GameSearch.Focus();
                break;

            case Step.Game when _games.Selected is { } game:
                OpenGoal(game);
                break;

            case Step.Goal when _goal.CurrentInput() is { } chosen:
                // Meta and Highest quality: Sensei warns first.
                if (PlanEngine.IsFixed(chosen.Goal) && !SenseiDialog.Show(this, "Sensei does not recommend this preset.",
                        PlanEngine.FixedWarning(chosen.Goal) + "\n\nShow the plan anyway?", "Show the plan", "Pick another goal"))
                {
                    Say("A wise choice to think twice. Frame rate, Middle and Quality check your FPS for you.");
                    break;
                }
                var input = PcgwFor(chosen.GameName) is { } wiki ? chosen with { Estimate = wiki.ToEstimate(chosen.Category) } : chosen;
                var plan = PlanEngine.Build(input);
                if (plan.HardwareLimited && plan.MaxReachableFps is { } reachable && reachable > 0)
                {
                    // The hardware limits the goal: say so and offer the number it can reach.
                    var lower = SenseiDialog.Show(this, "Sensei sees a limit.",
                        $"Your hardware can reach about {reachable} FPS in {_goal.GameName} with Sensei's rules. " +
                        $"Your target is {plan.TargetFps} FPS.\n\nLower the target to {reachable} FPS? " +
                        "Then the plan gives you the best picture at that number.",
                        $"Lower to {reachable} FPS", "Keep my target");
                    if (lower)
                    {
                        _goal.SetCustomTarget(reachable);
                        input = input with { CustomTargetFps = reachable };
                        plan = PlanEngine.Build(input);
                    }
                }
                _basePlan = plan;
                _planInput = input;
                ShowPlan();
                ShowStep(Step.Plan);
                break;
        }
    }

    /// <summary>Loads the selected game and shows Pick a goal. A plan of another game is no longer valid.</summary>
    private void OpenGoal(InstalledGame game)
    {
        if (!ReferenceEquals(game, _selectedGame)) { _basePlan = null; _planInput = null; }
        _selectedGame = game;
        _gameData = game.Known is { } known ? GameConfigService.LoadData(known.Id) : null;
        ReadGameFile();
        _goal.Load(BasePlanInput(game));
        ShowStep(Step.Goal);
    }

    /// <summary>A step in "Your path" can be opened when everything before it is ready.</summary>
    private bool CanGoTo(Step step) => step switch
    {
        Step.Hardware => true,
        Step.Game => _hardware.CanContinue,
        Step.Goal => _hardware.CanContinue && _games.Selected is not null,
        Step.Plan => _hardware.CanContinue && (_step == Step.Goal ? _goal.CanContinue
            : _basePlan is not null && ReferenceEquals(_games.Selected, _selectedGame)),
        _ => false,
    };

    /// <summary>Click a step in "Your path" to go straight to it, without clicking Back many times.</summary>
    private async void Step_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag } || !int.TryParse(tag, out var n)) return;
        var target = (Step)n;
        if (target == _step || ScanOverlay.Visibility == Visibility.Visible || !CanGoTo(target)) return;
        switch (target)
        {
            case Step.Hardware:
                ShowStep(Step.Hardware);
                break;
            case Step.Game:
                ShowStep(Step.Game);
                if (!_gamesScanned) await ScanGamesAsync();
                break;
            case Step.Goal when _games.Selected is { } game:
                if (_step == Step.Plan && ReferenceEquals(game, _selectedGame)) ShowStep(Step.Goal);
                else OpenGoal(game);
                break;
            case Step.Plan when _step == Step.Goal:
                Continue_Click(sender, e); // builds the plan for the goal on screen (with Sensei's checks)
                break;
            case Step.Plan:
                ShowStep(Step.Plan);
                break;
        }
    }

    /// <summary>The plan input from the checked hardware and the selected game. The goal is set on the next screen.</summary>
    private PlanInput BasePlanInput(InstalledGame game) =>
        HardwareInput(game.DisplayName, game.Known?.Category, _gameData?.Estimate?.ToEstimate());

    /// <summary>The plan input from the checked hardware, for any game (installed or not).</summary>
    private PlanInput HardwareInput(string gameName, GameCategory? category, GameEstimate? estimate)
    {
        var p = _hardware.Profile;
        return new PlanInput
        {
            Goal = Goal.Middle,
            GameName = gameName,
            Category = category,
            Gpu = p.Gpu.Value is { } gpu ? _catalog.Match(gpu, p.VramGb.HasValue ? p.VramGb.Value : null) : null,
            VramGb = p.VramGb.HasValue ? p.VramGb.Value : 0,
            Native = p.MonitorResolution.Value,
            RefreshHz = p.RefreshHz.HasValue ? p.RefreshHz.Value : 60,
            Estimate = estimate,
        };
    }

    // ---------- Game settings file: read, Apply, Restore ----------

    private void ReadGameFile()
    {
        _configPath = null;
        _fileValues = null;
        if (_gameData?.Config is not { } config) return;
        if (WaitingForReadPermission) return;
        try
        {
            _configPath = GameConfigService.FindFile(config, _selectedGame?.InstallPath);
            if (_configPath is not null) _fileValues = GameConfigService.Read(_configPath, config);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _fileValues = null;
        }
    }

    private void ShowPlan()
    {
        if (_basePlan is null) return;
        var name = _goal.GameName;
        var wiki = PcgwFor(name);
        var shown = _gameData is null
            ? wiki is null ? _basePlan : _basePlan with { Notes = wiki.Notes().Concat(_basePlan.Notes).ToList() }
            : GameSettingsAdapter.Adapt(_basePlan, name, _gameData, _fileValues,
                _configPath is null ? FileNameOf(_gameData) : GameConfigService.DisplayName(_configPath), _planInput?.Gpu?.Vendor,
                WaitingForReadPermission);

        string status;
        if (_gameData is null)
            status = wiki is not null
                ? "Sensei has no settings data for this game. The plan uses the PCGamingWiki facts. Make the changes in the game yourself."
                : "Sensei has no settings data for this game yet. Make the changes in the game yourself. PCGamingWiki tips can help.";
        else if (_gameData.Config is null)
            status = "Sensei does not change this game's settings (see the notice above). Make the changes in the game yourself.";
        else if (WaitingForReadPermission)
            status = "Sensei can read your current values to fill the Current column. He never changes this game's settings. Click Read my settings.";
        else if (_gameData.NoChanges && _configPath is not null && _fileValues is not null)
            status = $"Sensei read {GameConfigService.DisplayName(_configPath)} to show Current. He does not change this game's settings (see the notice above).";
        else if (_configPath is null || _fileValues is null)
            status = $"Sensei did not find {FileNameOf(_gameData)}. Start the game once, close it, then open the plan again.";
        else
            status = $"Settings file: {Path.GetFileName(_configPath)}. Select the lines you want Sensei to change, then click Apply selected changes. Close the game first.";

        _plan.Show(name, shown, status);
        _plan.CanAskToRead = WaitingForReadPermission;
        _plan.CanAskPcgw = _gameData is null && !_pcgw.ContainsKey(name);
        _plan.Expectations = _planInput is null ? Array.Empty<ExpectLine>() : WhatToExpect.Build(_basePlan, _planInput, _gameData?.Drop);
        _plan.CanRestore = _configPath is not null && GameConfigService.Backups(_configPath).Count > 0;
    }

    private static string FileNameOf(GameSettingsData data) =>
        data.Config is { Location: "registry" } r
            ? "the registry value " + r.RegistryValue + "…"
        : data.Config is { } c
            ? string.Join(" or ", c.Path.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(p => Path.GetFileName(p.Replace('/', Path.DirectorySeparatorChar))))
            : "the settings file";

    private void SelectAll_Click(object sender, RoutedEventArgs e) => _plan.SelectAll();

    /// <summary>Read-only games: Sensei reads the current values only after the user says yes.</summary>
    private void ReadSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_gameData?.Config is not { } config) return;
        var game = _goal.GameName;
        var where = config.Location == "registry"
            ? $"the Windows registry (HKEY_CURRENT_USER\\{config.Path.Replace('/', '\\')}, value {config.RegistryValue}…)"
            : FileNameOf(_gameData);
        if (!SenseiDialog.Show(this, $"Let Sensei read your {game} settings?",
                $"Sensei reads {where} to fill the Current column.\n\n" +
                "He only reads. He does not change the file, he does not send it anywhere, and he does not keep a copy. " +
                "If the folder name has an account number, Sensei does not show or keep it.",
                "Read my settings", "Cancel"))
            return;
        _readAllowed.Add(_gameData.Id);
        ReadGameFile();
        ShowPlan();
    }

    /// <summary>Games without Sensei data: ask PCGamingWiki, after a yes. Only the game name is sent.</summary>
    private async void PcgwTips_Click(object sender, RoutedEventArgs e)
    {
        if (_planInput is null) return;
        var game = _goal.GameName;
        if (!AskPcgw(game)) return;

        _plan.CanAskPcgw = false;
        PcgwInfo? info;
        try
        {
            info = await PcgwService.LookUpAsync(game);
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            _plan.CanAskPcgw = true;
            SenseiDialog.Show(this, "Sensei could not reach PCGamingWiki.",
                "Check your internet connection and try again. Your plan did not change.");
            return;
        }

        _pcgw[game] = info;
        if (info is null)
        {
            ShowPlan();
            Say($"The wiki has no page for {game}, young one. The general plan is still a good start.");
            return;
        }
        _planInput = _planInput with { Estimate = info.ToEstimate(_planInput.Category) };
        _basePlan = PlanEngine.Build(_planInput);
        ShowPlan();
        Say($"Sensei read the scrolls of PCGamingWiki. The plan now uses what the wiki knows about {info.Title}.");
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        var selected = _plan.SelectedRows;
        if (selected.Count == 0 || _gameData?.Config is not { } config || _configPath is null) return;
        var game = _goal.GameName;

        if (GameConfigService.IsRunning(config))
        {
            SenseiDialog.Show(this, $"Close {game} first.",
                $"{game} is running. A running game can overwrite its settings file. Close it, then click Apply selected changes again.");
            return;
        }

        var list = string.Join("\n", selected.Select(r => $"• {r.Setting}: {r.Current} → {r.Suggested}"));
        var ok = SenseiDialog.Show(this, $"Change {selected.Count} setting{(selected.Count == 1 ? "" : "s")} in {game}?",
            $"Sensei will change only these lines in {Path.GetFileName(_configPath)}:\n\n{list}\n\n" +
            "Sensei saves a backup first. You can put it back with Restore backup.",
            $"Apply {selected.Count} change{(selected.Count == 1 ? "" : "s")}", "Cancel");
        if (!ok) return;

        try
        {
            var backup = GameConfigService.Apply(_configPath, config, GameSettingsAdapter.Changes(selected));
            Log.Info("apply", $"{_gameData?.Id}: {selected.Count} line(s) changed, backup made");
            _fileValues = GameConfigService.Read(_configPath, config);
            if (_gameData is { } applied)
                GameWatch.Remember(applied.Id, game, _configPath, selected
                    .Where(r => r.ApplyValues is { Count: > 0 })
                    .Select(r => new AppliedLine(r.Setting, r.Suggested, new Dictionary<string, string>(r.ApplyValues!))));
            _ = CheckWatchedGamesAsync(sayIt: false);
            ShowPlan();
            Say($"Sensei made {selected.Count} change{(selected.Count == 1 ? "" : "s")}. A backup is saved. Start the game and feel the difference.");
            SenseiDialog.Show(this, "Changes applied.",
                $"Sensei changed {selected.Count} setting{(selected.Count == 1 ? "" : "s")} in {game}:\n\n{list}\n\n" +
                $"Backup saved: {Path.GetFileName(backup)}\nTo undo, click Restore backup." +
                (config.Cloud is { } cloud ? $"\n\n{cloud} can put an older file back. If a change does not stay, change it in the game." : ""));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn("apply", $"{_gameData?.Id}: not changed, {ex.GetType().Name}: {ex.Message}");
            SenseiDialog.Show(this, "Sensei could not change the file.",
                $"{ex.Message}\n\nYour settings file was not changed.");
        }
    }

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (_gameData?.Config is not { } config || _configPath is null) return;
        var backup = GameConfigService.Backups(_configPath).FirstOrDefault();
        if (backup is null) return;
        var game = _goal.GameName;

        if (GameConfigService.IsRunning(config))
        {
            SenseiDialog.Show(this, $"Close {game} first.", $"{game} is running. Close it, then click Restore backup again.");
            return;
        }
        var when = File.GetLastWriteTime(backup);
        if (!SenseiDialog.Show(this, "Put the backup back?",
                $"Sensei puts back the settings file from {when:g}. The file as it is now is saved first.",
                "Restore", "Cancel"))
            return;

        try
        {
            GameConfigService.Restore(_configPath, backup);
            Log.Info("restore", $"{_gameData?.Id}: backup put back");
            _fileValues = GameConfigService.Read(_configPath, config);
            if (_gameData is { } restored) GameWatch.Forget(restored.Id); // the old file is back on purpose
            _ = CheckWatchedGamesAsync(sayIt: false);
            ShowPlan();
            Say("The old settings are back, young one. Nothing is lost.");
            SenseiDialog.Show(this, "Backup restored.",
                $"Sensei put back the {game} settings file from {when:g}.\n\n" +
                "The file as it was before the restore is also saved as a backup." +
                (config.Cloud is { } cloud ? $"\n\n{cloud} can put a different file back. If a setting does not stay, change it in the game." : ""));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn("restore", $"{_gameData?.Id}: not restored, {ex.GetType().Name}: {ex.Message}");
            SenseiDialog.Show(this, "Sensei could not restore the file.", ex.Message);
        }
    }

    // ---------- Setting Dojo: what a setting does (read only) ----------

    private SettingsSensei.Core.Dojo.SettingDojo? _dojo;

    private void Dojo_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string setting }) return;
        _dojo ??= AppData.LoadDojo();
        if (_dojo.Find(setting) is not { } lesson)
        {
            SenseiDialog.Show(this, setting, "Sensei has no Dojo lesson for this setting yet. Point at the line's tags for help.");
            return;
        }
        Log.Info("dojo", "Lesson: " + lesson.Row);
        Say(Pick(DojoLines).Replace("{setting}", lesson.Row.ToUpperInvariant()));
        DojoDialog.Show(this, setting, lesson);
    }

    private static readonly string[] DojoLines =
    {
        "Today's lesson: {setting}. A student who knows his tools needs no luck.",
        "{setting}. Learn it once, use it in every game.",
        "Sensei opens the scroll of {setting}. Read slowly, young one.",
    };

    // ---------- FPS check: real FPS before and after (the admin copy only listens to the Windows frame log) ----------

    private FpsCapture? _fpsCapture;
    private InstalledGame? _fpsGame;

    private async void ShowFps()
    {
        _onFps = true;
        _onAntiCheat = false;
        _onCanRun = false;
        foreach (var panel in new FrameworkElement[] { HardwarePanel, GamePanel, GoalPanel, PlanPanel, CanRunPanel, AntiCheatPanel })
            panel.Visibility = Visibility.Collapsed;
        FpsPanel.Visibility = Visibility.Visible;
        PathList.Visibility = Visibility.Collapsed;
        BackButton.Visibility = RescanButton.Visibility = ContinueButton.Visibility = ApplyButton.Visibility = Visibility.Collapsed;
        StatusText.Text = "Sensei only listens to the Windows frame log. He changes nothing and sends nothing.";
        if (_fpsCapture is null)
            Say("Numbers do not lie, young one. Measure before, Apply the plan, then measure after.");

        if (!_gamesScanned) await ScanGamesAsync();
        if (!_onFps) return;
        if (FpsGame.ItemsSource != _games.All)
        {
            FpsGame.ItemsSource = _games.All;
            FpsGame.SelectedItem = _selectedGame is not null && _games.All.Contains(_selectedGame) ? _selectedGame : _games.Selected;
        }
        RefreshFps();
    }

    private void FpsGame_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_fpsCapture is null) _fpsGame = FpsGame.SelectedItem as InstalledGame;
        RefreshFps();
    }

    /// <summary>The address that asks the game's launcher to start it, or null when Sensei cannot start it.</summary>
    private static string? LaunchUri(InstalledGame game) => game.Launcher switch
    {
        Launcher.Steam when game.LauncherId is { Length: > 0 } id => $"steam://rungameid/{id}",
        Launcher.Epic when game.LauncherId is { Length: > 0 } id => $"com.epicgames.launcher://apps/{Uri.EscapeDataString(id)}?action=launch&silent=true",
        _ => null,
    };

    private void RefreshFps()
    {
        var game = _fpsGame;
        var running = _fpsCapture is not null;
        FpsStartButton.Content = running ? "Stop" : "Start";
        FpsStartButton.IsEnabled = running || game is not null;
        FpsGame.IsEnabled = FpsBefore.IsEnabled = FpsAfter.IsEnabled = !running;
        FpsClearButton.IsEnabled = !running && game is not null;
        FpsLaunchNote.Text = game is null
            ? "No game selected. Pick the game you want to measure."
            : LaunchUri(game) is not null
                ? $"Start opens {game.DisplayName} through {game.LauncherName}."
                : $"Sensei cannot open {game.DisplayName} by himself. Click Start, then start the game yourself.";

        var results = FpsStore.Results;
        var key = game?.DisplayName ?? "";
        FpsRun? before = game is not null && results.Before.TryGetValue(key, out var b) ? b : null;
        FpsRun? after = game is not null && results.After.TryGetValue(key, out var a) ? a : null;
        static string Fps(double v) => v.ToString("0.#");
        static string Length(FpsRun r) => $"{TimeSpan.FromSeconds(r.Stats.Seconds):m\\:ss} ({r.When:g})";
        FpsBeforeAvg.Text = before is null ? "–" : Fps(before.Stats.AverageFps);
        FpsBeforeLow.Text = before is null ? "–" : Fps(before.Stats.OnePercentLowFps);
        FpsBeforeLen.Text = before is null ? "Not measured yet" : Length(before);
        FpsAfterAvg.Text = after is null ? "–" : Fps(after.Stats.AverageFps);
        FpsAfterLow.Text = after is null ? "–" : Fps(after.Stats.OnePercentLowFps);
        FpsAfterLen.Text = after is null ? "Not measured yet" : Length(after);

        void Change(TextBlock target, double? percent)
        {
            target.Text = percent is { } p ? (p > 0 ? "+" : "") + p.ToString("0.#") + " %" : "–";
            target.SetResourceReference(TextBlock.ForegroundProperty, percent switch
            {
                > 0 => "GreenBrush",
                < 0 => "RedBrush",
                _ => "TextBrush",
            });
        }
        var both = before is not null && after is not null;
        Change(FpsChangeAvg, both ? FpsResults.Change(before!.Stats.AverageFps, after!.Stats.AverageFps) : null);
        Change(FpsChangeLow, both ? FpsResults.Change(before!.Stats.OnePercentLowFps, after!.Stats.OnePercentLowFps) : null);
        FpsResultNote.Text = both
            ? "A difference of a few percent can be normal: no two runs are the same. Play the same place for the same time."
            : before is not null
                ? "Now Apply your game plan, pick After my changes, and measure again."
                : "Measure Before first, with your old settings.";
        if (before is not null && after is not null && !string.Equals(before.Program, after.Program, StringComparison.OrdinalIgnoreCase))
            FpsResultNote.Text += $" Note: Sensei measured {before.Program} before and {after.Program} after.";
    }

    private async void FpsStart_Click(object sender, RoutedEventArgs e)
    {
        if (_fpsCapture is { } running) { await StopFpsAsync(running); return; }
        if (_fpsGame is not { } game) return;

        // Sensei explains first, so the Windows admin prompt is not a surprise.
        if (!SenseiDialog.Show(this, "FPS Check: Windows asks for admin rights.",
                "Windows lets only an admin read the frame log. For the test, Sensei starts a second, hidden copy of himself with admin rights.\n\n" +
                "• It only listens to the frame log. It does not read game memory, adds no overlay, and changes nothing.\n" +
                "• It stops when you click Stop, when you close Sensei, or after 30 minutes.\n" +
                "• Nothing is sent. The result stays on this PC.\n" +
                "• You can say No in the Windows prompt.",
                "Start the test", "Cancel"))
            return;

        FpsStartButton.IsEnabled = false;
        FpsStatus.Text = "Sensei starts the frame log...";
        try
        {
            var capture = await FpsCapture.StartAsync();
            Log.Info("fps", capture is null ? "Start: no admin rights (user said No or helper did not answer)" : "Start: frame log listening");
            if (capture is null)
            {
                FpsStatus.Text = "";
                Say("No admin rights, no frame log. That is your choice, young one.");
                return;
            }
            _fpsCapture = capture;
            _fpsRunAfter = FpsAfter.IsChecked == true;
            if (LaunchUri(game) is { } uri)
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true }); }
                catch (System.ComponentModel.Win32Exception) { FpsStatus.Text = $"Sensei could not open {game.LauncherName}. Start {game.DisplayName} yourself."; }
            }
            if (FpsStatus.Text.StartsWith("Sensei starts"))
                FpsStatus.Text = $"Sensei is listening. Play {game.DisplayName}, then leave the game window and click Stop.";
            Say($"Sensei is listening. Play, young one. Click Stop when you come back.");
        }
        catch (InvalidOperationException ex)
        {
            Log.Warn("fps", "Start failed: " + ex.Message);
            FpsStatus.Text = "";
            SenseiDialog.Show(this, "The FPS Check could not start.", ex.Message + "\n\nNothing was changed.");
        }
        finally { RefreshFps(); }
    }

    private bool _fpsRunAfter;

    private async Task StopFpsAsync(FpsCapture capture)
    {
        FpsStartButton.IsEnabled = false;
        FpsStatus.Text = "Sensei counts the frames...";
        CaptureResult? result;
        try { result = await capture.StopAsync(); }
        finally { _fpsCapture = null; }

        var game = _fpsGame;
        FpsStatus.Text = "";
        Log.Info("fps", result is null
            ? "Stop: no answer from the frame log"
            : $"Stop: {result.Processes.Count} process(es) seen{(result.Error is { } err ? ", error: " + err : "")}");
        if (game is null) { RefreshFps(); return; }
        if (result is null || result.Error is { } error && result.Processes.Count == 0)
        {
            SenseiDialog.Show(this, "No result.", (result?.Error ?? "The frame log did not answer.") + "\n\nTry again. Nothing was changed.");
            RefreshFps();
            return;
        }

        var names = game.Known is { } known ? GameConfigService.LoadData(known.Id)?.Config?.Processes : null;
        var picked = result.PickGame(names);
        var stats = picked is null ? null : FrameStats.FromFrameTimes(picked.FrameTimesMs);
        if (picked is null || stats is null)
        {
            SenseiDialog.Show(this, "Sensei saw no game frames.",
                picked is null
                    ? $"Sensei did not see frames from {game.DisplayName}. Start the game, play for at least 30 seconds, then click Stop. Some games that use Vulkan or OpenGL do not write to this log."
                    : "The test was too short. Play for at least 30 seconds, then click Stop.");
            RefreshFps();
            return;
        }

        Log.Info("fps", $"{(_fpsRunAfter ? "After" : "Before")} run: {stats.AverageFps:0.#} avg, {stats.OnePercentLowFps:0.#} 1% low, {picked.FrameTimesMs.Count} frames");
        FpsStore.Results.Save(game.DisplayName, _fpsRunAfter, new FpsRun(DateTime.Now, picked.Name, stats));
        FpsStore.Save();
        if (!_fpsRunAfter) { FpsAfter.IsChecked = true; } // the next run is the After run
        RefreshFps();

        var results = FpsStore.Results;
        if (_fpsRunAfter && results.Before.TryGetValue(game.DisplayName, out var before)
            && FpsResults.Change(before.Stats.AverageFps, stats.AverageFps) is { } change)
            Say(change >= 3
                ? $"{change:0.#} % more FPS. The plan works, young one. Wax on, V-Sync off."
                : change <= -3
                    ? $"{-change:0.#} % less FPS. Check that the game was in the same place, young one, then measure again."
                    : "About the same FPS. The look may still be better. Measure again in the same place to be sure.");
        else
            Say($"{stats.AverageFps:0.#} FPS on average, {stats.OnePercentLowFps:0.#} at the 1% low. Sensei wrote it down.");
    }

    private void FpsClear_Click(object sender, RoutedEventArgs e)
    {
        if (_fpsGame is not { } game) return;
        FpsStore.Results.Clear(game.DisplayName);
        FpsStore.Save();
        FpsBefore.IsChecked = true;
        RefreshFps();
        Say("A clean scroll. Measure again, young one.");
    }

    // ---------- Game update watch (reads only; writes only after "Apply again" with the normal Apply rules) ----------

    /// <summary>Reads the watched settings files again and shows the notices and badges.</summary>
    private async Task CheckWatchedGamesAsync(bool sayIt)
    {
        IReadOnlyList<WatchAlert> alerts;
        try { alerts = await Task.Run(GameWatch.Check); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
        WatchList.ItemsSource = alerts;
        if (alerts.Count > 0) Log.Info("watch", $"Changed settings in: {string.Join(", ", alerts.Select(a => a.Game.GameId))}");
        _games.Refresh(); // redraws the "Settings changed" badges
        if (!sayIt || alerts.Count == 0) return;
        Say(alerts.Count == 1
            ? $"Sensei sees that {alerts[0].Game.GameName} forgot {alerts[0].Changed.Count} of your settings. A game update can do this. Look in Pick a game, young one."
            : $"Sensei sees changed settings in {alerts.Count} games. A game update can do this. Look in Pick a Game, young one.");
    }

    private void WatchApplyAgain_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: WatchAlert alert }) return;
        var watched = alert.Game;
        var game = watched.GameName;
        if (GameConfigService.LoadData(watched.GameId)?.Config is not { } config || !File.Exists(watched.FilePath))
        {
            SenseiDialog.Show(this, "Sensei cannot find the file.",
                $"Sensei did not find the {game} settings file. Start the game once, close it, then start Sensei again.");
            return;
        }
        if (GameConfigService.IsRunning(config))
        {
            SenseiDialog.Show(this, $"Close {game} first.",
                $"{game} is running. A running game can overwrite its settings file. Close it, then click Apply again.");
            return;
        }

        var lines = alert.Changed;
        var list = string.Join("\n", lines.Select(l => $"• {l.Setting} → {l.Value}"));
        var count = $"{lines.Count} change{(lines.Count == 1 ? "" : "s")}";
        if (!SenseiDialog.Show(this, $"Apply {count} again in {game}?",
                $"Sensei will change only these lines in {Path.GetFileName(watched.FilePath)}:\n\n{list}\n\n" +
                "Sensei saves a backup first. You can put it back with Restore backup on the game plan.",
                $"Apply {count}", "Cancel"))
            return;

        try
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in lines)
                foreach (var (k, v) in line.FileValues) values[k] = v;
            var backup = GameConfigService.Apply(watched.FilePath, config, values);
            Log.Info("watch", $"{watched.GameId}: applied again, {lines.Count} line(s)");
            GameWatch.Remember(watched.GameId, game, watched.FilePath, lines);
            if (string.Equals(_configPath, watched.FilePath, StringComparison.OrdinalIgnoreCase))
            {
                _fileValues = GameConfigService.Read(watched.FilePath, config);
                ShowPlan();
            }
            _ = CheckWatchedGamesAsync(sayIt: false);
            Say($"Your {game} settings are back, young one. A backup is saved.");
            SenseiDialog.Show(this, "Changes applied again.",
                $"Sensei changed {count.Replace("change", "setting")} in {game}:\n\n{list}\n\n" +
                $"Backup saved: {Path.GetFileName(backup)}\nTo undo, open the game plan of {game} and click Restore backup." +
                (config.Cloud is { } cloud ? $"\n\n{cloud} can put an older file back. If a change does not stay, change it in the game." : ""));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn("watch", $"{watched.GameId}: not changed, {ex.GetType().Name}: {ex.Message}");
            SenseiDialog.Show(this, "Sensei could not change the file.", $"{ex.Message}\n\nYour settings file was not changed.");
        }
    }

    private void WatchNotNow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: WatchAlert alert }) return;
        GameWatch.Snooze(alert.Game.GameId);
        _ = CheckWatchedGamesAsync(sayIt: false);
        Say("Patience is also a skill. Sensei asks again next time he starts.");
    }

    private void WatchStop_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: WatchAlert alert }) return;
        GameWatch.Forget(alert.Game.GameId);
        _ = CheckWatchedGamesAsync(sayIt: false);
        Say($"Sensei stops watching {alert.Game.GameName}. Your next Apply starts the watch again.");
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        switch (_step)
        {
            case Step.Game: ShowStep(Step.Hardware); break;
            case Step.Goal: ShowStep(Step.Game); break;
            case Step.Plan: ShowStep(Step.Goal); break;
        }
    }

    private async void Rescan_Click(object sender, RoutedEventArgs e)
    {
        if (_step == Step.Hardware) await ScanHardwareAsync();
        else await ScanGamesAsync();
    }

    /// <summary>Steps in "Your path" that can be opened get a hand cursor and full color.</summary>
    private void RefreshPathLinks()
    {
        var steps = new[] { Step1, Step2, Step3, Step4 };
        for (var i = 0; i < steps.Length; i++)
        {
            var number = i + 1;
            if (number == (int)_step) { steps[i].Cursor = Cursors.Arrow; steps[i].ToolTip = null; continue; }
            var open = CanGoTo((Step)number);
            steps[i].Cursor = open ? Cursors.Hand : Cursors.Arrow;
            steps[i].ToolTip = open ? "Go to this step" : null;
            steps[i].Opacity = open || number < (int)_step ? 1 : 0.45;
        }
    }

    private void RefreshFooter()
    {
        RefreshPathLinks();
        if (_onAntiCheat || _onCanRun || _onFps) return;
        if (_step == Step.Hardware)
        {
            StatusText.Text = _hardware.StatusText;
            ContinueButton.IsEnabled = _hardware.CanContinue;
        }
        else if (_step == Step.Goal)
        {
            StatusText.Text = "Pick a goal, then Sensei shows your plan.";
            ContinueButton.IsEnabled = _goal.CanContinue;
        }
        else if (_step == Step.Plan)
        {
            StatusText.Text = "Sensei changes only the lines you select and apply, and saves a backup first.";
        }
        else
        {
            StatusText.Text = _games.Selected is { } g
                ? g.IsSupported
                    ? $"{g.DisplayName}: full support."
                    : $"{g.DisplayName}: not in the database yet. You will get general tips."
                : "Select a game to continue.";
            ContinueButton.IsEnabled = _games.CanContinue;
        }
    }

    /// <summary>Master RAMen says a new phrase and then the line for this step (he always talks about himself as "Sensei").</summary>
    private void Say(string line)
    {
        if (_onCanRun && Bust.IsIn) Bust.Say(line, BustMood.Neutral);
        else Sensei.Say($"“{HolidayCostume.MaybeQuote(_random) ?? _quotes.Next()}”\n\n{line}");
    }

    private bool _hardwareScanned;

    private string HardwareLine() => !_hardwareScanned
        ? "Show Sensei your hardware. A good student knows his tools."
        : _hardware.Profile.IsComplete
        ? "Sensei found everything. Check each line. A wrong part gives wrong advice."
        : "Some parts hide from Sensei. Select them below, young one.";

    /// <summary>On a narrow window Sensei steps out, so the content and buttons keep their space.</summary>
    private void Main_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var room = e.NewSize.Width >= 900;
        DojoColumn.Width = new GridLength(room ? 300 : 0);
        Sensei.Visibility = room ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------- Scans ----------

    private async Task ScanHardwareAsync()
    {
        ShowOverlay("Scanning your hardware...", "Sensei is reading the spec sheet. Nothing is changed.");
        try
        {
            var (profile, monitors) = await Task.Run(() =>
            {
                var scan = WindowsHardwareScanner.Scan();
                return (_interpreter.Interpret(scan), HardwareInterpreter.Monitors(scan.Monitors));
            });
            _hardware.LoadScan(profile, monitors);
            _hardwareScanned = true;
            Log.Info("scan", $"Hardware scan done, {monitors.Count} monitor(s)");

            _monitors = monitors;
            RefreshMonitorMap();
            MonitorPanel.Visibility = monitors.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

            if (_step == Step.Hardware)
                Say(HardwareLine());
        }
        finally
        {
            HideOverlay();
        }
    }

    private async Task ScanGamesAsync()
    {
        ShowOverlay("Looking for your games...", "Reading the launchers' game lists. Nothing is changed.");
        try
        {
            var games = await Task.Run(() => WindowsGameScanner.Scan(_gameIndex));
            _games.Load(games);
            _gamesScanned = true;
            Log.Info("scan", $"Game scan done, {games.Count} game(s) found");
        }
        finally
        {
            HideOverlay();
        }
    }

    private void ShowOverlay(string title, string text)
    {
        OverlayTitle.Text = title;
        OverlayText.Text = text;
        ScanOverlay.Visibility = Visibility.Visible;
        RescanButton.IsEnabled = false;
        ContinueButton.IsEnabled = false;
    }

    private void HideOverlay()
    {
        ScanOverlay.Visibility = Visibility.Collapsed;
        RescanButton.IsEnabled = true;
        RefreshFooter();
    }

    // ---------- Step 1: hardware rows ----------

    private static HardwareRowViewModel? RowOf(object sender) =>
        (sender as FrameworkElement)?.DataContext as HardwareRowViewModel;

    private void Change_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is not { } row) return;
        foreach (var other in _hardware.Rows) other.IsEditing = false;
        row.BeginEdit();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row) _hardware.TryApply(row);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row) row.IsEditing = false;
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row) _hardware.ResetToScan(row);
    }

    private void Editor_KeyDown(object sender, KeyEventArgs e)
    {
        if (RowOf(sender) is not { } row) return;
        if (e.Key == Key.Enter) { _hardware.TryApply(row); e.Handled = true; }
        else if (e.Key == Key.Escape) { row.IsEditing = false; e.Handled = true; }
    }

    // ---------- Monitors: map and Identify ----------

    /// <summary>The monitor whose resolution and refresh rate the profile uses now.</summary>
    private MonitorInfo? MonitorInUse()
    {
        var p = _hardware.Profile;
        return _monitors.FirstOrDefault(m => m.Native == p.MonitorResolution.Value && m.RefreshHz == p.RefreshHz.Value)
               ?? _monitors.FirstOrDefault(m => m.Native == p.MonitorResolution.Value);
    }

    private void RefreshMonitorMap() => MonitorMap.Show(_monitors, MonitorInUse());

    /// <summary>Sensei jumps out of his corner and hangs from the top-right corner of the chosen monitor.</summary>
    private async Task IdentifyAsync(MonitorInfo monitor)
    {
        if (_identifying) return;
        _identifying = true;
        MonitorMap.IdentifyEnabled = false;
        try
        {
            if (Sensei.IsVisible) await Sensei.HopAwayAsync();
            await PeekWindow.PeekAsync(monitor);
        }
        finally
        {
            await Sensei.ComeBackAsync();
            MonitorMap.IdentifyEnabled = true;
            _identifying = false;
        }
    }

    /// <summary>PCGamingWiki needs Sensei to be Online. Only the game name is sent.</summary>
    private bool AskPcgw(string game) => Network.Check(this, $"ask PCGamingWiki about {game}");

    // ---------- Can I run it? (estimate for any game, installed or not) ----------

    private readonly Random _random = new();
    private Dictionary<string, GpuModel>? _gpuByOption;
    private CancellationTokenSource? _suggestCancel;
    private bool _suppressSuggest;
    private Func<Task>? _lastCanRun;   // the last check, to run again when the target or the hardware changes

    private void SetUpCanRun()
    {
        _gpuByOption = _catalog.Models
            .GroupBy(HardwareScreenViewModel.GpuOption)
            .ToDictionary(g => g.Key, g => g.First());
        _canRun.GpuOptions = _gpuByOption.Keys.ToList();
        _canRun.CpuOptions = AppData.LoadCpuNames();
        _canRun.CustomTargetChanged += () => _ = RunAgainAsync();
        _canRun.HardwareChanged += () => _ = RunAgainAsync();
        _canRun.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CanRunViewModel.UseOtherPc) && _canRun.UseOtherPc) FillFromScan(all: false);
        };
        Deactivated += (_, _) => _canRun.ShowSuggestions = false;
        BustStage.SizeChanged += (_, e) =>
        {
            Bust.FitTo(e.NewSize.Height, e.NewSize.Width);
            CanRunResultCard.Margin = new Thickness(0, 4, 0, Bust.StandingHeight + 16);
        };
        LocationChanged += (_, _) => _canRun.ShowSuggestions = false;
    }

    private async void ShowCanRun()
    {
        _onCanRun = true;
        _onAntiCheat = false;
        _onFps = false;
        foreach (var panel in new FrameworkElement[] { HardwarePanel, GamePanel, GoalPanel, PlanPanel, AntiCheatPanel, FpsPanel })
            panel.Visibility = Visibility.Collapsed;
        CanRunPanel.Visibility = Visibility.Visible;
        PathList.Visibility = Visibility.Collapsed;
        BackButton.Visibility = RescanButton.Visibility = ContinueButton.Visibility = ApplyButton.Visibility = Visibility.Collapsed;
        StatusText.Text = "An estimate, not a promise. Sensei changes nothing here.";
        _canRun.DetectedLines = DetectedLines();
        CanRunSearch.Focus();

        // The corner Sensei jumps away, and the big Sensei jumps to the middle.
        if (!Bust.IsIn)
        {
            if (Sensei.IsVisible) await Sensei.FallAsync();   // he falls through the floor in his corner...
            if (!_onCanRun) return;
            await Bust.EnterAsync();                          // ...and pulls himself up in the middle
        }
        if (!_onCanRun) return;
        if (_canRun.Result is { } shown) Bust.Say(CanRunLines.Pick(shown, _random), SenseiBust.MoodOf(shown.Mood));
        else Bust.Say(Pick(CanRunLines.Arrive), BustMood.Neutral);
    }

    /// <summary>The big Sensei jumps back, and the corner Sensei comes back.</summary>
    private async Task LeaveCanRunAsync()
    {
        _canRun.ShowSuggestions = false;
        if (Bust.IsIn) await Bust.LeaveAsync();
        // The corner Sensei always comes back, also when the tab changed while he was still falling.
        if (!_onCanRun && !Sensei.IsIn) await Sensei.PuffInAsync();
    }

    private string Pick(string[] lines) => lines[_random.Next(lines.Length)];

    /// <summary>The scanned parts, written the way the pick lists write them.</summary>
    private (string Gpu, string Cpu, string Ram, string Resolution, string Refresh) ScanText()
    {
        var p = _hardware.Profile;
        var gpu = p.Gpu.Value is { } name
            ? (_catalog.Match(name, p.VramGb.HasValue ? p.VramGb.Value : null) is { } m ? HardwareScreenViewModel.GpuOption(m) : name)
            : "";
        return (gpu, p.Cpu.Value ?? "",
            p.RamGb.HasValue ? $"{p.RamGb.Value:0} GB" : "",
            p.MonitorResolution.HasValue ? p.MonitorResolution.Value.ToString() : "",
            p.RefreshHz.HasValue ? $"{p.RefreshHz.Value} Hz" : "");
    }

    private void FillFromScan(bool all)
    {
        var (gpu, cpu, ram, res, hz) = ScanText();
        _canRun.FillEmptyFrom(gpu, cpu, ram, res, hz, all);
    }

    private void ResetSetup_Click(object sender, RoutedEventArgs e)
    {
        FillFromScan(all: true);
        SetupStatus.Text = "Every part uses the scan of this PC again.";
    }

    private IReadOnlyList<string> DetectedLines()
    {
        var p = _hardware.Profile;
        return new[]
        {
            $"Graphics card: {p.Gpu.Value ?? "not found"}",
            $"Processor: {p.Cpu.Value ?? "not found"}",
            $"Memory: {(p.RamGb.HasValue ? $"{p.RamGb.Value:0} GB" : "not found")}",
            $"Monitor: {(p.MonitorResolution.HasValue ? p.MonitorResolution.Value.ToString() : "not found")}" +
            (p.RefreshHz.HasValue ? $" at {p.RefreshHz.Value} Hz" : ""),
        };
    }

    /// <summary>The plan input for the "Can I run it?" tab: this PC, or the PC on "Change detected hardware".</summary>
    private (PlanInput Input, double? RamGb) CanRunInput(string gameName, GameCategory? category, GameEstimate? estimate)
    {
        if (!_canRun.UseOtherPc)
            return (HardwareInput(gameName, category, estimate), _hardware.Profile.RamGb.HasValue ? _hardware.Profile.RamGb.Value : null);

        var scan = ScanText();
        string Or(string value, string fallback) => value.Trim().Length > 0 ? value.Trim() : fallback;
        var gpuText = Or(_canRun.OtherGpu, scan.Gpu);
        GpuModel? gpu = gpuText.Length == 0 ? null
            : _gpuByOption is not null && _gpuByOption.TryGetValue(gpuText, out var exact) ? exact
            : _catalog.Match(gpuText);
        Resolution.TryParse(Or(_canRun.OtherResolution, scan.Resolution), out var res);
        var hz = int.TryParse(new string(Or(_canRun.OtherRefresh, scan.Refresh).TakeWhile(char.IsDigit).ToArray()), out var h) ? h : 60;
        double? ram = double.TryParse(new string(Or(_canRun.OtherRam, scan.Ram).TakeWhile(char.IsDigit).ToArray()), out var r) ? r : null;
        var input = new PlanInput
        {
            Goal = Goal.Middle,
            GameName = gameName,
            Category = category,
            Gpu = gpu,
            VramGb = gpu?.VramGb ?? 0,
            Native = res.Width > 0 ? res : new Resolution(1920, 1080),
            RefreshHz = hz,
            Estimate = estimate,
        };
        return (input, ram);
    }

    // Auto-fill: Sensei's games at once, then PCGamingWiki (only when Online), after a short pause in typing.
    private async void CanRunSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressSuggest) return;
        _suggestCancel?.Cancel();
        var text = CanRunSearch.Text;
        var local = _canRun.LocalMatches(text);
        _canRun.SetSuggestions(local, Array.Empty<GameSuggestion>());
        if (!Network.CanUse || text.Trim().Length < 2) return;

        var cancel = _suggestCancel = new CancellationTokenSource();
        try
        {
            await Task.Delay(350, cancel.Token);
            var wiki = await PcgwService.SuggestAsync(text, cancel.Token);
            if (cancel.IsCancellationRequested || !CanRunSearch.IsKeyboardFocusWithin) return;
            _canRun.SetSuggestions(local, wiki);
        }
        catch (Exception ex) when (ex is TaskCanceledException or OperationCanceledException
                                       or System.Net.Http.HttpRequestException or System.Text.Json.JsonException) { }
    }

    private void CanRunSearch_LostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is DependencyObject d && (SuggestList.IsAncestorOf(d) || d == SuggestList)) return;
        _canRun.ShowSuggestions = false;
    }

    private async void CanRunSearch_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && _canRun.ShowSuggestions && _canRun.Suggestions.Count > 0)
        {
            SuggestList.SelectedIndex = 0;
            (SuggestList.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _canRun.ShowSuggestions = false;
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            var text = CanRunSearch.Text.Trim();
            if (_canRun.FindGame(text) is { } game) await PickAsync(new GameSuggestion(game.Name, game.Year, game.Publisher, game.Id));
            else if (_canRun.Suggestions.FirstOrDefault() is { } first) await PickAsync(first);
            else if (text.Length >= 2 && AskPcgw(text)) await RunWikiAsync(text);
        }
    }

    private async void SuggestList_Click(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(SuggestList, d) is ListBoxItem item
            && item.DataContext is GameSuggestion pick)
            await PickAsync(pick);
    }

    private async void SuggestList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && SuggestList.SelectedItem is GameSuggestion pick) { e.Handled = true; await PickAsync(pick); }
        else if (e.Key == Key.Escape) { _canRun.ShowSuggestions = false; CanRunSearch.Focus(); }
    }

    /// <summary>A pick from the list runs at once: Sensei's game offline, other games from PCGamingWiki.</summary>
    private async Task PickAsync(GameSuggestion pick)
    {
        _canRun.ShowSuggestions = false;
        _suppressSuggest = true;
        _canRun.Search = pick.Name;
        CanRunSearch.CaretIndex = CanRunSearch.Text.Length;
        _suppressSuggest = false;
        if (pick.SenseiId is { } id && _canRun.Game(id) is { } game) await RunSenseiAsync(game);
        else if (AskPcgw(pick.Name)) await RunWikiAsync(pick.Name);
    }

    private async Task RunAgainAsync()
    {
        if (_lastCanRun is { } run && _onCanRun) await run();
    }

    /// <summary>One of Sensei's games: the estimate uses Sensei's own game data. No internet.</summary>
    private async Task RunSenseiAsync(GameInfo game)
    {
        _lastCanRun = () => RunSenseiAsync(game);
        Bust.Say(Pick(CanRunLines.Thinking), BustMood.Thinking);
        if (SystemParameters.ClientAreaAnimation) await Task.Delay(700);
        var data = GameConfigService.LoadData(game.Id);
        var (input, ram) = CanRunInput(game.Name, game.Category, data?.Estimate?.ToEstimate());
        var result = CanRun.Check(input, null, _catalog, ram, _canRun.CustomTarget);
        ShowCanRunResult(result, data?.Estimate is not null
            ? $"From Sensei's game data for {game.Name}."
            : $"Sensei's general estimate for a {(game.Category == GameCategory.Competitive ? "competitive" : "story")} game.", input);
    }

    /// <summary>Any other game: PCGamingWiki (Sensei is Online). Only the game name is sent.</summary>
    private async Task RunWikiAsync(string name)
    {
        _canRun.Busy = true;
        Bust.Say(Pick(CanRunLines.Thinking), BustMood.Thinking);
        try
        {
            var info = _pcgw.TryGetValue(name, out var cached) && cached is not null ? cached : await PcgwService.LookUpAsync(name);
            if (info is null)
            {
                Bust.Say($"PCGamingWiki has no page for \"{name}\". Check the spelling, or try the full name.", BustMood.Neutral);
                return;
            }
            _pcgw[name] = info;
            _lastCanRun = () => RunWikiAsync(name);
            var (input, ram) = CanRunInput(info.Title, null, info.ToEstimate(null));
            var result = CanRun.Check(input, info.Requirements, _catalog, ram, _canRun.CustomTarget);
            ShowCanRunResult(result, info.Requirements is null
                ? $"From PCGamingWiki ({info.Title}). The page has no system requirements, so Sensei uses his general estimate."
                : $"From PCGamingWiki ({info.Title}): the game's minimum and recommended requirements, and Sensei's general estimate.", input);
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            Bust.Say("Sensei could not reach PCGamingWiki. " + (Network.WhyOffline ?? "Check your internet connection and try again."), BustMood.Neutral);
        }
        finally { _canRun.Busy = false; }
    }

    private void ShowCanRunResult(CanRunResult result, string source, PlanInput input)
    {
        _canRun.Show(result, source, input.RefreshHz, input.Estimate?.FpsCap);
        if (_onCanRun) Bust.Say(CanRunLines.Pick(result, _random), SenseiBust.MoodOf(result.Mood));
    }

    private void SaveSetup_Click(object sender, RoutedEventArgs e)
    {
        FillFromScan(all: false); // parts the user did not change are saved as scanned
        SetupStatus.Text = _canRun.SaveSetup();
    }

    private void DeleteSetup_Click(object sender, RoutedEventArgs e) => SetupStatus.Text = _canRun.DeleteSetup();

    // ---------- Tabs: Game plan, Can I run it? and Anti-cheat check ----------

    private void Tab_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded && sender == PlanTab) return;
        if (sender != CanRunTab) _ = LeaveCanRunAsync();
        if (sender is FrameworkElement { Name: { Length: > 0 } tab }) Log.Info("page", tab);
        if (sender == AntiCheatTab) ShowAntiCheat();
        else if (sender == CanRunTab) ShowCanRun();
        else if (sender == FpsTab) ShowFps();
        else if (_onAntiCheat || _onCanRun || _onFps) ShowStep(_step);
    }

    private void ShowAntiCheat()
    {
        _onAntiCheat = true;
        _onCanRun = false;
        _onFps = false;
        foreach (var panel in new FrameworkElement[] { HardwarePanel, GamePanel, GoalPanel, PlanPanel, CanRunPanel, FpsPanel })
            panel.Visibility = Visibility.Collapsed;
        AntiCheatPanel.Visibility = Visibility.Visible;
        PathList.Visibility = Visibility.Collapsed;
        BackButton.Visibility = RescanButton.Visibility = ContinueButton.Visibility = ApplyButton.Visibility = Visibility.Collapsed;
        StatusText.Text = "Report only. Sensei reads your Windows settings and changes nothing.";
        if (!_antiCheat.HasScan) RunAntiCheatScan();
        Say(AntiCheatLine());
    }

    private void RunAntiCheatScan()
    {
        _antiCheat.Show(WindowsSecurityScanner.Scan(), deep: false);
        DeepButton.IsEnabled = true;
    }

    private string AntiCheatLine()
    {
        var fails = _antiCheat.Cards.Count(c => c.Icon == CheckLine.IconOf(SettingsSensei.Core.AntiCheat.CheckState.Fail));
        return fails == 0
            ? "Sensei looked at your armor. It is ready for these anti-cheats. Items with a magnifier need your own eyes."
            : $"Sensei found {fails} anti-cheat{(fails == 1 ? "" : "s")} that will not let you in yet. Sensei only reports. The official pages show the way.";
    }

    private void AntiCheatRescan_Click(object sender, RoutedEventArgs e)
    {
        RunAntiCheatScan();
        Say(AntiCheatLine());
    }

    private async void DeepCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_antiCheatBusy) return;
        // Sensei explains first, so the Windows admin prompt is not a surprise.
        if (!SenseiDialog.Show(this, "Deep check: Windows asks for admin rights.",
                "Windows lets only an admin read if the TPM is enabled and activated. " +
                "For this one check, Sensei starts a second, hidden copy of himself with admin rights.\n\n" +
                "• It only reads. It changes nothing in Windows, the BIOS or your drivers.\n" +
                "• It closes as soon as it has the result.\n" +
                "• You can say No in the Windows prompt. The normal check stays.",
                "Continue", "Cancel"))
            return;

        _antiCheatBusy = true;
        DeepButton.IsEnabled = false;
        try
        {
            var deep = await WindowsSecurityScanner.RunDeepCheckAsync();
            Log.Info("anticheat", deep is null ? "Deep check: no admin rights" : "Deep check done");
            if (deep is null)
            {
                DeepButton.IsEnabled = true;
                Say("No admin rights, no deep look. That is your choice, young one. The normal check is still good.");
                return;
            }
            _antiCheat.AddDeep(deep);
            Say(AntiCheatLine());
            SenseiDialog.Show(this, "Deep check done.", "Sensei added the TPM state to the report. Nothing was changed.");
        }
        finally { _antiCheatBusy = false; }
    }

    private void Link_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        // Only the official https pages from the data file.
        if (e.Uri.Scheme == Uri.UriSchemeHttps)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    // ---------- Relay: Check for updates and Suggest a game (part 6) ----------

    /// <summary>The relay needs Sensei to be Online.</summary>
    private bool AskRelay(string what) => AskRelay(this, what);

    private bool AskRelay(Window owner, string what)
    {
        if (!Relay.IsReady)
        {
            SenseiDialog.Show(owner, "Sensei's relay is not open yet.",
                "This needs Sensei's relay, and the relay is not set up in this build. Try again with a newer Sensei.");
            return false;
        }
        return Network.Check(owner, what);
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (!AskRelay("check for a newer Sensei and newer game data")) return;
        UpdateButton.IsEnabled = false;
        try
        {
            // First the program itself, then the game data.
            if (await ProgramUpdate.CheckAsync() is { } program && ProgramUpdate.IsNewer(program)
                && await UpdateFlow.OfferAsync(this, program))
                return; // Sensei is starting again

            var remote = await DataUpdate.CheckAsync();
            if (remote is null)
            {
                SenseiDialog.Show(this, "Sensei is up to date.",
                    $"You have the newest game data (data {AppData.CurrentManifest?.Version ?? 0}) for Settings Sensei {AppInfo.Version}.");
                return;
            }
            var count = DataUpdate.FilesToDownload(remote).Count;
            if (!SenseiDialog.Show(this, "Newer game data is ready.",
                    $"Data {remote.Version} is ready. Sensei downloads {count} small file{(count == 1 ? "" : "s")} " +
                    "and checks each one before he uses it. The data is used after Sensei starts again.",
                    "Download", "Not now"))
                return;
            await DataUpdate.DownloadAsync(remote);
            Log.Info("update", $"Game data {remote.Version} downloaded");
            Say("New scrolls arrived, young one. Close Sensei and start him again to use them.");
            SenseiDialog.Show(this, "Update downloaded.",
                $"Sensei saved data {remote.Version}. Close Settings Sensei and start it again to use it.");
        }
        catch (RelayException ex)
        {
            Log.Warn("update", "Check failed: " + ex.Message);
            SenseiDialog.Show(this, "No update this time.", ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn("update", $"Save failed, {ex.GetType().Name}: {ex.Message}");
            SenseiDialog.Show(this, "Sensei could not save the update.", ex.Message + "\n\nYour current data still works.");
        }
        finally { UpdateButton.IsEnabled = true; }
    }

    private void OpenLogs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Log.Folder);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{Log.Folder}\"") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            SenseiDialog.Show(this, "Sensei could not open the folder.", $"The logs are here:\n{Log.Folder}");
        }
    }

    // ---------- Network switch (Online is the default) ----------

    private void Network_Click(object sender, RoutedEventArgs e)
    {
        Network.SetEnabled(!Network.Enabled);
        Log.Info("network", Network.Enabled ? "Set Online" : "Set Offline");
        Say(Network.Enabled
            ? (Network.Connected ? "Sensei is Online. He can ask PCGamingWiki and check for updates." : "Sensei wants to go online, but there is no connection. He uses his own scrolls for now.")
            : "Sensei is Offline. He makes no connections and uses only his own game data.");
        if (Network.CanUse) _ = QuietUpdateCheckAsync();
    }

    private void RefreshNetworkButton()
    {
        var (text, fg, bg, tip) = !Network.Enabled
            ? ("Offline", "RedBrush", "RedTagBrush", "Sensei makes no connections. Click to let him go online.")
            : !Network.Connected
                ? ("No connection", "RedBrush", "RedTagBrush", "Windows has no internet connection. Sensei uses only his own game data. Click to set him Offline.")
                : ("Online", "GreenBrush", "GreenTagBrush", "Sensei can use PCGamingWiki, check for updates and send reports. Click to set him Offline.");
        NetworkText.Text = text;
        NetworkButton.SetResourceReference(Control.ForegroundProperty, fg);
        NetworkButton.SetResourceReference(Control.BorderBrushProperty, fg);
        NetworkButton.SetResourceReference(Control.BackgroundProperty, bg);
        NetworkButton.ToolTip = tip;
        _canRun.Online = Network.CanUse;
    }

    private bool _quietCheckDone;

    /// <summary>When Online, Sensei checks for a newer version once at start. He downloads nothing without a yes.</summary>
    private async Task QuietUpdateCheckAsync()
    {
        if (_quietCheckDone || !Network.CanUse || !Relay.IsReady) return;
        _quietCheckDone = true;
        try
        {
            if (await ProgramUpdate.CheckAsync() is { } program && ProgramUpdate.IsNewer(program))
            {
                Log.Info("update", $"Program {program.Version} is ready");
                StyleSidebarButton(UpdateButton, "\u2B06", $"Update ready ({program.Version})");
                GearButton.Tag = Visibility.Visible; // green dot on the gear
                Say($"A new Sensei is ready: version {program.Version}. Click the gear, then Update ready, when you want it. Sensei downloads nothing without your yes.");
            }
            else if (await DataUpdate.CheckAsync() is not null)
            {
                StyleSidebarButton(UpdateButton, "\u2B06", "New game data ready");
                GearButton.Tag = Visibility.Visible;
            }
        }
        catch (Exception ex) when (ex is RelayException or UpdateException or IOException) { _quietCheckDone = false; }
    }

    // ---------- Suggest a game / Suggest a feature ----------

    /// <summary>"Suggest this game" next to the game list: the form starts with the selected game.</summary>
    private void SuggestGame_Click(object sender, RoutedEventArgs e)
    {
        var game = _games.Selected is { IsSupported: false } selected ? selected : null;
        OpenGameSuggestion(game?.DisplayName, game is null ? null : Suggestion.LauncherChoice(game.Launcher));
    }

    /// <summary>"Suggest a game" in the sidebar: an empty form (or the selected game, when Sensei does not know it yet).</summary>
    private void SuggestAnyGame_Click(object sender, RoutedEventArgs e) => SuggestGame_Click(sender, e);

    private void OpenGameSuggestion(string? name, string? launcher)
    {
        if (SuggestDialog.Show(this, SuggestDialog.Kind.Game, AskRelay, name, launcher) is { } sent)
            Say($"Sensei wrote {sent} on his list. Thank you, young one.");
    }

    private void SuggestFeature_Click(object sender, RoutedEventArgs e) =>
        SuggestDialog.Show(this, SuggestDialog.Kind.Feature, AskRelay);

    /// <summary>
    /// The sidebar buttons: Report a bug, Suggest a game, Suggest a feature, Check for updates.
    /// They fill the sidebar width and their text wraps, so no letter is cut off.
    /// </summary>
    private void AddSuggestButtons()
    {
        if (UpdateButton.Parent is not Panel sidebar) return;
        StyleSidebarButton(BugButton, "\U0001F41B", "Report a bug");
        StyleSidebarButton(UpdateButton, "\U0001F504", "Check for updates");
        // Settings menu order: Theme, Holiday costumes, Check for updates, Suggest a feature, Suggest a game, Report a bug.
        var at = sidebar.Children.IndexOf(UpdateButton);
        sidebar.Children.Insert(at + 1, SidebarButton("\U0001F4A1", "Suggest a feature", "Tell Sensei how he can get better", SuggestFeature_Click));
        sidebar.Children.Insert(at + 2, SidebarButton("\U0001F3AE", "Suggest a game", "Tell Sensei which game he should learn next", SuggestAnyGame_Click));
        // A click on an item closes the menu. Theme and Holiday costumes stay open, so the user sees the change and can click again.
        SettingsMenu.Closed += (_, _) => _menuClosedAt = DateTime.UtcNow;
        MenuList.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource != ThemeButton && e.OriginalSource != CostumeButton) SettingsMenu.IsOpen = false;
        }), handledEventsToo: true);
    }

    private Button SidebarButton(string icon, string text, string tip, RoutedEventHandler click)
    {
        var button = new Button { Style = (Style)FindResource("GhostButton"), ToolTip = tip };
        StyleSidebarButton(button, icon, text);
        button.Click += click;
        return button;
    }

    private static void StyleSidebarButton(Button button, string icon, string text)
    {
        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.Children.Add(new TextBlock
        {
            Text = icon, FontFamily = new FontFamily("Segoe UI Emoji"),
            Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
        });
        var label = new TextBlock
        {
            Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(0, 0, 3, 0), // room for the last letter of the brush font
        };
        Grid.SetColumn(label, 1);
        content.Children.Add(label);
        button.Content = content;
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.Padding = new Thickness(12, 7, 12, 7);
        button.Margin = new Thickness(0, 0, 0, 4);
    }

    // ---------- Report a bug (every page) ----------

    private void ReportBug_Click(object sender, RoutedEventArgs e) => BugReportDialog.Show(this, ReportFacts);

    private BugReport.Input ReportFacts(bool withHardware)
    {
        var page = _onAntiCheat ? "Anti-Cheat Check" : _onCanRun ? "Can I Run It?" : _onFps ? "FPS Check" : _step switch
        {
            Step.Game => "Pick a Game",
            Step.Goal => "Pick a Goal",
            Step.Plan => "Your Game Plan",
            _ => "Your Hardware",
        };
        var version = AppInfo.Version;
        var windows = $"Windows {Environment.OSVersion.Version}";
        IReadOnlyList<string>? hardware = null;
        if (withHardware)
        {
            var p = _hardware.Profile;
            hardware = new[]
            {
                $"CPU: {p.Cpu.Value ?? "not found"}",
                $"GPU: {p.Gpu.Value ?? "not found"}",
                $"VRAM: {(p.VramGb.HasValue ? $"{p.VramGb.Value} GB" : "not found")}",
                $"RAM: {(p.RamGb.HasValue ? $"{p.RamGb.Value} GB" : "not found")}",
                $"Monitor: {(p.MonitorResolution.HasValue ? p.MonitorResolution.Value.ToString() : "not found")}, " +
                $"{(p.RefreshHz.HasValue ? $"{p.RefreshHz.Value} Hz" : "refresh not found")}",
                $"Monitors found: {_monitors.Count}",
            };
        }
        return new BugReport.Input(page, version, windows, hardware);
    }

    // ---------- Step 2: games ----------

    private void OnGamesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(GameScreenViewModel.Selected) or nameof(GameScreenViewModel.Summary))
            RefreshFooter();
    }

    private void GameList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_games.CanContinue) Continue_Click(sender, e);
    }

    // ---------- Tall window (vertical monitor) ----------

    private bool? _tall;
    private readonly Dictionary<FrameworkElement, Thickness> _sidebarMargins = new();

    /// <summary>
    /// Sensei always opens on the main (primary) monitor, in the middle of it. On a vertical monitor the window
    /// starts tall and uses most of the screen height. (SystemParameters.WorkArea is the primary monitor.)
    /// </summary>
    private void FitToScreen()
    {
        var area = SystemParameters.WorkArea;
        if (area.Height > area.Width)
        {
            Width = Math.Max(MinWidth, area.Width * 0.96);
            Height = Math.Max(MinHeight, area.Height * 0.9);
        }
        else
        {
            if (Width > area.Width) Width = Math.Max(MinWidth, area.Width * 0.96);
            if (Height > area.Height) Height = Math.Max(MinHeight, area.Height * 0.92);
        }
        Left = area.Left + Math.Max(0, (area.Width - Width) / 2);
        Top = area.Top + Math.Max(0, (area.Height - Height) / 2);
    }

    private void Root_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        Sensei.FitTo(e.NewSize.Height);
        var tall = e.NewSize.Height > e.NewSize.Width;
        if (tall == _tall) return;
        _tall = tall;
        UseTallLayout(tall);
    }

    /// <summary>
    /// Tall window: the sidebar becomes a top bar (its parts side by side, they wrap) and the game plan shows
    /// each line as a card instead of a wide table row. Wide window: the normal sidebar and table.
    /// </summary>
    private void UseTallLayout(bool tall)
    {
        FrameworkElement[] parts = { LogoBlock, TabList, PathList, SidebarFooter };
        if (_sidebarMargins.Count == 0)
            foreach (var p in parts) _sidebarMargins[p] = p.Margin;

        SidebarDock.Children.Clear();
        SidebarWrap.Children.Clear();
        SidebarRight.Children.Clear();
        SidebarWrap.Children.Add(SidebarRight);
        if (tall)
        {
            // Left: name, Online and gear. Right: tabs, then the path, then the version.
            Place(LogoBlock, SidebarWrap, new Thickness(0, 0, 28, 0));
            Place(TabList, SidebarRight, new Thickness(0, 0, 0, 6));
            Place(PathList, SidebarRight, new Thickness(0, 0, 0, 4));
            Place(SidebarFooter, SidebarRight, new Thickness(2, 0, 0, 0));
        }
        else
        {
            foreach (var p in parts)
            {
                p.Margin = _sidebarMargins[p];
                p.VerticalAlignment = VerticalAlignment.Stretch;
                p.HorizontalAlignment = HorizontalAlignment.Stretch;
                SidebarDock.Children.Add(p);
            }
        }
        FooterNote.Visibility = tall ? Visibility.Collapsed : Visibility.Visible;
        PathLabel.VerticalAlignment = tall ? VerticalAlignment.Center : VerticalAlignment.Top;
        PathLabel.Margin = tall ? new Thickness(0, 0, 12, 6) : new Thickness(0, 0, 0, 10);
        SidebarWrap.Visibility = tall ? Visibility.Visible : Visibility.Collapsed;
        SidebarDock.Visibility = tall ? Visibility.Collapsed : Visibility.Visible;
        TabList.Orientation = PathList.Orientation = tall ? Orientation.Horizontal : Orientation.Vertical;
        foreach (var tab in new[] { PlanTab, CanRunTab, AntiCheatTab, FpsTab }) tab.Margin = tall ? new Thickness(0, 0, 6, 6) : new Thickness(0, 0, 0, 6);
        foreach (var step in new[] { Step1, Step2, Step3, Step4 }) step.Margin = tall ? new Thickness(0, 0, 6, 6) : new Thickness(0, 0, 0, 6);
        LogoBlock.Width = tall ? 200 : double.NaN;

        Grid.SetRow(SidebarBorder, 0);
        Grid.SetRowSpan(SidebarBorder, tall ? 1 : 2);
        Grid.SetColumnSpan(SidebarBorder, tall ? 2 : 1);
        SidebarBorder.BorderThickness = tall ? new Thickness(0, 0, 0, 1) : new Thickness(0, 0, 1, 0);

        Grid.SetRow(MainGrid, tall ? 1 : 0);
        Grid.SetRowSpan(MainGrid, tall ? 1 : 2);
        Grid.SetColumn(MainGrid, tall ? 0 : 1);
        Grid.SetColumnSpan(MainGrid, tall ? 2 : 1);

        PlanHeader.Visibility = tall ? Visibility.Collapsed : Visibility.Visible;
        PlanItems.ItemTemplate = (DataTemplate)FindResource(tall ? "PlanCardTemplate" : "PlanRowTemplate");
    }

    private static void Place(FrameworkElement part, Panel into, Thickness margin)
    {
        part.Margin = margin;
        part.VerticalAlignment = VerticalAlignment.Top;
        part.HorizontalAlignment = HorizontalAlignment.Left;
        into.Children.Add(part);
    }

    // ---------- Theme (light / dark) ----------

    /// <summary>The gear next to Online: opens or closes the Settings menu.</summary>
    private void Gear_Click(object sender, RoutedEventArgs e)
    {
        // A click on the gear while the menu is open first closes the menu (click outside it). Do not open it again then.
        if ((DateTime.UtcNow - _menuClosedAt).TotalMilliseconds < 300) return;
        SettingsMenu.IsOpen = !SettingsMenu.IsOpen;
    }

    private DateTime _menuClosedAt = DateTime.MinValue;

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        Theme.Next();
        Say(Theme.Choice switch
        {
            ThemeChoice.Light => "Light mode. Sensei can see every speck of dust on your settings now.",
            ThemeChoice.Dark => "Dark mode. The dojo at night. Sensei approves.",
            _ => "Sensei follows the Windows setting for light or dark apps. He only reads it.",
        });
    }

    private void Costume_Click(object sender, RoutedEventArgs e)
    {
        HolidayCostume.Toggle();
        RefreshCostumeButton();
        Say(HolidayCostume.Enabled
            ? "Holiday costumes are on. Near a holiday, Sensei dresses up. After it, he goes back to normal."
            : "Holiday costumes are off. Sensei keeps his normal cloak all year.");
    }

    private void RefreshCostumeButton()
    {
        CostumeText.Text = "Holiday costumes: " + (HolidayCostume.Enabled ? "On" : "Off");
        CostumeButton.ToolTip = "Near a holiday (7 days before to 1 day after), Sensei wears a costume: Halloween, Christmas, " +
                                "New Year, Valentine's Day, St. Patrick's Day, Easter, 4th of July and Thanksgiving. " +
                                "Sensei uses only your PC clock. Click to turn costumes on or off." +
                                (HolidayCostume.Current != Core.Holiday.None ? $"\nNow: {HolidayCostume.Name(HolidayCostume.Current)}." : "");
    }

    private void OnThemeChanged()
    {
        UseDarkTitleBar();
        RefreshThemeButton();
        RefreshMonitorMap();
    }

    private void RefreshThemeButton()
    {
        ThemeIcon.Text = Theme.IsLight ? "☀" : "🌙";
        ThemeText.Text = "Theme: " + Theme.ChoiceText;
        ThemeButton.ToolTip = "Click to change the colors: Same as Windows, Dark or Light. " +
                              "\"Same as Windows\" follows the Windows setting for light or dark apps. Sensei only reads it.";
    }

    // ---------- Title bar in the theme colors (Windows 10 2004+ and Windows 11) ----------

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private void UseDarkTitleBar()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var on = Theme.IsLight ? 0 : 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (19 on older Windows 10 builds).
            if (DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref on, sizeof(int));
            // Windows 11: title bar in the program's colors (COLORREF is 0x00BBGGRR). Ignored on Windows 10.
            var (caption, text) = Theme.TitleBarColors;
            DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int)); // DWMWA_CAPTION_COLOR
            DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));    // DWMWA_TEXT_COLOR
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }
}
