using System.IO;
using System.Text.Json;

namespace SettingsSensei.App.Services;

/// <summary>A PC that the user typed on the "Change detected hardware" tab (for example a friend's PC).</summary>
public sealed record PcSetup
{
    public string Name { get; init; } = "";
    public string? Gpu { get; init; }
    public string? Cpu { get; init; }
    public string? Ram { get; init; }
    public string? Resolution { get; init; }
    public string? Refresh { get; init; }
}

/// <summary>
/// Saved PC setups. They stay on this computer only (in Sensei's folder in AppData\Local). Saving is optional.
/// </summary>
public static class PcSetups
{
    private static string File => Path.Combine(AppData.Folder, "pc-setups.json");

    public static List<PcSetup> Load()
    {
        try
        {
            return System.IO.File.Exists(File)
                ? JsonSerializer.Deserialize<List<PcSetup>>(System.IO.File.ReadAllText(File)) ?? new List<PcSetup>()
                : new List<PcSetup>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new List<PcSetup>(); }
    }

    /// <summary>Saves the list. Returns false when Windows does not let Sensei write the file.</summary>
    public static bool Save(IEnumerable<PcSetup> setups)
    {
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            System.IO.File.WriteAllText(File, JsonSerializer.Serialize(setups.ToList(), new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
}
