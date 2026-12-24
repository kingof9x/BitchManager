using System.Globalization;
using System.Net;
using System.Net.Sockets;
using BitchManager.Models;
using BitchManager.Protocols;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>OSC / Art-Net / sACN transmit, the MIDI→OSC mapping matrix, templates and rig master controls.</summary>
public sealed partial class BitchBoyEngine
{
    [ObservableProperty] private string _customOSCHost = "127.0.0.1";
    [ObservableProperty] private ushort _customOSCPort = 53000;
    [ObservableProperty] private string _customOSCAddress = "/cue/selected/start";
    [ObservableProperty] private string _customOSCArgType = "NONE";
    [ObservableProperty] private string _customOSCArgValue = "1.0";

    [ObservableProperty] private string _artNetHost = "127.0.0.1";
    [ObservableProperty] private ushort _artNetPort = 6454;
    [ObservableProperty] private ushort _artNetUniverse;
    [ObservableProperty] private byte[] _artNetChannels = new byte[512];
    [ObservableProperty] private byte _artNetSequence;
    [ObservableProperty] private bool _artNetMirrorLEDs;

    [ObservableProperty] private string _sacnHost = "";
    [ObservableProperty] private ushort _sacnPort = 5568;
    [ObservableProperty] private ushort _sacnUniverse = 1;
    [ObservableProperty] private byte _sacnPriority = 100;
    [ObservableProperty] private byte[] _sacnChannels = new byte[512];
    [ObservableProperty] private byte _sacnSequence;

    [ObservableProperty] private string _showControlSubTab = "OSC";
    [ObservableProperty] private string _oscStudioMode = "MAPPINGS";
    [ObservableProperty] private bool _oscHardwareBroadcastEnabled;
    [ObservableProperty] private bool _artNetMirrorHardwareFaders;
    [ObservableProperty] private double _grandMasterLevel = 1.0;
    [ObservableProperty] private bool _isBlackoutActive;

    [ObservableProperty] private bool _midiToOSCMappingActive = true;
    [ObservableProperty] private string _midiToOSCFilter = "ALL";
    [ObservableProperty] private string _midiToOSCSearchText = "";

    private readonly Dictionary<string, UdpClient> _udpClients = new();
    private DateTime _lastArtNetMirrorTime = DateTime.MinValue;
    private bool _artNetMirrorPending;

    // --- Art-Net ------------------------------------------------------------------------------

    public void SendArtNetDMX(string host, ushort universe, byte[] channels)
    {
        RecordProtocolEvent(ProtocolEventType.Dmx, "ART-NET DMX DUMP", $"Univ: {universe} | {channels.Length} Chans",
            "41 72 74 2D 4E 65 74", $"{host}:{ArtNetPort}");
        var packet = ArtNetPacketBuilder.BuildDMXPacket(universe, channels, ArtNetSequence);
        ArtNetSequence = unchecked((byte)(ArtNetSequence + 1));
        SendUDP(packet, host, ArtNetPort, "Art-Net");
        Log($"Art-Net DMX -> {host}:{ArtNetPort} Univ:{universe} (512 Ch)");
    }

    public void SendArtNetFullRig() => SendArtNetDMX(ArtNetHost, ArtNetUniverse, Enumerable.Repeat((byte)255, 512).ToArray());
    public void SendArtNetBlackout() => SendArtNetDMX(ArtNetHost, ArtNetUniverse, new byte[512]);

    public void SendArtNetRGBChase() => SendArtNetDMX(ArtNetHost, ArtNetUniverse, RgbChase());

    private static byte[] RgbChase()
    {
        var chs = new byte[512];
        for (var i = 0; i < 16; i++)
        {
            chs[i * 3] = 255;
            chs[i * 3 + 1] = 128;
            chs[i * 3 + 2] = 0;
        }
        return chs;
    }

    // --- sACN ---------------------------------------------------------------------------------

