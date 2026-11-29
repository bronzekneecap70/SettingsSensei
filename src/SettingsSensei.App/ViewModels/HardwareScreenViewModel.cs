using System.Collections.ObjectModel;
using System.Globalization;
using SettingsSensei.Core.Hardware;

namespace SettingsSensei.App.ViewModels;

/// <summary>The "Your hardware" check screen.</summary>
public sealed class HardwareScreenViewModel : ObservableObject
{
    private static readonly string[] VramOptions = { "2 GB", "4 GB", "6 GB", "8 GB", "10 GB", "11 GB", "12 GB", "16 GB", "20 GB", "24 GB", "32 GB" };
    private static readonly string[] RamOptions = { "8 GB", "12 GB", "16 GB", "24 GB", "32 GB", "48 GB", "64 GB", "96 GB", "128 GB" };
    private static readonly string[] CommonResolutions =
        { "1920 x 1080", "2560 x 1080", "2560 x 1440", "3440 x 1440", "3840 x 1600", "3840 x 2160", "5120 x 1440" };
    private static readonly string[] RefreshOptions =
        { "60 Hz", "75 Hz", "100 Hz", "120 Hz", "144 Hz", "165 Hz", "170 Hz", "180 Hz", "200 Hz", "240 Hz", "280 Hz", "300 Hz", "360 Hz", "480 Hz", "500 Hz" };

    private readonly GpuCatalog _catalog;
    private readonly Dictionary<string, GpuModel> _gpuByOption;
    private readonly Action<HardwareOverrides> _save;

    private HardwareProfile _scanned = new();
    private HardwareOverrides _overrides;
    private HardwareProfile _profile = new();
    private IReadOnlyList<MonitorInfo> _monitors = Array.Empty<MonitorInfo>();
    private string _statusText = "";

    public HardwareScreenViewModel(GpuCatalog catalog, IReadOnlyList<string> cpuNames,
        HardwareOverrides savedOverrides, Action<HardwareOverrides> save)
    {
        _catalog = catalog;
        _overrides = savedOverrides;
        _save = save;

        _gpuByOption = catalog.Models
            .OrderBy(m => m.Integrated)
            .ThenBy(m => m.Vendor)
            .ThenByDescending(m => m.Perf)
            .ToDictionary(GpuOption, m => m);

        Rows = new ObservableCollection<HardwareRowViewModel>
        {
            new(HardwareField.Cpu, "Processor (CPU)", cpuNames),
            new(HardwareField.Gpu, "Graphics card (GPU)", _gpuByOption.Keys.ToList()),
            new(HardwareField.Vram, "Video memory (VRAM)", VramOptions),
            new(HardwareField.Ram, "System memory (RAM)", RamOptions),
            new(HardwareField.Resolution, "Monitor resolution", CommonResolutions),
            new(HardwareField.Refresh, "Monitor refresh rate", RefreshOptions),
        };
    }

    public ObservableCollection<HardwareRowViewModel> Rows { get; }

    public HardwareProfile Profile { get => _profile; private set { Set(ref _profile, value); Raise(nameof(CanContinue)); } }

