using System.Diagnostics;
using System.Runtime.InteropServices;
using SettingsSensei.Core.Fps;

namespace SettingsSensei.App.Fps;

/// <summary>
/// Listens to the Windows frame log (Event Tracing for Windows): every time a program shows a frame, Windows
/// writes a "Present" event. This is the same source that PresentMon and other FPS tools use.
/// Sensei only LISTENS: no game memory, no injected code, no overlay. Windows allows this only for an admin,
/// so the capture runs in a second copy of Sensei with admin rights (like the Deep check).
/// </summary>
internal sealed class EtwFrameCapture : IDisposable
{
    private const string SessionName = "SettingsSensei-FpsCheck";

    private static readonly Guid DxgiProvider = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");   // Microsoft-Windows-DXGI
    private static readonly Guid D3D9Provider = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");   // Microsoft-Windows-D3D9
    private static readonly Guid DxgKrnlProvider = new("802EC45A-1E99-4B83-9920-87C98277BA9D"); // Microsoft-Windows-DxgKrnl

    private const ushort DxgiPresentStart = 42;
    private const ushort DxgiPresentMpoStart = 55;
    private const ushort D3D9PresentStart = 1;
    private const ushort DxgKrnlPresentInfo = 184;
    private const ulong DxgKrnlPresentKeyword = 0x8000000;

    private readonly object _lock = new();
    private readonly Dictionary<(int Pid, string Source), List<long>> _ticks = new();
    private readonly EventRecordCallback _callback; // kept alive while Windows calls it
    private readonly long _ticksPerSecond;
    private ulong _session;
    private ulong _trace = InvalidHandle;
    private Thread? _thread;
    private IntPtr _props;

    public EtwFrameCapture()
    {
        _callback = OnEvent;
        QueryPerformanceFrequency(out _ticksPerSecond);
    }

    /// <summary>Starts the session. Throws <see cref="InvalidOperationException"/> with a short reason on failure.</summary>
    public void Start()
    {
        _props = NewProperties();
        var status = StartTraceW(out _session, SessionName, _props);
        if (status == ErrorAlreadyExists)
        {
            // An old session of Sensei is still open (for example after a crash): stop it, then start again.
            ControlTraceW(0, SessionName, _props, ControlStop);
            Marshal.FreeHGlobal(_props);
            _props = NewProperties();
            status = StartTraceW(out _session, SessionName, _props);
        }
        if (status != 0) throw new InvalidOperationException($"Windows did not start the frame log (code {status}).");

        Enable(DxgiProvider, ulong.MaxValue);
        Enable(D3D9Provider, ulong.MaxValue);
        Enable(DxgKrnlProvider, DxgKrnlPresentKeyword);

        var logfile = Marshal.AllocHGlobal(LogfileSize);
        var name = Marshal.StringToHGlobalUni(SessionName);
        try
        {
            for (var i = 0; i < LogfileSize; i++) Marshal.WriteByte(logfile, i, 0);
            Marshal.WriteIntPtr(logfile, LogfileLoggerName, name);
            Marshal.WriteInt32(logfile, LogfileProcessTraceMode, ProcessTraceModeRealTime | ProcessTraceModeEventRecord | ProcessTraceModeRawTimestamp);
            Marshal.WriteIntPtr(logfile, LogfileEventRecordCallback, Marshal.GetFunctionPointerForDelegate(_callback));
            _trace = OpenTraceW(logfile);
        }
        finally
        {
            Marshal.FreeHGlobal(name);
            Marshal.FreeHGlobal(logfile);
        }
        if (_trace == InvalidHandle)
        {
            StopSession();
            throw new InvalidOperationException($"Windows did not open the frame log (code {Marshal.GetLastWin32Error()}).");
        }
        _thread = new Thread(() => ProcessTrace(new[] { _trace }, 1, IntPtr.Zero, IntPtr.Zero)) { IsBackground = true, Name = "Sensei frame log" };
        _thread.Start();
    }

    private void Enable(Guid provider, ulong keywords)
    {
        var status = EnableTraceEx2(_session, ref provider, EventControlCodeEnable, TraceLevelVerbose, keywords, 0, 0, IntPtr.Zero);
        if (status != 0) Debug.WriteLine($"EnableTraceEx2 {provider}: {status}");
    }

    /// <summary>Stops the session and returns the frame times of every program that showed frames.</summary>
    public CaptureResult Stop()
    {
        StopSession();
        _thread?.Join(TimeSpan.FromSeconds(5));
        if (_trace != InvalidHandle) { CloseTrace(_trace); _trace = InvalidHandle; }

        Dictionary<(int Pid, string Source), List<long>> copy;
        lock (_lock) copy = _ticks.ToDictionary(kv => kv.Key, kv => kv.Value.ToList());

        // One source per program: DXGI or D3D9 when the game uses them, otherwise the kernel log (Vulkan, OpenGL).
        var result = new CaptureResult();
        foreach (var pid in copy.Keys.Select(k => k.Pid).Distinct())
        {
            var best = copy.Where(kv => kv.Key.Pid == pid)
                .OrderBy(kv => kv.Key.Source == "DxgKrnl" ? 1 : 0)
                .ThenByDescending(kv => kv.Value.Count)
                .First();
            if (best.Value.Count < 2) continue;
            best.Value.Sort();
            result.Processes.Add(new CapturedProcess
            {
                Pid = pid,
                Name = NameOf(pid),
                Source = best.Key.Source,
                FrameTimesMs = FrameStats.FrameTimes(best.Value, _ticksPerSecond).Select(t => Math.Round(t, 3)).ToList(),
            });
        }
        // Keep the file small: the 8 programs with the most frames are more than enough to find the game.
        result.Processes.Sort((a, b) => b.FrameTimesMs.Count.CompareTo(a.FrameTimesMs.Count));
        if (result.Processes.Count > 8) result.Processes.RemoveRange(8, result.Processes.Count - 8);
        return result;
    }

