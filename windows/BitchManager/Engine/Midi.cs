using System.Windows.Threading;
using BitchManager.Models;
using BitchManager.Platform;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>Hardware discovery, MIDI transmit, hardware mute matrix, MSC and inbound external MIDI.</summary>
public sealed partial class BitchBoyEngine
{
    /// <summary>Name of the WinMM output that is the physical BitchBoy (null when unplugged).</summary>
    private string? _bitchBoyOutput;
    private DispatcherTimer? _watchdogTimer;
    private readonly List<byte> _inboundSysExBuffer = new();

    [ObservableProperty] private List<MIDIOutputTarget> _availableOutputTargets = new();
    [ObservableProperty] private HashSet<string> _selectedOutputNames = new();
    [ObservableProperty] private List<string> _availableInputSources = new();
    // Windows: WinMM ports are single-client, so by default only the BitchBoy (and the loopMIDI virtual in) are opened,
    // leaving every other device free for DAWs. The Mac default is "ALL".
    [ObservableProperty] private string _selectedMIDIInputDevice = "AUTO";
    [ObservableProperty] private int _selectedMIDIInputChannel;
    /// <summary>Windows-only: whether the loopMIDI ports for the virtual bus exist.</summary>
    [ObservableProperty] private bool _virtualOutPortFound;
    [ObservableProperty] private bool _virtualInPortFound;
    /// <summary>Windows-only: inputs that another app holds open (WinMM inputs are single-client).</summary>
    [ObservableProperty] private List<string> _busyInputs = new();

    // --- Hardware MIDI I/O & mute matrix --------------------------------------------------------
    [ObservableProperty] private bool _hardwareMIDISendEnabled = true;
    [ObservableProperty] private bool _hardwareInputActionsEnabled = true;
    [ObservableProperty] private bool _qwertyKeybindsEnabled = true;
    [ObservableProperty] private bool _keyGridMIDISendEnabled = true;
    [ObservableProperty] private bool _keyStripMIDISendEnabled = true;
    [ObservableProperty] private bool _keypadMIDISendEnabled = true;
    [ObservableProperty] private bool _verticalFadersMIDISendEnabled = true;
    [ObservableProperty] private bool _horizontalFadersMIDISendEnabled = true;
    [ObservableProperty] private bool _rotaryKnobsMIDISendEnabled = true;
    [ObservableProperty] private bool _hardwareLEDSyncEnabled = true;
    [ObservableProperty] private bool _oscSendEnabled = true;
    [ObservableProperty] private bool _artNetSendEnabled = true;
    [ObservableProperty] private bool _sacnSendEnabled = true;
    [ObservableProperty] private bool _uiClickSoundEnabled = true;
    [ObservableProperty] private int _blockedMIDIPacketsCount;
    [ObservableProperty] private int _routedMIDIPacketsCount;

    private DateTime _lastRoutedMessageUpdateTime = DateTime.MinValue;
    private DateTime _lastProtocolEventLogTime = DateTime.MinValue;

    partial void OnHardwareMIDISendEnabledChanged(bool value)
    {
        if (_suppressPersist) return;
        Prefs.Set("bb_hw_midi_send_enabled", value);
        if (value) HardwareInputActionsEnabled = true;
    }

    partial void OnHardwareInputActionsEnabledChanged(bool value) { if (!_suppressPersist) Prefs.Set("bb_hw_input_actions_enabled", value); }
    partial void OnQwertyKeybindsEnabledChanged(bool value) { if (!_suppressPersist) Prefs.Set("bb_hw_qwerty_enabled", value); }

    partial void OnKeyGridMIDISendEnabledChanged(bool value)
    {
        if (_suppressPersist) return;
        Prefs.Set("bb_keygrid_midi_send", value);
        SetSectionBlackout("keyGrid", value);
        if (value) HardwareInputActionsEnabled = true;
    }

    partial void OnKeyStripMIDISendEnabledChanged(bool value)
    {
        if (_suppressPersist) return;
        Prefs.Set("bb_keystrip_midi_send", value);
        SetSectionBlackout("keyStrip", value);
        if (value) HardwareInputActionsEnabled = true;
    }

