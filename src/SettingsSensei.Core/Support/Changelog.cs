using System.Text.Json;
using System.Text.RegularExpressions;

namespace SettingsSensei.Core.Support;

using ChangelogSearch = SettingsSensei.Core.Support.Changelog;

/// <summary>One version in the change log.</summary>
public sealed record ChangeEntry(string Version, string Date, IReadOnlyList<string> Changes);

/// <summary>What the relay says about the newest program version.</summary>
public sealed record ProgramRelease(string Version, string? Sha256, long? Size, IReadOnlyList<ChangeEntry> Changelog)
{
    private sealed class Dto
    {
        public string? Version { get; set; }
        public string? Sha256 { get; set; }
        public long? Size { get; set; }
        public ChangelogDto? Changelog { get; set; }
    }

    private sealed class ChangelogDto { public List<EntryDto>? Versions { get; set; } }

    private sealed class EntryDto
    {
        public string? Version { get; set; }
        public string? Date { get; set; }
        public List<string>? Changes { get; set; }
    }

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };
    private static readonly Regex Hex = new("^[0-9a-f]{64}$");

    /// <summary>Reads the relay's /version answer. Throws <see cref="InvalidDataException"/> when it is not valid.</summary>
    public static ProgramRelease FromJson(string json)
    {
        Dto dto;
        try { dto = JsonSerializer.Deserialize<Dto>(json, Options) ?? throw new InvalidDataException("Empty answer."); }
        catch (JsonException ex) { throw new InvalidDataException("The version answer is not valid.", ex); }
        if (dto.Version is not { } version || !Versions.TryParse(version, out _))
            throw new InvalidDataException("The version answer has no valid version.");
        var sha = dto.Sha256?.Trim().ToLowerInvariant();
        return new ProgramRelease(version, sha is not null && Hex.IsMatch(sha) ? sha : null, dto.Size,
            ChangelogSearch.Entries(dto.Changelog?.Versions?.Select(e => (e.Version, e.Date, e.Changes))));
    }
}

/// <summary>The change log (changelog.json in the repository) and a simple search in it.</summary>
public static class Changelog
{
    private sealed class FileDto { public List<EntryDto>? Versions { get; set; } }

    private sealed class EntryDto
    {
        public string? Version { get; set; }
        public string? Date { get; set; }
        public List<string>? Changes { get; set; }
    }

    public static IReadOnlyList<ChangeEntry> FromJson(string json)
    {
        var dto = JsonSerializer.Deserialize<FileDto>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        return Entries(dto?.Versions?.Select(e => (e.Version, e.Date, e.Changes)));
    }

    internal static IReadOnlyList<ChangeEntry> Entries(IEnumerable<(string? Version, string? Date, List<string>? Changes)>? items) =>
        items?.Where(e => e.Version is { } v && Versions.TryParse(v, out _))
            .Select(e => new ChangeEntry(e.Version!, e.Date ?? "", (IReadOnlyList<string>?)e.Changes ?? Array.Empty<string>()))
            .ToList() ?? new List<ChangeEntry>();

    // Words that say nothing about the topic of a request.
    private static readonly HashSet<string> Stop = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "and", "for", "with", "that", "this", "from", "have", "when", "what", "will", "your", "game", "games",
        "sensei", "please", "would", "could", "should", "there", "they", "them", "then", "than", "into", "about",
        "make", "made", "does", "doesn", "dont", "didn", "just", "like", "also", "some", "more", "less", "very",
        "button", "click", "clicked", "page", "screen", "program", "settings", "setting", "after", "before",
        "happened", "what", "added", "fixed", "work", "works", "working", "need", "want", "version", "report",
    };

    /// <summary>The meaningful words of a text (4 or more letters, no common words).</summary>
    public static HashSet<string> Words(string text) =>
        Regex.Matches(text.ToLowerInvariant(), "[a-z0-9]{4,}")
            .Select(m => m.Value.EndsWith('s') && m.Value.Length > 4 ? m.Value[..^1] : m.Value)
            .Where(w => !Stop.Contains(w))
            .ToHashSet();

    /// <summary>
    /// Changes in versions newer than <paramref name="current"/> that share words with the user's text.
    /// A simple word match: it can miss a change or find a wrong one, so Sensei calls them "possibly related".
    /// </summary>
    public static IReadOnlyList<(string Version, string Change)> PossiblyRelated(
        IEnumerable<ChangeEntry> entries, string current, string text, int max = 5)
    {
        var words = Words(text);
        if (words.Count == 0) return Array.Empty<(string, string)>();
        return entries
            .Where(e => Versions.Compare(e.Version, current) > 0)
            .SelectMany(e => e.Changes.Select(c => (Version: e.Version, Change: c, Score: Words(c).Count(words.Contains))))
            .Where(x => x.Score >= 1)
            .OrderByDescending(x => x.Score)
            .Take(max)
            .Select(x => (x.Version, x.Change))
            .ToList();
    }
}

/// <summary>Program version numbers like "1.1.0" or "1.1.0-beta" (a test build is older than the release).</summary>
public static class Versions
{
    private static readonly Regex Pattern = new(@"^v?(?<maj>\d+)\.(?<min>\d+)(?:\.(?<pat>\d+))?(?:-(?<pre>[0-9A-Za-z.-]+))?$");

    public static bool TryParse(string text, out (int Major, int Minor, int Patch, string? Pre) version)
    {
        version = default;
        var m = Pattern.Match(text.Trim());
        if (!m.Success) return false;
        version = (int.Parse(m.Groups["maj"].Value), int.Parse(m.Groups["min"].Value),
            m.Groups["pat"].Success ? int.Parse(m.Groups["pat"].Value) : 0,
            m.Groups["pre"].Success ? m.Groups["pre"].Value : null);
        return true;
    }

    /// <summary>Negative when a is older than b, 0 when equal, positive when newer. Unknown text counts as oldest.</summary>
    public static int Compare(string a, string b)
    {
        var okA = TryParse(a, out var x);
        var okB = TryParse(b, out var y);
        if (!okA || !okB) return okA.CompareTo(okB);
        var c = x.Major.CompareTo(y.Major);
        if (c == 0) c = x.Minor.CompareTo(y.Minor);
        if (c == 0) c = x.Patch.CompareTo(y.Patch);
        if (c != 0) return c;
        if (x.Pre is null && y.Pre is null) return 0;
        if (x.Pre is null) return 1;   // 1.1.0 is newer than 1.1.0-beta
        if (y.Pre is null) return -1;
        return string.CompareOrdinal(x.Pre, y.Pre);
    }

    public static bool IsNewer(string candidate, string current) => Compare(candidate, current) > 0;
}
