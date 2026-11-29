using SettingsSensei.Core.Support;

namespace SettingsSensei.Core.Tests;

public static class UpdateCheckTests
{
    public static void ComparesVersions()
    {
        Assert.True(Versions.IsNewer("1.1.0", "1.0.0"), "minor");
        Assert.True(Versions.IsNewer("1.1.0", "1.1.0-beta"), "release after beta");
        Assert.True(Versions.IsNewer("1.0.10", "1.0.9"), "numbers, not text");
        Assert.True(!Versions.IsNewer("1.0.0", "1.0.0"), "same");
        Assert.True(!Versions.IsNewer("garbage", "1.0.0"), "unknown text is never newer");
        Assert.True(Versions.IsNewer("v2.0", "1.9.9"), "v prefix and two parts");
    }

    public static void ReadsTheRelayAnswer()
    {
        var json = """
            {"version":"1.2.0","sha256":"ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef0123456789","size":72000000,
             "changelog":{"versions":[{"version":"1.2.0","date":"2027-01-01","changes":["Fixed: the shadow quality line in CS2 was not read."]},
                                      {"version":"1.1.0","changes":["Can I run it? tab."]}]}}
            """;
        var release = ProgramRelease.FromJson(json);
        Assert.Equal("1.2.0", release.Version);
        Assert.Equal("abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789", release.Sha256 ?? "");
        Assert.Equal(2, release.Changelog.Count);
        Assert.True(ProgramRelease.FromJson("""{"version":"1.2.0","sha256":"not-a-hash"}""").Sha256 is null, "bad hash ignored");
        var bad = false;
        try { ProgramRelease.FromJson("""{"sha256":null}"""); } catch (InvalidDataException) { bad = true; }
        Assert.True(bad, "no version is an error");
    }

    public static void FindsPossiblyRelatedChanges()
    {
        var entries = new[]
        {
            new ChangeEntry("1.2.0", "", new[] { "Fixed: the shadow quality line in CS2 was not read.", "New game: Deep Rock Galactic." }),
            new ChangeEntry("1.1.0", "", new[] { "Shadows are now explained." }),
        };
        var found = Changelog.PossiblyRelated(entries, "1.1.0", "CS2 shadow quality shows Not read");
        Assert.Equal(1, found.Count);
        Assert.Equal("1.2.0", found[0].Version);
        Assert.Equal(0, Changelog.PossiblyRelated(entries, "1.2.0", "CS2 shadow quality").Count);
        Assert.Equal(0, Changelog.PossiblyRelated(entries, "1.0.0", "the game and the button").Count);
    }

    public static void ChangelogFileIsValid()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "changelog.json");
        var entries = Changelog.FromJson(File.ReadAllText(path));
        Assert.True(entries.Count >= 2, "versions");
        Assert.True(entries.All(e => e.Changes.Count > 0), "every version has changes");
        for (var i = 1; i < entries.Count; i++)
            Assert.True(Versions.IsNewer(entries[i - 1].Version, entries[i].Version), "newest first");
    }
}