    partial void OnKeypadMIDISendEnabledChanged(bool value)
    {
        if (_suppressPersist) return;
        Prefs.Set("bb_keypad_midi_send", value);
        SetSectionBlackout("keypad", value);
        if (value) HardwareInputActionsEnabled = true;
    }

    partial void OnVerticalFadersMIDISendEnabledChanged(bool value)
    {
        if (_suppressPersist) return;
        Prefs.Set("bb_vfaders_midi_send", value);
        if (value) HardwareInputActionsEnabled = true;
    }

    partial void OnHorizontalFadersMIDISendEnabledChanged(bool value)
    {
        if (_suppressPersist) return;
        Prefs.Set("bb_hfaders_midi_send", value);
        if (value) HardwareInputActionsEnabled = true;
    }

    partial void OnRotaryKnobsMIDISendEnabledChanged(bool value)
    {
        if (_suppressPersist) return;
        Prefs.Set("bb_knobs_midi_send", value);
        if (value) HardwareInputActionsEnabled = true;
    }

    partial void OnHardwareLEDSyncEnabledChanged(bool value) { if (!_suppressPersist) Prefs.Set("bb_hw_led_sync_enabled", value); }
    partial void OnOscSendEnabledChanged(bool value) { if (!_suppressPersist) Prefs.Set("bb_osc_send_enabled", value); }
    partial void OnArtNetSendEnabledChanged(bool value) { if (!_suppressPersist) Prefs.Set("bb_artnet_send_enabled", value); }
    partial void OnSacnSendEnabledChanged(bool value) { if (!_suppressPersist) Prefs.Set("bb_sacn_send_enabled", value); }
    partial void OnUiClickSoundEnabledChanged(bool value) { if (!_suppressPersist) Prefs.Set("bb_ui_click_sound", value); }

    private void LoadHardwareMuteSettings()
    {
        HardwareMIDISendEnabled = Prefs.Bool("bb_hw_midi_send_enabled", true);
        HardwareInputActionsEnabled = Prefs.Bool("bb_hw_input_actions_enabled", true);
        QwertyKeybindsEnabled = Prefs.Bool("bb_hw_qwerty_enabled", true);
        KeyGridMIDISendEnabled = Prefs.Bool("bb_keygrid_midi_send", true);
        KeyStripMIDISendEnabled = Prefs.Bool("bb_keystrip_midi_send", true);
        KeypadMIDISendEnabled = Prefs.Bool("bb_keypad_midi_send", true);
        VerticalFadersMIDISendEnabled = Prefs.Bool("bb_vfaders_midi_send", true);
        HorizontalFadersMIDISendEnabled = Prefs.Bool("bb_hfaders_midi_send", true);
        RotaryKnobsMIDISendEnabled = Prefs.Bool("bb_knobs_midi_send", true);
        HardwareLEDSyncEnabled = Prefs.Bool("bb_hw_led_sync_enabled", true);
        OscSendEnabled = Prefs.Bool("bb_osc_send_enabled", true);
        ArtNetSendEnabled = Prefs.Bool("bb_artnet_send_enabled", true);
        SacnSendEnabled = Prefs.Bool("bb_sacn_send_enabled", true);
        UiClickSoundEnabled = Prefs.Bool("bb_ui_click_sound", true);
    }

    public bool IsSectionEnabled(int index)
    {
        var section = HardwareSectionExt.SectionFor(index);
        if (section == null) return true;
        return section.Value switch
        {
            HardwareSection.Grid8x4 => KeyGridMIDISendEnabled,
            HardwareSection.Strip1x8 => KeyStripMIDISendEnabled,
            HardwareSection.Keypad3x3 => KeypadMIDISendEnabled,
            HardwareSection.VerticalFaders => VerticalFadersMIDISendEnabled,
            HardwareSection.HorizontalFaders => HorizontalFadersMIDISendEnabled,
            _ => RotaryKnobsMIDISendEnabled,
        };
    }

    public int? ControlIndexForNote(byte note)
    {
        if (note < 128 && BitchBoyKeyMap.NoteToIndex[note] >= 0) return BitchBoyKeyMap.NoteToIndex[note];
        var i = Controls.FindIndex(c => c.Kind == ControlKind.Key && c.Number == note);
        return i >= 0 ? i : null;
    }

