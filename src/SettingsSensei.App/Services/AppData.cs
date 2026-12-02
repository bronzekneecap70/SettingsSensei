using System.IO;
using System.Reflection;
using SettingsSensei.Core.Games;
using SettingsSensei.Core.Hardware;
using SettingsSensei.Core.Support;

namespace SettingsSensei.App.Services;

/// <summary>
/// Built-in data (inside the .exe) and the program's own small save file.
/// The program writes only to its own folder: %LOCALAPPDATA%\SettingsSensei.
/// </summary>
public static class AppData
{
    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SettingsSensei");

    private static string OverridesFile => Path.Combine(Folder, "hardware.json");

    /// <summary>Downloaded data (part 6 update check). Used only when every file matches its manifest hash.</summary>
    public static string UpdateFolder => Path.Combine(Folder, "data");

    private static readonly Lazy<DataManifest?> BuiltInManifestLazy = new(() =>
    {
        try { return DataManifest.FromJson(ReadBuiltIn("data/manifest.json")); }
        catch (Exception ex) when (ex is InvalidDataException or FileNotFoundException) { return null; }
    });

    private static readonly Lazy<DataManifest?> DownloadedManifestLazy = new(ReadDownloadedManifest);

    public static DataManifest? BuiltInManifest => BuiltInManifestLazy.Value;

    /// <summary>The downloaded manifest, only when it is newer than the built-in data.</summary>
    public static DataManifest? DownloadedManifest => DownloadedManifestLazy.Value;

    /// <summary>The manifest of the data Sensei uses now.</summary>
    public static DataManifest? CurrentManifest => DownloadedManifest ?? BuiltInManifest;

    private static DataManifest? ReadDownloadedManifest()
    {
        try
        {
            var file = Path.Combine(UpdateFolder, "manifest.json");
            if (!File.Exists(file)) return null;
            var downloaded = DataManifest.FromJson(File.ReadAllText(file));
            return downloaded.Version > (BuiltInManifest?.Version ?? 0) ? downloaded : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { return null; }
    }

    /// <summary>
    /// Reads a data file: the downloaded copy when it is newer and its hash matches the manifest,
    /// otherwise the copy built into the .exe.
    /// </summary>
    public static string ReadEmbedded(string logicalName)
    {
        var name = logicalName.Replace('\\', '/');
        if (DownloadedManifest is { } manifest && name.StartsWith("data/") && name["data/".Length..] is var rel
            && DataManifest.IsSafePath(rel) && manifest.Files.ContainsKey(rel))
        {
            try
            {
                var file = Path.Combine(UpdateFolder, rel.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(file) && File.ReadAllText(file) is var text && manifest.Matches(rel, text)) return text;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return ReadBuiltIn(logicalName);
    }

    /// <summary>
    /// Reads a data file built into the .exe. A Windows build names resources with '\' and a
    /// Linux build with '/', so the name is compared with both separators made the same.
    /// </summary>
    public static string ReadBuiltIn(string logicalName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var wanted = logicalName.Replace('\\', '/');
        var actual = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => string.Equals(n.Replace('\\', '/'), wanted, StringComparison.OrdinalIgnoreCase));
        using var stream = (actual is null ? null : assembly.GetManifestResourceStream(actual))
                           ?? throw new FileNotFoundException($"Built-in data is missing: {logicalName}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static GpuCatalog LoadGpuCatalog() => GpuCatalog.FromJson(ReadEmbedded("data/hardware/gpus.json"));

    public static SettingsSensei.Core.AntiCheat.AntiCheatFile LoadAntiCheat() =>
        SettingsSensei.Core.AntiCheat.AntiCheatFile.FromJson(ReadEmbedded("data/anticheat/requirements.json"));

    public static SettingsSensei.Core.Dojo.SettingDojo LoadDojo() =>
        SettingsSensei.Core.Dojo.SettingDojo.FromJson(ReadEmbedded("data/games/templates/setting-dojo.json"));

    public static GameIndex LoadGameIndex() => GameIndex.FromJson(ReadEmbedded("data/games/index.json"));

    public static IReadOnlyList<string> LoadCpuNames() =>
        System.Text.Json.JsonSerializer.Deserialize<List<string>>(ReadEmbedded("data/hardware/cpus.json"))
        ?? new List<string>();

    public static HardwareOverrides LoadOverrides()
    {
        try
        {
            return File.Exists(OverridesFile)
                ? HardwareOverrides.FromJson(File.ReadAllText(OverridesFile))
                : new HardwareOverrides();
        }
        catch (IOException) { return new HardwareOverrides(); }
        catch (UnauthorizedAccessException) { return new HardwareOverrides(); }
    }

    public static void SaveOverrides(HardwareOverrides overrides)
    {
        try
        {
            if (overrides.IsEmpty)
            {
                if (File.Exists(OverridesFile)) File.Delete(OverridesFile);
                return;
            }
            Directory.CreateDirectory(Folder);
            File.WriteAllText(OverridesFile, overrides.ToJson());
        }
        catch (IOException) { /* Not critical: the choice is kept for this session only. */ }
        catch (UnauthorizedAccessException) { }
    }
}
