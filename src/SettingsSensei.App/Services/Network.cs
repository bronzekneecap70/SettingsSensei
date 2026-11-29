using System.IO;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Windows;

namespace SettingsSensei.App.Services;

/// <summary>
/// Sensei's network switch. The first start is Offline. The user turns it on and off with the Online button,
/// and this copy of Sensei remembers the choice for the next start. When it is Offline, or when Windows has no network, Sensei makes no
/// connections at all and works from his own database.
/// </summary>
public static class Network
{
    private static string SettingsFile => Path.Combine(AppData.Folder, "network.json");

    private static bool _enabled = LoadEnabled();

    /// <summary>Raised on the UI thread when the switch or the connection changes.</summary>
    public static event Action? Changed;

    static Network()
    {
        NetworkChange.NetworkAvailabilityChanged += (_, _) =>
            Application.Current?.Dispatcher.BeginInvoke(() => Changed?.Invoke());
    }

    /// <summary>The user's switch: true is Online.</summary>
    public static bool Enabled => _enabled;

    /// <summary>Windows has a network connection.</summary>
    public static bool Connected
    {
        get
        {
            try { return NetworkInterface.GetIsNetworkAvailable(); }
            catch (NetworkInformationException) { return false; }
        }
    }

    /// <summary>Sensei can go online now.</summary>
    public static bool CanUse => _enabled && Connected;

    /// <summary>Why Sensei cannot go online now, or null when he can.</summary>
    public static string? WhyOffline =>
        !_enabled ? "Sensei is set to Offline. Click the Offline button at the top left to let him go online."
        : !Connected ? "There is no internet connection. Sensei uses only his own game data until the connection is back."
        : null;

    public static void SetEnabled(bool on)
    {
        if (_enabled == on) return;
        _enabled = on;
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(new { online = on, copy = CopyId }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Changed?.Invoke();
    }

    /// <summary>
    /// The first start of a copy of Sensei is Offline. After that, this copy keeps the user's last choice.
    /// A fresh download is a new copy (a new file location), so it starts Offline again. A self-update keeps the
    /// location, so it keeps the choice.
    /// </summary>
    private static bool LoadEnabled()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return false;
            using var doc = JsonDocument.Parse(File.ReadAllText(SettingsFile));
            var root = doc.RootElement;
            return root.TryGetProperty("online", out var v) && v.ValueKind == JsonValueKind.True
                && root.TryGetProperty("copy", out var c) && c.GetString() == CopyId;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    /// <summary>
    /// A short fingerprint of where this SettingsSensei.exe is (a hash, so the folder name and the
    /// Windows user name are not written to the file). It stays on this PC.
    /// </summary>
    private static string CopyId
    {
        get
        {
            var path = (Environment.ProcessPath ?? "").ToLowerInvariant();
            var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(path));
            return Convert.ToHexString(hash, 0, 8);
        }
    }

    /// <summary>Shows why Sensei cannot go online and returns false; returns true when he can.</summary>
    public static bool Check(Window owner, string what)
    {
        if (WhyOffline is not { } why) return true;
        SenseiDialog.Show(owner, _enabled ? "No internet connection." : "Sensei is offline.",
            $"Sensei needs the internet to {what}.\n\n{why}");
        return false;
    }
}
