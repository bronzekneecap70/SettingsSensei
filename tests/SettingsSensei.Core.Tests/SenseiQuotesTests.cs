namespace SettingsSensei.Core.Tests;

public static class SenseiQuotesTests
{
    public static void EveryPhraseBeforeRepeat()
    {
        var quotes = new SenseiQuotes(new Random(1));
        var first = Enumerable.Range(0, SenseiQuotes.All.Count).Select(_ => quotes.Next()).ToList();
        Assert.Equal(SenseiQuotes.All.Count, first.Distinct().Count(), "distinct phrases in one round");
    }

    public static void NeverSameTwiceInARow()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var quotes = new SenseiQuotes(new Random(seed));
            var prev = quotes.Next();
            for (var i = 0; i < 40; i++)
            {
                var next = quotes.Next();
                Assert.True(next != prev, $"repeat with seed {seed}: {next}");
                prev = next;
            }
        }
    }
}
