using System.Net;
using System.Net.Sockets;
using BitchManager.Models;
using BitchManager.Platform;
using BitchManager.Protocols;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>Protocol terminal receivers: OSC, Art-Net and sACN UDP listeners plus their saved settings.</summary>
public sealed partial class BitchBoyEngine
{
    [ObservableProperty] private string _oscIncomingHost = "0.0.0.0";
    [ObservableProperty] private ushort _oscIncomingPort = 8000;
    [ObservableProperty] private bool _isOSCListenerActive;
    [ObservableProperty] private string _artNetIncomingHost = "0.0.0.0";
    [ObservableProperty] private ushort _artNetIncomingPort = 6454;
    [ObservableProperty] private ushort _artNetIncomingUniverse;
    [ObservableProperty] private bool _isArtNetListenerActive;
    [ObservableProperty] private string _sacnIncomingHost = "0.0.0.0";
    [ObservableProperty] private ushort _sacnIncomingPort = 5568;
    [ObservableProperty] private ushort _sacnIncomingUniverse = 1;
    [ObservableProperty] private bool _isSACNListenerActive;

    private UdpClient? _oscListener, _artNetListener, _sacnListener;

    private const string OscPortKey = "BitchBoy_OSCIncomingPort_v1";
    private const string OscHostKey = "BitchBoy_OSCIncomingHost_v1";
    private const string MidiDeviceKey = "BitchBoy_MIDIInputDevice_v1";
    private const string MidiChannelKey = "BitchBoy_MIDIInputChannel_v1";
    private const string ArtNetPortKey = "BitchBoy_ArtNetIncomingPort_v1";
    private const string ArtNetHostKey = "BitchBoy_ArtNetIncomingHost_v1";
    private const string ArtNetUnivKey = "BitchBoy_ArtNetIncomingUniverse_v1";
    private const string SacnPortKey = "BitchBoy_SACNIncomingPort_v1";
    private const string SacnHostKey = "BitchBoy_SACNIncomingHost_v1";
    private const string SacnUnivKey = "BitchBoy_SACNIncomingUniverse_v1";
    private const string TerminalFontSizeKey = "BitchBoy_TerminalFontSize_v1";

    private void LoadProtocolSettings()
    {
        if (Prefs.Has(OscPortKey) && Prefs.Int(OscPortKey) is > 0 and < 65536 and var p1) OscIncomingPort = (ushort)p1;
        if (Prefs.String(OscHostKey) is { Length: > 0 } h1) OscIncomingHost = h1;
        if (Prefs.String(MidiDeviceKey) is { Length: > 0 } dev) SelectedMIDIInputDevice = dev;
        if (Prefs.Has(MidiChannelKey)) SelectedMIDIInputChannel = Prefs.Int(MidiChannelKey);
        if (Prefs.Has(ArtNetPortKey) && Prefs.Int(ArtNetPortKey) is > 0 and < 65536 and var p2) ArtNetIncomingPort = (ushort)p2;
        if (Prefs.String(ArtNetHostKey) is { Length: > 0 } h2) ArtNetIncomingHost = h2;
        if (Prefs.Has(ArtNetUnivKey)) ArtNetIncomingUniverse = (ushort)Prefs.Int(ArtNetUnivKey);
        if (Prefs.Has(SacnPortKey) && Prefs.Int(SacnPortKey) is > 0 and < 65536 and var p3) SacnIncomingPort = (ushort)p3;
        if (Prefs.String(SacnHostKey) is { Length: > 0 } h3) SacnIncomingHost = h3;
        if (Prefs.Has(SacnUnivKey)) SacnIncomingUniverse = (ushort)Prefs.Int(SacnUnivKey);
        if (Prefs.Has(TerminalFontSizeKey) && Prefs.Double(TerminalFontSizeKey) is >= 8.0 and <= 24.0 and var sz) TerminalFontSize = sz;

        // Self-healing: if any output is active, inputs must not be deadlocked.
        var anySection = KeyGridMIDISendEnabled || KeyStripMIDISendEnabled || KeypadMIDISendEnabled ||
                         VerticalFadersMIDISendEnabled || HorizontalFadersMIDISendEnabled || RotaryKnobsMIDISendEnabled;
        if (HardwareMIDISendEnabled || anySection) HardwareInputActionsEnabled = true;
    }