    public void SendSACNDMX(string host, ushort universe, byte priority, byte[] channels)
    {
        var packet = SACNPacketBuilder.BuildDMXPacket(universe, channels, SacnSequence, priority);
        SacnSequence = unchecked((byte)(SacnSequence + 1));
        var trimmed = host.Trim();
        var target = trimmed.Length == 0 ? $"239.255.{(universe >> 8) & 0xFF}.{universe & 0xFF}" : trimmed;
        RecordProtocolEvent(ProtocolEventType.Dmx, "sACN E1.31 DMX DUMP", $"Univ: {universe} | Pri: {priority} | {channels.Length} Chans",
            "41 53 43 2D 45 31 2E 31 37", $"{target}:{SacnPort}");
        SendUDP(packet, target, SacnPort, "sACN");
        Log($"sACN E1.31 -> {target}:{SacnPort} Univ:{universe} Pri:{priority} (512 Ch)");
    }

    public void SendSACNFullRig() => SendSACNDMX(SacnHost, SacnUniverse, SacnPriority, Enumerable.Repeat((byte)255, 512).ToArray());
    public void SendSACNBlackout() => SendSACNDMX(SacnHost, SacnUniverse, SacnPriority, new byte[512]);
    public void SendSACNRGBChase() => SendSACNDMX(SacnHost, SacnUniverse, SacnPriority, RgbChase());

    // --- OSC ----------------------------------------------------------------------------------

    public void SendCustomOSC(string host, ushort port, string address, string argType, string argValue)
    {
        var valStr = argType == "NONE" ? "" : $" [{argType}: {argValue}]";
        var hexSample = Hex.Dump(System.Text.Encoding.UTF8.GetBytes(address).Take(8));
        RecordProtocolEvent(ProtocolEventType.OscOut, address, $"Target: {host}:{port}{valStr}", hexSample, $"{host}:{port}");
        var packet = OSCPacketBuilder.BuildMessage(address, argType, argValue);
        SendUDP(packet, host, port, "OSC");
        Log($"OSC UDP -> {host}:{port} {address}{valStr}");
    }

    public void SendCustomOSC(string host, ushort port, string address, OSCArgumentType argType, string argValue = "") =>
        SendCustomOSC(host, port, address, argType.RawValue(), argValue);

    /// <summary>Pooled UDP transmit: one socket per host:port, dropped and recreated on error.</summary>
    private void SendUDP(byte[] packet, string host, ushort port, string protocolName)
    {
        if (port == 0 || string.IsNullOrWhiteSpace(host)) return;
        var key = $"{host}:{port}";
        try
        {
            if (!_udpClients.TryGetValue(key, out var client))
            {
                client = new UdpClient();
                client.EnableBroadcast = true;
                if (IPAddress.TryParse(host, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    var first = ip.GetAddressBytes()[0];
                    if (first is >= 224 and <= 239)
                        client.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 8);
                }
                client.Connect(host, port);
                _udpClients[key] = client;
            }
            client.Send(packet, packet.Length);
        }
        catch (Exception ex)
        {
            if (_udpClients.Remove(key, out var dead)) dead.Dispose();
            Log($"{protocolName} send error: {ex.Message}");
        }
    }

    // --- MIDI → OSC mapping matrix --------------------------------------------------------------

    public List<int> FilteredControlIndices()
    {
        IEnumerable<int> indices = Enumerable.Range(0, Controls.Count);
        if (Raw.Parse<HardwareSection>(MidiToOSCFilter) is { } sec)
            indices = indices.Where(i => sec.Contains(i));
        var query = MidiToOSCSearchText.Trim().ToLowerInvariant();
        if (query.Length > 0)
        {
            indices = indices.Where(i =>
            {
                var c = Controls[i];
                return c.Label.ToLowerInvariant().Contains(query) || c.CustomName.ToLowerInvariant().Contains(query) ||
                       c.Zone.ToLowerInvariant().Contains(query) || c.OscAddress.ToLowerInvariant().Contains(query) ||
                       c.Number.ToString().Contains(query);
            });
        }
        return indices.ToList();
    }

