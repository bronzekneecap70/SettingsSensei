using System.Globalization;
using System.Text.RegularExpressions;

namespace SettingsSensei.Core.Games;

/// <summary>
/// The Windows minimum and recommended requirements from a PCGamingWiki page ({{System requirements}} template).
/// Graphics cards are listed as alternatives (for example one NVIDIA and one AMD card of the same class).
/// </summary>
public sealed record SystemRequirements(
    IReadOnlyList<string> MinGpus, IReadOnlyList<string> RecGpus, double? MinRamGb, double? RecRamGb)
{
    public bool IsEmpty => MinGpus.Count == 0 && RecGpus.Count == 0 && MinRamGb is null && RecRamGb is null;

    private static readonly Regex Block = new(@"\{\{\s*System requirements\s*(?<body>(?:[^{}]|\{\{[^{}]*\}\})*)\}\}",
        RegexOptions.IgnoreCase | RegexOptions.Singleline);
    private static readonly Regex Param = new(@"\|\s*(?<key>[^=|]+?)\s*=\s*(?<value>[^|]*)", RegexOptions.Singleline);
    private static readonly Regex Gb = new(@"(?<n>\d+(?:\.\d+)?)\s*(?<unit>GB|MB)", RegexOptions.IgnoreCase);

    /// <summary>The Windows requirements of the page, or null when the page has none.</summary>
    public static SystemRequirements? Parse(string wikitext)
    {
        foreach (Match block in Block.Matches(wikitext))
        {
            var body = Regex.Replace(block.Groups["body"].Value, @"\{\{(?:[^{}|]*\|)*(?<last>[^{}|]*)\}\}", "${last}");
            body = Regex.Replace(body, @"\[\[(?:[^|\]]*\|)?(?<text>[^\]]*)\]\]", "${text}");
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Param.Matches(body))
                values[m.Groups["key"].Value.Trim()] = Clean(m.Groups["value"].Value);
            if (values.TryGetValue("OSfamily", out var os) && !os.Contains("Windows", StringComparison.OrdinalIgnoreCase))
                continue;

            var result = new SystemRequirements(Gpus(values, "minGPU"), Gpus(values, "recGPU"),
                Ram(values, "minRAM"), Ram(values, "recRAM"));
            return result.IsEmpty ? null : result;
        }
        return null;
    }

    private static List<string> Gpus(Dictionary<string, string> values, string key) =>
        new[] { key, key + "2", key + "3" }
            .Select(k => values.TryGetValue(k, out var v) ? v : "")
            .Where(v => v.Length > 0)
            .ToList();

    private static double? Ram(Dictionary<string, string> values, string key)
    {
        if (!values.TryGetValue(key, out var v) || Gb.Match(v) is not { Success: true } m) return null;
        var n = double.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture);
        return m.Groups["unit"].Value.Equals("MB", StringComparison.OrdinalIgnoreCase) ? n / 1024 : n;
    }

    private static string Clean(string text) =>
        Regex.Replace(Regex.Replace(text, @"<[^>]+>|'''?", " "), @"\s+", " ").Trim();
}
