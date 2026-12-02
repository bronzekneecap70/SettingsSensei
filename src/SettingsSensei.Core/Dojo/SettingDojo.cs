using System.Text.Json;
using System.Text.Json.Serialization;

namespace SettingsSensei.Core.Dojo;

/// <summary>One lesson of the Setting Dojo: what a graphics setting does, in plain words.</summary>
public sealed record DojoEntry
{
    [JsonPropertyName("row")] public string Row { get; init; } = "";
    [JsonPropertyName("aliases")] public IReadOnlyList<string> Aliases { get; init; } = Array.Empty<string>();
    [JsonPropertyName("what")] public string What { get; init; } = "";
    [JsonPropertyName("low")] public string Low { get; init; } = "";
    [JsonPropertyName("high")] public string High { get; init; } = "";
    [JsonPropertyName("cost")] public string Cost { get; init; } = "";
    [JsonPropertyName("tip")] public string Tip { get; init; } = "";
    [JsonPropertyName("scene")] public string Scene { get; init; } = "";
}

/// <summary>
/// The Setting Dojo lessons. Updatable data, read only. The file is data/games/templates/setting-dojo.json because
/// Sensei 1.5 and older accept new data files only in the games, hardware and anticheat folders.
/// </summary>
public sealed class SettingDojo
{
    private readonly Dictionary<string, DojoEntry> _byName = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<DojoEntry> Entries { get; }

    public SettingDojo(IEnumerable<DojoEntry> entries)
    {
        Entries = entries.ToList();
        foreach (var e in Entries)
        {
            _byName.TryAdd(e.Row, e);
            foreach (var a in e.Aliases) _byName.TryAdd(a, e);
        }
    }

    public static SettingDojo FromJson(string json)
    {
        var file = JsonSerializer.Deserialize<DojoFile>(json) ?? new DojoFile();
        return new SettingDojo(file.Entries);
    }

    /// <summary>The lesson for a game plan line (its setting name), or null when Sensei has none.</summary>
    public DojoEntry? Find(string setting)
    {
        if (string.IsNullOrWhiteSpace(setting)) return null;
        if (_byName.TryGetValue(setting.Trim(), out var e)) return e;
        // "Shadows (sun)" or "Textures: world" still find the main lesson.
        var head = setting.Split('(', ':')[0].Trim();
        return _byName.TryGetValue(head, out e) ? e : null;
    }

    private sealed class DojoFile
    {
        [JsonPropertyName("entries")] public List<DojoEntry> Entries { get; init; } = new();
    }
}
