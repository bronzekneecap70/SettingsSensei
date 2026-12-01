using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SettingsSensei.App.Services;
using SettingsSensei.Core.Support;

namespace SettingsSensei.App;

/// <summary>The dialogs around a newer program version: before Send, and from Check for updates.</summary>
public static class UpdateFlow
{
    private const string ManualSteps =
        "To update by hand: click Download page, download SettingsSensei.exe, and put it in place of your old file. " +
        "Your settings and backups stay.";

    /// <summary>
    /// Before a bug report, game suggestion or idea is sent: when a newer version is out, Sensei says so, lists
    /// changes that are possibly related to the message, and offers to update. Returns true to send the message.
    /// </summary>
    public static async Task<bool> CheckBeforeSendAsync(Window owner, string messageText)
    {
        ProgramRelease? release;
        try { release = await ProgramUpdate.CheckAsync(); }
        catch (RelayException) { return true; } // offline: the Send itself reports the problem
        if (release is null || !ProgramUpdate.IsNewer(release)) return true;

        var related = Changelog.PossiblyRelated(release.Changelog, AppInfo.Version, messageText);
        var text = $"You have Settings Sensei {AppInfo.Version}. Version {release.Version} is out.";
        if (related.Count > 0)
            text += "\n\nThese changes in newer versions are possibly related to your message:\n" +
                    string.Join("\n", related.Select(r => $"• {r.Version}: {r.Change}")) +
                    "\n\n(Sensei matches words, so he can be wrong.)";
        text += "\n\nUpdate first? If the update fixes it, you do not need to send your message.";

        if (SenseiDialog.Show(owner, "A newer Sensei is out.", text, "Update now", "Not now"))
        {
            if (await InstallAsync(owner, release)) return false; // Sensei starts again
        }
        return SenseiDialog.Show(owner, "Send your message anyway?",
            $"You can still send it from version {AppInfo.Version}.", "Send", "Do not send");
    }

    /// <summary>Offers the newer version (from Check for updates). Returns true when Sensei is restarting.</summary>
    public static async Task<bool> OfferAsync(Window owner, ProgramRelease release)
    {
        var news = release.Changelog.Where(e => Versions.IsNewer(e.Version, AppInfo.Version)).SelectMany(e => e.Changes).Take(6).ToList();
        var text = $"You have Settings Sensei {AppInfo.Version}. Version {release.Version} is out." +
                   (news.Count > 0 ? "\n\nWhat is new:\n" + string.Join("\n", news.Select(n => "• " + n)) : "") +
                   "\n\nSensei can download it, check it and start again. It takes a moment (about 70 MB).";
        return SenseiDialog.Show(owner, "Update Settings Sensei?", text, "Update now", "Not now")
               && await InstallAsync(owner, release);
    }

    /// <summary>Installs the release with a progress window. Returns true when Sensei is restarting.</summary>
    public static async Task<bool> InstallAsync(Window owner, ProgramRelease release)
    {
        var (window, bar) = ProgressWindow(owner, $"Downloading Settings Sensei {release.Version}...");
        try
        {
            owner.IsEnabled = false;
            window.Show();
            await ProgramUpdate.InstallAsync(release, new Progress<double>(p => bar.Value = p * 100));
            window.Close();
            // The new version is already starting. Close this one at once (no question that keeps it open).
            Log.Info("update", $"Program {release.Version} installed, this copy closes");
            Application.Current.Shutdown();
            return true;
        }
        catch (UpdateException ex)
        {
            window.Close();
            owner.IsEnabled = true;
            if (SenseiDialog.Show(owner, "Sensei cannot update himself.", ex.Message + "\n\n" + ManualSteps, "Download page", "Close"))
                ProgramUpdate.OpenDownloadPage();
            return false;
        }
        finally
        {
            owner.IsEnabled = true;
        }
    }

    private static (Window, ProgressBar) ProgressWindow(Window owner, string title)
    {
        var bar = new ProgressBar { Height = 10, Minimum = 0, Maximum = 100, Margin = new Thickness(0, 12, 0, 0),
            Foreground = (Brush)Application.Current.FindResource("PinkBrush"),
            Background = (Brush)Application.Current.FindResource("InputBrush"), BorderThickness = new Thickness(0) };
        var panel = new StackPanel { Margin = new Thickness(22, 18, 22, 20) };
        panel.Children.Add(new TextBlock
        {
            Text = title, FontSize = 14, TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)Application.Current.FindResource("TextBrush"),
            FontFamily = (FontFamily)Application.Current.FindResource("UiFont"),
        });
        panel.Children.Add(bar);
        var window = new Window
        {
            Owner = owner.IsVisible ? owner : null,
            WindowStartupLocation = owner.IsVisible ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
            Width = 420, SizeToContent = SizeToContent.Height,
            Background = (Brush)Application.Current.FindResource("CardBrush"),
            BorderBrush = (Brush)Application.Current.FindResource("PurpleBrush"), BorderThickness = new Thickness(1),
            Content = panel,
        };
        return (window, bar);
    }
}
