using SettingsSensei.Core.Support;

namespace SettingsSensei.Core.Tests;

public static class BugReportTests
{
    public static void ErrorCodeIsStableAndShort()
    {
        var a = ErrorCode.From("NullReferenceException", "ScanGamesAsync");
        Assert.Equal(a, ErrorCode.From("NullReferenceException", "ScanGamesAsync"), "same input, same code");
        Assert.True(a.Length == 7 && a.StartsWith("SS-"), "format SS-XXXX: " + a);
        Assert.True(a != ErrorCode.From("IOException", "ScanGamesAsync"), "different error, different code");
    }

    public static void ReportHoldsTheFieldsOnly()
    {
        var text = new BugReport("  The game list is empty.  ", "ss-1a2b", "Pick a game", "0.1.0", "Windows 10.0.22631")
        {
            Hardware = new[] { "GPU: NVIDIA GeForce RTX 3060", "RAM: 16 GB" },
        }.ToText();
        Assert.True(text.Contains("Error code: SS-1A2B"), "code upper case");
        Assert.True(text.Contains("Page: Pick a game"), "page");
        Assert.True(text.Contains("  GPU: NVIDIA GeForce RTX 3060"), "hardware line");
        Assert.True(text.Contains("The game list is empty.\n") || text.Contains("The game list is empty.\r\n"), "trimmed text");
        Assert.True(!text.Contains(Environment.MachineName), "no PC name");
        Assert.True(!text.Contains(Environment.UserName), "no user name");
    }

    public static void ReportWithoutHardwareOrCode()
    {
        var text = new BugReport("", null, "Your hardware", "0.1.0", "Windows").ToText();
        Assert.True(text.Contains("Error code: none"), "no code");
        Assert.True(!text.Contains("Hardware:"), "hardware left out");
        Assert.True(text.Contains("(no description)"), "empty description");
    }
}
