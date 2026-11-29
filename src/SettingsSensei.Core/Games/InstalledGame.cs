namespace SettingsSensei.Core.Games;

public enum Launcher { Steam, Epic, BattleNet, Riot, EA, Ubisoft, Gog, HoYoPlay, Roblox, Minecraft, Other }

/// <summary>A game that the scan found on this PC.</summary>
/// <param name="Name">Display name, as the launcher shows it.</param>
/// <param name="Launcher">Where the game came from.</param>
/// <param name="InstallPath">Install folder, or null if unknown.</param>
/// <param name="LauncherId">ID inside the launcher, for example a Steam app ID.</param>
public sealed record InstalledGame(string Name, Launcher Launcher, string? InstallPath, string? LauncherId)
{
    /// <summary>The game in the Settings Sensei database, or null if it has only general tips.</summary>
    public GameInfo? Known { get; init; }

    public bool IsSupported => Known is not null;

    public string LauncherName => Launcher switch
    {
        Launcher.BattleNet => "Battle.net",
        Launcher.EA => "EA app",
        Launcher.Ubisoft => "Ubisoft Connect",
        Launcher.Gog => "GOG",
        Launcher.HoYoPlay => "HoYoPlay",
        _ => Launcher.ToString(),
    };

    public string DisplayName => Known?.Name ?? Name;
}

/// <summary>One line from the Windows "installed programs" list.</summary>
public sealed record UninstallEntry(string DisplayName, string? Publisher, string? InstallLocation);
