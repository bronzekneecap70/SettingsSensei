using System.Reflection;

namespace SettingsSensei.App.Services;

/// <summary>The program version as people see it, for example "1.1.0" or "1.1.0-beta" for a test build.</summary>
public static class AppInfo
{
    public static string Version { get; } = Read();

    private static string Read()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info)) return info.Split('+')[0];
        var v = assembly.GetName().Version;
        return v is null ? "unknown" : $"{v.Major}.{v.Minor}.{v.Build}";
    }
}