    public int? ControlIndexForCC(byte cc)
    {
        if (cc < 128 && BitchBoyKeyMap.CcToIndex[cc] >= 0) return BitchBoyKeyMap.CcToIndex[cc];
        var i = Controls.FindIndex(c => c.Kind != ControlKind.Key && c.Number == cc);
        return i >= 0 ? i : null;
    }

    public void SetSectionBlackout(HardwareSection section, bool enabled) => SetSectionBlackout(section.RawValue(), enabled);

    public void SetSectionBlackout(string section, bool enabled)
    {
        IEnumerable<int> indices = section switch
        {
            "keyGrid" or "GRID" => Enumerable.Range(0, 32),
            "keyStrip" or "STRIP" => Enumerable.Range(32, 8),
            "keypad" or "PAD" => Enumerable.Range(40, 9),
            "all" => Enumerable.Range(0, 49),
            _ => Enumerable.Empty<int>(),
        };
        var batch = new List<(byte, byte)>();
        foreach (var idx in indices)
        {
            if (idx >= Controls.Count) continue;
            var c = Controls[idx];
            if (!enabled)
            {
                c.CurrentLED = 0;
                c.IsPressed = false;
                batch.Add((c.Number, 0));
            }
            else
            {
                byte restore = c.FeedbackMode switch
                {
                    FeedbackMode.Toggle => c.ToggleLatched ? c.ActiveVelocity : c.IdleVelocity,
                    FeedbackMode.Disabled => 0,
                    _ => c.IdleVelocity,
                };
                c.CurrentLED = restore;
                c.IsPressed = false;
                batch.Add((c.Number, restore));
            }
        }
        NotifyControls();
        if (batch.Count > 0) SendBatchNoteOn(batch);
    }

    private void SetAllSectionFlags(bool value)
    {
        KeyGridMIDISendEnabled = value;
        KeyStripMIDISendEnabled = value;
        KeypadMIDISendEnabled = value;
        VerticalFadersMIDISendEnabled = value;
        HorizontalFadersMIDISendEnabled = value;
        RotaryKnobsMIDISendEnabled = value;
    }

    public void ApplyProfileHotkeysOnly()
    {
        HardwareMIDISendEnabled = false;
        QwertyKeybindsEnabled = true;
        HardwareInputActionsEnabled = true;
        SetAllSectionFlags(true);
        SetSectionBlackout("all", true);
        Play(SoundEffect.KeyTap);
        Log("Switched Profile: HOTKEYS ONLY (MIDI Muted - No Keybind Conflicts)");
    }

    public void ApplyProfileDAWMIDIOnly()
    {
        HardwareMIDISendEnabled = true;
        QwertyKeybindsEnabled = false;
        HardwareInputActionsEnabled = true;
        SetAllSectionFlags(true);
        SetSectionBlackout("all", true);
        Play(SoundEffect.KnobTick);
        Log("Switched Profile: DAW / MIDI ONLY (Hotkeys Muted)");
    }

    public void ApplyProfileHybrid()
    {
        HardwareMIDISendEnabled = true;
        QwertyKeybindsEnabled = true;
        HardwareInputActionsEnabled = true;
        SetAllSectionFlags(true);
        SetSectionBlackout("all", true);
        Play(SoundEffect.KnobTick);
        Log("Switched Profile: HYBRID (All MIDI & Hotkeys Active)");
    }

    public void ApplyProfilePanicMute()
    {
        HardwareMIDISendEnabled = false;
        QwertyKeybindsEnabled = false;
        HardwareInputActionsEnabled = false;
        SetAllSectionFlags(false);
        SetSectionBlackout("all", false);
        Play(SoundEffect.KeyTap);
        Log("Switched Profile: PANIC MUTE (All Hardware Out Muted & Blacked Out)");
    }

    public void UnmuteAllInputs()
    {
        HardwareMIDISendEnabled = true;
        HardwareInputActionsEnabled = true;
        QwertyKeybindsEnabled = true;
        SetAllSectionFlags(true);
        MidiThruEnabled = true;
        ForwardNotes = true;
        ForwardCCs = true;
        ForwardUIInteractions = true;
        VirtualOutEnabled = true;
        SetSectionBlackout("all", true);
        BlockedMIDIPacketsCount = 0;
        if (SoundPack == SoundPack.Mute) SoundPack = SoundPack.Arcade8Bit;
        UiClickSoundEnabled = true;
        Play(SoundEffect.KeyTap);
        Log("Switched Profile: UNMUTE ALL (All Hardware, Sliders, Knobs & MIDI Routing Active)");
    }

