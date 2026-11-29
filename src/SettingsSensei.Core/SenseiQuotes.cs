namespace SettingsSensei.Core;

/// <summary>Master RAMen's phrases. A new one each time the user goes to a new step.</summary>
public sealed class SenseiQuotes
{
    public static readonly IReadOnlyList<string> All = new[]
    {
        "Wax on, V-Sync off.",
        "A true master never chases frames. He sets them free.",
        "Patience, young one. Even ramen takes 3 minutes to load.",
        "Shadows on Ultra? Your enemies thank you.",
        "Motion blur hides your mistakes. It also hides your enemies.",
        "The noodle is strong, but 32 GB is stronger.",
        "Do not fear the low preset. Fear the stutter.",
        "One does not simply run ray tracing on a potato.",
        "Balance in all things: frames, quality, and broth.",
        "Fake frames, real wins. But only above 60, young one.",
    };

    private readonly Random _random;
    private readonly Queue<string> _bag = new();
    private string? _last;

    public SenseiQuotes(Random? random = null) => _random = random ?? new Random();

    /// <summary>
    /// Returns the next phrase. Every phrase is used once before any repeats,
    /// and the same phrase never shows two times in a row.
    /// </summary>
    public string Next()
    {
        if (_bag.Count == 0)
        {
            var shuffled = All.OrderBy(_ => _random.Next()).ToList();
            if (shuffled.Count > 1 && shuffled[0] == _last)
                (shuffled[0], shuffled[^1]) = (shuffled[^1], shuffled[0]);
            foreach (var q in shuffled) _bag.Enqueue(q);
        }
        _last = _bag.Dequeue();
        return _last;
    }
}
