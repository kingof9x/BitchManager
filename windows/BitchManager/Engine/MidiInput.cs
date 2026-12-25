using System.IO;
using BitchManager.Models;
using BitchManager.Platform;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>Incoming hardware MIDI parser, the MIDI router, tap tempo and protocol-terminal helpers.</summary>
public sealed partial class BitchBoyEngine
{
    [ObservableProperty] private string _leftWingTab = "ROUTER";
    [ObservableProperty] private bool _midiThruEnabled = true;
    [ObservableProperty] private bool _virtualOutEnabled = true;
    [ObservableProperty] private bool _forwardUIInteractions = true;
    [ObservableProperty] private bool _forwardNotes = true;
    [ObservableProperty] private bool _forwardCCs = true;
    [ObservableProperty] private int _remapChannel;
    [ObservableProperty] private int _transposeSemitones;
    [ObservableProperty] private MIDIVelocityCurve _velocityCurve = MIDIVelocityCurve.Linear;
    [ObservableProperty] private int _txPacketCount;
    [ObservableProperty] private string _lastRoutedMessage = "READY // NO TX YET";
    [ObservableProperty] private List<string> _routerPacketHistory = new();
    [ObservableProperty] private double _tapTempoBPM = 120.0;
    private readonly List<DateTime> _lastTapTimes = new();
    private double _lastStreamUpdateTime;

    private static string Hex3(byte s, byte d1, byte d2) => $"{s:X2} {d1:X2} {d2:X2}";

    private void RecordMidiIn(bool isNoteOn, bool isNoteOff, bool isCC, byte status, byte d1, byte d2, string ch)
    {
        if (isNoteOn)
            RecordProtocolEvent(ProtocolEventType.MidiIn, $"NOTE ON #{d1} ({MidiText.NoteName(d1)})",
                $"Velocity: {d2} [{(int)Math.Round(d2 / 127.0 * 100, MidpointRounding.AwayFromZero)}%]", Hex3(status, d1, d2), ch);
        else if (isNoteOff)
            RecordProtocolEvent(ProtocolEventType.MidiIn, $"NOTE OFF #{d1} ({MidiText.NoteName(d1)})", "Velocity: 0", Hex3(status, d1, d2), ch);
        else if (isCC)
            RecordProtocolEvent(ProtocolEventType.MidiIn, $"CC #{d1}", $"Value: {d2}", Hex3(status, d1, d2), ch);
    }

