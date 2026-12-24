using BitchManager.Models;
using BitchManager.Platform;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>Custom Lighting FX Studio: keyframe sequencer, wave synth, library, playback, and the on-connect FX.</summary>
public sealed partial class BitchBoyEngine
{
    [ObservableProperty] private string _rightWingTab = "SEQUENCER";
    [ObservableProperty] private List<CustomLightEffect> _customEffects = new();
    [ObservableProperty] private CustomLightEffect _editingCustomFX = CustomLightEffect.BuildStarterEffects()[0];
    [ObservableProperty] private int _editingFrameIndex;
    [ObservableProperty] private byte _customBrushVelocity = 78;
    [ObservableProperty] private bool _paintOnMainChassis;
    [ObservableProperty] private bool _isPlayingCustomFX;
    [ObservableProperty] private string _activeCustomFXName = "";
    private int _customFXStep;
    private int _customFXDirection = 1;

    [ObservableProperty] private bool _connectEffectEnabled = true;
    [ObservableProperty] private string _connectCustomFXName = "BITCHBOY CONNECT IGNITION";
    [ObservableProperty] private bool _showConnectionBanner;
    [ObservableProperty] private string _connectionBannerTitle = "BITCHBOY CONTROLLER CONNECTED & READY";
    [ObservableProperty] private string _connectionBannerSubtitle = "Hardware Recognized // Playing On-Connect FX";
    private int _connectBannerToken;

    private const string CustomFXKey = "BitchBoy_CustomLightFX_v1";
    private const string ConnectFXEnabledKey = "BitchBoy_ConnectFXEnabled_v1";
    private const string ConnectFXNameKey = "BitchBoy_ConnectFXName_v1";

    /// <summary>Raised when the frames of the effect being edited change (painting, frame ops).</summary>
    public event Action? EditingFXChanged;
    private void TouchEditingFX()
    {
        EditingFXChanged?.Invoke();
        OnPropertyChanged(nameof(EditingCustomFX));
    }

    private void LoadCustomEffectsFromDisk()
    {
        if (Prefs.Has(ConnectFXEnabledKey)) ConnectEffectEnabled = Prefs.Bool(ConnectFXEnabledKey);
        if (Prefs.String(ConnectFXNameKey) is { Length: > 0 } n) ConnectCustomFXName = n;
        var decoded = Prefs.Get<List<CustomLightEffect>>(CustomFXKey);
        if (decoded is { Count: > 0 })
        {
            if (!decoded.Any(e => e.Name == "BITCHBOY CONNECT IGNITION")) decoded.Insert(0, CustomLightEffect.BuildDefaultConnectEffect());
            CustomEffects = decoded;
            EditingCustomFX = decoded[0].Clone();
            return;
        }
        var starters = CustomLightEffect.BuildStarterEffects();
        CustomEffects = starters;
        EditingCustomFX = starters[0].Clone();
        SaveCustomEffectsToDisk();
    }

    public void SaveCustomEffectsToDisk() => Prefs.Set(CustomFXKey, CustomEffects);

    public void SaveEditingCustomFXToLibrary()
    {
        var list = new List<CustomLightEffect>(CustomEffects);
        var idx = list.FindIndex(e => e.Id == EditingCustomFX.Id);
        if (idx >= 0) list[idx] = EditingCustomFX.Clone();
        else
        {
            var copy = EditingCustomFX.Clone();
            copy.Id = Guid.NewGuid();
            list.Insert(0, copy);
            EditingCustomFX = copy.Clone();
        }
        CustomEffects = list;
        SaveCustomEffectsToDisk();
        Play(SoundEffect.PresetSwitch);
        Log($"Saved Custom Light Show: '{EditingCustomFX.Name}'");
    }

    public void CreateNewBlankCustomFX()
    {
        EditingCustomFX = new CustomLightEffect
        {
            Name = $"CUSTOM SHOW #{CustomEffects.Count + 1}",
            Frames = new() { CustomLightEffect.EmptyFrame() },
            Fps = 10.0,
            LoopMode = CustomFXLoopMode.Loop,
        };
        EditingFrameIndex = 0;
        PreviewCurrentCustomFrameOnHardware();
        Log("Created new blank Custom Light Show");
    }

