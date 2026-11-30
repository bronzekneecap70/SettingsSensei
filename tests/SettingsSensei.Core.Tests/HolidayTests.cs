using SettingsSensei.Core;

namespace SettingsSensei.Core.Tests;

public static class HolidayTests
{
    private static Holiday At(int y, int m, int d) => Holidays.Active(new DateOnly(y, m, d));

    public static void EasterDatesAreCorrect()
    {
        Assert.Equal(new DateOnly(2025, 4, 20), Holidays.EasterSunday(2025));
        Assert.Equal(new DateOnly(2026, 4, 5), Holidays.EasterSunday(2026));
        Assert.Equal(new DateOnly(2027, 3, 28), Holidays.EasterSunday(2027));
        Assert.Equal(new DateOnly(2038, 4, 25), Holidays.EasterSunday(2038));
        Assert.Equal(new DateOnly(2285, 3, 22), Holidays.EasterSunday(2285));
    }

    public static void ThanksgivingIsFourthThursday()
    {
        Assert.Equal(new DateOnly(2026, 11, 26), Holidays.FourthThursdayOfNovember(2026));
        Assert.Equal(new DateOnly(2027, 11, 25), Holidays.FourthThursdayOfNovember(2027));
        Assert.Equal(new DateOnly(2029, 11, 22), Holidays.FourthThursdayOfNovember(2029));
    }

    public static void WindowIsWeekBeforeToDayAfter()
    {
        Assert.Equal(Holiday.None, At(2026, 10, 23), "Oct 23");
        Assert.Equal(Holiday.Halloween, At(2026, 10, 24), "Oct 24");
        Assert.Equal(Holiday.Halloween, At(2026, 11, 1), "Nov 1");
        Assert.Equal(Holiday.None, At(2026, 11, 2), "Nov 2");
        Assert.Equal(Holiday.July4, At(2026, 7, 5), "Jul 5");
        Assert.Equal(Holiday.None, At(2026, 7, 6), "Jul 6");
    }

    public static void ChristmasAndNewYearShareTheEndOfDecember()
    {
        Assert.Equal(Holiday.Christmas, At(2026, 12, 18), "Dec 18");
        Assert.Equal(Holiday.Christmas, At(2026, 12, 25), "Dec 25");
        Assert.Equal(Holiday.Christmas, At(2026, 12, 26), "Dec 26");
        Assert.Equal(Holiday.NewYear, At(2026, 12, 27), "Dec 27");
        Assert.Equal(Holiday.NewYear, At(2027, 1, 2), "Jan 2");
        Assert.Equal(Holiday.None, At(2027, 1, 3), "Jan 3");
    }

    public static void ThanksgivingAndEasterMove()
    {
        Assert.Equal(Holiday.Thanksgiving, At(2026, 11, 27), "day after Thanksgiving 2026");
        Assert.Equal(Holiday.None, At(2026, 11, 28), "two days after");
        Assert.Equal(Holiday.Easter, At(2026, 3, 29), "week before Easter 2026");
        Assert.Equal(Holiday.StPatrick, At(2027, 3, 18), "day after St. Patrick's 2027 (Easter Mar 28)");
        Assert.Equal(Holiday.Easter, At(2027, 3, 21), "Easter week 2027");
    }

    public static void EveryHolidayHasQuotes()
    {
        foreach (var h in Enum.GetValues<Holiday>().Where(h => h != Holiday.None))
            Assert.True(Holidays.Quotes(h).Count >= 3, $"{h} quotes");
    }
}
