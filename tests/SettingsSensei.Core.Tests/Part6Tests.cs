using SettingsSensei.Core.GameData;
using SettingsSensei.Core.Support;

namespace SettingsSensei.Core.Tests;

/// <summary>Part 6: the data manifest, safe data paths and safe settings paths.</summary>
public static class Part6Tests
{
    public static void ManifestMatchesEveryDataFile()
    {
        var manifest = DataManifest.FromJson(File.ReadAllText(Assert.DataPath("manifest.json")));
        var root = Path.GetDirectoryName(Assert.DataPath("manifest.json"))!;
        var files = Directory.GetFiles(root, "*.json", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Where(f => f != "manifest.json")
            .ToList();
        Assert.Equal(files.Count, manifest.Files.Count, "every data file is in the manifest (run tools/make_manifest.py)");
        foreach (var f in files)
            Assert.True(manifest.Matches(f, File.ReadAllText(Path.Combine(root, f))), f + " hash (run tools/make_manifest.py)");
    }

    public static void ManifestRejectsUnsafePaths()
    {
        foreach (var bad in new[] { "../secret.json", "games/settings/../../x.json", "C:/x.json", "games/settings/X.json", "games/settings/x.exe" })
        {
            var json = "{\"version\":2,\"files\":{\"" + bad + "\":\"" + new string('a', 64) + "\"}}";
            var threw = false;
            try { DataManifest.FromJson(json); } catch (InvalidDataException) { threw = true; }
            Assert.True(threw, "rejects " + bad);
        }
        var good = DataManifest.FromJson("{\"version\":2,\"files\":{\"games/settings/cs2.json\":\"" + new string('b', 64) + "\"}}");
        Assert.Equal(2, good.Version);
    }

    public static void ChangedFilesAreFound()
    {
        var a = new DataManifest(1, new Dictionary<string, string> { ["games/index.json"] = "1", ["hardware/gpus.json"] = "2" });
        var b = new DataManifest(2, new Dictionary<string, string> { ["games/index.json"] = "1", ["hardware/gpus.json"] = "3", ["games/settings/new.json"] = "4" });
        var changed = a.ChangedIn(b);
        Assert.True(changed.Count == 2 && changed.Contains("hardware/gpus.json") && changed.Contains("games/settings/new.json"), "changed list");
        Assert.Equal(DataManifest.Hash("a\nb"), DataManifest.Hash("a\r\nb"), "line ends do not change the hash");
    }

    public static void SettingsPathsMustStayInTheGameFolder()
    {
        foreach (var bad in new[] { "../../Windows/win.ini", "C:/x.ini", "/etc/x", "a//b.ini", "a/*.ini", "a\\b.ini" })
        {
            var threw = false;
            try { new ConfigFileData { Location = "documents", Path = bad }.Validate(); } catch (InvalidDataException) { threw = true; }
            Assert.True(threw, "rejects " + bad);
        }
        var unknown = false;
        try { new ConfigFileData { Location = "system32", Path = "a.ini" }.Validate(); } catch (InvalidDataException) { unknown = true; }
        Assert.True(unknown, "rejects an unknown location");
        new ConfigFileData { Location = "localappdata", Path = "Game/Saved/Config/Windows/GameUserSettings.ini|Game/b.ini" }.Validate();
    }
}