    public void DeleteSavedCustomFX(CustomLightEffect fx)
    {
        var list = CustomEffects.Where(e => e.Id != fx.Id).ToList();
        if (list.Count == 0) list = CustomLightEffect.BuildStarterEffects();
        CustomEffects = list;
        SaveCustomEffectsToDisk();
        Log($"Deleted Custom Show '{fx.Name}'");
    }

    public void SelectCustomFXForEditing(CustomLightEffect fx)
    {
        EditingCustomFX = fx.Clone();
        EditingFrameIndex = 0;
        RightWingTab = fx.IsProcedural ? "WAVESYNTH" : "SEQUENCER";
        PreviewCurrentCustomFrameOnHardware();
        Log($"Loaded '{fx.Name}' into FX Studio");
    }

    private int SafeFrameIndex => Math.Clamp(EditingFrameIndex, 0, Math.Max(0, EditingCustomFX.Frames.Count - 1));

    public void PreviewCurrentCustomFrameOnHardware()
    {
        if (EditingCustomFX.Frames.Count == 0) return;
        var frame = EditingCustomFX.Frames[SafeFrameIndex];
        var n = Math.Min(49, frame.Length);
        for (var k = 0; k < n; k++) Controls[k].CurrentLED = frame[k];
        NotifyControls();
        for (var k = 0; k < n; k++) SendNoteOn(Controls[k].Number, frame[k]);
    }

    public void PaintCustomFXKey(int keyIndex, byte velocity)
    {
        if (keyIndex is < 0 or >= 49) return;
        if (EditingCustomFX.Frames.Count == 0) EditingCustomFX.Frames.Add(CustomLightEffect.EmptyFrame());
        var idx = SafeFrameIndex;
        EditingFrameIndex = idx;
        if (keyIndex >= EditingCustomFX.Frames[idx].Length) return;
        var current = EditingCustomFX.Frames[idx][keyIndex];
        var newVel = current == velocity && velocity > 0 ? (byte)0 : velocity;
        EditingCustomFX.Frames[idx][keyIndex] = newVel;
        Controls[keyIndex].CurrentLED = newVel;
        NotifyControl(keyIndex);
        SendNoteOn(Controls[keyIndex].Number, newVel);
        TouchEditingFX();
        Play(SoundEffect.KeyTap);
    }

    public void AddCustomFXFrame()
    {
        RecordUndoSnapshot("Add FX Frame");
        EditingCustomFX.Frames.Add(CustomLightEffect.EmptyFrame());
        EditingFrameIndex = EditingCustomFX.Frames.Count - 1;
        TouchEditingFX();
        PreviewCurrentCustomFrameOnHardware();
        Play(SoundEffect.KnobTick);
    }

    public void DuplicateCustomFXFrame()
    {
        if (EditingCustomFX.Frames.Count == 0) return;
        RecordUndoSnapshot("Duplicate FX Frame");
        var idx = SafeFrameIndex;
        EditingCustomFX.Frames.Insert(idx + 1, (byte[])EditingCustomFX.Frames[idx].Clone());
        EditingFrameIndex = idx + 1;
        TouchEditingFX();
        PreviewCurrentCustomFrameOnHardware();
        Play(SoundEffect.KnobTick);
    }

    public void DeleteCustomFXFrame()
    {
        if (EditingCustomFX.Frames.Count <= 1)
        {
            ClearCurrentCustomFXFrame();
            return;
        }
        RecordUndoSnapshot("Delete FX Frame");
        var idx = SafeFrameIndex;
        EditingCustomFX.Frames.RemoveAt(idx);
        EditingFrameIndex = Math.Max(0, idx - 1);
        TouchEditingFX();
        PreviewCurrentCustomFrameOnHardware();
    }

    private void ReplaceFrame(byte[] frame)
    {
        if (EditingCustomFX.Frames.Count == 0) return;
        EditingCustomFX.Frames[SafeFrameIndex] = frame;
        TouchEditingFX();
        PreviewCurrentCustomFrameOnHardware();
    }

    public void ClearCurrentCustomFXFrame() => ReplaceFrame(CustomLightEffect.EmptyFrame());
    public void FillCurrentCustomFXFrame(byte vel) => ReplaceFrame(CustomLightEffect.EmptyFrame(vel));

