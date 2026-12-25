using System.Diagnostics;
using System.Windows.Media;
using BitchManager.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>Key presses, fader/knob moves, and the reactive key-press FX engine.</summary>
public sealed partial class BitchBoyEngine
{
    [ObservableProperty] private ReactiveKeyFXMode _reactiveKeyFXMode = ReactiveKeyFXMode.Ripple;
    [ObservableProperty] private double _reactiveFXSpeed = 1.4;
    [ObservableProperty] private byte _reactiveFXColorVelocity = 78;
    [ObservableProperty] private bool _reactiveFXRainbowColor = true;
    [ObservableProperty] private int _reactiveWaveCount;
    public List<ReactivePulseEvent> ActiveReactivePulses { get; } = new();

    private int _lastReactiveOriginKey = -1;
    private bool _reactiveFXTimerRunning;
    private byte[] _lastSentReactiveLEDs = Enumerable.Repeat((byte)255, 49).ToArray();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastFrameTimestamp;
    private int _frameCountSinceLastMeasure;
    private double _lastFPSMeasureTimestamp;
    private double _lastHardwareMIDISendTime;
    private static readonly byte[] RainbowPalette = { 72, 61, 96, 74, 87, 33, 78, 41, 67, 57, 3 };
    private readonly Random _rnd = new();

    private double Now => _clock.Elapsed.TotalSeconds;

    public void HandleKeyPressWithModifiers(int index, bool isShiftDown)
    {
        if (index < 0 || index >= Controls.Count || !IsSectionEnabled(index)) return;
        if (PaintOnMainChassis && index < 49)
        {
            PaintCustomFXKey(index, CustomBrushVelocity);
            SelectedIndex = index;
            return;
        }
        if (isShiftDown)
        {
            var set = new HashSet<int>(SelectedIndices);
            if (!set.Remove(index)) set.Add(index);
            SelectedIndices = set;
            SelectedIndex = index;
        }
        else
        {
            SelectedIndices = new HashSet<int> { index };
            SelectedIndex = index;
        }
        SimulateKeyPress(index);
    }

    public void SimulateKeyPress(int index)
    {
        if (index >= Controls.Count || !IsSectionEnabled(index)) return;
        SelectedIndex = index;
        if (!SelectedIndices.Contains(index)) SelectedIndices = new HashSet<int>(SelectedIndices) { index };
        var c = Controls[index];
        c.IsPressed = true;
        var note = c.Number;
        var activeVel = c.ActiveVelocity;
        Play(SoundEffect.KeyTap);
        LastStreamMessage = $"[{c.Label}] PRESS #{note} V:{activeVel}";
        Log($"Tap: {c.Label} (Note #{note} Vel: {activeVel})");
        if (HardwareFeedbackEnabled)
        {
            switch (c.FeedbackMode)
            {
                case FeedbackMode.Momentary:
                case FeedbackMode.EchoInbound:
                    c.CurrentLED = activeVel;
                    SendNoteOn(note, activeVel);
                    break;
                case FeedbackMode.Toggle:
                    c.ToggleLatched = !c.ToggleLatched;
                    var v = c.ToggleLatched ? activeVel : c.IdleVelocity;
                    c.CurrentLED = v;
                    SendNoteOn(note, v);
                    break;
                case FeedbackMode.StaticLED:
                    c.CurrentLED = c.IdleVelocity;
                    SendNoteOn(note, c.IdleVelocity);
                    break;
                case FeedbackMode.CustomVelocity:
                    c.CurrentLED = c.FeedbackCustomVelocity;
                    SendNoteOn(note, c.FeedbackCustomVelocity);
                    break;
            }
        }
        NotifyControl(index);
        ExecuteAction(c);
        if (index < 49) TriggerReactiveKeyFX(index);
        SendOSCForControl(index, true);
        if (ForwardUIInteractions) RouteIncomingMIDIToTargets(0x90, note, activeVel, false);

        After(120, () =>
        {
            if (index >= Controls.Count) return;
            var item = Controls[index];
            item.IsPressed = false;
            SendOSCForControl(index, false);
            if ((item.FeedbackMode is FeedbackMode.Momentary or FeedbackMode.CustomVelocity) && ActiveReactivePulses.Count == 0)
            {
                item.CurrentLED = item.IdleVelocity;
                if (HardwareFeedbackEnabled) SendNoteOn(note, item.IdleVelocity);
                LastStreamMessage = $"[{item.Label}] RELEASE #{note} V:{item.IdleVelocity}";
            }
            NotifyControl(index);
            if (ForwardUIInteractions) RouteIncomingMIDIToTargets(0x80, note, 0, false);
        });
    }

