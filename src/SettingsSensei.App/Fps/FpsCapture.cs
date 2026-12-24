using System.Diagnostics;
using System.IO;
using SettingsSensei.App.Services;
using SettingsSensei.Core.Fps;

namespace SettingsSensei.App.Fps;

/// <summary>
/// The FPS check test run. The normal Sensei never has admin rights: for the test he starts a second, hidden copy
/// of himself with admin rights (Windows asks first). That copy only listens to the Windows frame log until the
/// user clicks Stop, writes the frame times to a file in the temp folder, and closes. Nothing is sent anywhere.
/// </summary>
public sealed class FpsCapture
{
    public const string Argument = "--fps-capture";
    private const string Prefix = "sensei-fps-";

    /// <summary>The longest test. After this the capture copy stops by itself.</summary>
    public static readonly TimeSpan MaxLength = TimeSpan.FromMinutes(30);

    private readonly string _output;
    private readonly string _stop;
    private readonly string _ready;
    private readonly Process _process;

    private FpsCapture(string output, string stop, string ready, Process process)
    {
        _output = output;
        _stop = stop;
        _ready = ready;
        _process = process;
    }

    public bool IsRunning => !_process.HasExited;

    /// <summary>
    /// Starts the capture copy with admin rights and waits until it listens. Returns null when the user said
    /// No to the Windows prompt. Throws <see cref="InvalidOperationException"/> with a reason when it failed.
    /// </summary>
    public static async Task<FpsCapture?> StartAsync()
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Sensei cannot find his own program file.");
        var id = Guid.NewGuid().ToString("N");
        var output = HelperFiles.NewPath(Prefix, id, "json");
        var stop = HelperFiles.NewPath(Prefix, id, "stop");
        var ready = HelperFiles.NewPath(Prefix, id, "ready");
        Process? process;
        try
        {
            process = Process.Start(new ProcessStartInfo(exe,
                $"{Argument} \"{output}\" \"{stop}\" \"{ready}\" {Environment.ProcessId}")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
        }
        catch (System.ComponentModel.Win32Exception) { return null; } // No in the Windows prompt
        if (process is null) return null;

        var capture = new FpsCapture(output, stop, ready, process);
        var waited = Stopwatch.StartNew();
        while (!File.Exists(ready))
        {
            if (process.HasExited || waited.Elapsed > TimeSpan.FromSeconds(20))
            {
                var reason = File.Exists(output) ? CaptureResult.FromJson(await File.ReadAllTextAsync(output))?.Error : null;
                capture.CleanUp();
                if (!process.HasExited) try { process.Kill(); } catch (InvalidOperationException) { }
                throw new InvalidOperationException(reason ?? "The frame log did not start.");
            }
            await Task.Delay(150);
        }
        return capture;
    }

    /// <summary>Stops the test and returns what the capture copy saw (null when it wrote nothing).</summary>
    public async Task<CaptureResult?> StopAsync()
    {
        try
        {
            await File.WriteAllTextAsync(_stop, "stop");
            var exited = _process.WaitForExitAsync();
            if (await Task.WhenAny(exited, Task.Delay(TimeSpan.FromSeconds(20))) != exited) return null;
            return File.Exists(_output) ? CaptureResult.FromJson(await File.ReadAllTextAsync(_output)) : null;
        }
        finally { CleanUp(); }
    }

    private void CleanUp()
    {
        foreach (var file in new[] { _output, _stop, _ready })
            try { if (File.Exists(file)) File.Delete(file); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// The capture copy (admin rights, no window): listen until the stop file appears, the normal Sensei closes,
    /// or 30 minutes pass. Then write the result and close.
    /// </summary>
    /// <remarks>It writes only new files with names that the normal Sensei made (see <see cref="HelperFiles"/>).</remarks>
    public static void RunCaptureCopy(string output, string stop, string ready, int parentPid)
    {
        if (!HelperFiles.IsOwnPath(output, Prefix, "json") || !HelperFiles.IsOwnPath(stop, Prefix, "stop")
            || !HelperFiles.IsOwnPath(ready, Prefix, "ready")) return;

        using var capture = new EtwFrameCapture();
        try { capture.Start(); }
        catch (InvalidOperationException ex)
        {
            HelperFiles.WriteNew(output, new CaptureResult { Error = ex.Message }.ToJson());
            return;
        }
        HelperFiles.WriteNew(ready, "ready");

        var started = Stopwatch.StartNew();
        while (!File.Exists(stop) && started.Elapsed < MaxLength && ParentAlive(parentPid))
            Thread.Sleep(200);

        HelperFiles.WriteNew(output, capture.Stop().ToJson());
    }

    private static bool ParentAlive(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return !p.HasExited; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return false; }
    }
}