    public void ToggleMasterHardwareMIDISend()
    {
        HardwareMIDISendEnabled = !HardwareMIDISendEnabled;
        if (HardwareMIDISendEnabled) HardwareInputActionsEnabled = true;
        Play(SoundEffect.KnobTick);
        Log(HardwareMIDISendEnabled ? "Hardware MIDI Send: ENABLED" : "Hardware MIDI Send: MUTED");
    }

    // --- Setup & discovery --------------------------------------------------------------------

    private void SetupMidi()
    {
        _midi.ShortMessage += (src, s, d1, d2) => UI.BeginInvoke(() => OnHardwareShortMessage(src, s, d1, d2));
        _midi.SysEx += (_, bytes) => UI.BeginInvoke(() => HandleIncomingSysExBytes(bytes));
        _midi.VirtualInMessage += (s, d1, d2) => UI.BeginInvoke(() => HandleInboundExternalMIDI(s, d1, d2));
        _midi.VirtualInSysEx += bytes => UI.BeginInvoke(() => HandleIncomingSysExBytes(bytes));
        ScanForBitchBoy();
    }

    private void StartHardwareWatchdog()
    {
        _watchdogTimer = new DispatcherTimer(DispatcherPriority.Background, UI) { Interval = TimeSpan.FromSeconds(2) };
        _watchdogTimer.Tick += (_, _) => ScanForBitchBoy();
        _watchdogTimer.Start();
    }

    private void OnHardwareShortMessage(string source, byte status, byte d1, byte d2)
    {
        // Messages from the physical BitchBoy (or any other selected input) go through the main handler.
        HandleMIDIMessage(status, d1, d2);
    }

    public static bool IsRealBitchBoy(string name)
    {
        var n = name.ToLowerInvariant();
        if (n.Contains("bitchboy virtual out") || n.Contains("bitchboy virtual in") || n.Contains("virtual out") ||
            n.Contains("virtual in") || n.Contains("bitchmanager") || n.Contains("simulated"))
            return false;
        string[] software =
        {
            "qlab", "iac", "network", "session", "ableton", "logic", "mainstage", "pro tools", "reaper", "bitwig",
            "fl studio", "cubase", "garageband", "traktor", "serato", "rekordbox", "resolume", "loopmidi", "loopbe",
        };
        if (software.Any(n.Contains)) return false;
        return n.Contains("bitchboy") || n.Contains("bitch boy") || n.Contains("block system");
    }