    public bool CanContinue => Profile.IsComplete;

    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }

    public IReadOnlyList<MonitorInfo> Monitors => _monitors;

    public void LoadScan(HardwareProfile scanned, IReadOnlyList<MonitorInfo> monitors)
    {
        _scanned = scanned;
        _monitors = monitors;
        Raise(nameof(Monitors));
        Rebuild();
    }

    /// <summary>Applies the text that the user typed or selected. Returns false and shows an error if it is not valid.</summary>
    public bool TryApply(HardwareRowViewModel row)
    {
        var text = row.EditText?.Trim() ?? "";
        if (text.Length == 0) { row.Error = "Type or select a value."; return false; }

        switch (row.Field)
        {
            case HardwareField.Cpu:
                _overrides = _overrides with { Cpu = text };
                break;

            case HardwareField.Gpu:
                if (_gpuByOption.TryGetValue(text, out var model))
                {
                    // A catalog card also tells us its video memory.
                    _overrides = _overrides with { Gpu = model.Name, VramGb = model.Integrated ? _overrides.VramGb : model.VramGb };
                }
                else
                {
                    var match = _catalog.Match(text);
                    _overrides = _overrides with
                    {
                        Gpu = text,
                        VramGb = _overrides.VramGb ?? (match is { Integrated: false } ? match.VramGb : null),
                    };
                }
                break;

            case HardwareField.Vram:
                if (!TryNumber(text, 1, 128, out var vram)) { row.Error = "Type a number of GB, for example 8."; return false; }
                _overrides = _overrides with { VramGb = vram };
                break;

            case HardwareField.Ram:
                if (!TryNumber(text, 2, 1024, out var ram)) { row.Error = "Type a number of GB, for example 16."; return false; }
                _overrides = _overrides with { RamGb = ram };
                break;

            case HardwareField.Resolution:
                if (!Resolution.TryParse(text, out var res)) { row.Error = "Type it like 2560 x 1440."; return false; }
                _overrides = _overrides with { Resolution = $"{res.Width}x{res.Height}" };
                break;

            case HardwareField.Refresh:
                if (!TryNumber(text, 30, 1000, out var hz)) { row.Error = "Type a number of Hz, for example 144."; return false; }
                _overrides = _overrides with { RefreshHz = (int)Math.Round(hz) };
                break;
        }

        row.IsEditing = false;
        _save(_overrides);
        Rebuild();
        return true;
    }

    /// <summary>Removes the user's value for this row and goes back to the scan result.</summary>
    public void ResetToScan(HardwareRowViewModel row)
    {
        _overrides = row.Field switch
        {
            HardwareField.Cpu => _overrides with { Cpu = null },
            HardwareField.Gpu => _overrides with { Gpu = null, VramGb = null },
            HardwareField.Vram => _overrides with { VramGb = null },
            HardwareField.Ram => _overrides with { RamGb = null },
            HardwareField.Resolution => _overrides with { Resolution = null },
            HardwareField.Refresh => _overrides with { RefreshHz = null },
            _ => _overrides,
        };
        row.IsEditing = false;
        _save(_overrides);
        Rebuild();
    }

    /// <summary>Uses the resolution and refresh rate of another monitor.</summary>
    public void UseMonitor(MonitorInfo monitor)
    {
        _overrides = _overrides with
        {
            Resolution = $"{monitor.Native.Width}x{monitor.Native.Height}",
            RefreshHz = monitor.RefreshHz > 0 ? monitor.RefreshHz : _overrides.RefreshHz,
        };
        _save(_overrides);
        Rebuild();
    }

    private void Rebuild()
    {
        Profile = _overrides.ApplyTo(_scanned);
        foreach (var row in Rows)
        {
            switch (row.Field)
            {
                case HardwareField.Cpu: row.Show(Profile.Cpu.Value, Profile.Cpu.Source); break;
                case HardwareField.Gpu: row.Show(Profile.Gpu.Value, Profile.Gpu.Source); break;
                case HardwareField.Vram: row.Show(Gb(Profile.VramGb.Value), Profile.VramGb.Source); break;
                case HardwareField.Ram: row.Show(Gb(Profile.RamGb.Value), Profile.RamGb.Source); break;
                case HardwareField.Resolution: row.Show(Profile.MonitorResolution.Value.ToString(), Profile.MonitorResolution.Source); break;
                case HardwareField.Refresh: row.Show($"{Profile.RefreshHz.Value} Hz", Profile.RefreshHz.Source); break;
            }
        }

        var missing = Profile.MissingFields;
        StatusText = missing.Count == 0
            ? "Everything looks good. Check each line, then continue."
            : $"Select a value for: {string.Join(", ", missing)}.";
    }

    private static string GpuOption(GpuModel m)
    {
        var vendor = m.Vendor switch { GpuVendor.Nvidia => "NVIDIA", GpuVendor.Amd => "AMD", GpuVendor.Intel => "Intel", _ => "" };
        return m.Integrated ? $"{vendor} {m.Name} (built into CPU)" : $"{vendor} {m.Name} ({m.VramGb:0} GB)";
    }

    private static string Gb(double gb) => $"{gb.ToString("0.#", CultureInfo.InvariantCulture)} GB";

    private static bool TryNumber(string text, double min, double max, out double value)
    {
        var digits = new string(text.Where(c => char.IsDigit(c) || c == '.' || c == ',').ToArray()).Replace(',', '.');
        return double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
               && value >= min && value <= max;
    }
}
