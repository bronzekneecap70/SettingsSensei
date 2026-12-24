using System.IO;
using System.Text.RegularExpressions;

namespace SettingsSensei.App.Services;

/// <summary>
/// Result files of the admin-rights copies (Deep check, FPS check). The admin copy gets the file names on its
/// command line and writes into the user's temp folder, which every program of the user can change. So before it
/// writes, it checks that the name is one that Sensei made (temp folder, own prefix, random part) and that no folder
/// on the way is a link to another place; it makes only NEW files and never writes into a file that is already there.
/// </summary>
public static partial class HelperFiles
{
    /// <summary>A new name in the temp folder: <c>&lt;prefix&gt;&lt;32 hex&gt;.&lt;extension&gt;</c>.</summary>
    public static string NewPath(string prefix, string id, string extension) =>
        Path.Combine(Path.GetTempPath(), $"{prefix}{id}.{extension}");

    /// <summary>True when <paramref name="path"/> is a name that <see cref="NewPath"/> can make for this prefix.</summary>
    public static bool IsOwnPath(string path, string prefix, params string[] extensions)
    {
        try
        {
            var full = Path.GetFullPath(path);
            var folder = Path.GetDirectoryName(full);
            var temp = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
            if (!string.Equals(folder, temp, StringComparison.OrdinalIgnoreCase)) return false;
            var name = Path.GetFileName(full);
            if (!name.StartsWith(prefix, StringComparison.Ordinal)) return false;
            var rest = name[prefix.Length..];
            return extensions.Any(ext => rest.Length == 32 + 1 + ext.Length
                                         && rest.EndsWith("." + ext, StringComparison.Ordinal)
                                         && Hex32().IsMatch(rest[..32]))
                   && !HasLinkOnTheWay(temp);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException or System.Security.SecurityException)
        {
            return false;
        }
    }

    /// <summary>Writes a NEW file. Fails when something is already at that name (also a link).</summary>
    public static void WriteNew(string path, string text)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new StreamWriter(stream);
        writer.Write(text);
    }

    /// <summary>True when the folder or a folder above it is a link (junction or symbolic link) to another place.</summary>
    private static bool HasLinkOnTheWay(string folder)
    {
        for (var dir = new DirectoryInfo(folder); dir is not null; dir = dir.Parent)
        {
            if (!dir.Exists) return true;
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) return true;
        }
        return false;
    }

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex Hex32();
}