    public void ScanForBitchBoy()
    {
        List<string> outputs, inputs;
        try
        {
            outputs = MidiService.OutputNames();
            inputs = MidiService.InputNames();
        }
        catch
        {
            return;
        }

        var found = false;
        string? targetDest = null;
        var targetName = "Unplugged";
        foreach (var o in outputs)
        {
            if (MidiService.IsVirtualName(o)) continue;
            if (IsRealBitchBoy(o))
            {
                targetDest = o;
                targetName = o;
                found = true;
                break;
            }
        }

        var discovered = new List<string>();
        var wanted = new HashSet<string>();
        foreach (var s in inputs)
        {
            if (MidiService.IsVirtualOut(s)) continue; // never listen to our own output bus
            if (MidiService.IsVirtualIn(s))
            {
                wanted.Add(s); // DAWs → BitchManager
                continue;
            }
            if (!discovered.Contains(s)) discovered.Add(s);
            var isBB = IsRealBitchBoy(s);
            if (isBB && !found)
            {
                targetName = s;
                found = true;
            }
            var shouldConnect = SelectedMIDIInputDevice switch
            {
                "ALL" => true,
                "AUTO" => isBB,
                _ => s == SelectedMIDIInputDevice || isBB,
            };
            if (shouldConnect) wanted.Add(s);
        }
        var failed = _midi.SyncInputs(wanted);
        if (!failed.SequenceEqual(BusyInputs)) BusyInputs = failed;
        if (!AvailableInputSources.SequenceEqual(discovered)) AvailableInputSources = discovered;

        _virtualOutName = outputs.FirstOrDefault(MidiService.IsVirtualOut);
        var vOut = _virtualOutName != null;
        var vIn = inputs.Any(MidiService.IsVirtualIn);
        if (VirtualOutPortFound != vOut) VirtualOutPortFound = vOut;
        if (VirtualInPortFound != vIn) VirtualInPortFound = vIn;

        var targets = new List<MIDIOutputTarget>();
        for (var i = 0; i < outputs.Count; i++)
        {
            var d = outputs[i];
            if (MidiService.IsVirtualName(d)) continue;
            if (d.Equals("Microsoft GS Wavetable Synth", StringComparison.OrdinalIgnoreCase)) continue;
            var isBB = (d == targetDest && found) || IsRealBitchBoy(d);
            targets.Add(new MIDIOutputTarget(d, i, isBB));
        }
        var prevEmpty = AvailableOutputTargets.Count == 0;
        if (!AvailableOutputTargets.SequenceEqual(targets)) AvailableOutputTargets = targets;
        // The Mac auto-selects every external output as a router target. On Windows that would open (and lock)
        // every MIDI device a DAW might need, so router targets are only the ones the user ticks in the MIDI Router.
        _ = prevEmpty;

        var keep = new HashSet<string>(outputs);
        _midi.SyncOutputs(keep);

        var wasConnected = IsConnected;
        var prevDest = _bitchBoyOutput;
        var newDest = found ? targetDest : null;
        var newName = found ? targetName : "Unplugged";
        _bitchBoyOutput = newDest;
        if (DeviceName != newName) DeviceName = newName;
        if (IsConnected != found) IsConnected = found;

        if (IsConnected && (!wasConnected || prevDest != _bitchBoyOutput))
        {
            Log($"BitchBoy Hardware Recognized: {DeviceName}");
            TriggerBitchBoyConnectedNotificationFX(false);
        }
        else if (!IsConnected && wasConnected)
        {
            ShowConnectionBanner = false;
            Play(SoundEffect.HardwareDisconnected);
            Log("BitchBoy Hardware Disconnected");
        }
    }

    private bool HardwareReady => IsConnected && _bitchBoyOutput != null;

    // --- Transmit -----------------------------------------------------------------------------

    private void SendToHardware(byte[] data)
    {
        if (_bitchBoyOutput != null) _midi.Send(_bitchBoyOutput, data);
    }

    /// <summary>The loopMIDI "BitchBoy Virtual Out" port found by the last scan (cached so routing doesn't re-enumerate WinMM per message).</summary>
    private string? _virtualOutName;

    private void SendToVirtualOut(byte[] data)
    {
        if (_virtualOutName != null) _midi.Send(_virtualOutName, data);
    }

    private void SendToOutput(string name, byte[] data) => _midi.Send(name, data);

    public void SendNoteOn(byte note, byte velocity)
    {
        if (velocity > 0 && ControlIndexForNote(note) is { } idx && !IsSectionEnabled(idx)) return;
        RecordProtocolEvent(ProtocolEventType.MidiOut, $"NOTE ON #{note} ({MidiText.NoteName(note)})",
            $"Velocity: {velocity} [{(int)Math.Round(velocity / 127.0 * 100)}%]", $"90 {note:X2} {velocity:X2}", "Ch:1");
        if (!HardwareReady) return;
        SendToHardware(velocity == 0 ? new byte[] { 0x80, note, 0 } : new byte[] { 0x90, note, velocity });
    }

    public void SendCC(byte cc, byte value)
    {
        if (ControlIndexForCC(cc) is { } idx && !IsSectionEnabled(idx)) return;
        var now = DateTime.Now;
        if ((now - _lastProtocolEventLogTime).TotalSeconds >= 0.08)
        {
            _lastProtocolEventLogTime = now;
            RecordProtocolEvent(ProtocolEventType.MidiOut, $"CC #{cc}", $"Value: {value}", $"B0 {cc:X2} {value:X2}", "Ch:1");
        }
        if (!HardwareReady) return;
        SendToHardware(new byte[] { 0xB0, cc, value });
    }