    // --- Reactive key FX ----------------------------------------------------------------------

    public void TriggerReactiveKeyFX(int keyIndex)
    {
        if (keyIndex < 0 || keyIndex >= 49 || ReactiveKeyFXMode == ReactiveKeyFXMode.Off) return;
        _lastReactiveOriginKey = keyIndex;
        var pos = BitchBoyKeyMap.KeyPositions[keyIndex];
        var chosen = ReactiveFXRainbowColor
            ? RainbowPalette[(keyIndex * 3 + ActiveReactivePulses.Count * 2) % RainbowPalette.Length]
            : ReactiveFXColorVelocity;
        var targets = new HashSet<int>();
        if (ReactiveKeyFXMode == ReactiveKeyFXMode.ArcLightning)
        {
            var pool = Enumerable.Range(0, 49).Where(i => i != keyIndex).OrderBy(_ => _rnd.Next()).Take(8);
            targets = pool.ToHashSet();
        }
        ActiveReactivePulses.Add(new ReactivePulseEvent
        {
            OriginKeyIndex = keyIndex, OriginCol = pos.Col, OriginRow = pos.Row, Mode = ReactiveKeyFXMode,
            BaseVelocity = chosen, LightningTargets = targets,
        });
        if (ActiveReactivePulses.Count > 4) ActiveReactivePulses.RemoveRange(0, ActiveReactivePulses.Count - 4);
        if (ReactiveWaveCount != ActiveReactivePulses.Count) ReactiveWaveCount = ActiveReactivePulses.Count;
        StartReactiveTimerIfNeeded();
    }

    private void StartReactiveTimerIfNeeded()
    {
        if (_reactiveFXTimerRunning) return;
        _lastSentReactiveLEDs = Enumerable.Repeat((byte)255, 49).ToArray();
        _lastFrameTimestamp = Now;
        _reactiveFXTimerRunning = true;
        FrameTicker.Subscribe(StepReactiveKeyFX);
    }

    private void StopReactiveTimer()
    {
        if (!_reactiveFXTimerRunning) return;
        _reactiveFXTimerRunning = false;
        FrameTicker.Unsubscribe(StepReactiveKeyFX);
        SyncLEDDisplayFromControls();
    }

    public void TriggerRandomDemoReactiveFX()
    {
        int[] centerKeys = { 11, 12, 19, 20, 18, 21, 44 };
        var key = centerKeys[_rnd.Next(centerKeys.Length)];
        if (ReactiveKeyFXMode == ReactiveKeyFXMode.Off) ReactiveKeyFXMode = ReactiveKeyFXMode.Ripple;
        TriggerReactiveKeyFX(key);
        Play(SoundEffect.KeyTap);
    }

    private void MeasureFrame(double now)
    {
        _frameCountSinceLastMeasure++;
        if (now - _lastFPSMeasureTimestamp >= 0.5)
        {
            var elapsed = now - _lastFPSMeasureTimestamp;
            MeasuredFPS = _frameCountSinceLastMeasure / elapsed;
            FrameLatencyMs = 1.0 / Math.Max(1.0, MeasuredFPS) * 1000.0;
            _frameCountSinceLastMeasure = 0;
            _lastFPSMeasureTimestamp = now;
        }
    }

