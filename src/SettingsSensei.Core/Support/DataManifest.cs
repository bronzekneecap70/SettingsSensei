using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SettingsSensei.Core.Support;

/// <summary>
/// data/manifest.json: the data version and the SHA-256 of every data file (made by tools/make_manifest.py).
/// Sensei uses it to find newer data on the relay and to check every downloaded file before it uses it.
/// </summary>
public sealed record DataManifest(int Version, IReadOnlyDictionary<string, string> Files)
{
    /// <summary>The only data paths Sensei accepts: known folders, lower-case names, .json, no "..".</summary>
    private static readonly Regex SafePath = new(
        @"^(games/index|games/settings/[a-z0-9-]+|games/templates/[a-z0-9-]+|hardware/[a-z0-9-]+|anticheat/[a-z0-9-]+)\.json$",
        RegexOptions.Compiled);

    public static bool IsSafePath(string path) => SafePath.IsMatch(path);

    /// <summary>Reads a manifest. Throws InvalidDataException when it is not valid or names an unsafe path.</summary>
    public static DataManifest FromJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var version = root.GetProperty("version").GetInt32();
            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in root.GetProperty("files").EnumerateObject())
            {
                var hash = p.Value.GetString() ?? "";
                if (!IsSafePath(p.Name) || !Regex.IsMatch(hash, "^[0-9a-f]{64}$"))
                    throw new InvalidDataException($"Unsafe entry in the data manifest: {p.Name}");
                files[p.Name] = hash;
            }
            if (version < 1) throw new InvalidDataException("The data manifest has no version.");
            return new DataManifest(version, files);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException("The data manifest is not valid.", ex);
        }
    }

    /// <summary>SHA-256 of a data file, with "\r\n" made "\n" first (same as tools/make_manifest.py).</summary>
    public static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n")))).ToLowerInvariant();

    /// <summary>The file is in this manifest and has the same hash.</summary>
    public bool Matches(string path, string text) => Files.TryGetValue(path, out var hash) && hash == Hash(text);

    /// <summary>Files that are new or different in <paramref name="newer"/>.</summary>
    public IReadOnlyList<string> ChangedIn(DataManifest newer) =>
        newer.Files.Where(f => !Files.TryGetValue(f.Key, out var mine) || mine != f.Value).Select(f => f.Key).ToList();
}