    public void HandleMIDIMessage(byte status, byte data1, byte data2)
    {
        var channelNum = (status & 0x0F) + 1;
        if (SelectedMIDIInputChannel > 0 && channelNum != SelectedMIDIInputChannel) return;
        if (!HardwareInputActionsEnabled)
        {
            BlockedMIDIPacketsCount++;
            return;
        }
        var type = status & 0xF0;
        var isNoteOn = type == 0x90 && data2 > 0;
        var isNoteOff = type == 0x80 || (type == 0x90 && data2 == 0);
        var isCC = type == 0xB0;
        var isNote = type is 0x90 or 0x80;
        var ch = $"Ch:{channelNum}";
        int? found = isCC ? ControlIndexForCC(data1) : isNote ? ControlIndexForNote(data1) : null;
        if (found is not { } idx)
        {
            RoutedMIDIPacketsCount++;
            RecordMidiIn(isNoteOn, isNoteOff, isCC, status, data1, data2, ch);
            RouteIncomingMIDIToTargets(status, data1, data2, false);
            return;
        }
        if (!IsSectionEnabled(idx))
        {
            BlockedMIDIPacketsCount++;
            return;
        }
        RoutedMIDIPacketsCount++;
        RouteIncomingMIDIToTargets(status, data1, data2, true);
        RecordMidiIn(isNoteOn, isNoteOff, isCC, status, data1, data2, ch);
        SelectedIndex = idx;
        var c = Controls[idx];

        if (isNoteOn)
        {
            c.IsPressed = true;
            LastStreamMessage = $"[{c.Label}] ON #{data1} V:{data2}";
            Play(SoundEffect.KeyTap);
            if (HardwareFeedbackEnabled && HardwareLEDSyncEnabled)
            {
                switch (c.FeedbackMode)
                {
                    case FeedbackMode.Momentary:
                        c.CurrentLED = c.ActiveVelocity;
                        SendNoteOn(data1, c.ActiveVelocity);
                        break;
                    case FeedbackMode.Toggle:
                        c.ToggleLatched = !c.ToggleLatched;
                        var v = c.ToggleLatched ? c.ActiveVelocity : c.IdleVelocity;
                        c.CurrentLED = v;
                        SendNoteOn(data1, v);
                        break;
                    case FeedbackMode.StaticLED:
                        c.CurrentLED = c.IdleVelocity;
                        SendNoteOn(data1, c.IdleVelocity);
                        break;
                    case FeedbackMode.CustomVelocity:
                        c.CurrentLED = c.FeedbackCustomVelocity;
                        SendNoteOn(data1, c.FeedbackCustomVelocity);
                        break;
                    case FeedbackMode.EchoInbound:
                        var echo = BitchBoyHardwareColor.ClosestHardwareVelocity(data2);
                        c.CurrentLED = echo;
                        SendNoteOn(data1, echo);
                        break;
                }
            }
            NotifyControl(idx);
            ExecuteAction(c);
            if (idx < 49) TriggerReactiveKeyFX(idx);
            if (OscSendEnabled) SendOSCForControl(idx, true, data2);
        }
        else if (isNoteOff)
        {
            c.IsPressed = false;
            LastStreamMessage = $"[{c.Label}] OFF #{data1} V:0";
            if (OscSendEnabled) SendOSCForControl(idx, false, 0);
            if (HardwareFeedbackEnabled && HardwareLEDSyncEnabled && ActiveReactivePulses.Count == 0)
            {
                byte restore = c.FeedbackMode switch
                {
                    FeedbackMode.Toggle => c.ToggleLatched ? c.ActiveVelocity : c.IdleVelocity,
                    FeedbackMode.Disabled => c.CurrentLED,
                    _ => c.IdleVelocity,
                };
                c.CurrentLED = restore;
                if (c.FeedbackMode != FeedbackMode.Disabled)
                {
                    After(15, () =>
                    {
                        if (ActiveReactivePulses.Count == 0) SendNoteOn(data1, restore);
                    });
                }
            }
            NotifyControl(idx);
        }
        else if (isCC)
        {
            c.LiveValue = data2;
            _pendingLiveValues.Remove(idx);
            LiveValueChanged?.Invoke(idx, data2);
            NotifyControl(idx);
            var now = Now;
            if (now - _lastStreamUpdateTime > 0.04)
            {
                LastStreamMessage = $"[{c.Label}] CC #{data1} VAL:{data2}";
                _lastStreamUpdateTime = now;
            }
            if (CurrentFXMode == LEDFXMode.VuMeter && idx is >= 49 and < 57) UpdateVUMeterFaders();
            if (ArtNetMirrorHardwareFaders && idx is >= 49 and < 57)
            {
                var chs = (byte[])ArtNetChannels.Clone();
                chs[idx - 49] = (byte)Math.Clamp(data2 / 127.0 * 255.0 * GrandMasterLevel, 0, 255);
                ArtNetChannels = chs;
                SendThrottledArtNetFaderMirror();
            }
            if (OscSendEnabled) SendOSCForControl(idx, true, data2);
        }
    }

    // --- MIDI router --------------------------------------------------------------------------