    private void StepReactiveKeyFX()
    {
        if (ActiveReactivePulses.Count == 0)
        {
            StopReactiveTimer();
            if (ReactiveWaveCount != 0) ReactiveWaveCount = 0;
            return;
        }
        var now = Now;
        var elapsed = _lastFrameTimestamp > 0 ? now - _lastFrameTimestamp : 1.0 / TargetFPS;
        _lastFrameTimestamp = now;
        var dt = Math.Min(0.04, elapsed) * Math.Max(0.3, ReactiveFXSpeed);
        MeasureFrame(now);

        foreach (var p in ActiveReactivePulses) p.Age += dt;
        ActiveReactivePulses.RemoveAll(p => p.Age > 1.05);
        if (ReactiveWaveCount != ActiveReactivePulses.Count) ReactiveWaveCount = ActiveReactivePulses.Count;

        var hardwareNotes = new List<(int Key, byte Note, byte Vel, int Delta)>();
        for (var k = 0; k < 49; k++)
        {
            if (!IsSectionEnabled(k)) continue;
            var c = Controls[k];
            byte baseVel = c.IsPressed ? c.ActiveVelocity
                : c.FeedbackMode == FeedbackMode.Toggle && c.ToggleLatched ? c.ActiveVelocity
                : c.IdleVelocity;
            byte effectVel = 0;
            var maxIntensity = 0.0;
            var kPos = BitchBoyKeyMap.KeyPositions[k];
            double kc = kPos.Col, kr = kPos.Row;
            foreach (var pulse in ActiveReactivePulses)
            {
                var dist = BitchBoyKeyMap.KeyDistances[k, pulse.OriginKeyIndex];
                var dx = kc - pulse.OriginCol;
                var dy = kr - pulse.OriginRow;
                var intensity = 0.0;
                switch (pulse.Mode)
                {
                    case ReactiveKeyFXMode.Ripple:
                    {
                        var radius = pulse.Age * 11.5;
                        var ringDiff = Math.Abs(dist - radius);
                        if (ringDiff < 1.45) intensity = (1.0 - ringDiff / 1.45) * Math.Max(0.0, 1.0 - pulse.Age * 0.75);
                        break;
                    }
                    case ReactiveKeyFXMode.CrossLaser:
                    {
                        var beamPos = pulse.Age * 11.0;
                        if ((int)kr == (int)pulse.OriginRow)
                        {
                            var d = Math.Abs(Math.Abs(dx) - beamPos);
                            if (d < 1.6) intensity = (1.0 - d / 1.6) * (1.0 - pulse.Age * 0.65);
                        }
                        if ((int)kc == (int)pulse.OriginCol)
                        {
                            var d = Math.Abs(Math.Abs(dy) - beamPos * 0.65);
                            if (d < 1.3) intensity = Math.Max(intensity, (1.0 - d / 1.3) * (1.0 - pulse.Age * 0.65));
                        }
                        break;
                    }
                    case ReactiveKeyFXMode.Supernova:
                    {
                        var maxR = 6.5 * Math.Sin(pulse.Age * Math.PI);
                        if (dist <= maxR) intensity = (1.0 - dist / Math.Max(0.5, maxR)) * (1.0 - pulse.Age * 0.5);
                        break;
                    }
                    case ReactiveKeyFXMode.HeatTrail:
                        if (k == pulse.OriginKeyIndex) intensity = Math.Max(0.0, 1.0 - pulse.Age);
                        else if (dist <= 1.5) intensity = Math.Max(0.0, (0.65 - pulse.Age * 0.85) * (1.0 - dist / 1.6));
                        break;
                    case ReactiveKeyFXMode.MeteorRain:
                        if ((int)kc == (int)pulse.OriginCol)
                        {
                            var dropRow = (pulse.OriginRow + pulse.Age * 7.5) % 5.0;
                            var d = Math.Abs(kr - dropRow);
                            if (d < 1.35) intensity = (1.0 - d / 1.35) * (1.0 - pulse.Age * 0.65);
                        }
                        break;
                    case ReactiveKeyFXMode.ArcLightning:
                        if (k == pulse.OriginKeyIndex || pulse.LightningTargets.Contains(k))
                        {
                            var flicker = Math.Sin(pulse.Age * 42.0 + k) > -0.2 ? 1.0 : 0.35;
                            intensity = (1.0 - pulse.Age * 0.85) * flicker;
                        }
                        break;
                }
                if (intensity > maxIntensity)
                {
                    maxIntensity = intensity;
                    if (ReactiveFXRainbowColor)
                    {
                        var pIdx = Math.Abs((int)Math.Round(dist + pulse.Age * 8.0, MidpointRounding.AwayFromZero) + pulse.OriginKeyIndex) % RainbowPalette.Length;
                        effectVel = intensity > 0.72 ? (byte)3 : RainbowPalette[pIdx];
                    }
                    else
                    {
                        effectVel = intensity > 0.82 ? (byte)3 : pulse.BaseVelocity;
                    }
                }
            }
            var finalVel = maxIntensity > 0.14 ? effectVel : baseVel;
            LedDisplay.Set(k, finalVel);
            var last = _lastSentReactiveLEDs[k];
            var delta = Math.Abs(last - finalVel);
            if (delta >= 3 || (finalVel == 0 && last != 0) || (last == 0 && finalVel != 0))
                hardwareNotes.Add((k, c.Number, finalVel, delta));
        }

        if (hardwareNotes.Count > 0 && HardwareReady && now - _lastHardwareMIDISendTime >= 0.016)
        {
            _lastHardwareMIDISendTime = now;
            if (hardwareNotes.Count > 16) hardwareNotes = hardwareNotes.OrderByDescending(h => h.Delta).Take(16).ToList();
            foreach (var h in hardwareNotes) _lastSentReactiveLEDs[h.Key] = h.Vel;
            SendBatchNoteOn(hardwareNotes.Select(h => (h.Note, h.Vel)));
        }

        if (ActiveReactivePulses.Count == 0)
        {
            StopReactiveTimer();
            if (ReactiveWaveCount != 0) ReactiveWaveCount = 0;
            var restore = new List<(byte, byte)>();
            for (var k = 0; k < 49; k++)
            {
                if (!IsSectionEnabled(k)) continue;
                var v = Controls[k].CurrentLED;
                if (_lastSentReactiveLEDs[k] != v)
                {
                    _lastSentReactiveLEDs[k] = v;
                    restore.Add((Controls[k].Number, v));
                }
            }
            if (restore.Count > 0) SendBatchNoteOn(restore);
        }
    }

