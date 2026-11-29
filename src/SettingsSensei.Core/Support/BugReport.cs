using System.Text;

namespace SettingsSensei.Core.Support;

/// <summary>
/// Short error codes. The same kind of error at the same place always gives the same code,
/// so a friend can type "SS-4F1A" and the owner knows which error it is.
/// </summary>
public static class ErrorCode
{
    public static string From(string exceptionType, string? place)
    {
        // FNV-1a: small, stable between runs and machines (string.GetHashCode is not).
        uint hash = 2166136261;
        foreach (var c in $"{exceptionType}|{place}")
        {
            hash ^= c;
            hash *= 16777619;
        }
        return $"SS-{(hash ^ (hash >> 16)) & 0xFFFF:X4}";
    }
}

/// <summary>What the user typed in the bug report window, plus optional program facts.</summary>
public sealed record BugReport(string Description, string? ErrorCode, string Page, string Version, string WindowsVersion)
{
    /// <summary>Hardware lines (part names and numbers only), or null when the user unticks the box.</summary>
    public IReadOnlyList<string>? Hardware { get; init; }

    public const int MaxDescriptionLength = 2000;

    /// <summary>The facts the program adds to a report (the user's text is added separately).</summary>
    public sealed record Input(string Page, string Version, string Windows, IReadOnlyList<string>? Hardware);

    /// <summary>
    /// The report as plain text. It holds only what is listed here: no PC name, user name,
    /// file paths or game list.
    /// </summary>
    public string ToText()
    {
        var description = Description.Trim();
        if (description.Length > MaxDescriptionLength) description = description[..MaxDescriptionLength];

        var sb = new StringBuilder();
        sb.AppendLine("Settings Sensei bug report");
        sb.AppendLine($"Version: {Version}");
        sb.AppendLine($"Windows: {WindowsVersion}");
        sb.AppendLine($"Page: {Page}");
        sb.AppendLine($"Error code: {(string.IsNullOrWhiteSpace(ErrorCode) ? "none" : ErrorCode.Trim().ToUpperInvariant())}");
        if (Hardware is { Count: > 0 })
        {
            sb.AppendLine("Hardware:");
            foreach (var line in Hardware) sb.AppendLine($"  {line}");
        }
        sb.AppendLine();
        sb.AppendLine("What happened:");
        sb.AppendLine(description.Length == 0 ? "(no description)" : description);
        return sb.ToString();
    }
}
