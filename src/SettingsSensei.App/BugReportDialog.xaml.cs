using System.Windows;
using System.Windows.Input;
using SettingsSensei.Core.Support;

namespace SettingsSensei.App;

/// <summary>
/// Asks the user what went wrong and for the error code. Nothing is sent without a click on Send.
/// </summary>
public partial class BugReportDialog : Window
{
    private readonly Func<bool, BugReport.Input> _facts;

    /// <param name="facts">Gives page, version and (when the box is selected) hardware lines.</param>
    private BugReportDialog(Func<bool, BugReport.Input> facts)
    {
        InitializeComponent();
        _facts = facts;
        if (App.LastErrorCode is { Length: > 0 } code)
        {
            CodeBox.Text = code;
            CodeHint.Visibility = Visibility.Visible;
        }
        if (ReadLogTail() is null) LogRow.Visibility = Visibility.Collapsed;
        Loaded += (_, _) => DescriptionBox.Focus();
    }

    public static void Show(Window owner, Func<bool, BugReport.Input> facts)
    {
        var dialog = new BugReportDialog(facts) { Owner = owner };
        dialog.ShowDialog();
    }

    private string? BuildReport()
    {
        if (DescriptionBox.Text.Trim().Length < 5)
        {
            ErrorText.Text = "Please tell Sensei what happened (a few words are enough).";
            ErrorText.Visibility = Visibility.Visible;
            DescriptionBox.Focus();
            return null;
        }
        ErrorText.Visibility = Visibility.Collapsed;
        var f = _facts(HardwareBox.IsChecked == true);
        return new BugReport(DescriptionBox.Text, CodeBox.Text, f.Page, f.Version, f.Windows)
        {
            Hardware = f.Hardware,
            LogTail = LogBox.IsChecked == true ? ReadLogTail() : null,
        }.ToText();
    }

    /// <summary>The newest lines of today's (or the last) log file, already cut to fit the report.</summary>
    private static string? ReadLogTail()
    {
        try
        {
            if (Services.Log.Newest() is not { } file) return null;
            using var stream = new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite);
            using var reader = new System.IO.StreamReader(stream);
            var text = reader.ReadToEnd();
            return string.IsNullOrWhiteSpace(text) ? null : BugReport.Tail(Services.Log.Clean(text));
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { return null; }
    }

    private void OnSeeLog(object sender, RoutedEventArgs e)
    {
        SenseiDialog.Show(this, "The last log lines", ReadLogTail() ?? "The log is empty.");
    }

    private bool CopyToClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            ErrorText.Text = "Windows did not let Sensei use the clipboard. Please try again.";
            ErrorText.Visibility = Visibility.Visible;
            return false;
        }
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (BuildReport() is not { } text || !CopyToClipboard(text)) return;
        SenseiDialog.Show(this, "Report copied.",
            "Paste it (Ctrl+V) in a message to the friend who gave you Settings Sensei.");
        DialogResult = true;
    }

    private async void OnSend(object sender, RoutedEventArgs e)
    {
        if (BuildReport() is not { } text) return;
        if (!Services.Relay.IsReady)
        {
            // No relay yet: Send copies the report.
            if (!CopyToClipboard(text)) return;
            SenseiDialog.Show(this, "Sensei's mailbox is not open yet.",
                "Sensei copied your report. Paste it (Ctrl+V) in a message to the friend who gave you Settings Sensei.");
            DialogResult = true;
            return;
        }

        // A newer version may already fix it: Sensei asks before he sends.
        if (!await UpdateFlow.CheckBeforeSendAsync(this, DescriptionBox.Text)) return;

        IsEnabled = false;
        try
        {
            // Only the report text you see in this window is sent. The relay does not keep your internet address.
            await Services.Relay.PostAsync("/report", new { report = text, code = CodeBox.Text.Trim() });
            SenseiDialog.Show(this, "Report sent.", "Thank you. Sensei received your report.");
            DialogResult = true;
        }
        catch (Services.RelayException ex)
        {
            IsEnabled = true;
            var copied = CopyToClipboard(text);
            SenseiDialog.Show(this, "Sensei could not send the report.",
                ex.Message + (copied ? "\n\nSensei copied your report. You can paste it (Ctrl+V) in a message instead." : ""));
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
