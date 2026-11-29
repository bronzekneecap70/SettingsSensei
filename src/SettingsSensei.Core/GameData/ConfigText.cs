using System.Text;
using System.Text.RegularExpressions;

namespace SettingsSensei.Core.GameData;

/// <summary>
/// Reads and changes the text settings files of games. A change touches only the given keys;
/// every other line (comments, order, unknown keys) stays as it was.
/// </summary>
public static class ConfigText
{
    // "key"  "value"   (Valve KeyValues, for example cs2_video.txt)
    private static readonly Regex KeyValuesLine = new(@"^(?<pre>\s*"")(?<key>[^""]+)(?<mid>""\s+"")(?<value>[^""]*)(?<post>"".*)$", RegexOptions.Compiled);

    // key=value   (INI)
    private static readonly Regex IniLine = new(@"^(?<pre>\s*)(?<key>[^=;#\[\s][^=]*?)(?<mid>\s*=\s*)(?<value>.*?)(?<post>\s*)$", RegexOptions.Compiled);

    // key:value   (Minecraft options.txt)
    private static readonly Regex ColonLine = new(@"^(?<pre>)(?<key>[^:]+)(?<mid>:)(?<value>.*?)(?<post>\s*)$", RegexOptions.Compiled);

    private static readonly Regex Section = new(@"^\s*\[(?<name>[^\]]+)\]\s*$", RegexOptions.Compiled);

    /// <summary>All key/value pairs of the file. For INI files only the given section (or all sections when null).</summary>
    public static Dictionary<string, string> Read(string text, ConfigFormat format, string? section = null)
    {
        switch (format)
        {
            case ConfigFormat.WtfSet: return ReadWtf(text);
            case ConfigFormat.XmlNamed: return ReadXmlNamed(text);
            case ConfigFormat.Json: return ReadJson(text);
            case ConfigFormat.CodCst: return ReadCod(text);
        }
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? current = null;
        foreach (var line in SplitLines(text))
        {
            if (format == ConfigFormat.Ini && Section.Match(line) is { Success: true } s) { current = s.Groups["name"].Value; continue; }
            if (format == ConfigFormat.Ini && section is not null && !string.Equals(current, section, StringComparison.OrdinalIgnoreCase)) continue;
            var m = Pattern(format).Match(line);
            if (!m.Success) continue;
            var key = m.Groups["key"].Value.Trim();
            values[key] = m.Groups["value"].Value;
            // INI: the same key can be in two sections, so it is also readable as "[Section]key".
            if (format == ConfigFormat.Ini && current is not null) values[$"[{current}]{key}"] = m.Groups["value"].Value;
        }
        return values;
    }

    // SET name "value"   (World of Warcraft Config.wtf)
    private static readonly Regex WtfLine = new(@"^\s*SET\s+(?<key>\S+)\s+""(?<value>[^""]*)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static Dictionary<string, string> ReadWtf(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in SplitLines(text))
            if (WtfLine.Match(line) is { Success: true } m) values[m.Groups["key"].Value] = m.Groups["value"].Value;
        return values;
    }

    /// <summary>XML elements with a name attribute, for example &lt;int name="FramerateCap"&gt;240&lt;/int&gt; (Roblox).</summary>
    private static Dictionary<string, string> ReadXmlNamed(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        System.Xml.Linq.XDocument doc;
        try { doc = System.Xml.Linq.XDocument.Parse(text); }
        catch (System.Xml.XmlException) { return values; }
        foreach (var e in doc.Descendants())
            if (e.Attribute("name")?.Value is { Length: > 0 } name && !e.HasElements)
                values.TryAdd(name, e.Value.Trim());
        return values;
    }

