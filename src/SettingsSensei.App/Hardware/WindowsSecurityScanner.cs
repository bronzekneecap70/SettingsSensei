using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;
using SettingsSensei.Core.AntiCheat;

namespace SettingsSensei.App.Hardware;

/// <summary>
/// Reads the Windows security state that anti-cheats check. Read-only: it never changes Windows,
/// the BIOS or any driver. Each value is read on its own; a value it cannot read stays null
/// ("check manually").
/// </summary>
public static class WindowsSecurityScanner
{
    public const string DeepCheckArgument = "--deep-check";

    public static SecurityStatus Scan()
    {
        var (build, version) = Try(ReadWindowsVersion);
        var (vbs, hvci) = Try(ReadDeviceGuard);
        return new SecurityStatus
        {
            WindowsBuild = build,
            WindowsVersion = version,
            Uefi = Try(ReadUefi),
            Tpm20 = Try(ReadTpm20),
            SecureBoot = Try(ReadSecureBoot),
            Iommu = Try(ReadIommu),
            Vbs = vbs,
            Hvci = hvci,
        };
    }

    /// <summary>The checks that need admin rights. Runs in the elevated copy of the program.</summary>
    public static SecurityStatus DeepScan()
    {
        var status = Scan();
        var (ready, is20) = Try(ReadTpmWmi);
        return status with { TpmReady = ready, Tpm20 = is20 ?? status.Tpm20 };
    }

    private static T? Try<T>(Func<T> read)
    {
        try { return read(); }
        catch { return default; }
    }

    private static (int?, string?) ReadWindowsVersion()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        int? build = int.TryParse(key?.GetValue("CurrentBuildNumber") as string, out var b) ? b : null;
        var display = key?.GetValue("DisplayVersion") as string;
        var name = build >= 22000 ? "Windows 11" : "Windows 10";
        return (build, display is null ? name : $"{name} {display}");
    }

    // ---------- UEFI and Secure Boot ----------

    [DllImport("kernel32.dll")]
    private static extern bool GetFirmwareType(out int firmwareType); // 1 = BIOS, 2 = UEFI

    private static bool? ReadUefi() => GetFirmwareType(out var type) ? type == 2 : null;

    private static bool? ReadSecureBoot()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
        return key?.GetValue("UEFISecureBootEnabled") is int value ? value == 1 : null;
    }

    // ---------- TPM (TPM Base Services, no admin rights needed) ----------

    [StructLayout(LayoutKind.Sequential)]
    private struct TpmDeviceInfo
    {
        public uint StructVersion;
        public uint TpmVersion;      // 1 = TPM 1.2, 2 = TPM 2.0
        public uint TpmInterfaceType;
        public uint TpmImpRevision;
    }

    [DllImport("tbs.dll")]
    private static extern uint Tbsi_GetDeviceInfo(uint size, ref TpmDeviceInfo info);

    private const uint TbsTpmNotFound = 0x8028400F;

    private static bool? ReadTpm20()
    {
        var info = new TpmDeviceInfo { StructVersion = 1 };
        var result = Tbsi_GetDeviceInfo((uint)Marshal.SizeOf<TpmDeviceInfo>(), ref info);
        if (result == 0) return info.TpmVersion == 2;
        return result == TbsTpmNotFound ? false : null;
    }

    /// <summary>Admin only: is the TPM enabled and activated, and is it version 2.0.</summary>
    private static (bool?, bool?) ReadTpmWmi()
    {
        using var searcher = new ManagementObjectSearcher(@"root\CIMV2\Security\MicrosoftTpm", "SELECT * FROM Win32_Tpm");
        foreach (ManagementObject tpm in searcher.Get())
        {
            using (tpm)
            {
                var enabled = tpm["IsEnabled_InitialValue"] as bool?;
                var activated = tpm["IsActivated_InitialValue"] as bool?;
                var spec = tpm["SpecVersion"] as string;
                bool? ready = enabled is null || activated is null ? null : enabled == true && activated == true;
                bool? is20 = spec is null ? null : spec.TrimStart().StartsWith("2.0");
                return (ready, is20);
            }
        }
        return (false, false); // no TPM in the list
    }

    // ---------- IOMMU: the firmware only lists the DMAR (Intel) or IVRS (AMD) table when it is on ----------

    [DllImport("kernel32.dll")]
    private static extern uint EnumSystemFirmwareTables(uint provider, byte[]? buffer, uint size);

    private const uint AcpiProvider = 0x41435049; // 'ACPI'

    private static bool? ReadIommu()
    {
        var size = EnumSystemFirmwareTables(AcpiProvider, null, 0);
        if (size == 0) return null;
        var buffer = new byte[size];
        if (EnumSystemFirmwareTables(AcpiProvider, buffer, size) == 0) return null;
        for (var i = 0; i + 4 <= buffer.Length; i += 4)
        {
            var name = System.Text.Encoding.ASCII.GetString(buffer, i, 4);
            if (name is "DMAR" or "IVRS") return true;
        }
        return false;
    }

    // ---------- VBS and memory integrity (HVCI), as Windows reports them ----------

    private static (bool?, bool?) ReadDeviceGuard()
    {
        using var searcher = new ManagementObjectSearcher(@"root\Microsoft\Windows\DeviceGuard", "SELECT * FROM Win32_DeviceGuard");
        foreach (ManagementObject guard in searcher.Get())
        {
            using (guard)
            {
                bool? vbs = guard["VirtualizationBasedSecurityStatus"] is uint status ? status == 2 : null;
                bool? hvci = guard["SecurityServicesRunning"] is uint[] running ? running.Contains(2u) : null;
                return (vbs, hvci);
            }
        }
        return (null, null);
    }

    // ---------- Deep check: a second copy of the program runs with admin rights and only reads ----------

    /// <summary>
    /// Starts this program again with admin rights (Windows asks the user), reads the extra values,
    /// and returns them. Returns null when the user says no or the check fails.
    /// </summary>
    public static async Task<SecurityStatus?> RunDeepCheckAsync()
    {
        var exe = Environment.ProcessPath;
        if (exe is null) return null;
        var output = Services.HelperFiles.NewPath(DeepCheckPrefix, Guid.NewGuid().ToString("N"), "json");
        try
        {
            var start = new ProcessStartInfo(exe, $"{DeepCheckArgument} \"{output}\"")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            using var process = Process.Start(start);
            if (process is null) return null;
            await process.WaitForExitAsync();
            if (!File.Exists(output)) return null;
            return JsonSerializer.Deserialize<SecurityStatus>(await File.ReadAllTextAsync(output));
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null; // the user said no to the Windows prompt
        }
        finally
        {
            try { if (File.Exists(output)) File.Delete(output); } catch (IOException) { }
        }
    }

    /// <summary>The elevated copy: read, write the result file, and close. No window opens.</summary>
    /// <remarks>Writes only to a new file with a name that the normal Sensei made (see <see cref="Services.HelperFiles"/>).</remarks>
    public static void RunDeepCheckAndWrite(string outputPath)
    {
        if (!Services.HelperFiles.IsOwnPath(outputPath, DeepCheckPrefix, "json")) return;
        var status = DeepScan();
        Services.HelperFiles.WriteNew(outputPath, JsonSerializer.Serialize(status));
    }

    private const string DeepCheckPrefix = "sensei-deep-check-";
}
