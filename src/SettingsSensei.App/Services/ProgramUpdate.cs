using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using SettingsSensei.Core.Support;

namespace SettingsSensei.App.Services;

/// <summary>A message for the user when Sensei cannot update himself.</summary>
public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Newer program versions through Sensei's relay. Sensei updates himself only after a yes:
/// download, SHA-256 check, swap the .exe, start again. The owner's GitHub name is never in the program.
/// </summary>
public static class ProgramUpdate
{
    public const string OldSuffix = ".old";

    /// <summary>The new version gets this argument, so it can say that the update worked.</summary>
    public const string UpdatedArgument = "--updated";

    /// <summary>True when this copy was started by an update.</summary>
    public static bool JustUpdated { get; set; }
    private const string TempSuffix = ".update";

    /// <summary>The page with the newest release, opened through the relay.</summary>
    public static string DownloadPageUrl => Relay.BaseUrl.TrimEnd('/') + "/releases";

    /// <summary>The newest release, or null when there is none yet. Throws <see cref="RelayException"/> when offline.</summary>
    public static async Task<ProgramRelease?> CheckAsync()
    {
        string json;
        try { json = await Relay.GetAsync("/version"); }
        catch (RelayException ex) when (ex.Message.Contains("does not know")) { return null; } // 404: no release yet
        try { return ProgramRelease.FromJson(json); }
        catch (InvalidDataException ex) { throw new RelayException("The relay sent a damaged version answer.", ex); }
    }

    public static bool IsNewer(ProgramRelease release) => Versions.IsNewer(release.Version, AppInfo.Version);

    public static void OpenDownloadPage() =>
        Process.Start(new ProcessStartInfo(DownloadPageUrl) { UseShellExecute = true });

    /// <summary>
    /// Downloads, checks and installs the release, then starts the new Sensei. Throws <see cref="UpdateException"/>
    /// with the reason when Sensei cannot update himself; then nothing is changed.
    /// </summary>
    public static async Task InstallAsync(ProgramRelease release, IProgress<double>? progress, CancellationToken cancel = default)
    {
        var exe = Environment.ProcessPath ?? throw new UpdateException("Sensei cannot find his own file, so he cannot replace it.");
        var dir = Path.GetDirectoryName(exe)!;
        if (release.Sha256 is null)
            throw new UpdateException("The relay did not give a checksum for this version, so Sensei cannot check the download. " +
                                      "He never installs a file he cannot check.");
        if (!CanWrite(dir))
            throw new UpdateException($"Sensei is in a folder that Windows protects ({dir}). " +
                                      "Move SettingsSensei.exe to your Desktop or Documents and try again, or download the new version.");

        var temp = exe + TempSuffix;
        try
        {
            await DownloadAsync(temp, release, progress, cancel);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            TryDelete(temp);
            throw new UpdateException(ex is TaskCanceledException
                ? "The download took too long and stopped. Check your internet connection and try again."
                : "Sensei could not download the new version. Check your internet connection and try again.", ex);
        }

        // Windows does not let a running program overwrite itself, but it can rename it.
        var old = exe + OldSuffix;
        try
        {
            TryDelete(old);
            File.Move(exe, old);
            try { File.Move(temp, exe); }
            catch { File.Move(old, exe); throw; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(temp);
            throw new UpdateException("Sensei could not replace his file. Close other copies of Settings Sensei and try again, " +
                                      "or download the new version.", ex);
        }

        Process.Start(new ProcessStartInfo(exe, UpdatedArgument) { UseShellExecute = true, WorkingDirectory = dir });
    }

    private static async Task DownloadAsync(string temp, ProgramRelease release, IProgress<double>? progress, CancellationToken cancel)
    {
        if (Network.WhyOffline is { } why) throw new UpdateException(why);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SettingsSensei/" + AppInfo.Version);
        using var response = await http.GetAsync(Relay.BaseUrl.TrimEnd('/') + "/download", HttpCompletionOption.ResponseHeadersRead, cancel);
        if (!response.IsSuccessStatusCode)
            throw new UpdateException("The relay has no download for this version yet. Try again later, or use the download page.");

        var total = response.Content.Headers.ContentLength ?? release.Size;
        await using (var input = await response.Content.ReadAsStreamAsync(cancel))
        await using (var output = File.Create(temp))
        using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, cancel)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), cancel);
                sha.AppendData(buffer, 0, read);
                done += read;
                if (total is > 0) progress?.Report(Math.Min(1.0, done / (double)total.Value));
            }
            var hash = Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
            if (hash != release.Sha256)
            {
                output.Close();
                TryDelete(temp);
                throw new UpdateException("The download did not pass Sensei's check (wrong checksum). He deleted it and changed nothing.");
            }
        }
    }

    private static bool CanWrite(string dir)
    {
        try
        {
            using (File.Create(Path.Combine(dir, ".sensei-write-test"), 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>After an update: removes the old file (the old Sensei may still be closing, so it tries a few times).</summary>
    public static void CleanUpAfterUpdate()
    {
        if (Environment.ProcessPath is not { } exe) return;
        _ = Task.Run(async () =>
        {
            await CloseOldCopyAsync(exe, exe + OldSuffix);
            for (var i = 0; i < 10 && (File.Exists(exe + OldSuffix) || File.Exists(exe + TempSuffix)); i++)
            {
                TryDelete(exe + OldSuffix);
                TryDelete(exe + TempSuffix);
                await Task.Delay(1000);
            }
        });
    }

    /// <summary>
    /// After an update the old version may still be open. The new version closes it: first politely, then
    /// (after 4 seconds) for sure. The old copy has nothing open to save then.
    /// Windows keeps the start name and path of a running program when its file is renamed, so the old copy
    /// can show the new file's name or the ".old" name: both count, but only a copy that started before this one.
    /// </summary>
    private static async Task CloseOldCopyAsync(string exe, string oldExe)
    {
        if (!JustUpdated && !File.Exists(oldExe)) return;
        DateTime myStart;
        using (var me = Process.GetCurrentProcess()) myStart = me.StartTime;
        var names = new[] { Path.GetFileNameWithoutExtension(exe), Path.GetFileName(exe), Path.GetFileName(oldExe) }
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
        foreach (var p in Process.GetProcessesByName(name))
        {
            using (p)
            {
                try
                {
                    if (p.Id == Environment.ProcessId || p.StartTime >= myStart) continue;
                    var path = p.MainModule?.FileName;
                    if (!string.Equals(path, exe, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(path, oldExe, StringComparison.OrdinalIgnoreCase)) continue;
                    Log.Info("update", "Closing the old version");
                    p.CloseMainWindow();
                    if (!p.WaitForExit(4000)) p.Kill();
                    await p.WaitForExitAsync();
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    Log.Warn("update", "Could not close the old version: " + ex.Message);
                }
            }
        }
    }
}
