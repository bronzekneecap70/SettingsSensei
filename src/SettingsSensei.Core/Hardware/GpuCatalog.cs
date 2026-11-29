using System.Text.Json;
using System.Text.Json.Serialization;

namespace SettingsSensei.Core.Hardware;

public enum GpuVendor { Nvidia, Amd, Intel, Other }

/// <summary>One graphics card model in the catalog.</summary>
public sealed record GpuModel
{
    public required string Name { get; init; }
    public required GpuVendor Vendor { get; init; }
    public required double VramGb { get; init; }

    /// <summary>Approximate 1440p raster performance. RTX 4090 = 100.</summary>
    public required double Perf { get; init; }

    public bool Integrated { get; init; }

    /// <summary>Upscaling / frame generation features, for example "dlss", "dlss-fg", "fsr4".</summary>
    public IReadOnlyList<string> Features { get; init; } = Array.Empty<string>();

    public bool Has(string feature) => Features.Contains(feature, StringComparer.OrdinalIgnoreCase);

    public override string ToString() => Name;
}

/// <summary>The list of known graphics cards, and name matching.</summary>
public sealed class GpuCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    // Words that brand names add but that do not identify the model.
    private static readonly HashSet<string> NoiseWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "nvidia", "geforce", "amd", "radeon", "intel", "(r)", "(tm)", "graphics", "laptop", "gpu",
        "series", "edition", "oc",
    };

    public IReadOnlyList<GpuModel> Models { get; }

    public GpuCatalog(IEnumerable<GpuModel> models) => Models = models.ToList();

    public static GpuCatalog FromJson(string json)
    {
        var models = JsonSerializer.Deserialize<List<GpuModel>>(json, JsonOptions)
                     ?? throw new InvalidDataException("GPU catalog is empty.");
        return new GpuCatalog(models);
    }

    /// <summary>Finds the catalog model for a Windows adapter name, or null.</summary>
    /// <remarks>
    /// All words of the catalog name must be in the adapter name. The match with the most words wins,
    /// so "RTX 4080 Super" wins over "RTX 4080". VRAM breaks ties ("RTX 3060 8 GB" vs "12 GB").
    /// </remarks>
    public GpuModel? Match(string adapterName, double? vramGb = null)
    {
        var nameTokens = Tokens(adapterName);
        if (nameTokens.Count == 0) return null;

        return Models
            .Select(m => (Model: m, Tokens: Tokens(m.Name)))
            .Where(x => x.Tokens.Count > 0 && x.Tokens.All(nameTokens.Contains))
            .OrderByDescending(x => x.Tokens.Count)
            .ThenBy(x => vramGb is null ? 0 : Math.Abs(x.Model.VramGb - vramGb.Value))
            .Select(x => x.Model)
            .FirstOrDefault();
    }

    public static HashSet<string> Tokens(string name)
    {
        var cleaned = name.ToLowerInvariant()
            .Replace("(r)", " ").Replace("(tm)", " ").Replace("™", " ").Replace("®", " ");
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in cleaned.Split(new[] { ' ', '-', '_', '/' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var t = raw.Trim();
            if (t.Length == 0 || NoiseWords.Contains(t)) continue;
            // "16gb" -> ignore memory size words; VRAM is matched separately.
            if (t.EndsWith("gb") && double.TryParse(t[..^2], out _)) continue;
            tokens.Add(t);
        }
        return tokens;
    }
}
