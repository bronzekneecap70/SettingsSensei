using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace SettingsSensei.App.Services;

/// <summary>The user's theme choice. "Windows" follows the Windows light/dark setting for apps.</summary>
public enum ThemeChoice { Windows, Dark, Light }

/// <summary>
/// Light and dark colors. Every brush in App.xaml is used with DynamicResource, so the program changes color
/// at once when the theme changes. The choice is saved in the program's own folder (theme.json).
/// Sensei only READS the Windows setting; he never changes it.
/// </summary>
public static class Theme
{
    private static string SettingsFile => Path.Combine(AppData.Folder, "theme.json");

    // Muted vaporwave, dark (the colors in App.xaml).
    private static readonly Dictionary<string, string> DarkColors = new()
    {
        ["BgBrush"] = "#17131F", ["SidebarBrush"] = "#1D1828", ["CardBrush"] = "#251F33", ["InputBrush"] = "#2E2740",
        ["HoverBrush"] = "#3A3150", ["LineBrush"] = "#3A3150", ["TextBrush"] = "#EDE7F6", ["MutedBrush"] = "#A197B8",
        ["AccentBrush"] = "#8ECFC9", ["PinkBrush"] = "#D98CB3", ["PinkHoverBrush"] = "#E7A6C6", ["OnPinkBrush"] = "#1A1424",
        ["PurpleBrush"] = "#9B7FD1", ["GoldBrush"] = "#E9B872", ["RedBrush"] = "#E0788C", ["GreenBrush"] = "#8ED1A8",
        ["GreenTagBrush"] = "#23362F", ["GoldTagBrush"] = "#3B3124", ["RedTagBrush"] = "#3E2330",
        ["BlueBrush"] = "#9EC4E6", ["BlueTagBrush"] = "#22303F", ["OverlayBrush"] = "#E617131F",
    };

    // Muted vaporwave, light: pale lavender page, white cards, darker accents so text stays easy to read.
    private static readonly Dictionary<string, string> LightColors = new()
    {
        ["BgBrush"] = "#F3EEF6", ["SidebarBrush"] = "#EAE3F0", ["CardBrush"] = "#FFFFFF", ["InputBrush"] = "#F1ECF6",
        ["HoverBrush"] = "#E4DAEE", ["LineBrush"] = "#D8CDE6", ["TextBrush"] = "#2A2238", ["MutedBrush"] = "#6E6485",
        ["AccentBrush"] = "#2F8A82", ["PinkBrush"] = "#B9568A", ["PinkHoverBrush"] = "#C96A9A", ["OnPinkBrush"] = "#FFFFFF",
        ["PurpleBrush"] = "#7358B0", ["GoldBrush"] = "#A86E1F", ["RedBrush"] = "#B8445C", ["GreenBrush"] = "#2E8A5C",
        ["GreenTagBrush"] = "#E1F2E8", ["GoldTagBrush"] = "#F6EAD6", ["RedTagBrush"] = "#F7E1E6",
        ["BlueBrush"] = "#3E6E9E", ["BlueTagBrush"] = "#E0EAF5", ["OverlayBrush"] = "#E6F3EEF6",
    };

    private static ThemeChoice _choice = Load();

    /// <summary>Raised on the UI thread after the colors change.</summary>
    public static event Action? Changed;

    public static ThemeChoice Choice => _choice;

    /// <summary>True when the program shows the light colors now.</summary>
    public static bool IsLight { get; private set; }

    /// <summary>Sets the colors for the saved choice and follows Windows when the choice is "Windows".</summary>
    public static void Start()
    {
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && _choice == ThemeChoice.Windows)
                Application.Current?.Dispatcher.BeginInvoke(Apply);
        };
        Apply();
    }

    /// <summary>Next choice for the theme button: Same as Windows, then Dark, then Light.</summary>
    public static void Next() => Set(_choice switch
    {
        ThemeChoice.Windows => ThemeChoice.Dark,
        ThemeChoice.Dark => ThemeChoice.Light,
        _ => ThemeChoice.Windows,
    });

    public static void Set(ThemeChoice choice)
    {
        _choice = choice;
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(new { theme = choice.ToString() }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Apply();
    }

    public static string ChoiceText => _choice switch
    {
        ThemeChoice.Light => "Light",
        ThemeChoice.Dark => "Dark",
        _ => "Same as Windows",
    };

    private static void Apply()
    {
        IsLight = _choice switch
        {
            ThemeChoice.Light => true,
            ThemeChoice.Dark => false,
            _ => WindowsUsesLightApps(),
        };
        var colors = IsLight ? LightColors : DarkColors;
        var resources = Application.Current.Resources;
        foreach (var (key, hex) in colors)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            resources[key] = brush;
        }
        Changed?.Invoke();
    }

    /// <summary>Reads (only reads) the Windows setting "Choose your default app mode". Missing = dark.</summary>
    public static bool WindowsUsesLightApps()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    /// <summary>Title bar colors (COLORREF 0x00BBGGRR) for the theme in use.</summary>
    public static (int Caption, int Text) TitleBarColors => IsLight
        ? (0x00F6EEF3, 0x0038222A)  // #F3EEF6 / #2A2238
        : (0x001F1317, 0x00F6E7ED); // #17131F / #EDE7F6

    private static ThemeChoice Load()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return ThemeChoice.Windows;
            using var doc = JsonDocument.Parse(File.ReadAllText(SettingsFile));
            return doc.RootElement.TryGetProperty("theme", out var t) && Enum.TryParse<ThemeChoice>(t.GetString(), out var c)
                ? c : ThemeChoice.Windows;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return ThemeChoice.Windows; }
    }
}
