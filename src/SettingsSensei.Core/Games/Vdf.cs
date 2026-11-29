using System.Text;

namespace SettingsSensei.Core.Games;

/// <summary>
/// Minimal reader for Valve's KeyValues text format (libraryfolders.vdf, appmanifest_*.acf).
/// Keys are case-insensitive. Unknown or broken input gives an empty node, never an exception.
/// </summary>
public sealed class VdfNode
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, VdfNode> Children { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string? Get(string key) => Values.TryGetValue(key, out var v) ? v : null;
    public VdfNode? Child(string key) => Children.TryGetValue(key, out var c) ? c : null;

    public static VdfNode Parse(string text)
    {
        var tokens = Tokenize(text).GetEnumerator();
        var root = new VdfNode();
        try { ReadInto(root, tokens); }
        catch (FormatException) { /* keep what was read */ }
        return root;
    }

    private static void ReadInto(VdfNode node, IEnumerator<string> tokens)
    {
        while (tokens.MoveNext())
        {
            var key = tokens.Current;
            if (key == "}") return;
            if (key == "{") throw new FormatException("unexpected {");
            if (!tokens.MoveNext()) return;
            var value = tokens.Current;
            if (value == "{")
            {
                var child = new VdfNode();
                ReadInto(child, tokens);
                node.Children[key] = child;
            }
            else if (value == "}")
            {
                return;
            }
            else
            {
                node.Values[key] = value;
            }
        }
    }

    private static IEnumerable<string> Tokenize(string text)
    {
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n') i++;
                continue;
            }
            if (c is '{' or '}') { yield return c.ToString(); i++; continue; }
            if (c == '"')
            {
                var sb = new StringBuilder();
                i++;
                while (i < text.Length && text[i] != '"')
                {
                    if (text[i] == '\\' && i + 1 < text.Length)
                    {
                        i++;
                        sb.Append(text[i] switch { 'n' => '\n', 't' => '\t', _ => text[i] });
                    }
                    else sb.Append(text[i]);
                    i++;
                }
                i++; // closing quote
                yield return sb.ToString();
                continue;
            }
            // Unquoted token.
            var start = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] is not ('{' or '}' or '"')) i++;
            yield return text[start..i];
        }
    }
}
