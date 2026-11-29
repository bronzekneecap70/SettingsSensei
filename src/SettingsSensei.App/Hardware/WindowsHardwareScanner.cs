using System.Runtime.InteropServices;
using Microsoft.Win32;
using SettingsSensei.Core.Hardware;

namespace SettingsSensei.App.Hardware;

/// <summary>
/// Reads hardware information from Windows. Read-only: it does not change anything.
/// Each part is read on its own, so one failure does not stop the others.
/// </summary>
public static class WindowsHardwareScanner
{
    public static ScanResult Scan() => new(
        CpuName: Try(ReadCpuName),
        Adapters: Try(ReadAdapters) ?? Array.Empty<RawAdapter>(),
        TotalRamBytes: Try(ReadInstalledRam),
        Monitors: Try(ReadMonitors) ?? Array.Empty<RawMonitor>());

    private static T? Try<T>(Func<T?> read)
    {
        try { return read(); }
        catch { return default; }
    }

    // ---------- CPU ----------

    private static string? ReadCpuName()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        return (key?.GetValue("ProcessorNameString") as string)?.Trim();
    }

    // ---------- RAM ----------

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetPhysicallyInstalledSystemMemory(out ulong totalMemoryInKilobytes);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    private static ulong? ReadInstalledRam()
    {
        if (GetPhysicallyInstalledSystemMemory(out var kb) && kb > 0) return kb * 1024;
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        return GlobalMemoryStatusEx(ref status) ? status.TotalPhys : null;
    }

    // ---------- Graphics adapters (DXGI first, display devices as fallback) ----------

    private static IReadOnlyList<RawAdapter>? ReadAdapters()
    {
        var dxgi = Try(ReadDxgiAdapters);
        return dxgi is { Count: > 0 } ? dxgi : ReadDisplayDeviceAdapters();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DxgiAdapterDesc1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }

    // Only the vtable order matters. The placeholder methods are never called.
    [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDxgiFactory1
    {
        void SetPrivateData();
        void SetPrivateDataInterface();
        void GetPrivateData();
        void GetParent();
        void EnumAdapters();
        void MakeWindowAssociation();
        void GetWindowAssociation();
        void CreateSwapChain();
        void CreateSoftwareAdapter();
        [PreserveSig] int EnumAdapters1(uint index, out IDxgiAdapter1 adapter);
    }

    [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDxgiAdapter1
    {
        void SetPrivateData();
        void SetPrivateDataInterface();
        void GetPrivateData();
        void GetParent();
        void EnumOutputs();
        void GetDesc();
        void CheckInterfaceSupport();
        [PreserveSig] int GetDesc1(out DxgiAdapterDesc1 desc);
    }

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IDxgiFactory1 factory);

    private const uint DxgiAdapterFlagSoftware = 2;

    private static IReadOnlyList<RawAdapter> ReadDxgiAdapters()
    {
        var list = new List<RawAdapter>();
        var iid = typeof(IDxgiFactory1).GUID;
        if (CreateDXGIFactory1(ref iid, out var factory) < 0) return list;
        try
        {
            for (uint i = 0; i < 16; i++)
            {
                if (factory.EnumAdapters1(i, out var adapter) < 0) break; // DXGI_ERROR_NOT_FOUND = end
                try
                {
                    if (adapter.GetDesc1(out var desc) < 0) continue;
                    if ((desc.Flags & DxgiAdapterFlagSoftware) != 0) continue;
                    var vram = (ulong)desc.DedicatedVideoMemory;
                    list.Add(new RawAdapter(desc.Description.Trim(), vram > 0 ? vram : null));
                }
                finally { Marshal.ReleaseComObject(adapter); }
            }
        }
        finally { Marshal.ReleaseComObject(factory); }
        return list;
    }

    private static IReadOnlyList<RawAdapter> ReadDisplayDeviceAdapters()
    {
        var byName = new Dictionary<string, RawAdapter>(StringComparer.OrdinalIgnoreCase);
        foreach (var dev in EnumDevices(null))
        {
            if (string.IsNullOrWhiteSpace(dev.DeviceString) || byName.ContainsKey(dev.DeviceString)) continue;
            byName[dev.DeviceString] = new RawAdapter(dev.DeviceString.Trim(), Try(() => ReadVramFromKey(dev.DeviceKey)));
        }
        return byName.Values.ToList();
    }

    private static ulong? ReadVramFromKey(string deviceKey)
    {
        const string prefix = @"\Registry\Machine\";
        if (!deviceKey.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        using var key = Registry.LocalMachine.OpenSubKey(deviceKey[prefix.Length..]);
        return key?.GetValue("HardwareInformation.qwMemorySize") switch
        {
            long q when q > 0 => (ulong)q,
            _ => key?.GetValue("HardwareInformation.MemorySize") switch
            {
                int d when d != 0 => (uint)d,
                byte[] b when b.Length >= 4 => BitConverter.ToUInt32(b, 0),
                _ => null,
            },
        };
    }

    // ---------- Monitors ----------

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public short SpecVersion;
        public short DriverVersion;
        public short Size;
        public short DriverExtra;
        public int Fields;
        public int PositionX;
        public int PositionY;
        public int DisplayOrientation;
        public int DisplayFixedOutput;
        public short Color;
        public short Duplex;
        public short YResolution;
        public short TTOption;
        public short Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public short LogPixels;
        public int BitsPerPel;
        public int PelsWidth;
        public int PelsHeight;
        public int DisplayFlags;
        public int DisplayFrequency;
        public int IcmMethod;
        public int IcmIntent;
        public int MediaType;
        public int DitherType;
        public int Reserved1;
        public int Reserved2;
        public int PanningWidth;
        public int PanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice displayDevice, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DevMode devMode);

    private const int EnumCurrentSettings = -1;
    private const int AttachedToDesktop = 0x1;
    private const int PrimaryDevice = 0x4;
    private const int MirroringDriver = 0x8;

    private const uint GetDeviceInterfaceName = 0x1; // EDD_GET_DEVICE_INTERFACE_NAME

    private static IEnumerable<DisplayDevice> EnumDevices(string? parent, uint flags = 0)
    {
        for (uint i = 0; i < 64; i++)
        {
            var d = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            if (!EnumDisplayDevices(parent, i, ref d, flags)) yield break;
            yield return d;
        }
    }

    /// <summary>
    /// Reads the monitor's EDID (maker, model, native resolution) from the registry.
    /// The interface name looks like \\?\DISPLAY#ABC1234#5&amp;123&amp;0&amp;UID4352#{guid};
    /// the EDID is under HKLM\SYSTEM\CurrentControlSet\Enum\DISPLAY\ABC1234\5&amp;123&amp;0&amp;UID4352.
    /// </summary>
    private static byte[]? ReadEdid(string outputDeviceName)
    {
        var monitor = EnumDevices(outputDeviceName, GetDeviceInterfaceName)
            .OrderByDescending(m => (m.StateFlags & 0x1) != 0) // active monitor first
            .FirstOrDefault(m => m.DeviceId.StartsWith(@"\\?\DISPLAY#", StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrEmpty(monitor.DeviceId)) return null;
        var parts = monitor.DeviceId.Split('#');
        if (parts.Length < 3) return null;
        using var key = Registry.LocalMachine.OpenSubKey(
            $@"SYSTEM\CurrentControlSet\Enum\DISPLAY\{parts[1]}\{parts[2]}\Device Parameters");
        return key?.GetValue("EDID") as byte[];
    }

    private static IReadOnlyList<RawMonitor> ReadMonitors()
    {
        var monitors = new List<RawMonitor>();
        var number = 0;
        var usedLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var output in EnumDevices(null))
        {
            if ((output.StateFlags & AttachedToDesktop) == 0 || (output.StateFlags & MirroringDriver) != 0) continue;
            number++;

            var edid = Try(() => ReadEdid(output.DeviceName));
            var label = Edid.FriendlyName(edid) ?? $"Display {number}";
            if (!usedLabels.Add(label)) label = $"{label} ({number})"; // two monitors of the same model

            DisplayMode? current = ReadMode(output.DeviceName, EnumCurrentSettings);
            var layout = new DevMode { Size = (short)Marshal.SizeOf<DevMode>() };
            var hasLayout = EnumDisplaySettings(output.DeviceName, EnumCurrentSettings, ref layout);
            var modes = new List<DisplayMode>();
            for (var i = 0; i < 4096; i++)
            {
                var mode = ReadMode(output.DeviceName, i);
                if (mode is null) break;
                modes.Add(mode.Value);
            }

            monitors.Add(new RawMonitor(label, (output.StateFlags & PrimaryDevice) != 0, current, modes)
            {
                EdidNative = Edid.PreferredResolution(edid),
                X = hasLayout ? layout.PositionX : 0,
                Y = hasLayout ? layout.PositionY : 0,
                Orientation = hasLayout ? layout.DisplayOrientation : 0,
                DeviceName = output.DeviceName,
            });
        }
        return monitors;
    }

    private static DisplayMode? ReadMode(string device, int index)
    {
        var dm = new DevMode { Size = (short)Marshal.SizeOf<DevMode>() };
        if (!EnumDisplaySettings(device, index, ref dm)) return null;
        // Frequency 0 or 1 means "hardware default". Treat it as unknown.
        var hz = dm.DisplayFrequency > 1 ? dm.DisplayFrequency : 0;
        return new DisplayMode(dm.PelsWidth, dm.PelsHeight, hz);
    }
}