    public void RouteIncomingMIDIToTargets(byte status, byte data1, byte data2, bool isFromHardware)
    {
        if (!MidiThruEnabled) return;
        if (isFromHardware && !HardwareMIDISendEnabled)
        {
            BlockedMIDIPacketsCount++;
            return;
        }
        var type = (byte)(status & 0xF0);
        var isNote = type is 0x90 or 0x80;
        var isCC = type == 0xB0;
        int? target = isCC ? ControlIndexForCC(data1) : isNote ? ControlIndexForNote(data1) : null;
        if (target is { } t && !IsSectionEnabled(t))
        {
            BlockedMIDIPacketsCount++;
            return;
        }
        if (isNote && !ForwardNotes) return;
        if (isCC && !ForwardCCs) return;

        var outChan = (byte)(RemapChannel == 0 ? status & 0x0F : (RemapChannel - 1) & 0x0F);
        var outStatus = (byte)(type | outChan);
        byte out1, out2;
        if (isNote)
        {
            out1 = (byte)Math.Clamp(data1 + TransposeSemitones, 0, 127);
            out2 = type == 0x90 && data2 > 0 ? VelocityCurve.Transform(data2) : data2;
        }
        else
        {
            out1 = data1;
            out2 = data2;
        }
        var bytes = new[] { outStatus, out1, out2 };
        if (VirtualOutEnabled) SendToVirtualOut(bytes);
        foreach (var tgt in AvailableOutputTargets)
        {
            if (!SelectedOutputNames.Contains(tgt.Name)) continue;
            if (isFromHardware && tgt.Name == _bitchBoyOutput) continue;
            SendToOutput(tgt.Name, bytes);
        }

        var nowDt = DateTime.Now;
        if (!isCC || (nowDt - _lastRoutedMessageUpdateTime).TotalSeconds >= 0.08)
        {
            _lastRoutedMessageUpdateTime = nowDt;
            TxPacketCount++;
            var chDisplay = outChan + 1;
            var hex = Hex3(outStatus, out1, out2);
            var desc = isCC ? $"CH{chDisplay} CC#{out1} = {out2}"
                : type == 0x90 && out2 > 0 ? $"CH{chDisplay} NOTE ON #{out1} V:{out2}"
                : $"CH{chDisplay} NOTE OFF #{out1}";
            LastRoutedMessage = $"{desc} [{hex}]";
            var hist = new List<string> { $"[{hex}] {desc}" };
            hist.AddRange(RouterPacketHistory.Take(15));
            RouterPacketHistory = hist;
        }
    }

    public void ToggleOutputTarget(string name)
    {
        var set = new HashSet<string>(SelectedOutputNames);
        if (!set.Remove(name)) set.Add(name);
        SelectedOutputNames = set;
    }

    public void SelectAllExternalOutputs()
    {
        var set = new HashSet<string>(SelectedOutputNames);
        foreach (var t in AvailableOutputTargets.Where(t => !t.IsHardwareBitchBoy)) set.Add(t.Name);
        SelectedOutputNames = set;
        Log($"Selected all {SelectedOutputNames.Count} external MIDI outputs");
    }

    public void SendTestNoteToOutputs()
    {
        byte[] chord = { 60, 64, 67, 72 };
        foreach (var n in chord) RouteIncomingMIDIToTargets(0x90, n, 110, false);
        Play(SoundEffect.PresetSwitch);
        Log("Sent Test C-Major Chord to routed MIDI outputs");
        After(350, () =>
        {
            foreach (var n in chord) RouteIncomingMIDIToTargets(0x80, n, 0, false);
        });
    }

    public void SendPanicAllNotesOffToOutputs()
    {
        for (byte ch = 0; ch < 16; ch++) RouteIncomingMIDIToTargets((byte)(0xB0 | ch), 123, 0, false);
        Log("Sent All-Notes-Off (CC 123) across Channels 1–16");
    }

