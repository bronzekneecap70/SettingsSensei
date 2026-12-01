using System.IO;

namespace SettingsSensei.App.Services;

/// <summary>
/// The program log: one text file per day in Sensei's own folder (logs\sensei-yyyy-MM-dd.log), kept for 7 days.
/// It holds what Sensei did and every error, so a problem can be found later. It never holds personal data:
/// the user folder, user name and PC name are replaced before a line is written. Nothing is sent anywhere.
/// </summary>
public static class Log
{
    public static string Folder { get; } = Path.Combine(AppData.Folder, "logs");

    private const int KeepDays = 7;
    private static readonly object Lock = new();

    private static readonly (string Value, string Mark)[] Private = new[]
        {
            (Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "%USERPROFILE%"),
            (Environment.UserName, "<user>"),
            (Environment.MachineName, "<pc>"),
        }
        .Where(p => p.Item1.Length >= 3)
        .OrderByDescending(p => p.Item1.Length)
        .ToArray();

    private static string TodayFile => Path.Combine(Folder, $"sensei-{DateTime.Now:yyyy-MM-dd}.log");

    public static void Info(string area, string message) => Write("INFO ", area, message);

    public static void Warn(string area, string message) => Write("WARN ", area, message);

    public static void Error(string area, Exception ex) => Write("ERROR", area, ex.ToString());

    /// <summary>Removes the user folder, user name and PC name from a text.</summary>
    public static string Clean(string text)
    {
        foreach (var (value, mark) in Private)
            text = text.Replace(value, mark, StringComparison.OrdinalIgnoreCase);
        return text;
    }

    private static void Write(string level, string area, string message)
    {
        try
        {
            var line = $"{DateTime.Now:HH:mm:ss.fff} {level} [{area}] {Clean(message)}{Environment.NewLine}";
            lock (Lock)
            {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(TodayFile, line);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* a log must never break Sensei */ }
    }

    /// <summary>Deletes log files older than 7 days. Called once at start.</summary>
    public static void CleanUpOldFiles()
    {
        try
        {
            if (!Directory.Exists(Folder)) return;
            foreach (var file in Directory.GetFiles(Folder, "sensei-*.log"))
                if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-KeepDays)) File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The newest log file, or null.</summary>
    public static string? Newest()
    {
        try
        {
            return Directory.Exists(Folder)
                ? Directory.GetFiles(Folder, "sensei-*.log").OrderByDescending(f => f, StringComparer.Ordinal).FirstOrDefault()
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