    public void SaveProtocolSettings()
    {
        Prefs.Set(OscPortKey, (int)OscIncomingPort);
        Prefs.Set(OscHostKey, OscIncomingHost);
        Prefs.Set(MidiDeviceKey, SelectedMIDIInputDevice);
        Prefs.Set(MidiChannelKey, SelectedMIDIInputChannel);
        Prefs.Set(ArtNetPortKey, (int)ArtNetIncomingPort);
        Prefs.Set(ArtNetHostKey, ArtNetIncomingHost);
        Prefs.Set(ArtNetUnivKey, (int)ArtNetIncomingUniverse);
        Prefs.Set(SacnPortKey, (int)SacnIncomingPort);
        Prefs.Set(SacnHostKey, SacnIncomingHost);
        Prefs.Set(SacnUnivKey, (int)SacnIncomingUniverse);
        Prefs.Set(TerminalFontSizeKey, TerminalFontSize);
    }

    public void UpdateOSCReceiver(ushort port, string host)
    {
        OscIncomingPort = port;
        OscIncomingHost = host;
        SaveProtocolSettings();
        StartOSCListener(port, host);
        Play(SoundEffect.KeyTap);
        Log($"OSC Receiver updated: {host}:{port}");
    }

    public void UpdateMIDIReceiver(string device, int channel)
    {
        SelectedMIDIInputDevice = device;
        SelectedMIDIInputChannel = channel;
        SaveProtocolSettings();
        ScanForBitchBoy();
        Play(SoundEffect.KeyTap);
        Log($"MIDI Receiver: {device} ({(channel == 0 ? "Omni" : $"Ch {channel}")})");
    }

    public void UpdateArtNetReceiver(ushort port, string host, ushort universe)
    {
        ArtNetIncomingPort = port;
        ArtNetIncomingHost = host;
        ArtNetIncomingUniverse = universe;
        SaveProtocolSettings();
        if (IsArtNetListenerActive) StartArtNetListener(port);
        Play(SoundEffect.KeyTap);
        Log($"Art-Net Receiver: {host}:{port} Univ:{universe}");
    }

    public void UpdateSACNReceiver(ushort port, string host, ushort universe)
    {
        SacnIncomingPort = port;
        SacnIncomingHost = host;
        SacnIncomingUniverse = universe;
        SaveProtocolSettings();
        if (IsSACNListenerActive) StartSACNListener(port);
        Play(SoundEffect.KeyTap);
        Log($"sACN Receiver: {host}:{port} Univ:{universe}");
    }

