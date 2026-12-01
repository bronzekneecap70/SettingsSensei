using System.IO;
using SettingsSensei.App.Services;
using SettingsSensei.Core.Fps;

namespace SettingsSensei.App.Fps;

/// <summary>The saved FPS check results (fps-results.json in Sensei's own folder). Stays on this PC.</summary>
public static class FpsStore
{
    private static string FilePath => Path.Combine(AppData.Folder, "fps-results.json");

    private static FpsResults? _results;

    public static FpsResults Results => _results ??= Load();

    private static FpsResults Load()
    {
        try { return File.Exists(FilePath) ? FpsResults.FromJson(File.ReadAllText(FilePath)) : new FpsResults(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return new FpsResults(); }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            File.WriteAllText(FilePath, Results.ToJson());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* kept for this session only */ }
    }
}
