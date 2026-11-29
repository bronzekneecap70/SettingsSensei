using System.Diagnostics;
using System.IO;
using System.Text;
using SettingsSensei.App.Games;
using SettingsSensei.Core.GameData;

namespace SettingsSensei.App.Services;

/// <summary>
/// Finds, reads and (only after the user clicks Apply) changes a game's own settings file.
/// Before every change it saves a dated backup next to the file. It never touches game program files,
/// Windows, drivers or any other settings.
/// </summary>
public static class GameConfigService
{
    public const string BackupMarker = ".sensei-backup-";

    /// <summary>Start of the path of a registry value (HKEY_CURRENT_USER). Sensei only reads these.</summary>
    public const string RegistryPrefix = "registry:";

    /// <summary>The settings data of a game in the database, or null when the game has none yet.</summary>
    public static GameSettingsData? LoadData(string gameId)
    {
        try { return GameSettingsData.Load(gameId, path => AppData.ReadEmbedded("data/" + path)); }
        catch (FileNotFoundException) { return null; }
    }

    /// <summary>The settings file on this PC (the newest one when there are several Steam accounts), or null.</summary>
    public static string? FindFile(ConfigFileData config, string? installPath)
    {
        if (config.Location == "registry") return FindRegistryValue(config);

        // Several paths (for example a DX11 and a DX12 file): the newest file wins.
        var relatives = config.Path.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => p.Replace('/', Path.DirectorySeparatorChar))
            .ToList();
        IEnumerable<string> roots = config.Location switch
        {
            "steam-userdata" => SteamUserFolders(),
            "documents" => new[] { Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) },
            "localappdata" => new[] { Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) },
            "appdata" => new[] { Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) },
            "install" when installPath is not null => new[] { installPath },
            _ => Array.Empty<string>(),
        };
        var candidates = roots.SelectMany(root => relatives.Select(r => Path.Combine(root, r)));
        return candidates
            .Where(File.Exists)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    private static IEnumerable<string> SteamUserFolders()
    {
        var root = WindowsGameScanner.SteamRoot();
        var userdata = root is null ? null : Path.Combine(root, "userdata");
        return userdata is not null && Directory.Exists(userdata)
            ? Directory.GetDirectories(userdata)
            : Array.Empty<string>();
    }

    public static Dictionary<string, string> Read(string path, ConfigFileData config) =>
        ConfigText.Read(path.StartsWith(RegistryPrefix) ? ReadRegistryText(path) : ReadText(path, out _), config.Format, config.Section);

    /// <summary>A short name of the file or registry value, for the screen.</summary>
    public static string DisplayName(string path) =>
        path.StartsWith(RegistryPrefix) ? "registry value " + path[(path.LastIndexOf('\\') + 1)..] : Path.GetFileName(path);

    // ---------- Registry (read only: Sensei never writes the registry) ----------

    private static string? FindRegistryValue(ConfigFileData config)
    {
        var keyPath = config.Path.Replace('/', '\\');
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(keyPath, writable: false);
        var name = key?.GetValueNames()
            .Where(n => config.RegistryValue is { Length: > 0 } start && n.StartsWith(start, StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n, StringComparer.Ordinal)
            .FirstOrDefault();
        return name is null ? null : $"{RegistryPrefix}{keyPath}\\{name}";
    }

    private static string ReadRegistryText(string path)
    {
        var full = path[RegistryPrefix.Length..];
        var split = full.LastIndexOf('\\');
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(full[..split], writable: false);
        return key?.GetValue(full[(split + 1)..]) switch
        {
            byte[] bytes => Encoding.UTF8.GetString(bytes).TrimEnd('\0'),
            string text => text,
            _ => "",
        };
    }

    /// <summary>The game is running (then its settings file must not be changed).</summary>
    public static bool IsRunning(ConfigFileData config) =>
        config.Processes.Any(name =>
        {
            var processes = Process.GetProcessesByName(name);
            foreach (var p in processes) p.Dispose();
            return processes.Length > 0;
        });

    /// <summary>Saves a backup, then writes the changes. Returns the backup path.</summary>
    public static string Apply(string path, ConfigFileData config, IReadOnlyDictionary<string, string> changes)
    {
        if (path.StartsWith(RegistryPrefix)) throw new NotSupportedException("Sensei never changes the registry.");
        var backup = path + BackupMarker + DateTime.Now.ToString("yyyy-MM-dd-HHmmss");
        File.Copy(path, backup, overwrite: false);

        var text = ReadText(path, out var encoding);
        var changed = ConfigText.Write(text, config.Format, changes, config.Section);

        // Write to a temporary file first, so a failure never leaves a half-written settings file.
        var temp = path + ".sensei-tmp";
        File.WriteAllText(temp, changed, encoding);
        File.Copy(temp, path, overwrite: true);
        File.Delete(temp);
        return backup;
    }

    /// <summary>Backups of this file, newest first.</summary>
    public static IReadOnlyList<string> Backups(string path)
    {
        if (path.StartsWith(RegistryPrefix)) return Array.Empty<string>();
        var folder = Path.GetDirectoryName(path);
        if (folder is null || !Directory.Exists(folder)) return Array.Empty<string>();
        return Directory.GetFiles(folder, Path.GetFileName(path) + BackupMarker + "*")
            .OrderByDescending(f => f, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Puts a backup back. The file as it is now is saved first, so a restore can be undone too.</summary>
    public static void Restore(string path, string backup)
    {
        if (File.Exists(path))
            File.Copy(path, path + BackupMarker + DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + "-before-restore", overwrite: true);
        File.Copy(backup, path, overwrite: true);
    }

    /// <summary>Reads text and keeps the file's encoding (with or without a byte order mark).</summary>
    private static string ReadText(string path, out Encoding encoding)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            encoding = Encoding.Unicode;
        else
            encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        using var reader = new StreamReader(new MemoryStream(bytes), encoding, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
