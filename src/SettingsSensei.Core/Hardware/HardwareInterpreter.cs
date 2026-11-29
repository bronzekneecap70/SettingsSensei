namespace SettingsSensei.Core.Hardware;

/// <summary>Turns a raw Windows scan into a <see cref="HardwareProfile"/>.</summary>
public sealed class HardwareInterpreter
{
    // Adapters that are not real graphics cards (remote desktop, streaming, virtual displays).
    private static readonly string[] VirtualAdapterWords =
    {
        "microsoft basic", "remote display", "parsec", "virtual", "citrix", "displaylink",
        "spacedesk", "idd", "vmware", "virtualbox", "hyper-v", "meta quest", "oculus",
    };

    private const double BytesPerGb = 1024d * 1024 * 1024;

    private readonly GpuCatalog _catalog;

    public HardwareInterpreter(GpuCatalog catalog) => _catalog = catalog;

    public HardwareProfile Interpret(ScanResult scan)
    {
        var adapter = PickGamingAdapter(scan.Adapters);
        var monitor = PickMonitor(Monitors(scan.Monitors));

        double? vram = adapter?.VramBytes is { } bytes and > 0 ? Math.Round(bytes / BytesPerGb) : null;
        double? ram = scan.TotalRamBytes is { } r and > 0 ? RoundRam(r / BytesPerGb) : null;

        return new HardwareProfile
        {
            Cpu = HardwareValue<string>.FromScan(Clean(scan.CpuName)),
            Gpu = HardwareValue<string>.FromScan(Clean(adapter?.Name)),
            VramGb = vram is null ? HardwareValue<double>.Missing : HardwareValue<double>.FromScan(vram.Value),
            RamGb = ram is null ? HardwareValue<double>.Missing : HardwareValue<double>.FromScan(ram.Value),
            MonitorResolution = monitor is null
                ? HardwareValue<Resolution>.Missing
                : HardwareValue<Resolution>.FromScan(monitor.Native),
            RefreshHz = monitor is null || monitor.RefreshHz <= 0
                ? HardwareValue<int>.Missing
                : HardwareValue<int>.FromScan(monitor.RefreshHz),
        };
    }

    /// <summary>
    /// Picks the adapter that games use: real adapters only, a known discrete card first
    /// (highest performance), then the adapter with the most video memory.
    /// </summary>
    public RawAdapter? PickGamingAdapter(IEnumerable<RawAdapter> adapters)
    {
        var real = adapters
            .Where(a => !string.IsNullOrWhiteSpace(a.Name) && !IsVirtual(a.Name))
            .Select(a => (Adapter: a, Model: _catalog.Match(a.Name, ToGb(a.VramBytes))))
            .ToList();
        if (real.Count == 0) return null;

        return real
            .OrderByDescending(x => x.Model is { Integrated: false })
            .ThenByDescending(x => !LooksIntegrated(x.Adapter.Name, x.Model))
            .ThenByDescending(x => x.Model?.Perf ?? 0)
            .ThenByDescending(x => x.Adapter.VramBytes ?? 0)
            .First().Adapter;
    }

    public static bool IsVirtual(string name)
    {
        var n = name.ToLowerInvariant();
        return VirtualAdapterWords.Any(n.Contains);
    }

    /// <summary>"AMD Radeon(TM) Graphics" (no model number) is the integrated GPU of a Ryzen CPU.</summary>
    public static bool LooksIntegrated(string name, GpuModel? model)
    {
        if (model is not null) return model.Integrated;
        var tokens = GpuCatalog.Tokens(name);
        return tokens.Count == 0 || !tokens.Any(t => t.Any(char.IsDigit));
    }

    public static IReadOnlyList<MonitorInfo> Monitors(IEnumerable<RawMonitor> raw)
    {
        var list = new List<MonitorInfo>();
        foreach (var m in raw)
        {
            var modes = m.Modes.Where(x => x.Width > 0 && x.Height > 0).ToList();
            var current = m.Current is { Width: > 0, Height: > 0 } c ? c : (DisplayMode?)null;
            if (current is { } cur) modes.Add(cur);
            if (modes.Count == 0) continue;

            // Native resolution: the panel's own (EDID) resolution. The largest mode in the list
            // is NOT used: monitors and drivers can list bigger modes that are only scaled down.
            // Without EDID, the Windows desktop resolution is the best guess.
            var portrait = m.Orientation is 1 or 3;
            Resolution native;
            if (m.EdidNative is { } edid) native = edid;
            else if (current is { } cu) native = portrait ? new Resolution(cu.Height, cu.Width) : new Resolution(cu.Width, cu.Height);
            else
            {
                var big = modes.OrderByDescending(x => (long)x.Width * x.Height).First();
                native = new Resolution(big.Width, big.Height);
            }

            bool AtNative(DisplayMode x) =>
                (x.Width == native.Width && x.Height == native.Height) ||
                (x.Width == native.Height && x.Height == native.Width); // portrait

            var maxHz = modes.Where(AtNative).Select(x => x.Hz).DefaultIfEmpty(0).Max();

            // Refresh rate: what Windows is set to, when the desktop runs at native resolution.
            var refresh = current is { } now && AtNative(now) && now.Hz > 0 ? now.Hz : maxHz;
            if (refresh <= 0) refresh = current?.Hz ?? 0;

            list.Add(new MonitorInfo(m.DisplayName, m.IsPrimary, native, refresh, current?.Hz)
            {
                MaxHzAtNative = maxHz,
                X = m.X,
                Y = m.Y,
                PixelWidth = current?.Width ?? 0,
                PixelHeight = current?.Height ?? 0,
                IsPortrait = portrait,
                DeviceName = m.DeviceName,
            });
        }
        return list;
    }

    public static MonitorInfo? PickMonitor(IReadOnlyList<MonitorInfo> monitors) =>
        monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors.FirstOrDefault();

    /// <summary>Windows reports a bit less than the installed RAM. Round to the size people buy.</summary>
    public static double RoundRam(double gb)
    {
        int[] sizes = { 2, 4, 6, 8, 12, 16, 24, 32, 48, 64, 96, 128, 192, 256 };
        foreach (var s in sizes)
            if (gb <= s * 1.02) return gb >= s * 0.85 ? s : Math.Round(gb);
        return Math.Round(gb);
    }

    private static double? ToGb(ulong? bytes) => bytes is { } b and > 0 ? b / BytesPerGb : null;

    private static string? Clean(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = s.Replace("(R)", "").Replace("(TM)", "").Replace("(tm)", "").Replace("®", "").Replace("™", "");
        return string.Join(' ', t.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
