using System.Reflection;
using System.Windows;
using System.Windows.Input;
using SettingsSensei.App.Services;
using SettingsSensei.Core.Support;

namespace SettingsSensei.App;

/// <summary>
/// "Suggest a game" and "Suggest a feature". Nothing is sent without a click on Send and a yes to go online.
/// </summary>
public partial class SuggestDialog : Window
{
    public enum Kind { Game, Feature }

    private readonly Kind _kind;
    private readonly Func<Window, string, bool> _askOnline;

    /// <summary>The game name that was sent, or null.</summary>
    public string? SentGame { get; private set; }

    private SuggestDialog(Kind kind, Func<Window, string, bool> askOnline, string? game, string? launcher)
    {
        InitializeComponent();
        _kind = kind;
        _askOnline = askOnline;
        LauncherBox.ItemsSource = Suggestion.Launchers;
        LauncherBox.SelectedItem = launcher ?? Suggestion.NotSure;

        if (kind == Kind.Game)
        {
            Title = "Suggest a game";
            TitleText.Text = "Suggest a game";
            IntroText.Text = "Tell Sensei which game he should learn next. A later version can then give it full support.";
            GameBox.Text = game ?? "";
            Loaded += (_, _) => (GameBox.Text.Length == 0 ? GameBox : StoreBox).Focus();
        }
        else
        {
            Title = "Suggest a feature";
            TitleText.Text = "Suggest a feature";
            IntroText.Text = "Tell Sensei how he can get better. Every idea is read.";
            GamePanel.Visibility = Visibility.Collapsed;
            IdeaPanel.Visibility = Visibility.Visible;
            Loaded += (_, _) => IdeaTitleBox.Focus();
        }
    }

    /// <param name="askOnline">Asks the user (once per session) to let Sensei use the relay.</param>
    /// <param name="game">Fills in the game name, for example the game selected in the list.</param>
    /// <param name="launcher">Fills in the launcher (one of <see cref="Suggestion.Launchers"/>).</param>
    /// <returns>The game name when a game suggestion was sent, or null.</returns>
    public static string? Show(Window owner, Kind kind, Func<Window, string, bool> askOnline,
        string? game = null, string? launcher = null)
    {
        var dialog = new SuggestDialog(kind, askOnline, game, launcher) { Owner = owner };
        dialog.ShowDialog();
        return dialog.SentGame;
    }

    private static string Version() => AppInfo.Version;

    private bool ShowProblem(string? problem)
    {
        ErrorText.Text = problem ?? "";
        ErrorText.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
        return problem is not null;
    }

    private async void OnSend(object sender, RoutedEventArgs e)
    {
        string path, what, done;
        object body;
        if (_kind == Kind.Game)
        {
            if (ShowProblem(Suggestion.GameProblem(GameBox.Text))) { GameBox.Focus(); return; }
            var game = Suggestion.Clean(GameBox.Text, Suggestion.MaxGame);
            path = "/suggest";
            what = "send your game suggestion";
            done = $"Thank you. Sensei wrote {game} on his list.";
            body = new
            {
                game,
                launcher = LauncherBox.SelectedItem as string ?? Suggestion.NotSure,
                store = Suggestion.Clean(StoreBox.Text, Suggestion.MaxStore),
                note = Suggestion.Clean(NoteBox.Text, Suggestion.MaxNote),
                version = Version(),
            };
        }
        else
        {
            if (ShowProblem(Suggestion.IdeaProblem(IdeaTitleBox.Text, IdeaBox.Text)))
            {
                (IdeaTitleBox.Text.Trim().Length < 3 ? IdeaTitleBox : IdeaBox).Focus();
                return;
            }
            path = "/idea";
            what = "send your idea";
            done = "Thank you. Sensei received your idea.";
            body = new
            {
                title = Suggestion.Clean(IdeaTitleBox.Text, Suggestion.MaxIdeaTitle),
                idea = Suggestion.Clean(IdeaBox.Text, Suggestion.MaxIdea),
                version = Version(),
            };
        }

        if (!_askOnline(this, what)) return;

        // A newer version may already have it: Sensei asks before he sends.
        var message = _kind == Kind.Game ? GameBox.Text + " " + NoteBox.Text : IdeaTitleBox.Text + " " + IdeaBox.Text;
        if (!await UpdateFlow.CheckBeforeSendAsync(this, message)) return;

        IsEnabled = false;
        try
        {
            await Relay.PostAsync(path, body);
            SenseiDialog.Show(this, "Sent.", done);
            if (_kind == Kind.Game) SentGame = Suggestion.Clean(GameBox.Text, Suggestion.MaxGame);
            DialogResult = true;
        }
        catch (RelayException ex)
        {
            IsEnabled = true;
            SenseiDialog.Show(this, "Sensei could not send it.", ex.Message);
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) DialogResult = false;
    }
}