    /// <summary>Windows stand-in for "Open Audio MIDI Setup": opens loopMIDI if installed, else its download page.</summary>
    public void OpenMIDISetupApp()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Tobias Erichsen", "loopMIDI", "loopMIDI.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tobias Erichsen", "loopMIDI", "loopMIDI.exe"),
        };
        var exe = candidates.FirstOrDefault(File.Exists);
        try
        {
            if (exe != null)
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true });
                Log("Opened loopMIDI");
            }
            else
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://www.tobias-erichsen.de/software/loopmidi.html") { UseShellExecute = true });
                Log("loopMIDI not found — opened its download page");
            }
        }
        catch { }
    }

    public void RegisterTapTempo()
    {
        var now = DateTime.Now;
        _lastTapTimes.Add(now);
        _lastTapTimes.RemoveAll(t => (now - t).TotalSeconds >= 4.0);
        if (_lastTapTimes.Count >= 2)
        {
            var intervals = new List<double>();
            for (var i = 1; i < _lastTapTimes.Count; i++) intervals.Add((_lastTapTimes[i] - _lastTapTimes[i - 1]).TotalSeconds);
            var avg = intervals.Average();
            if (avg > 0.15)
            {
                TapTempoBPM = Math.Clamp(Math.Round(60.0 / avg, MidpointRounding.AwayFromZero), 40.0, 240.0);
                FxSpeed = Math.Clamp(Math.Round(TapTempoBPM / 120.0 * 10.0, MidpointRounding.AwayFromZero) / 10.0, 0.4, 2.5);
                Log($"Tap Tempo: {(int)TapTempoBPM} BPM (FX Speed {FxSpeed:0.0}x)");
            }
        }
        Play(SoundEffect.KnobTick);
    }

    // --- Protocol terminal helpers -------------------------------------------------------------

    public void IncreaseTerminalFontSize() => SetTerminalFontSize(TerminalFontSize + 1.0);
    public void DecreaseTerminalFontSize() => SetTerminalFontSize(TerminalFontSize - 1.0);
    public void ResetTerminalFontSize() => SetTerminalFontSize(11.5);

    public void SetTerminalFontSize(double size)
    {
        TerminalFontSize = Math.Clamp(size, 8.5, 22.0);
        Prefs.Set(TerminalFontSizeKey, TerminalFontSize);
    }

    public void ExportProtocolLogsToClipboard()
    {
        FlushTelemetry();
        var text = string.Join("\n", Enumerable.Reverse(ProtocolEvents).Select(e =>
            $"[{e.Timestamp:HH:mm:ss.fff}] [{e.Type.RawValue()}] {e.ChannelOrTarget} {e.Command} | {e.Details} {(e.RawHex.Length == 0 ? "" : $"[{e.RawHex}]")}"));
        ClipboardHelper.SetText(text);
        Play(SoundEffect.PresetSwitch);
        Log($"Copied {ProtocolEvents.Count} protocol entries to clipboard");
    }

    public void InjectTestProtocolPacket(ProtocolEventType type = ProtocolEventType.OscIn)
    {
        Play(SoundEffect.KeyTap);
        switch (type)
        {
            case ProtocolEventType.MidiIn:
                RecordProtocolEvent(type, "NOTE ON #60 (C4)", "Vel: 127 [100%]", "90 3C 7F", "Ch:1"); break;
            case ProtocolEventType.MidiOut:
                RecordProtocolEvent(type, "CC #1 (MOD WHEEL)", "Value: 64 [50%]", "B0 01 40", "Ch:1"); break;
            case ProtocolEventType.OscIn:
                RecordProtocolEvent(type, "/qlab/cue/1/start", "Type: ,f | Arg: 1.0", "2F 71 6C 61 62", "127.0.0.1:53000"); break;
            case ProtocolEventType.OscOut:
                RecordProtocolEvent(type, "/live/track/1/volume", "Arg: 0.85", "2F 6C 69 76 65", $"{CustomOSCHost}:{CustomOSCPort}"); break;
            case ProtocolEventType.Dmx:
                RecordProtocolEvent(type, "ART-NET DMX DUMP", "Univ: 0 | Chans 1..8: [255, 128, 0, 255...]", "41 72 74 2D 4E 65 74", $"{ArtNetHost}:6454"); break;
            case ProtocolEventType.Msc:
                RecordProtocolEvent(type, "MSC GO", "Cue: 101.5 | Q-List: 1", "F0 7F 01 02 01 01 F7", "All Call"); break;
            default:
                RecordProtocolEvent(ProtocolEventType.Sys, "HEARTBEAT PING", "WinMM MIDI Engine Latency: 0.4ms", "", "System"); break;
        }
    }
}
