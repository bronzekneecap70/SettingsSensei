using SettingsSensei.Core.Games;

namespace SettingsSensei.Core.Support;

/// <summary>
/// Game suggestions and feature ideas. Only the text the user types (plus the program version) is sent.
/// </summary>
public static class Suggestion
{
    public const int MaxGame = 120;
    public const int MaxStore = 200;
    public const int MaxNote = 1000;
    public const int MaxIdeaTitle = 120;
    public const int MaxIdea = 2000;

    public const string NotSure = "Not sure";
    public const string NoLauncher = "No launcher";

    /// <summary>The launcher choices in the game suggestion window.</summary>
    public static readonly IReadOnlyList<string> Launchers =
    [
        "Steam", "Epic Games", "Battle.net", "EA app", "Ubisoft Connect", "Riot Client",
        "Xbox app / Microsoft Store", "GOG", "Rockstar Games Launcher", "HoYoPlay", "Roblox",
        "Minecraft Launcher", "Other", NoLauncher, NotSure,
    ];

    /// <summary>The choice for a launcher Sensei found, so the window can fill it in.</summary>
    public static string LauncherChoice(Launcher launcher) => launcher switch
    {
        Launcher.Steam => "Steam",
        Launcher.Epic => "Epic Games",
        Launcher.BattleNet => "Battle.net",
        Launcher.EA => "EA app",
        Launcher.Ubisoft => "Ubisoft Connect",
        Launcher.Riot => "Riot Client",
        Launcher.Gog => "GOG",
        Launcher.HoYoPlay => "HoYoPlay",
        Launcher.Roblox => "Roblox",
        Launcher.Minecraft => "Minecraft Launcher",
        _ => "Other",
    };

    /// <summary>A message for the user when the game suggestion cannot be sent, or null when it is OK.</summary>
    public static string? GameProblem(string? game) =>
        (game ?? "").Trim().Length < 2 ? "Please type the name of the game." : null;

    /// <summary>A message for the user when the feature idea cannot be sent, or null when it is OK.</summary>
    public static string? IdeaProblem(string? title, string? idea)
    {
        if ((title ?? "").Trim().Length < 3) return "Please give your idea a short name.";
        if ((idea ?? "").Trim().Length < 10) return "Please tell Sensei a bit more about your idea (one sentence is enough).";
        return null;
    }

    /// <summary>Removes control characters and cuts the text to the maximum length.</summary>
    public static string Clean(string? text, int max)
    {
        var chars = (text ?? "").Where(c => c is '\n' or '\t' || !char.IsControl(c)).ToArray();
        var s = new string(chars).Replace("\r", "").Trim();
        return s.Length <= max ? s : s[..max];
    }
}