    private static int KeyAt(int col, int row) => Array.FindIndex(BitchBoyKeyMap.KeyPositions, p => p.Col == col && p.Row == row);

    public void ShiftCurrentFrame(int dx, int dy)
    {
        if (EditingCustomFX.Frames.Count == 0) return;
        var old = EditingCustomFX.Frames[SafeFrameIndex];
        var f = CustomLightEffect.EmptyFrame();
        for (var k = 0; k < 49; k++)
        {
            var p = BitchBoyKeyMap.KeyPositions[k];
            var src = KeyAt((p.Col - dx + 11) % 11, (p.Row - dy + 5) % 5);
            if (src >= 0 && src < old.Length) f[k] = old[src];
        }
        ReplaceFrame(f);
        Play(SoundEffect.KnobTick);
    }

    public void InvertCurrentFrame()
    {
        if (EditingCustomFX.Frames.Count == 0) return;
        var old = EditingCustomFX.Frames[SafeFrameIndex];
        ReplaceFrame(old.Select(v => v == 0 ? CustomBrushVelocity : (byte)0).ToArray());
    }

    public void MirrorCurrentFrameHorizontal()
    {
        if (EditingCustomFX.Frames.Count == 0) return;
        var old = EditingCustomFX.Frames[SafeFrameIndex];
        var f = (byte[])old.Clone();
        for (var k = 0; k < 49; k++)
        {
            var p = BitchBoyKeyMap.KeyPositions[k];
            var mc = p.Col < 8 ? 7 - p.Col : 18 - p.Col;
            var src = KeyAt(mc, p.Row);
            if (src >= 0 && src < old.Length && k < f.Length) f[k] = old[src];
        }
        ReplaceFrame(f);
    }

    public void RandomizeCurrentFrameSparks()
    {
        byte[] pal = { 0, 0, 72, 61, 96, 74, 87, 33, 78, 41, 67, 57, 3 };
        ReplaceFrame(Enumerable.Range(0, 49).Select(_ => pal[_rnd.Next(pal.Length)]).ToArray());
    }

    public void ApplyRainbowToCurrentFrame()
    {
        var idx = SafeFrameIndex;
        ReplaceFrame(Enumerable.Range(0, 49).Select(k => RainbowPalette[(BitchBoyKeyMap.KeyPositions[k].Col + idx) % RainbowPalette.Length]).ToArray());
    }

    public static byte EvaluateProceduralWave(CustomLightEffect fx, int keyIndex, double phase)
    {
        var pos = BitchBoyKeyMap.KeyPositions[keyIndex];
        var x = pos.Col / 10.0;
        var y = pos.Row / 4.0;
        var cx = x - 0.45;
        var cy = y - 0.5;
        var coord = fx.WaveDirection switch
        {
            CustomWaveDirection.LeftToRight => x,
            CustomWaveDirection.TopToBottom => y,
            CustomWaveDirection.Diagonal => (x + y) * 0.5,
            CustomWaveDirection.CenterOut => Math.Sqrt(cx * cx + cy * cy) * 1.4,
            _ => 1.0 - Math.Min(1.0, Math.Sqrt(cx * cx + cy * cy) * 1.4),
        };
        var arg = (coord * fx.WaveFrequency - phase) * 2.0 * Math.PI;
        double norm;
        switch (fx.WaveShape)
        {
            case CustomWaveShape.Sine:
                norm = (Math.Sin(arg) + 1.0) * 0.5;
                break;
            case CustomWaveShape.Sawtooth:
            {
                var f = coord * fx.WaveFrequency - phase;
                norm = f - Math.Floor(f);
                break;
            }
            case CustomWaveShape.Triangle:
            {
                var f = coord * fx.WaveFrequency - phase;
                var frac = f - Math.Floor(f);
                norm = frac < 0.5 ? frac * 2.0 : 1.0 - (frac - 0.5) * 2.0;
                break;
            }
            case CustomWaveShape.Square:
                norm = Math.Sin(arg) >= 0 ? 1.0 : 0.0;
                break;
            case CustomWaveShape.Radial:
            {
                var dist = Math.Sqrt(cx * cx + cy * cy);
                norm = (Math.Sin((dist * 3.0 * fx.WaveFrequency - phase) * 2.0 * Math.PI) + 1.0) * 0.5;
                break;
            }
            case CustomWaveShape.Spiral:
            {
                var angle = Math.Atan2(cy, cx) / (2.0 * Math.PI);
                var dist = Math.Sqrt(cx * cx + cy * cy);
                norm = (Math.Sin((angle * 2.0 + dist * fx.WaveFrequency - phase) * 2.0 * Math.PI) + 1.0) * 0.5;
                break;
            }
            default:
            {
                var hash = Math.Sin(keyIndex * 37 + Math.Floor(phase * 12.0) * 17.3);
                norm = hash > 0.25 ? (hash - 0.25) / 0.75 : 0.0;
                break;
            }
        }
        double lo = Math.Min(fx.MinVelocity, fx.MaxVelocity);
        double hi = Math.Max(fx.MinVelocity, fx.MaxVelocity);
        return (byte)Math.Clamp((int)Math.Round(lo + norm * (hi - lo), MidpointRounding.AwayFromZero), 0, 255);
    }