    private UdpClient? OpenListener(ushort port, string host, string name, Action<byte[], IPEndPoint> onPacket, Action<bool> setActive,
        string onlineCommand, string onlineDetails)
    {
        try
        {
            // The Mac NWListener listens on every interface whatever host is shown; binding to a specific IP here would
            // fail at startup once that adapter's address changes (DHCP, unplugged Ethernet).
            var bindIp = IPAddress.Any;
            var client = new UdpClient(AddressFamily.InterNetwork);
            client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            client.Client.Bind(new IPEndPoint(bindIp, port));
            setActive(true);
            RecordProtocolEvent(ProtocolEventType.Sys, onlineCommand, onlineDetails);
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    UdpReceiveResult r;
                    try { r = await client.ReceiveAsync(); }
                    catch (ObjectDisposedException) { break; }
                    catch (SocketException) { continue; }
                    var data = r.Buffer;
                    var remote = r.RemoteEndPoint;
                    _ = UI.BeginInvoke(() => onPacket(data, remote));
                }
            });
            return client;
        }
        catch (Exception ex)
        {
            setActive(false);
            RecordProtocolEvent(ProtocolEventType.Sys, $"{name} LISTENER FAILED", ex.Message);
            return null;
        }
    }

    public void StartOSCListener(ushort port = 8000, string host = "0.0.0.0")
    {
        StopOSCListener();
        OscIncomingPort = port;
        OscIncomingHost = host;
        _oscListener = OpenListener(port, host, "OSC", (d, r) => ParseAndRecordIncomingOSC(d, r.ToString()),
            v => IsOSCListenerActive = v, "OSC UDP LISTENER ONLINE", $"Listening on {host}:{port}");
    }

    public void StopOSCListener()
    {
        _oscListener?.Dispose();
        _oscListener = null;
        IsOSCListenerActive = false;
    }

    public void StartArtNetListener(ushort port = 6454)
    {
        StopArtNetListener();
        ArtNetIncomingPort = port;
        _artNetListener = OpenListener(port, "0.0.0.0", "ART-NET", (d, r) => ParseAndRecordIncomingArtNet(d, r.ToString()),
            v => IsArtNetListenerActive = v, "ART-NET LISTENER ONLINE", $"Listening on UDP :{port}");
    }

    public void StopArtNetListener()
    {
        _artNetListener?.Dispose();
        _artNetListener = null;
        IsArtNetListenerActive = false;
    }

    public void StartSACNListener(ushort port = 5568)
    {
        StopSACNListener();
        SacnIncomingPort = port;
        _sacnListener = OpenListener(port, "0.0.0.0", "sACN", (d, r) => ParseAndRecordIncomingSACN(d, r.ToString()),
            v => IsSACNListenerActive = v, "sACN E1.31 LISTENER ONLINE", $"Listening on UDP :{port}");
    }

    public void StopSACNListener()
    {
        _sacnListener?.Dispose();
        _sacnListener = null;
        IsSACNListenerActive = false;
    }

    private void StopAllListeners()
    {
        StopOSCListener();
        StopArtNetListener();
        StopSACNListener();
        foreach (var c in _udpClients.Values) c.Dispose();
        _udpClients.Clear();
    }

    private void ParseAndRecordIncomingOSC(byte[] data, string remote)
    {
        var hex = Hex.Dump(data.Take(12));
        var nullIdx = Array.IndexOf(data, (byte)0);
        if (nullIdx > 0)
        {
            var addr = System.Text.Encoding.UTF8.GetString(data, 0, nullIdx);
            if (addr.StartsWith('/'))
            {
                var details = $"Remote: {remote}";
                var comma = Array.IndexOf(data, (byte)0x2C, nullIdx);
                if (comma > 0)
                {
                    var typeNull = Array.IndexOf(data, (byte)0, comma);
                    if (typeNull > comma) details += $" | Tags: {System.Text.Encoding.UTF8.GetString(data, comma, typeNull - comma)}";
                }
                RecordProtocolEvent(ProtocolEventType.OscIn, addr, details, hex, remote);
                return;
            }
        }
        string str;
        try { str = new System.Text.UTF8Encoding(false, true).GetString(data); }
        catch { str = $"Binary [{data.Length} bytes]"; }
        RecordProtocolEvent(ProtocolEventType.OscIn, "UDP PACKET", str, hex, remote);
    }

    private void ParseAndRecordIncomingArtNet(byte[] data, string remote)
    {
        if (data.Length < 18) return;
        byte[] header = { 0x41, 0x72, 0x74, 0x2D, 0x4E, 0x65, 0x74, 0x00 };
        if (!data.Take(8).SequenceEqual(header)) return;
        var opCode = data[8] | (data[9] << 8);
        if (opCode != 0x5000) return;
        var universe = data[14] | (data[15] << 8);
        var length = (data[16] << 8) | data[17];
        var dmx = data.Skip(18).Take(Math.Min(length, data.Length - 18));
        var first = string.Join(", ", dmx.Take(6));
        RecordProtocolEvent(ProtocolEventType.Dmx, $"ART-NET DMX RX (Univ {universe})", $"{length} Chans [{first}...]",
            Hex.Dump(data.Take(12)), remote);
    }

    private void ParseAndRecordIncomingSACN(byte[] data, string remote)
    {
        if (data.Length < 126) return;
        var universe = (data[113] << 8) | data[114];
        var priority = data[108];
        RecordProtocolEvent(ProtocolEventType.Dmx, $"sACN E1.31 RX (Univ {universe})", $"Priority: {priority} | Remote: {remote}",
            Hex.Dump(data.Take(12)), remote);
    }
}
