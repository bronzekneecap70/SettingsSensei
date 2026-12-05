using System.IO;
using System.Windows;
using System.Windows.Threading;
using SettingsSensei.App.Services;
using SettingsSensei.Core.Support;

namespace SettingsSensei.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // The Deep check copy (started with admin rights by the Anti-cheat tab): read, write, close. No window.
        if (e.Args.Length == 2 && e.Args[0] == Hardware.WindowsSecurityScanner.DeepCheckArgument)
        {
            StartupUri = null;
            try { Hardware.WindowsSecurityScanner.RunDeepCheckAndWrite(e.Args[1]); }
            catch { /* the normal copy shows "could not read" */ }
            Shutdown(0);
            return;
        }

        // The FPS check copy (started with admin rights by the FPS check tab): listen to the frame log, write, close.
        if (e.Args.Length == 5 && e.Args[0] == Fps.FpsCapture.Argument && int.TryParse(e.Args[4], out var parent))
        {
            StartupUri = null;
            try { Fps.FpsCapture.RunCaptureCopy(e.Args[1], e.Args[2], e.Args[3], parent); }
            catch { /* the normal copy shows "no result" */ }
            Shutdown(0);
            return;
        }

        // Layout check for test builds (build machine only): screenshots of every page, then close.
        if (e.Args.Length == 2 && e.Args[0] == "--screenshots") global::SettingsSensei.App.MainWindow.ScreenshotFolder = Path.GetFullPath(e.Args[1]);

        DispatcherUnhandledException += OnUnhandledException;
        WhatsNew.NoteStart(); // before the log writes the first file
        Log.CleanUpOldFiles();
        Log.Info("app", $"Start, version {AppInfo.Version}, {Environment.OSVersion.VersionString}, " +
                        $"{(Environment.Is64BitProcess ? "64" : "32")}-bit");
        Exit += (_, args) => Log.Info("app", $"Close, code {args.ApplicationExitCode}");
        ProgramUpdate.JustUpdated = e.Args.Contains(ProgramUpdate.UpdatedArgument);
        ProgramUpdate.CleanUpAfterUpdate();
        Theme.Start(); // light or dark colors before the first window opens
        HolidayCostume.Start(e.Args); // Sensei's holiday costume (PC clock only)
        base.OnStartup(e);
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Show the real cause (the innermost error), not only the wrapper message.
        var root = e.Exception;
        while (root.InnerException is not null) root = root.InnerException;

        // No visible window (the error happened at start-up): close the whole program after the message,
        // so it does not keep running in the background.
        var window = Current?.MainWindow;
        var fatal = window is null || !window.IsLoaded || !window.IsVisible;

        var code = ErrorCode.From(root.GetType().Name, root.TargetSite?.Name);
        LastErrorCode = code;
        var logPath = WriteErrorLog(e.Exception, code);
        Log.Warn("app", $"Error {code}{(fatal ? " at start, program closes" : "")}");
        Log.Error("app", e.Exception);
        var message = "Error code: " + code + "\n\n" +
                      root.GetType().Name + ": " + root.Message +
                      (logPath is null ? "" : "\n\nDetails were saved to:\n" + logPath) +
                      "\n\nYour settings were not changed. To tell us about it, use Report a bug and type the error code." +
                      (fatal ? " The program will now close. Please start it again." : "");
        e.Handled = true;
        try
        {
            SenseiDialog.Show(window, "Sensei tripped over a cable.", message);
        }
        catch
        {
            // The themed dialog itself failed: use the plain Windows box so the error is still shown.
            MessageBox.Show("Sensei tripped over a cable.\n\n" + message,
                "Settings Sensei", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        if (fatal) Current?.Shutdown(1);
    }

    /// <summary>The code of the last error, in this run or the last one (for the bug report window).</summary>
    public static string? LastErrorCode { get; private set; } = ReadLastCode();

    private static string? ReadLastCode()
    {
        try
        {
            var path = Path.Combine(AppData.Folder, "error.log");
            if (!File.Exists(path)) return null;
            var line = File.ReadLines(path).FirstOrDefault(l => l.StartsWith("Error code: "));
            return line?["Error code: ".Length..].Trim();
        }
        catch { return null; }
    }

    /// <summary>Writes the full error to the program's own folder. Nothing is sent anywhere.</summary>
    private static string? WriteErrorLog(Exception ex, string code)
    {
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            var path = Path.Combine(AppData.Folder, "error.log");
            File.WriteAllText(path, Log.Clean($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\nError code: {code}\n{ex}\n"));
            return path;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }
}