    public void SendOSCForControl(int index, bool isPress = true, byte? liveVal = null)
    {
        if (!MidiToOSCMappingActive || index < 0 || index >= Controls.Count || !IsSectionEnabled(index)) return;
        var item = Controls[index];
        if (!item.OscEnabled && item.ActionType != ActionType.Osc) return;
        var host = item.OscHost.Trim().Length == 0 ? CustomOSCHost : item.OscHost.Trim();
        var port = item.OscPort == 0 ? CustomOSCPort : item.OscPort;
        var addr = item.OscAddress.Trim();
        var isAnalog = item.Kind != ControlKind.Key;
        if (addr.Length == 0)
            addr = isAnalog ? $"/bitchboy/fader/{Math.Max(1, index - 48)}" : $"/bitchboy/key/{index + 1}";
        if (!addr.StartsWith('/')) addr = "/" + addr;

        if (isPress)
        {
            if (isAnalog)
            {
                var raw = liveVal ?? item.LiveValue;
                var norm = raw / 127.0;
                var scaled = item.OscMinVal + norm * (item.OscMaxVal - item.OscMinVal);
                switch (item.OscArgType)
                {
                    case "INT":
                        SendCustomOSC(host, port, addr, "INT", ((int)Math.Round(scaled, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture));
                        break;
                    case "NONE":
                        SendCustomOSC(host, port, addr, "NONE", "");
                        break;
                    case "STRING":
                        SendCustomOSC(host, port, addr, "STRING", item.OscArgValue);
                        break;
                    default:
                        SendCustomOSC(host, port, addr, "FLOAT", scaled.ToString("0.000", CultureInfo.InvariantCulture));
                        break;
                }
            }
            else
            {
                switch (item.OscArgType)
                {
                    case "BOOLEAN":
                        SendCustomOSC(host, port, addr, "BOOLEAN_TRUE", "1");
                        break;
                    case "INT":
                        var rawV = liveVal ?? item.ActiveVelocity;
                        SendCustomOSC(host, port, addr, "INT", item.OscArgValue.Trim().Length == 0 ? rawV.ToString() : item.OscArgValue);
                        break;
                    case "FLOAT":
                        SendCustomOSC(host, port, addr, "FLOAT", item.OscArgValue.Trim().Length == 0 ? "1.0" : item.OscArgValue);
                        break;
                    case "STRING":
                        SendCustomOSC(host, port, addr, "STRING", item.OscArgValue);
                        break;
                    default:
                        SendCustomOSC(host, port, addr, "NONE", "");
                        break;
                }
            }
        }
        else if (item.OscSendRelease)
        {
            switch (item.OscArgType)
            {
                case "BOOLEAN":
                    SendCustomOSC(host, port, addr, "BOOLEAN_FALSE", "0");
                    break;
                case "INT":
                    SendCustomOSC(host, port, addr, "INT", item.OscReleaseVal.Trim().Length == 0 ? "0" : item.OscReleaseVal);
                    break;
                case "FLOAT":
                    SendCustomOSC(host, port, addr, "FLOAT", item.OscReleaseVal.Trim().Length == 0 ? "0.0" : item.OscReleaseVal);
                    break;
            }
        }
    }

    public void ApplyOSCAutoMapTemplate()
    {
        for (var i = 0; i < Controls.Count; i++)
        {
            var c = Controls[i];
            c.OscEnabled = true;
            c.OscHost = CustomOSCHost;
            c.OscPort = CustomOSCPort;
            if (i < 49)
            {
                c.OscAddress = $"/bitchboy/key/{i + 1}";
                c.OscArgType = "FLOAT";
                c.OscArgValue = "1.0";
                c.OscSendRelease = true;
                c.OscReleaseVal = "0.0";
            }
            else
            {
                c.OscAddress = i < 57 ? $"/bitchboy/fader/{i - 48}" : i < 61 ? $"/bitchboy/fader/h/{i - 56}" : $"/bitchboy/knob/{i - 60}";
                c.OscArgType = "FLOAT";
                c.OscMinVal = 0.0;
                c.OscMaxVal = 1.0;
            }
        }
        NotifyControls();
        Log("OSC Auto-Map Template Applied: All 65 controls configured with standard /bitchboy endpoints");
        Play(SoundEffect.PresetSwitch);
    }

    private static void SetOsc(ControlItem c, string name, string addr, string type = "NONE")
    {
        c.CustomName = name;
        c.OscAddress = addr;
        c.OscArgType = type;
    }

    public void ApplyOSCQLabTemplate()
    {
        CustomOSCPort = 53000;
        for (var i = 0; i < Controls.Count; i++)
        {
            var c = Controls[i];
            c.OscEnabled = true;
            c.OscHost = CustomOSCHost;
            c.OscPort = 53000;
            if (i < 32)
            {
                SetOsc(c, $"Cue {i + 1}", $"/cue/{i + 1}/start");
                c.OscSendRelease = false;
            }
            else if (i == 32) SetOsc(c, "QLab GO", "/go");
            else if (i == 33) SetOsc(c, "Panic All", "/panic");
            else if (i == 34) SetOsc(c, "Hard Stop", "/hardStop");
            else if (i == 35) SetOsc(c, "Pause", "/pause");
            else if (i == 36) SetOsc(c, "Resume", "/resume");
            else if (i == 37) SetOsc(c, "Prev Cue", "/previous");
            else if (i == 38) SetOsc(c, "Next Cue", "/next");
            else if (i == 39) SetOsc(c, "Reset", "/reset");
            else if (i < 49) SetOsc(c, $"Cue Pad {i - 39}", $"/cue/{i - 39}/start");
            else if (i < 57)
            {
                SetOsc(c, $"Cue {i - 48} Vol", $"/cue/{i - 48}/sliderLevel/1", "FLOAT");
                c.OscMinVal = -60.0;
                c.OscMaxVal = 12.0;
            }
            else if (i < 61)
            {
                SetOsc(c, $"Aux {i - 56}", $"/cue/selected/level/{i - 56}", "FLOAT");
                c.OscMinVal = 0.0;
                c.OscMaxVal = 1.0;
            }
            else
            {
                SetOsc(c, "Master Level", "/masterVolume", "FLOAT");
                c.OscMinVal = 0.0;
                c.OscMaxVal = 1.0;
            }
        }
        NotifyControls();
        Log("QLab OSC Template Applied: Port 53000, 32 Cues, Transport Keys & 8 Volume Faders");
        Play(SoundEffect.PresetSwitch);
    }

    public void ApplyOSCResolumeTemplate()
    {
        CustomOSCPort = 7000;
        for (var i = 0; i < Controls.Count; i++)
        {
            var c = Controls[i];
            c.OscEnabled = true;
            c.OscHost = CustomOSCHost;
            c.OscPort = 7000;
            if (i < 32)
            {
                var layer = i % 4 + 1;
                var clip = i / 4 + 1;
                SetOsc(c, $"L{layer} C{clip}", $"/composition/layers/{layer}/clips/{clip}/connect", "INT");
                c.OscArgValue = "1";
            }
            else if (i is >= 49 and < 57)
            {
                SetOsc(c, $"Layer {i - 48} Opacity", $"/composition/layers/{i - 48}/video/opacity", "FLOAT");
                c.OscMinVal = 0.0;
                c.OscMaxVal = 1.0;
            }
            else if (i >= 61)
            {
                SetOsc(c, "Master Opacity", "/composition/master", "FLOAT");
                c.OscMinVal = 0.0;
                c.OscMaxVal = 1.0;
            }
        }
        NotifyControls();
        Log("Resolume OSC Template Applied: Port 7000, Clip Grid Matrix & Layer Opacity Faders");
        Play(SoundEffect.PresetSwitch);
    }

    public void ApplyOSCEosTemplate()
    {
        CustomOSCPort = 8000;
        for (var i = 0; i < Controls.Count; i++)
        {
            var c = Controls[i];
            c.OscEnabled = true;
            c.OscHost = CustomOSCHost;
            c.OscPort = 8000;
            if (i < 32) SetOsc(c, $"EOS Key {i + 1}", $"/eos/key/{i + 1}");
            else if (i == 32) SetOsc(c, "EOS GO", "/eos/key/go_0");
            else if (i == 33) SetOsc(c, "EOS Stop", "/eos/key/stop");
            else if (i is >= 49 and < 57)
            {
                SetOsc(c, $"Submaster {i - 48}", $"/eos/fader/1/{i - 48}", "FLOAT");
                c.OscMinVal = 0.0;
                c.OscMaxVal = 1.0;
            }
        }
        NotifyControls();
        Log("ETC EOS OSC Template Applied: Port 8000, Go/Stop & Submaster Faders");
        Play(SoundEffect.PresetSwitch);
    }

    public void ClearAllOSCMappings()
    {
        foreach (var c in Controls)
        {
            c.OscEnabled = false;
            c.OscAddress = "";
            c.CustomName = "";
        }
        NotifyControls();
        Log("All MIDI to OSC Mappings Cleared");
        Play(SoundEffect.KeyTap);
    }

    public void ToggleAllOSCMappings(bool enabled)
    {
        foreach (var c in Controls) c.OscEnabled = enabled;
        NotifyControls();
        Log($"All MIDI to OSC Mappings: {(enabled ? "ENABLED" : "DISABLED")}");
        Play(SoundEffect.KnobTick);
    }

    // --- Rig master controls ------------------------------------------------------------------

    public void PanicBlackoutAll()
    {
        IsBlackoutActive = true;
        SendArtNetBlackout();
        SendSACNBlackout();
        SendMSCBroadcast(MSCCommand.AllOff, "", "", 127);
        SendCustomOSC(CustomOSCHost, CustomOSCPort, "/panic", "NONE", "");
        SendPanicAllNotesOffToOutputs();
        SetZoneLEDs(0, 49, 0);
        Play(SoundEffect.HardwareDisconnected);
        Log("PANIC BLACKOUT EXECUTED: All Lighting, Audio, MSC & MIDI Silenced");
    }

    public void ToggleBlackout()
    {
        IsBlackoutActive = !IsBlackoutActive;
        if (IsBlackoutActive)
        {
            PanicBlackoutAll();
        }
        else
        {
            SendArtNetFullRig();
            SendSACNFullRig();
            Play(SoundEffect.PresetSwitch);
            Log("Blackout Disengaged — Restored Rig Levels");
        }
    }

    public void FlashRigMomentary()
    {
        Play(SoundEffect.PresetSwitch);
        var saved = GrandMasterLevel;
        GrandMasterLevel = 1.0;
        SendArtNetFullRig();
        SendSACNFullRig();
        SetZoneLEDs(0, 49, 3);
        After(300, () =>
        {
            GrandMasterLevel = saved;
            if (IsBlackoutActive)
            {
                SendArtNetBlackout();
                SendSACNBlackout();
                SetZoneLEDs(0, 49, 0);
            }
            else
            {
                SendArtNetFullRig();
            }
        });
    }

    public void SetGrandMaster(double level)
    {
        GrandMasterLevel = Math.Clamp(level, 0.0, 1.0);
        var chs = (byte[])ArtNetChannels.Clone();
        for (var i = 0; i < 8; i++)
        {
            var baseVal = Controls[49 + i].LiveValue * 2.0;
            chs[i] = (byte)Math.Clamp(baseVal * GrandMasterLevel, 0, 255);
        }
        ArtNetChannels = chs;
        SendThrottledArtNetFaderMirror();
    }

    /// <summary>Art-Net fader mirror capped at 40 Hz with a trailing send so the final position always goes out.</summary>
    private void SendThrottledArtNetFaderMirror()
    {
        var now = DateTime.Now;
        if ((now - _lastArtNetMirrorTime).TotalSeconds >= 1.0 / 40.0)
        {
            _artNetMirrorPending = false;
            _lastArtNetMirrorTime = now;
            SendArtNetDMX(ArtNetHost, ArtNetUniverse, ArtNetChannels);
        }
        else if (!_artNetMirrorPending)
        {
            _artNetMirrorPending = true;
            After(25, () =>
            {
                if (!_artNetMirrorPending) return;
                _artNetMirrorPending = false;
                _lastArtNetMirrorTime = DateTime.Now;
                SendArtNetDMX(ArtNetHost, ArtNetUniverse, ArtNetChannels);
            });
        }
    }
}