    public void SendBatchNoteOn(IEnumerable<(byte Note, byte Velocity)> notes)
    {
        if (!HardwareReady) return;
        var filtered = notes.Where(n =>
        {
            if (n.Velocity == 0) return true;
            return ControlIndexForNote(n.Note) is not { } idx || IsSectionEnabled(idx);
        }).ToList();
        if (filtered.Count == 0) return;
        _midi.SendBatch(_bitchBoyOutput!, filtered);
    }

    // --- MIDI Show Control --------------------------------------------------------------------

    [ObservableProperty] private bool _mscBroadcastEnabled = true;
    [ObservableProperty] private byte _mscDeviceID = 1;
    [ObservableProperty] private MSCCommandFormat _mscCommandFormat = MSCCommandFormat.AllTypes;
    [ObservableProperty] private string _mscCueNumber = "1.0";
    [ObservableProperty] private string _mscCueList = "";
    [ObservableProperty] private bool _mscAutoTriggerOnInbound = true;
    [ObservableProperty] private List<MSCMessage> _mscLogHistory = new();

    public void SendMSCBroadcast(MSCCommand command, string cue = "", string cueList = "", byte deviceID = 1,
        MSCCommandFormat format = MSCCommandFormat.AllTypes)
    {
        var bytes = new List<byte> { 0xF0, 0x7F, deviceID, 0x02, (byte)format, (byte)command };
        if (cue.Length > 0) bytes.AddRange(System.Text.Encoding.UTF8.GetBytes(cue));
        if (cueList.Length > 0)
        {
            bytes.Add(0x00);
            bytes.AddRange(System.Text.Encoding.UTF8.GetBytes(cueList));
        }
        bytes.Add(0xF7);
        var data = bytes.ToArray();
        if (HardwareReady) SendToHardware(data);
        if (VirtualOutEnabled) SendToVirtualOut(data);
        foreach (var t in AvailableOutputTargets.Where(t => SelectedOutputNames.Contains(t.Name)))
        {
            if (t.Name == _bitchBoyOutput) continue;
            SendToOutput(t.Name, data);
        }
        var msg = new MSCMessage(true, deviceID, format, command, cue, cueList, data);
        AddMSCHistory(msg);
        Log($"TX MSC: {msg.Summary}");
        Play(SoundEffect.PresetSwitch);
    }

    private void AddMSCHistory(MSCMessage msg)
    {
        var list = new List<MSCMessage> { msg };
        list.AddRange(MscLogHistory.Take(49));
        MscLogHistory = list;
    }

    public void HandleIncomingSysExBytes(byte[] bytes)
    {
        foreach (var b in bytes)
        {
            if (b == 0xF0)
            {
                _inboundSysExBuffer.Clear();
                _inboundSysExBuffer.Add(0xF0);
            }
            else if (b == 0xF7)
            {
                if (_inboundSysExBuffer.Count > 0 && _inboundSysExBuffer[0] == 0xF0)
                {
                    _inboundSysExBuffer.Add(0xF7);
                    ProcessCompletedSysEx(_inboundSysExBuffer.ToArray());
                    _inboundSysExBuffer.Clear();
                }
            }
            else if (_inboundSysExBuffer.Count > 0)
            {
                _inboundSysExBuffer.Add(b);
                if (_inboundSysExBuffer.Count > 512) _inboundSysExBuffer.Clear();
            }
        }
    }

