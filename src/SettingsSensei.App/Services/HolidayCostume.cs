using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using SettingsSensei.Core;

namespace SettingsSensei.App.Services;

/// <summary>
/// Master RAMen's holiday costume. Uses only the PC clock. Checks again every minute, so the costume
/// comes and goes at midnight while the program is open. The user can turn costumes off (saved in holidays.json).
/// For a preview, start the program with --holiday=christmas (or another holiday name).
/// </summary>
public static class HolidayCostume
{
    private static string SettingsFile => Path.Combine(AppData.Folder, "holidays.json");
    private static readonly DispatcherTimer Clock = new() { Interval = TimeSpan.FromMinutes(1) };
    private static Holiday? _preview;
    private static bool _enabled = LoadEnabled();

    /// <summary>The costume to show now (None when costumes are off or no holiday is near).</summary>
    public static Holiday Current { get; private set; } = Holiday.None;

    public static bool Enabled => _enabled;

    /// <summary>Raised on the UI thread when the costume changes.</summary>
    public static event Action? Changed;

    public static void Start(string[] args)
    {
        foreach (var arg in args)
            if (arg.StartsWith("--holiday=", StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse<Holiday>(arg["--holiday=".Length..].Replace("'", "").Replace(".", "").Replace(" ", ""), true, out var h))
                _preview = h;
        Clock.Tick += (_, _) => Refresh();
        Clock.Start();
        Refresh();
    }

    public static void Toggle()
    {
        _enabled = !_enabled;
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(new { costumes = _enabled }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Refresh();
    }

    private static void Refresh()
    {
        var now = !_enabled ? Holiday.None : _preview ?? Holidays.Active(DateOnly.FromDateTime(DateTime.Now));
        if (now == Current) return;
        Current = now;
        Changed?.Invoke();
    }

    /// <summary>A holiday phrase about half of the time while a costume shows; otherwise null.</summary>
    public static string? MaybeQuote(Random random)
    {
        var quotes = Holidays.Quotes(Current);
        return quotes.Count > 0 && random.Next(2) == 0 ? quotes[random.Next(quotes.Count)] : null;
    }

    public static string Name(Holiday holiday) => holiday switch
    {
        Holiday.NewYear => "New Year",
        Holiday.Valentine => "Valentine's Day",
        Holiday.StPatrick => "St. Patrick's Day",
        Holiday.July4 => "4th of July",
        _ => holiday.ToString(),
    };

    private static bool LoadEnabled()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return true;
            using var doc = JsonDocument.Parse(File.ReadAllText(SettingsFile));
            return !doc.RootElement.TryGetProperty("costumes", out var c) || c.ValueKind != JsonValueKind.False;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return true; }
    }
}