    /// <summary>The top-level values of a JSON object (for example a registry value that holds JSON).</summary>
    private static Dictionary<string, string> ReadJson(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(text.Trim('\0', ' ', '\r', '\n'));
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object) return values;
            foreach (var p in doc.RootElement.EnumerateObject())
                if (p.Value.ValueKind is not (System.Text.Json.JsonValueKind.Object or System.Text.Json.JsonValueKind.Array))
                    values[p.Name] = p.Value.ValueKind == System.Text.Json.JsonValueKind.String ? p.Value.GetString() ?? "" : p.Value.GetRawText();
        }
        catch (System.Text.Json.JsonException) { }
        return values;
    }

    /// <summary>Splits an INI change key "[Section]key" into its section and key. A plain key has no section.</summary>
    public static (string? Section, string Key) SplitKey(string key)
    {
        if (key.StartsWith('[') && key.IndexOf(']') is var end and > 1)
            return (key[1..end], key[(end + 1)..]);
        return (null, key);
    }

    /// <summary>
    /// Returns the text with the given keys set. Keys that are not in the file are added
    /// (KeyValues: before the last closing brace; INI: at the end of the section; others: at the end).
    /// </summary>
    public static string Write(string text, ConfigFormat format, IReadOnlyDictionary<string, string> changes, string? section = null)
    {
        if (format is ConfigFormat.WtfSet or ConfigFormat.XmlNamed or ConfigFormat.Json or ConfigFormat.CodCst)
            throw new NotSupportedException("Sensei only reads this file format. It never writes it.");
        if (format == ConfigFormat.Ini) return WriteIni(text, changes, section);
        var newline = text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = SplitLines(text).ToList();
        var left = new Dictionary<string, string>(changes, StringComparer.OrdinalIgnoreCase);
        string? current = null;
        var sectionEnd = -1;

        for (var i = 0; i < lines.Count; i++)
        {
            if (format == ConfigFormat.Ini && Section.Match(lines[i]) is { Success: true } s)
            {
                current = s.Groups["name"].Value;
                continue;
            }
            var inSection = format != ConfigFormat.Ini || section is null || string.Equals(current, section, StringComparison.OrdinalIgnoreCase);
            if (!inSection) continue;
            if (format == ConfigFormat.Ini && lines[i].Trim().Length > 0) sectionEnd = i;

            var m = Pattern(format).Match(lines[i]);
            if (!m.Success) continue;
            var key = m.Groups["key"].Value.Trim();
            if (!left.Remove(key, out var value)) continue;
            lines[i] = m.Groups["pre"].Value + m.Groups["key"].Value + m.Groups["mid"].Value + value + m.Groups["post"].Value;
        }

        if (left.Count > 0)
        {
            var added = left.Select(kv => format switch
            {
                ConfigFormat.KeyValues => $"\t\"{kv.Key}\"\t\t\"{kv.Value}\"",
                ConfigFormat.Ini => $"{kv.Key}={kv.Value}",
                _ => $"{kv.Key}:{kv.Value}",
            }).ToList();

            if (format == ConfigFormat.KeyValues)
            {
                var close = lines.FindLastIndex(l => l.Trim() == "}");
                lines.InsertRange(close >= 0 ? close : lines.Count, added);
            }
            else if (format == ConfigFormat.Ini && section is not null)
            {
                if (sectionEnd >= 0) lines.InsertRange(sectionEnd + 1, added);
                else
                {
                    if (lines.Count > 0 && lines[^1].Length > 0) lines.Add("");
                    lines.Add($"[{section}]");
                    lines.AddRange(added);
                }
            }
            else
            {
                var insertAt = lines.Count;
                while (insertAt > 0 && lines[insertAt - 1].Length == 0) insertAt--;
                lines.InsertRange(insertAt, added);
            }
        }

        var result = new StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            result.Append(lines[i]);
            if (i < lines.Count - 1) result.Append(newline);
        }
        if (text.EndsWith('\n')) result.Append(newline);
        return result.ToString();
    }

    /// <summary>
    /// INI write. A key "[Section]key" changes the key in that section only; a plain key changes it in
    /// <paramref name="defaultSection"/> (or in any section when that is null). Missing keys are added at the
    /// end of their section, or in a new section at the end of the file.
    /// </summary>
    private static string WriteIni(string text, IReadOnlyDictionary<string, string> changes, string? defaultSection)
    {
        var newline = text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = SplitLines(text).ToList();
        var left = changes.Select(kv =>
        {
            var (sec, key) = SplitKey(kv.Key);
            return (Section: sec ?? defaultSection, Key: key, kv.Value);
        }).ToList();

        string? current = null;
        var lastLine = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < lines.Count; i++)
        {
            if (Section.Match(lines[i]) is { Success: true } s)
            {
                current = s.Groups["name"].Value;
                lastLine[current] = i;
                continue;
            }
            if (current is not null && lines[i].Trim().Length > 0) lastLine[current] = i;

            var m = IniLine.Match(lines[i]);
            if (!m.Success) continue;
            var key = m.Groups["key"].Value.Trim();
            var at = left.FindIndex(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase)
                                         && (c.Section is null || string.Equals(c.Section, current, StringComparison.OrdinalIgnoreCase)));
            if (at < 0) continue;
            lines[i] = m.Groups["pre"].Value + m.Groups["key"].Value + m.Groups["mid"].Value + left[at].Value + m.Groups["post"].Value;
            left.RemoveAt(at);
        }

        // Keys that are not in the file: insert from the bottom up, so the line numbers stay correct.
        var inserts = left
            .GroupBy(c => c.Section ?? "", StringComparer.OrdinalIgnoreCase)
            .Select(g => (Section: g.Key, Lines: g.Select(c => $"{c.Key}={c.Value}").ToList(),
                          At: g.Key.Length > 0 && lastLine.TryGetValue(g.Key, out var last) ? last + 1 : -1))
            .ToList();
        foreach (var ins in inserts.Where(x => x.At >= 0).OrderByDescending(x => x.At))
            lines.InsertRange(ins.At, ins.Lines);
        foreach (var ins in inserts.Where(x => x.At < 0))
        {
            var end = lines.Count;
            while (end > 0 && lines[end - 1].Length == 0) end--;
            var block = new List<string>();
            if (ins.Section.Length > 0)
            {
                if (end > 0) block.Add("");
                block.Add($"[{ins.Section}]");
            }
            block.AddRange(ins.Lines);
            lines.InsertRange(end, block);
        }

        var result = new StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            result.Append(lines[i]);
            if (i < lines.Count - 1) result.Append(newline);
        }
        if (text.EndsWith('\n')) result.Append(newline);
        return result.ToString();
    }

    // Call of Duty: "TextureQuality@0;61129;7712 = 1 // 0 to 3" or "TextureQuality:0.0 = "1" // 0 to 3"
    private static readonly Regex CodLine = new(@"^\s*(?<key>[A-Za-z][A-Za-z0-9_]*)(?:@\d+(?:;[^=]*)?|:[0-9.]+)\s*=\s*(?<value>""[^""]*""|[^/\s][^/]*?)\s*(?://.*)?$",
        RegexOptions.Compiled);

    /// <summary>Call of Duty settings lines (read only). Comment lines (//) are skipped.</summary>
    public static Dictionary<string, string> ReadCod(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in SplitLines(text))
            if (CodLine.Match(line) is { Success: true } m)
                values[m.Groups["key"].Value] = m.Groups["value"].Value.Trim().Trim('"');
        return values;
    }

    private static Regex Pattern(ConfigFormat format) => format switch
    {
        ConfigFormat.KeyValues => KeyValuesLine,
        ConfigFormat.Ini => IniLine,
        _ => ColonLine,
    };

    private static IEnumerable<string> SplitLines(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        // A final newline gives one empty element at the end: drop it (Write adds it back).
        return text.EndsWith('\n') ? lines.Take(lines.Length - 1) : lines;
    }
}