    private void ProcessCompletedSysEx(byte[] bytes)
    {
        if (bytes.Length < 7 || bytes[0] != 0xF0 || bytes[1] != 0x7F || bytes[3] != 0x02 || bytes[^1] != 0xF7) return;
        var deviceID = bytes[2];
        var command = MSCCommandExt.FromByte(bytes[5]);
        var format = MSCCommandFormatExt.FromByte(bytes[4]);
        var cueStr = "";
        var listStr = "";
        if (bytes.Length > 7)
        {
            var slice = bytes[6..^1];
            var sep = Array.IndexOf(slice, (byte)0);
            if (sep < 0) cueStr = System.Text.Encoding.UTF8.GetString(slice);
            else
            {
                cueStr = System.Text.Encoding.UTF8.GetString(slice, 0, sep);
                var rest = slice[(sep + 1)..];
                var sep2 = Array.IndexOf(rest, (byte)0);
                listStr = System.Text.Encoding.UTF8.GetString(sep2 < 0 ? rest : rest[..sep2]);
            }
        }
        var msg = new MSCMessage(false, deviceID, format, command, cueStr, listStr, bytes);
        AddMSCHistory(msg);
        Log($"RX MSC: {msg.Summary}");
        RecordProtocolEvent(ProtocolEventType.Msc, $"MSC {command.Title().ToUpperInvariant()}",
            $"Format: {(byte)format} | Q: {(cueStr.Length == 0 ? "None" : cueStr)}",
            Protocols.Hex.Dump(bytes.Take(10)), $"Dev:{deviceID}");
        Play(SoundEffect.KeyTap);
        if (MscAutoTriggerOnInbound) HandleMSCAutoTrigger(command, cueStr);
    }

    private void HandleMSCAutoTrigger(MSCCommand command, string cueNumber)
    {
        switch (command)
        {
            case MSCCommand.Go:
            case MSCCommand.Resume:
            case MSCCommand.TimedGo:
                SelectSlot((ActiveSlot + 1) % Slots.Count);
                TriggerRandomDemoReactiveFX();
                Log($"MSC Auto-Trigger: GO -> Preset Slot {Slots[ActiveSlot].Name}");
                break;
            case MSCCommand.Stop:
            case MSCCommand.AllOff:
            case MSCCommand.Reset:
            case MSCCommand.GoOff:
                SetZoneLEDs(0, 49, 0);
                CurrentFXMode = LEDFXMode.StaticFX;
                StopFXTimer();
                ClearReactiveKeyFX();
                Log("MSC Auto-Trigger: STOP / PANIC Blackout");
                break;
            case MSCCommand.Load:
                if (int.TryParse(cueNumber, out var cueInt) && cueInt >= 1 && cueInt <= Slots.Count)
                {
                    SelectSlot(cueInt - 1);
                    Log($"MSC Auto-Trigger: LOAD -> Preset Slot {cueInt}");
                }
                break;
            case MSCCommand.Fire:
                TriggerBitchBoyConnectedNotificationFX(true);
                Log("MSC Auto-Trigger: FIRE MACRO Ignition");
                break;
        }
    }

    public void ClearMSCLogHistory() => MscLogHistory = new();

    // --- Inbound external MIDI (DAWs → "BitchBoy Virtual In") ----------------------------------

    [ObservableProperty] private bool _hardwareFeedbackEnabled = true;
    [ObservableProperty] private bool _inboundMIDIEchoEnabled = true;

    public void HandleInboundExternalMIDI(byte status, byte data1, byte data2)
    {
        var type = status & 0xF0;
        var isNoteOn = type == 0x90 && data2 > 0;
        var isNoteOff = type == 0x80 || (type == 0x90 && data2 == 0);
        var isCC = type == 0xB0;
        int? found = isCC ? ControlIndexForCC(data1) : (isNoteOn || isNoteOff ? ControlIndexForNote(data1) : null);
        if (found is not { } idx || !IsSectionEnabled(idx)) return;
        var c = Controls[idx];
        if (isNoteOn)
        {
            c.IsPressed = true;
            LastStreamMessage = $"[EXT RX // {c.Label}] NOTE #{data1} VEL:{data2}";
            if (InboundMIDIEchoEnabled && idx < 49)
            {
                var echo = BitchBoyHardwareColor.ClosestHardwareVelocity(data2);
                c.CurrentLED = echo;
                SendNoteOn(data1, echo);
                TriggerReactiveKeyFX(idx);
            }
        }
        else if (isNoteOff)
        {
            c.IsPressed = false;
            if (InboundMIDIEchoEnabled && idx < 49 && ActiveReactivePulses.Count == 0)
            {
                c.CurrentLED = c.IdleVelocity;
                SendNoteOn(data1, c.IdleVelocity);
            }
        }
        else
        {
            c.LiveValue = data2;
            LastStreamMessage = $"[EXT RX // {c.Label}] CC #{data1} VAL:{data2}";
        }
        NotifyControl(idx);
    }
}