    public void BakeProceduralWaveToFrames()
    {
        var baked = new List<byte[]>();
        for (var f = 0; f < 12; f++)
        {
            var phase = f / 12.0;
            baked.Add(Enumerable.Range(0, 49).Select(k => EvaluateProceduralWave(EditingCustomFX, k, phase)).ToArray());
        }
        EditingCustomFX.Frames = baked;
        EditingCustomFX.IsProcedural = false;
        EditingFrameIndex = 0;
        RightWingTab = "SEQUENCER";
        TouchEditingFX();
        PreviewCurrentCustomFrameOnHardware();
        Play(SoundEffect.PresetSwitch);
        Log("Baked Procedural Wave into 12 editable keyframes!");
    }

    public void PlayCustomEffect(CustomLightEffect fx)
    {
        StopFXTimer();
        CurrentFXMode = LEDFXMode.StaticFX;
        VuMeterLEDsEnabled = false;
        // Swift structs copy on assignment: play a copy so editing never mutates a library entry in place.
        EditingCustomFX = ReferenceEquals(fx, EditingCustomFX) ? fx : fx.Clone();
        IsPlayingCustomFX = true;
        ActiveCustomFXName = fx.Name;
        _customFXStep = 0;
        _customFXDirection = 1;
        var interval = Math.Max(0.035, 1.0 / Math.Max(1.0, fx.Fps * FxSpeed));
        var phase = 0.0;
        StartFXTimer(interval, () =>
        {
            var active = EditingCustomFX;
            if (active.IsProcedural)
            {
                phase += 0.06 * FxSpeed;
                var p = phase;
                Frame(k => EvaluateProceduralWave(active, k, p));
                return;
            }
            var count = active.Frames.Count;
            if (count == 0) return;
            var idx = Math.Clamp(_customFXStep, 0, count - 1);
            if (EditingFrameIndex != idx) EditingFrameIndex = idx;
            var frame = active.Frames[idx];
            BatchUpdateLEDs(Enumerable.Range(0, Math.Min(49, frame.Length)).Select(k => (k, frame[k])));
            if (count <= 1) return;
            switch (active.LoopMode)
            {
                case CustomFXLoopMode.Loop:
                    _customFXStep = (_customFXStep + 1) % count;
                    break;
                case CustomFXLoopMode.PingPong:
                    var next = _customFXStep + _customFXDirection;
                    if (next >= count)
                    {
                        _customFXDirection = -1;
                        _customFXStep = Math.Max(0, count - 2);
                    }
                    else if (next < 0)
                    {
                        _customFXDirection = 1;
                        _customFXStep = Math.Min(count - 1, 1);
                    }
                    else _customFXStep = next;
                    break;
                case CustomFXLoopMode.OneShot:
                    if (_customFXStep + 1 < count) _customFXStep++;
                    else StopCustomEffect();
                    break;
            }
        });
        Log($"Playing Custom FX: {fx.Name}");
    }

