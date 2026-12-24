using NAudio.Midi;

namespace BitchManager.Platform;

/// <summary>A MIDI output the router can send to (mirrors Swift MIDIOutputTarget).</summary>
public sealed record MIDIOutputTarget(string Name, int DeviceIndex, bool IsHardwareBitchBoy);

/// <summary>
/// Windows MIDI layer over WinMM (NAudio). It replaces the Mac app's CoreMIDI client.
/// macOS lets the app publish its own virtual ports; Windows can't, so the virtual bus uses two loopMIDI
/// ports named "BitchBoy Virtual Out" (we send, DAWs listen) and "BitchBoy Virtual In" (DAWs send, we listen).
/// All callbacks arrive on a MIDI driver thread; the engine marshals them to the UI thread.
/// </summary>
public sealed class MidiService : IDisposable
{
    public const string VirtualOutName = "BitchBoy Virtual Out";
    public const string VirtualInName = "BitchBoy Virtual In";

    /// <summary>Short message from a hardware or external input: (source name, status, data1, data2).</summary>
    public event Action<string, byte, byte, byte>? ShortMessage;
    /// <summary>Complete SysEx message (F0 … F7) from any connected input.</summary>
    public event Action<string, byte[]>? SysEx;
    /// <summary>Short message that arrived on the "BitchBoy Virtual In" port.</summary>
    public event Action<byte, byte, byte>? VirtualInMessage;
    public event Action<byte[]>? VirtualInSysEx;

    private readonly Dictionary<string, MidiIn> _openInputs = new();
    private readonly Dictionary<string, MidiOut> _openOutputs = new();
    private readonly object _lock = new();
    private readonly Dictionary<string, DateTime> _failedOutputs = new();

    public static List<string> InputNames()
    {
        var list = new List<string>();
        for (var i = 0; i < MidiIn.NumberOfDevices; i++)
        {
            try { list.Add(MidiIn.DeviceInfo(i).ProductName); } catch { }
        }
        return list;
    }

    public static List<string> OutputNames()
    {
        var list = new List<string>();
        for (var i = 0; i < MidiOut.NumberOfDevices; i++)
        {
            try { list.Add(MidiOut.DeviceInfo(i).ProductName); } catch { }
        }
        return list;
    }

    public static bool IsVirtualName(string n)
    {
        var l = n.ToLowerInvariant();
        return l.Contains("bitchboy virtual out") || l.Contains("bitchboy virtual in");
    }

    public static bool IsVirtualOut(string n) => n.ToLowerInvariant().Contains("bitchboy virtual out");
    public static bool IsVirtualIn(string n) => n.ToLowerInvariant().Contains("bitchboy virtual in");

    public bool IsInputOpen(string name)
    {
        lock (_lock) return _openInputs.ContainsKey(name);
    }

    /// <summary>Opens exactly the named inputs and closes the rest. Returns names that failed to open (busy in another app).</summary>
    public List<string> SyncInputs(ICollection<string> wanted)
    {
        var failed = new List<string>();
        lock (_lock)
        {
            foreach (var name in _openInputs.Keys.ToList())
            {
                if (wanted.Contains(name)) continue;
                CloseInput(name);
            }
            var names = InputNames();
            for (var i = 0; i < names.Count; i++)
            {
                var name = names[i];
                if (!wanted.Contains(name) || _openInputs.ContainsKey(name)) continue;
                MidiIn? input = null;
                try
                {
                    input = new MidiIn(i);
                    var captured = name;
                    var isVirtualIn = IsVirtualIn(name);
                    input.MessageReceived += (_, e) => OnShort(captured, isVirtualIn, e.RawMessage);
                    input.SysexMessageReceived += (_, e) =>
                    {
                        if (isVirtualIn) VirtualInSysEx?.Invoke(e.SysexBytes);
                        else SysEx?.Invoke(captured, e.SysexBytes);
                    };
                    input.ErrorReceived += (_, _) => { };
                    input.CreateSysexBuffers(1024, 4);
                    input.Start();
                    _openInputs[name] = input;
                }
                catch
                {
                    // Close a handle that opened but failed to start, or the device stays held by us and every retry fails.
                    if (input != null)
                    {
                        try { input.Dispose(); } catch { }
                    }
                    failed.Add(name);
                }
            }
        }
        return failed;
    }

    private void OnShort(string source, bool isVirtualIn, int raw)
    {
        var status = (byte)(raw & 0xFF);
        var d1 = (byte)((raw >> 8) & 0x7F);
        var d2 = (byte)((raw >> 16) & 0x7F);
        if (status < 0x80 || status >= 0xF0) return;
        if (isVirtualIn) VirtualInMessage?.Invoke(status, d1, d2);
        else ShortMessage?.Invoke(source, status, d1, d2);
    }

    private void CloseInput(string name)
    {
        if (!_openInputs.Remove(name, out var input)) return;
        try { input.Stop(); } catch { }
        try { input.Dispose(); } catch { }
    }

    private MidiOut? Output(string name)
    {
        lock (_lock)
        {
            if (_openOutputs.TryGetValue(name, out var o)) return o;
            // An output another app holds (WinMM ports are single-client) fails to open; don't re-enumerate and
            // throw on every LED frame, retry at most every 2 s.
            if (_failedOutputs.TryGetValue(name, out var failedAt) && (DateTime.UtcNow - failedAt).TotalSeconds < 2) return null;
            var names = OutputNames();
            var idx = names.IndexOf(name);
            if (idx < 0) return null;
            try
            {
                o = new MidiOut(idx);
                _openOutputs[name] = o;
                _failedOutputs.Remove(name);
                return o;
            }
            catch
            {
                _failedOutputs[name] = DateTime.UtcNow;
                return null;
            }
        }
    }

    /// <summary>Closes outputs that are no longer present or wanted.</summary>
    public void SyncOutputs(ICollection<string> keep)
    {
        lock (_lock)
        {
            foreach (var name in _openOutputs.Keys.ToList())
            {
                if (keep.Contains(name)) continue;
                if (_openOutputs.Remove(name, out var o))
                {
                    try { o.Dispose(); } catch { }
                }
            }
        }
    }

    public bool Send(string outputName, byte[] data)
    {
        if (data.Length == 0) return false;
        var o = Output(outputName);
        if (o == null) return false;
        try
        {
            if (data[0] == 0xF0)
            {
                o.SendBuffer(data);
            }
            else
            {
                for (var i = 0; i < data.Length; i += 3)
                {
                    var s = data[i];
                    var d1 = i + 1 < data.Length ? data[i + 1] : (byte)0;
                    var d2 = i + 2 < data.Length ? data[i + 2] : (byte)0;
                    o.Send(s | (d1 << 8) | (d2 << 16));
                }
            }
            return true;
        }
        catch
        {
            lock (_lock)
            {
                if (_openOutputs.Remove(outputName, out var dead))
                {
                    try { dead.Dispose(); } catch { }
                }
            }
            return false;
        }
    }

    public void SendBatch(string outputName, IEnumerable<(byte Note, byte Velocity)> notes)
    {
        var o = Output(outputName);
        if (o == null) return;
        try
        {
            foreach (var (note, vel) in notes)
            {
                var msg = vel == 0 ? 0x80 | (note << 8) : 0x90 | (note << 8) | (vel << 16);
                o.Send(msg);
            }
        }
        catch { }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            foreach (var n in _openInputs.Keys.ToList()) CloseInput(n);
            foreach (var o in _openOutputs.Values)
            {
                try { o.Dispose(); } catch { }
            }
            _openOutputs.Clear();
        }
    }
}
