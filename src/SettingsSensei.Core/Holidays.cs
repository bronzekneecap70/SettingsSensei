namespace SettingsSensei.Core;

public enum Holiday { None, Halloween, Christmas, NewYear, Valentine, StPatrick, Easter, July4, Thanksgiving }

/// <summary>
/// Holiday costumes. Uses only the PC clock (no network). A costume shows from 7 days before the holiday
/// to 1 day after it, then Sensei goes back to normal. When two windows touch (Christmas and New Year),
/// the holiday that is nearer wins; on a tie, the earlier holiday wins.
/// </summary>
public static class Holidays
{
    public const int DaysBefore = 7;
    public const int DaysAfter = 1;

    private static readonly Holiday[] All =
    {
        Holiday.NewYear, Holiday.Valentine, Holiday.StPatrick, Holiday.Easter,
        Holiday.July4, Holiday.Halloween, Holiday.Thanksgiving, Holiday.Christmas,
    };

    /// <summary>The holiday costume for this date, or <see cref="Holiday.None"/>.</summary>
    public static Holiday Active(DateOnly date)
    {
        var best = Holiday.None;
        var bestDistance = int.MaxValue;
        var bestDay = DateOnly.MaxValue;
        foreach (var year in new[] { date.Year - 1, date.Year, date.Year + 1 })
        foreach (var holiday in All)
        {
            var day = DayOf(holiday, year);
            var offset = date.DayNumber - day.DayNumber; // negative = before the holiday
            if (offset < -DaysBefore || offset > DaysAfter) continue;
            var distance = Math.Abs(offset);
            if (distance < bestDistance || (distance == bestDistance && day < bestDay))
            {
                best = holiday;
                bestDistance = distance;
                bestDay = day;
            }
        }
        return best;
    }

    /// <summary>The day of the holiday in a year.</summary>
    public static DateOnly DayOf(Holiday holiday, int year) => holiday switch
    {
        Holiday.NewYear => new DateOnly(year, 1, 1),
        Holiday.Valentine => new DateOnly(year, 2, 14),
        Holiday.StPatrick => new DateOnly(year, 3, 17),
        Holiday.Easter => EasterSunday(year),
        Holiday.July4 => new DateOnly(year, 7, 4),
        Holiday.Halloween => new DateOnly(year, 10, 31),
        Holiday.Thanksgiving => FourthThursdayOfNovember(year),
        Holiday.Christmas => new DateOnly(year, 12, 25),
        _ => throw new ArgumentOutOfRangeException(nameof(holiday)),
    };

    /// <summary>Western (Gregorian) Easter Sunday: the "Anonymous Gregorian" calculation.</summary>
    public static DateOnly EasterSunday(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100, d = b / 4, e = b % 4;
        int f = (b + 8) / 25, g = (b - f + 1) / 3, h = (19 * a + b - d - g + 15) % 30;
        int i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7;
        int m = (a + 11 * h + 22 * l) / 451;
        int month = (h + l - 7 * m + 114) / 31, day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(year, month, day);
    }

    /// <summary>US Thanksgiving: the 4th Thursday of November.</summary>
    public static DateOnly FourthThursdayOfNovember(int year)
    {
        var first = new DateOnly(year, 11, 1);
        var toThursday = ((int)DayOfWeek.Thursday - (int)first.DayOfWeek + 7) % 7;
        return first.AddDays(toThursday + 21);
    }

    /// <summary>Sensei's holiday phrases (third person, as always).</summary>
    public static IReadOnlyList<string> Quotes(Holiday holiday) => holiday switch
    {
        Holiday.Halloween => new[]
        {
            "Sensei vants to drink... your input lag.",
            "The scariest monster is 30 FPS.",
            "Sensei's cape is ultra. His shadows stay on low.",
        },
        Holiday.Christmas => new[]
        {
            "Sensei wishes you a high frame rate holiday.",
            "Sensei checked his list. Motion blur is on the naughty list.",
            "The best gift is a stable frame time.",
        },
        Holiday.NewYear => new[]
        {
            "Sensei's resolution: native.",
            "New year, new drivers. Same wise Sensei.",
            "Sensei counts down from 10. Your frame time should not.",
        },
        Holiday.Valentine => new[]
        {
            "Sensei loves you more than DLSS.",
            "Roses are red, V-Sync is off.",
            "Sensei's heart beats at 144 Hz.",
        },
        Holiday.StPatrick => new[]
        {
            "Sensei found a pot of frames.",
            "Luck is not a setting. Sensei checked.",
            "Green means go. Sensei means frames.",
        },
        Holiday.Easter => new[]
        {
            "Sensei hid the best settings. Go find them.",
            "Some bunny needs more frames.",
            "Sensei found an egg. It was a hidden setting.",
        },
        Holiday.July4 => new[]
        {
            "Sensei salutes 240 Hz.",
            "Freedom from stutter. Sensei approves.",
            "Fireworks belong in the sky, not in your frame time.",
        },
        Holiday.Thanksgiving => new[]
        {
            "Sensei is thankful for your GPU.",
            "Sensei gives thanks for every frame.",
            "Stuff the turkey, not the VRAM.",
        },
        _ => Array.Empty<string>(),
    };
}