    public void StopCustomEffect()
    {
        IsPlayingCustomFX = false;
        ActiveCustomFXName = "";
        StopFXTimer();
        RestorePresetLEDs();
        Log("Stopped Custom FX (Restored Preset LEDs)");
    }

    public void ExportCustomFXToClipboard()
    {
        ClipboardHelper.SetText(JsonSerializer.Serialize(EditingCustomFX, Prefs.Json));
        Log($"⤓ Exported Custom FX '{EditingCustomFX.Name}' to Clipboard JSON");
    }

    public void ImportCustomFXFromClipboard()
    {
        CustomLightEffect? decoded = null;
        try
        {
            var s = ClipboardHelper.GetText();
            if (s != null) decoded = JsonSerializer.Deserialize<CustomLightEffect>(s, Prefs.Json);
        }
        catch { }
        if (decoded == null || decoded.Frames == null)
        {
            Log("Clipboard does not contain valid Custom FX JSON");
            return;
        }
        decoded.Id = Guid.NewGuid();
        var list = new List<CustomLightEffect>(CustomEffects);
        list.Insert(0, decoded);
        CustomEffects = list;
        EditingCustomFX = decoded.Clone();
        EditingFrameIndex = 0;
        SaveCustomEffectsToDisk();
        PreviewCurrentCustomFrameOnHardware();
        Log($"⤒ Imported Custom FX '{decoded.Name}'!");
    }

    // --- On-connect FX ------------------------------------------------------------------------

    public void SetAsOnConnectFX(CustomLightEffect fx)
    {
        ConnectCustomFXName = fx.Name;
        ConnectEffectEnabled = true;
        Prefs.Set(ConnectFXNameKey, ConnectCustomFXName);
        Prefs.Set(ConnectFXEnabledKey, ConnectEffectEnabled);
        Play(SoundEffect.PresetSwitch);
        Log($"Set '{fx.Name}' as the BitchBoy On-Connect Notification FX!");
    }

    public void ToggleConnectEffectEnabled()
    {
        ConnectEffectEnabled = !ConnectEffectEnabled;
        Prefs.Set(ConnectFXEnabledKey, ConnectEffectEnabled);
        Play(SoundEffect.KnobTick);
        Log(ConnectEffectEnabled ? $"On-Connect FX: ENABLED ({ConnectCustomFXName})" : "On-Connect FX: DISABLED");
    }

    public void TriggerBitchBoyConnectedNotificationFX(bool isManualTest = false)
    {
        if (!IsConnected && !isManualTest) return;
        Play(SoundEffect.HardwareConnected);
        var title = IsConnected ? DeviceName.ToUpperInvariant() : "BITCHBOY (PREVIEW)";
        ConnectionBannerTitle = $"{title} CONNECTED & READY";
        ConnectionBannerSubtitle = ConnectEffectEnabled ? $"PLAYING ON-CONNECT FX: {ConnectCustomFXName}" : "69-CONTROL HARDWARE MATRIX SYNCHRONIZED";
        ShowConnectionBanner = true;
        MascotSpeech = "BITCHBOY CONTROLLER ONLINE & READY!";
        MascotSpeechVisible = true;
        MascotScale = 1.1;
        After(300, () => MascotScale = 1.0);
        var token = ++_connectBannerToken;
        After(4200, () =>
        {
            if (token != _connectBannerToken) return;
            ShowConnectionBanner = false;
            MascotSpeechVisible = false;
        });

        if (!ConnectEffectEnabled)
        {
            if (CurrentFXMode == LEDFXMode.StaticFX) RestorePresetLEDs();
            else ApplyFXMode(CurrentFXMode);
            return;
        }
        var chosen = (CustomEffects.FirstOrDefault(e => e.Name == ConnectCustomFXName) ?? CustomLightEffect.BuildDefaultConnectEffect()).Clone();
        if (!chosen.IsProcedural) chosen.LoopMode = CustomFXLoopMode.OneShot;
        PlayCustomEffect(chosen);
        Log($"Playing BitchBoy Connection FX: '{chosen.Name}'");
        if (chosen.IsProcedural)
        {
            After(2400, () =>
            {
                if (IsPlayingCustomFX && ActiveCustomFXName == chosen.Name) StopCustomEffect();
            });
        }
    }
}
