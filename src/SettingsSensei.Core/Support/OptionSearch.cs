namespace SettingsSensei.Core.Support;

/// <summary>
/// Wildcard search for pick lists: every typed word must appear somewhere in the option, in any order.
/// "1080" finds "NVIDIA GeForce GTX 1080 (8 GB)" and "GTX 1080 Ti"; "rtx 70" finds "RTX 4070" and "RTX 3070".
/// Case, spaces and dashes do not matter. Whole-word hits and options that start with the text come first.
/// </summary>
public static class OptionSearch
{
    public static IReadOnlyList<string> Filter(IEnumerable<string> options, string? text, int max = 12)
    {
        var words = Words(text);
        if (words.Count == 0) return options.Take(max).ToList();
        return options
            .Select(o => (Option: o, Key: Squash(o), Tokens: Words(o)))
            .Where(x => words.All(w => x.Key.Contains(w)))
            .Select(x => (x.Option, Score: Score(x.Tokens, x.Key, words)))
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Option.Length)
            .ThenBy(x => x.Option, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .Select(x => x.Option)
            .ToList();
    }

    private static int Score(IReadOnlyList<string> tokens, string key, IReadOnlyList<string> words)
    {
        var score = 0;
        foreach (var w in words)
        {
            if (tokens.Contains(w)) score += 3;                         // whole word: "1080"
            else if (tokens.Any(t => t.StartsWith(w))) score += 2;      // start of a word: "108"
            else score += 1;                                            // inside a word
        }
        if (key.StartsWith(words[0])) score += 1;
        return score;
    }

    /// <summary>Lower case words of letters and digits.</summary>
    public static IReadOnlyList<string> Words(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return Array.Empty<string>();
        var words = new List<string>();
        var current = new System.Text.StringBuilder();
        foreach (var c in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c)) current.Append(c);
            else if (current.Length > 0) { words.Add(current.ToString()); current.Clear(); }
        }
        if (current.Length > 0) words.Add(current.ToString());
        return words;
    }

    private static string Squash(string text) => string.Concat(Words(text));
}