    private readonly Dictionary<int, string> _names = new();

    private string NameOf(int pid)
    {
        lock (_names) if (_names.TryGetValue(pid, out var known)) return known;
        try { using var p = Process.GetProcessById(pid); return p.ProcessName; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return $"process {pid}"; }
    }

    private void StopSession()
    {
        if (_props == IntPtr.Zero) return;
        ControlTraceW(_session, null, _props, ControlStop);
        Marshal.FreeHGlobal(_props);
        _props = IntPtr.Zero;
    }

    private void OnEvent(IntPtr record)
    {
        try
        {
            var provider = Marshal.PtrToStructure<Guid>(record + HeaderProviderId);
            var id = (ushort)Marshal.ReadInt16(record + HeaderEventId);
            string? source = null;
            if (provider == DxgiProvider && id is DxgiPresentStart or DxgiPresentMpoStart) source = "DXGI";
            else if (provider == D3D9Provider && id == D3D9PresentStart) source = "D3D9";
            else if (provider == DxgKrnlProvider && id == DxgKrnlPresentInfo) source = "DxgKrnl";
            if (source is null) return;

            var pid = Marshal.ReadInt32(record + HeaderProcessId);
            var ticks = Marshal.ReadInt64(record + HeaderTimeStamp);
            bool first;
            lock (_lock)
            {
                first = !_ticks.ContainsKey((pid, source));
                if (first) _ticks[(pid, source)] = new List<long>(4096);
                _ticks[(pid, source)].Add(ticks);
            }
            if (first) RememberName(pid);
        }
        catch { /* never let an error reach Windows' callback */ }
    }

    // A program can close before the test stops: read its name when its first frame arrives.
    private void RememberName(int pid)
    {
        lock (_names) if (_names.ContainsKey(pid)) return;
        string name;
        try { using var p = Process.GetProcessById(pid); name = p.ProcessName; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return; }
        lock (_names) _names[pid] = name;
    }

    public void Dispose()
    {
        StopSession();
        if (_trace != InvalidHandle) { CloseTrace(_trace); _trace = InvalidHandle; }
    }

    // ---------- Windows API (advapi32) ----------

    private static IntPtr NewProperties()
    {
        var size = PropertiesSize + (SessionName.Length + 1) * 2 + 1024;
        var p = Marshal.AllocHGlobal(size);
        for (var i = 0; i < size; i++) Marshal.WriteByte(p, i, 0);
        Marshal.WriteInt32(p, 0, size);                     // Wnode.BufferSize
        Marshal.WriteInt32(p, 40, 1);                       // Wnode.ClientContext: QueryPerformanceCounter time stamps
        Marshal.WriteInt32(p, 44, WnodeFlagTracedGuid);     // Wnode.Flags
        Marshal.WriteInt32(p, 48, 64);                      // BufferSize (KB)
        Marshal.WriteInt32(p, 64, EventTraceRealTimeMode);  // LogFileMode
        Marshal.WriteInt32(p, 68, 1);                       // FlushTimer (seconds)
        Marshal.WriteInt32(p, 116, PropertiesSize);         // LoggerNameOffset
        return p;
    }

    private const int PropertiesSize = 120;          // EVENT_TRACE_PROPERTIES on 64-bit Windows
    private const int LogfileSize = 448;             // EVENT_TRACE_LOGFILEW on 64-bit Windows
    private const int LogfileLoggerName = 8;
    private const int LogfileProcessTraceMode = 28;
    private const int LogfileEventRecordCallback = 424;
    private const int HeaderProcessId = 12;          // EVENT_RECORD.EventHeader
    private const int HeaderTimeStamp = 16;
    private const int HeaderProviderId = 24;
    private const int HeaderEventId = 40;

    private const int WnodeFlagTracedGuid = 0x00020000;
    private const int EventTraceRealTimeMode = 0x00000100;
    private const int ProcessTraceModeRealTime = 0x00000100;
    private const int ProcessTraceModeRawTimestamp = 0x00001000;
    private const int ProcessTraceModeEventRecord = 0x10000000;
    private const uint ControlStop = 1;
    private const uint EventControlCodeEnable = 1;
    private const byte TraceLevelVerbose = 5;
    private const int ErrorAlreadyExists = 183;
    private const ulong InvalidHandle = ulong.MaxValue;

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void EventRecordCallback(IntPtr eventRecord);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int StartTraceW(out ulong sessionHandle, string sessionName, IntPtr properties);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int ControlTraceW(ulong sessionHandle, string? sessionName, IntPtr properties, uint controlCode);

    [DllImport("advapi32.dll")]
    private static extern int EnableTraceEx2(ulong sessionHandle, ref Guid providerId, uint controlCode, byte level,
        ulong matchAnyKeyword, ulong matchAllKeyword, uint timeout, IntPtr enableParameters);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern ulong OpenTraceW(IntPtr logfile);

    [DllImport("advapi32.dll")]
    private static extern int ProcessTrace(ulong[] handleArray, uint handleCount, IntPtr startTime, IntPtr endTime);

    [DllImport("advapi32.dll")]
    private static extern int CloseTrace(ulong traceHandle);

    [DllImport("kernel32.dll")]
    private static extern bool QueryPerformanceFrequency(out long frequency);
}