    public void ClearReactiveKeyFX()
    {
        ActiveReactivePulses.Clear();
        ReactiveWaveCount = 0;
        StopReactiveTimer();
        _lastSentReactiveLEDs = Enumerable.Repeat((byte)255, 49).ToArray();
        RestorePresetLEDs();
    }

    // --- Faders & knobs -----------------------------------------------------------------------

    private DateTime _lastFaderSlideSoundTime = DateTime.MinValue;
    private readonly Dictionary<int, byte> _pendingLiveValues = new();
    private string? _pendingStreamMessage;
    private bool _isLiveValueFlushScheduled;

    public byte LatestLiveValue(int index) => _pendingLiveValues.TryGetValue(index, out var v) ? v : Controls[index].LiveValue;

    /// <summary>Raised immediately (before the batched UI flush) when a fader/knob value changes.</summary>
    public event Action<int, byte>? LiveValueChanged;

    private void ScheduleLiveValueFlush()
    {
        if (_isLiveValueFlushScheduled) return;
        _isLiveValueFlushScheduled = true;
        After(50, FlushPendingLiveValues);
    }

    public void FlushPendingLiveValues()
    {
        _isLiveValueFlushScheduled = false;
        if (_pendingLiveValues.Count == 0) return;
        var touchedVFaders = _pendingLiveValues.Keys.Any(k => k is >= 49 and < 57);
        foreach (var (index, value) in _pendingLiveValues)
        {
            if (index < Controls.Count)
            {
                Controls[index].LiveValue = value;
                ControlChanged?.Invoke(index);
            }
        }
        _pendingLiveValues.Clear();
        ControlsVersion++;
        OnPropertyChanged(nameof(ControlsVersion));
        if (_pendingStreamMessage != null)
        {
            LastStreamMessage = _pendingStreamMessage;
            _pendingStreamMessage = null;
        }
        if (CurrentFXMode == LEDFXMode.VuMeter && touchedVFaders) UpdateVUMeterFaders();
    }

