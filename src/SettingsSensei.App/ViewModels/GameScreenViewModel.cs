using System.Collections.ObjectModel;
using SettingsSensei.Core.Games;

namespace SettingsSensei.App.ViewModels;

/// <summary>The "Pick a game" screen: a searchable list of the games found on this PC.</summary>
public sealed class GameScreenViewModel : ObservableObject
{
    private IReadOnlyList<InstalledGame> _all = Array.Empty<InstalledGame>();
    private string _search = "";
    private InstalledGame? _selected;

    public ObservableCollection<InstalledGame> Visible { get; } = new();

    public string Search
    {
        get => _search;
        set { if (Set(ref _search, value)) ApplyFilter(); }
    }

    public InstalledGame? Selected
    {
        get => _selected;
        set { if (Set(ref _selected, value)) Raise(nameof(CanContinue)); }
    }

    public bool CanContinue => Selected is not null;

    /// <summary>Every game found on this PC (not filtered by the search box).</summary>
    public IReadOnlyList<InstalledGame> All => _all;

    public int SupportedCount => _all.Count(g => g.IsSupported);

    public string Summary => _all.Count == 0
        ? "No games found. Check that the game is installed, then click Find games again."
        : $"{_all.Count} games found, {SupportedCount} with full support.";

    public void Load(IReadOnlyList<InstalledGame> games)
    {
        _all = games;
        if (Selected is not null && !games.Contains(Selected)) Selected = null;
        Raise(nameof(Summary));
        Raise(nameof(SupportedCount));
        ApplyFilter();
    }

    /// <summary>Draws the list again (for example when a "Settings changed" badge changes).</summary>
    public void Refresh() => ApplyFilter();

    private void ApplyFilter()
    {
        var term = _search.Trim();
        var keep = Selected; // the list control clears the selection while the list changes
        Visible.Clear();
        foreach (var g in _all)
            if (term.Length == 0
                || g.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || g.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
                Visible.Add(g);
        Selected = keep is not null && Visible.Contains(keep) ? keep : null;
    }
}
