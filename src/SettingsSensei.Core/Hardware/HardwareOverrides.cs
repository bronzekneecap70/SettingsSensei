using System.Text.Json;

namespace SettingsSensei.Core.Hardware;

/// <summary>
/// Values that the user corrected on the "Your hardware" screen.
/// A null field means "use the scan".
/// </summary>
public sealed record HardwareOverrides
{
    public string? Cpu { get; init; }
    public string? Gpu { get; init; }
    public double? VramGb { get; init; }
    public double? RamGb { get; init; }
    public string? Resolution { get; init; }
    public int? RefreshHz { get; init; }

    public bool IsEmpty =>
        Cpu is null && Gpu is null && VramGb is null && RamGb is null && Resolution is null && RefreshHz is null;

    public HardwareProfile ApplyTo(HardwareProfile scanned)
    {
        var p = scanned;
        if (!string.IsNullOrWhiteSpace(Cpu)) p = p with { Cpu = User(Cpu.Trim()) };
        if (!string.IsNullOrWhiteSpace(Gpu)) p = p with { Gpu = User(Gpu.Trim()) };
        if (VramGb is > 0) p = p with { VramGb = User(VramGb.Value) };
        if (RamGb is > 0) p = p with { RamGb = User(RamGb.Value) };
        if (Hardware.Resolution.TryParse(Resolution, out var res)) p = p with { MonitorResolution = User(res) };
        if (RefreshHz is >= 30 and <= 1000) p = p with { RefreshHz = User(RefreshHz.Value) };
        return p;
    }

    private static HardwareValue<T> User<T>(T value) => new(value, ValueSource.User);

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>Reads saved overrides. A broken file gives empty overrides, never an error.</summary>
    public static HardwareOverrides FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new HardwareOverrides();
        try
        {
            return JsonSerializer.Deserialize<HardwareOverrides>(json) ?? new HardwareOverrides();
        }
        catch (JsonException)
        {
            return new HardwareOverrides();
        }
    }
}
