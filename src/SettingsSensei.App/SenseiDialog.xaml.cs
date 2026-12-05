using System.Windows;
using System.Windows.Input;

namespace SettingsSensei.App;

/// <summary>A message box in the program's own style, used for every pop-up.</summary>
public partial class SenseiDialog : Window
{
    private SenseiDialog()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Shows a themed message. Returns true when the user clicks the main button.
    /// With <paramref name="cancelText"/> the dialog also has a second button.
    /// </summary>
    public static bool Show(Window? owner, string heading, string message,
        string okText = "OK", string? cancelText = null)
    {
        var dialog = new SenseiDialog();
        if (owner is { IsLoaded: true, IsVisible: true })
            dialog.Owner = owner;
        else
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;

        dialog.HeadingText.Text = heading;
        dialog.MessageText.Text = message;
        dialog.OkButton.Content = okText;
        if (cancelText is not null)
        {
            dialog.CancelButton.Content = cancelText;
            dialog.CancelButton.Visibility = Visibility.Visible;
        }
        return dialog.ShowDialog() == true;
    }

    /// <summary>
    /// Shows a themed message with one OK button WITHOUT blocking the owner window (it can still be moved and used).
    /// For messages at start, such as What's New.
    /// </summary>
    public static SenseiDialog ShowLater(Window owner, string heading, string message)
    {
        var dialog = new SenseiDialog { _modeless = true };
        dialog.Owner = owner;
        dialog.HeadingText.Text = heading;
        dialog.MessageText.Text = message;
        dialog.Show();
        return dialog;
    }

    private bool _modeless;

    private void Answer(bool ok)
    {
        if (_modeless) Close();
        else DialogResult = ok;
    }

    private void OnOk(object sender, RoutedEventArgs e) => Answer(true);

    private void OnCancel(object sender, RoutedEventArgs e) => Answer(false);

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Answer(false);
    }
}