    public void SetControlLiveValue(int index, byte value)
    {
        if (index >= Controls.Count || !IsSectionEnabled(index)) return;
        if (LatestLiveValue(index) == value && SelectedIndex == index) return;
        RecordUndoSnapshot($"Move {Controls[index].Label}", 0.8);
        if (SelectedIndex != index) SelectedIndex = index;
        _pendingLiveValues[index] = value;
        LiveValueChanged?.Invoke(index, value);
        ScheduleLiveValueFlush();

        var canSendCC = HardwareMIDISendEnabled && index switch
        {
            >= 49 and < 57 => VerticalFadersMIDISendEnabled,
            >= 57 and < 61 => HorizontalFadersMIDISendEnabled,
            >= 61 and < 69 => RotaryKnobsMIDISendEnabled,
            _ => true,
        };
        if (canSendCC)
        {
            SendCC(Controls[index].Number, value);
            if (ForwardUIInteractions) RouteIncomingMIDIToTargets(0xB0, Controls[index].Number, value, false);
        }
        if (OscSendEnabled) SendOSCForControl(index, true, value);
        _pendingStreamMessage = $"[{Controls[index].Label}] CC #{Controls[index].Number} VAL: {value}";
        var now = DateTime.Now;
        if ((now - _lastFaderSlideSoundTime).TotalSeconds >= 0.08 && UiClickSoundEnabled)
        {
            _lastFaderSlideSoundTime = now;
            Play(SoundEffect.FaderSlide);
        }
    }

    /// <summary>Pushes one light-show frame to the on-screen keys and the hardware.</summary>
    public void BatchUpdateLEDs(IEnumerable<(int Index, byte Velocity)> updates)
    {
        var notes = new List<(byte, byte)>();
        foreach (var (idx, vel) in updates)
        {
            if (idx >= Controls.Count || idx >= LEDDisplayStore.KeyCount) continue;
            var target = IsSectionEnabled(idx) ? vel : (byte)0;
            if (LedDisplay.Set(idx, target)) notes.Add((Controls[idx].Number, target));
        }
        if (notes.Count > 0 && HardwareReady) SendBatchNoteOn(notes);
    }
}

/// <summary>Per-frame callback source (CompositionTarget.Rendering) shared by all animations.</summary>
public static class FrameTicker
{
    private static readonly List<Action> Subscribers = new();
    private static bool _hooked;
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static double _lastFrame;
    // WPF stops raising Rendering while the window is minimised or fully covered. Without frames the reactive
    // pulses never age out, so hardware LEDs stay lit and note-off restores are held back. This timer keeps
    // the animation (and the hardware LEDs) running whenever Rendering has stalled.
    private static System.Windows.Threading.DispatcherTimer? _fallback;

    public static void Subscribe(Action a)
    {
        if (!Subscribers.Contains(a)) Subscribers.Add(a);
        if (!_hooked)
        {
            CompositionTarget.Rendering += OnRender;
            _fallback ??= CreateFallback();
            _fallback.Start();
            _hooked = true;
        }
    }

    public static void Unsubscribe(Action a)
    {
        Subscribers.Remove(a);
        if (Subscribers.Count == 0 && _hooked)
        {
            CompositionTarget.Rendering -= OnRender;
            _fallback?.Stop();
            _hooked = false;
        }
    }

    private static System.Windows.Threading.DispatcherTimer CreateFallback()
    {
        var t = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16),
        };
        t.Tick += (_, _) =>
        {
            if (Clock.Elapsed.TotalSeconds - _lastFrame >= 0.03) Tick();
        };
        return t;
    }

    private static void OnRender(object? sender, EventArgs e) => Tick();

    private static void Tick()
    {
        _lastFrame = Clock.Elapsed.TotalSeconds;
        foreach (var a in Subscribers.ToArray()) a();
    }
}
