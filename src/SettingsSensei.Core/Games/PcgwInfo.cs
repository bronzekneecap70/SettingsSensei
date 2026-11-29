using System.Text.RegularExpressions;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.Core.Games;

/// <summary>
/// What PCGamingWiki says about a game's video features (from the {{Video}} template of its page).
/// Values are "true", "false", "hackable", "limited", "unknown" or "n/a". Sensei uses only "true" and "false".
/// </summary>
public sealed record PcgwInfo(string Title, IReadOnlyDictionary<string, string> Video)
{
    public const string Site = "https://www.pcgamingwiki.com";

    /// <summary>The Windows system requirements from the page, or null when it has none.</summary>
    public SystemRequirements? Requirements { get; init; }

    public string PageUrl => $"{Site}/wiki/{Uri.EscapeDataString(Title.Replace(' ', '_'))}";

    private string? Value(string key) => Video.TryGetValue(key, out var v) ? v.Trim().ToLowerInvariant() : null;
    private bool? Flag(string key) => Value(key) switch { "true" => true, "false" => false, _ => null };

    public bool? Upscaling => Flag("upscaling");
    public bool? RayTracing => Flag("ray tracing");
    public bool? Fps60 => Flag("60 fps");
    public bool? Fps120 => Flag("120 fps");
    public bool? Hdr => Flag("hdr");
    public string? UpscalingTech => Video.TryGetValue("upscaling tech", out var t) && t.Trim().Length > 0 ? Clean(t) : null;

    /// <summary>The highest FPS the game supports, from PCGamingWiki, or null when not known.</summary>
    public int? FpsCap => Fps60 == false ? 30 : Fps120 == false && Fps60 == true ? 60 : null;

    private static readonly Regex VideoBlock = new(@"\{\{\s*Video\s*(?<body>(?:[^{}]|\{\{[^{}]*\}\})*)\}\}", RegexOptions.IgnoreCase | RegexOptions.Singleline);
    private static readonly Regex Param = new(@"\|\s*(?<key>[^=|]+?)\s*=\s*(?<value>[^|]*)", RegexOptions.Singleline);

    /// <summary>Reads the {{Video}} template parameters from the page's wikitext.</summary>
    public static PcgwInfo Parse(string title, string wikitext)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (VideoBlock.Match(wikitext) is { Success: true } block)
        {
            // Nested templates (for example {{term|FSR}}) keep only their last part, so their "|" does not split a value.
            var body = Regex.Replace(block.Groups["body"].Value, @"\{\{(?:[^{}|]*\|)*(?<last>[^{}|]*)\}\}", "${last}");
            body = Regex.Replace(body, @"\[\[(?:[^|\]]*\|)?(?<text>[^\]]*)\]\]", "${text}");
            foreach (Match m in Param.Matches(body))
                values[m.Groups["key"].Value.Trim()] = m.Groups["value"].Value.Trim();
        }
        return new PcgwInfo(title, values) { Requirements = SystemRequirements.Parse(wikitext) };
    }

    /// <summary>A game estimate with the general FPS numbers and the features PCGamingWiki confirms.</summary>
    public GameEstimate ToEstimate(GameCategory? category) => new(FpsEstimator.GeneralBase(category), FpsEstimator.GeneralCeiling(category))
    {
        Upscaling = Upscaling != false,
        RayTracing = RayTracing != false,
        FpsCap = FpsCap,
        CapReason = FpsCap is { } cap ? $"PCGamingWiki says {Title} does not support more than about {cap} FPS." : null,
    };

    /// <summary>Plain notes for the plan.</summary>
    public IEnumerable<string> Notes()
    {
        yield return $"Tips from PCGamingWiki for {Title} (community wiki, can be wrong).";
        if (Upscaling == true) yield return $"The game has upscaling{(UpscalingTech is { } t ? $" ({t})" : "")}.";
        if (Upscaling == false) yield return "The game has no upscaling, so Sensei does not suggest it.";
        if (RayTracing == false) yield return "The game has no ray tracing.";
        if (FpsCap is { } cap) yield return $"The game does not support more than about {cap} FPS.";
        if (Hdr == true) yield return "The game has HDR.";
    }

    private static string Clean(string text) => Regex.Replace(Regex.Replace(text, @"<[^>]+>|\[\[|\]\]|'''?", ""), @"\s+", " ").Trim();
}
