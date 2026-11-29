using SettingsSensei.Core.Games;
using SettingsSensei.Core.Support;

namespace SettingsSensei.Core.Tests;

public static class SuggestionTests
{
    public static void EveryFoundLauncherIsAChoice()
    {
        foreach (var launcher in Enum.GetValues<Launcher>())
            Assert.True(Suggestion.Launchers.Contains(Suggestion.LauncherChoice(launcher)), launcher.ToString());
        Assert.True(Suggestion.Launchers.Contains(Suggestion.NotSure), "Not sure");
        Assert.True(Suggestion.Launchers.Contains(Suggestion.NoLauncher), "No launcher");
    }

    public static void GameNameIsNeeded()
    {
        Assert.True(Suggestion.GameProblem("") is not null, "empty");
        Assert.True(Suggestion.GameProblem("  x ") is not null, "one letter");
        Assert.True(Suggestion.GameProblem("Deep Rock Galactic") is null, "ok");
    }

    public static void IdeaNeedsNameAndText()
    {
        Assert.True(Suggestion.IdeaProblem("", "A long enough idea text.") is not null, "no name");
        Assert.True(Suggestion.IdeaProblem("Dark theme", "short") is not null, "short text");
        Assert.True(Suggestion.IdeaProblem("Dark theme", "Please add a light theme option.") is null, "ok");
    }

    public static void CleanRemovesControlCharactersAndCuts()
    {
        Assert.Equal("ab\ncd", Suggestion.Clean("a\u0007b\r\ncd ", 100));
        Assert.Equal("abc", Suggestion.Clean("abcdef", 3));
        Assert.Equal("", Suggestion.Clean(null, 10));
    }
}
