using System.Windows.Threading;
using BitchManager.Models;

namespace BitchManager.Engine;

/// <summary>The 15 procedural light shows, rainbow refresh sweep, and LED preset restore.</summary>
public sealed partial class BitchBoyEngine
{
    private DispatcherTimer? _fxTimer;

    private void StopFXTimer()
    {
        _fxTimer?.Stop();
        _fxTimer = null;
    }

    private void StartFXTimer(double intervalSeconds, Action tick)
    {
        StopFXTimer();
        var t = new DispatcherTimer(DispatcherPriority.Render, UI) { Interval = TimeSpan.FromSeconds(Math.Max(0.004, intervalSeconds)) };
        t.Tick += (_, _) => tick();
        _fxTimer = t;
        t.Start();
    }

    /// <summary>
    /// Timer for the FPS-scaled shows. A DispatcherTimer can't tick faster than the ~15.6 ms Windows timer
    /// resolution (Swift's 120 Hz timers can), so the tick gets how many nominal intervals really elapsed
    /// and the show advances its phase by that much, keeping its on-screen speed the same as the Mac.
    /// </summary>
    private void StartScaledFXTimer(double intervalSeconds, Action<double> tick)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var last = 0.0;
        StartFXTimer(intervalSeconds, () =>
        {
            var now = clock.Elapsed.TotalSeconds;
            var steps = Math.Clamp((now - last) / intervalSeconds, 0.0, 8.0);
            last = now;
            tick(steps);
        });
    }

    private void Frame(Func<int, byte> velocityFor)
    {
        var updates = new (int, byte)[49];
        for (var k = 0; k < 49; k++) updates[k] = (k, velocityFor(k));
        BatchUpdateLEDs(updates);
    }

    public void CycleFXMode()
    {
        var modes = Enum.GetValues<LEDFXMode>();
        var idx = Array.IndexOf(modes, CurrentFXMode);
        ApplyFXMode(modes[(idx + 1) % modes.Length]);
    }

    public void ApplyFXMode(LEDFXMode mode)
    {
        IsPlayingCustomFX = false;
        ActiveCustomFXName = "";
        CurrentFXMode = mode;
        VuMeterLEDsEnabled = mode == LEDFXMode.VuMeter;
        StopFXTimer();
        switch (mode)
        {
            case LEDFXMode.StaticFX: RestorePresetLEDs(); Log("FX Mode: STATIC PRESET (Restored LEDs)"); break;
            case LEDFXMode.RainbowContinuous: StartContinuousRainbowFX(); Log("FX Mode: CONTINUOUS RAINBOW WAVE"); break;
            case LEDFXMode.KnightRider: StartKnightRiderFX(); Log("FX Mode: CYLON SCANNER"); break;
            case LEDFXMode.MatrixRain: StartMatrixRainFX(); Log("FX Mode: DIGITAL MATRIX RAIN"); break;
            case LEDFXMode.CyberPulse: StartCyberPulseFX(); Log("FX Mode: CYBERPUNK PULSE"); break;
            case LEDFXMode.VuMeter: StartVUMeterFX(); Log("FX Mode: LIVE FADER VU METER"); break;
            case LEDFXMode.FireEmbers: StartFireEmbersFX(); Log("FX Mode: FIRE & EMBERS"); break;
            case LEDFXMode.WaterRipple: StartWaterRippleFX(); Log("FX Mode: CENTER RIPPLE"); break;
            case LEDFXMode.Starfield: StartStarfieldFX(); Log("FX Mode: TWINKLE STARS"); break;
            case LEDFXMode.AudioStrobe: StartAudioStrobeFX(); Log("FX Mode: STROBE FLASH"); break;
            case LEDFXMode.Heartbeat: StartHeartbeatFX(); Log("FX Mode: HEARTBEAT"); break;
            case LEDFXMode.PlasmaWave: StartPlasmaWaveFX(); Log("FX Mode: PLASMA FIELD"); break;
            case LEDFXMode.SpiralVortex: StartSpiralVortexFX(); Log("FX Mode: SPIRAL VORTEX"); break;
            case LEDFXMode.EqDance: StartEQDanceFX(); Log("FX Mode: EQ DANCE"); break;
            case LEDFXMode.ColorChase: StartColorChaseFX(); Log("FX Mode: COLOR RUNNER"); break;
        }
    }

    public void RestorePresetLEDs()
    {
        var notes = new List<(byte, byte)>();
        for (var i = 0; i < 49; i++)
        {
            var c = Controls[i];
            byte v = !IsSectionEnabled(i) ? (byte)0 : (byte)(c.FeedbackMode switch
            {
                FeedbackMode.Toggle => c.ToggleLatched ? c.ActiveVelocity : c.IdleVelocity,
                FeedbackMode.Disabled => 0,
                _ => c.IdleVelocity,
            });
            c.CurrentLED = v;
            notes.Add((c.Number, v));
        }
        NotifyControls();
        SyncLEDDisplayFromControls(true);
        SendBatchNoteOn(notes);
    }

    public async void RunRainbowWaveRefresh()
    {
        if (IsRainbowRunning) return;
        IsRainbowRunning = true;
        Log("Sweeping Rainbow Wave Hardware LED Refresh...");
        for (var step = 0; step < 22; step++)
        {
            var updates = new List<(int, byte)>(49);
            for (var k = 0; k < 49; k++)
            {
                var col = BitchBoyKeyMap.KeyPositions[k].Col;
                var wave = step - col;
                if (wave >= 0 && wave < RainbowPalette.Length) updates.Add((k, RainbowPalette[wave]));
                else if (wave >= RainbowPalette.Length) updates.Add((k, Controls[k].IdleVelocity));
            }
            BatchUpdateLEDs(updates);
            await Task.Delay(50);
        }
        if (CurrentFXMode == LEDFXMode.StaticFX) RestorePresetLEDs();
        IsRainbowRunning = false;
        Log("Rainbow Wave Refresh Complete");
    }

    private double Speed => Math.Max(0.2, FxSpeed);

    private void StartContinuousRainbowFX()
    {
        var step = 0;
        StartFXTimer(0.07 / Speed, () =>
        {
            step++;
            Frame(k => RainbowPalette[(step + BitchBoyKeyMap.KeyPositions[k].Col) % RainbowPalette.Length]);
        });
    }

    private void StartKnightRiderFX()
    {
        var step = 0;
        StartFXTimer(0.05 / Speed, () =>
        {
            step = (step + 1) % 20;
            var active = step <= 10 ? step : 20 - step;
            Frame(k =>
            {
                var dist = Math.Abs(BitchBoyKeyMap.KeyPositions[k].Col - active);
                return dist switch { 0 => 72, 1 => 61, 2 => 83, _ => 0 };
            });
        });
    }

    private void StartMatrixRainFX()
    {
        var step = 0;
        StartFXTimer(0.07 / Speed, () =>
        {
            step++;
            Frame(k =>
            {
                var (col, row) = BitchBoyKeyMap.KeyPositions[k];
                var drop = (step + col * 3) % 7;
                if (row == drop) return 3;
                if (row == (drop - 1 + 7) % 7) return 87;
                if (row == (drop - 2 + 7) % 7) return 33;
                return 0;
            });
        });
    }

    /// <summary>High-rate shows step their phase in proportion to the timer interval (Swift's FPS-scaled timers).</summary>
    private (double Interval, double Scale) HighRate(double baseInterval, double divisor)
    {
        var interval = Math.Max(1.0 / TargetFPS, baseInterval / (TargetFPS / divisor));
        return (interval, interval / baseInterval);
    }

    private void StartCyberPulseFX()
    {
        var phase = 0.0;
        var (interval, scale) = HighRate(0.04 / Speed, 25.0);
        StartScaledFXTimer(interval, steps =>
        {
            phase += 0.12 * scale * steps;
            var norm = (Math.Sin(phase) + 1.0) * 0.5;
            var vel = (byte)(norm * 115.0 + 12.0);
            Frame(_ => vel);
        });
    }

    private void StartVUMeterFX()
    {
        var bgTick = 0;
        StartFXTimer(0.08 / Speed, () =>
        {
            bgTick++;
            UpdateVUMeterFaders(bgTick);
        });
    }

    public void UpdateVUMeterFaders(int bgTick = 0)
    {
        var updates = new List<(int, byte)>(49);
        double[] thresholds = { 15, 40, 65, 90, 115 };
        byte[] colors = { 87, 87, 74, 61, 72 };
        for (var col = 0; col < 8; col++)
        {
            double faderVal = LatestLiveValue(49 + col);
            int[] keys = { 32 + col, 24 + col, 16 + col, 8 + col, col };
            for (var seg = 0; seg < 5; seg++)
                updates.Add((keys[seg], faderVal >= thresholds[seg] ? colors[seg] : (byte)0));
        }
        var padWave = (byte)((Math.Sin(bgTick * 0.2) + 1.0) * 0.5 * 40.0 + 10.0);
        for (var p = 40; p < 49; p++) updates.Add((p, padWave));
        BatchUpdateLEDs(updates);
    }

    private void StartFireEmbersFX()
    {
        byte[] pal = { 0, 83, 72, 61, 96, 74, 3 };
        StartFXTimer(0.08 / Speed, () =>
        {
            Frame(k =>
            {
                var row = BitchBoyKeyMap.KeyPositions[k].Row;
                var heat = Math.Clamp(4 - row + _rnd.Next(-1, 2), 0, pal.Length - 1);
                return pal[heat];
            });
        });
    }

    private void StartWaterRippleFX()
    {
        var phase = 0.0;
        var (interval, scale) = HighRate(0.05 / Speed, 20.0);
        byte[] pal = { 0, 41, 33, 78, 3 };
        StartScaledFXTimer(interval, steps =>
        {
            phase += 0.25 * scale * steps;
            Frame(k =>
            {
                var (col, row) = BitchBoyKeyMap.KeyPositions[k];
                var dist = Math.Sqrt(Math.Pow(col - 3.5, 2) + Math.Pow(row - 2.0, 2));
                var norm = Math.Max(0.0, Math.Sin(dist * 1.6 - phase));
                return pal[Math.Clamp((int)(norm * (pal.Length - 1)), 0, pal.Length - 1)];
            });
        });
    }

    private void StartStarfieldFX()
    {
        var stars = new byte[49];
        byte[] starColors = { 3, 78, 33, 41, 74, 57 };
        StartFXTimer(0.08 / Speed, () =>
        {
            for (var i = 0; i < 49; i++) stars[i] = stars[i] > 14 ? (byte)(stars[i] - 14) : (byte)0;
            var n = _rnd.Next(2, 5);
            for (var j = 0; j < n; j++) stars[_rnd.Next(49)] = starColors[_rnd.Next(starColors.Length)];
            Frame(k => stars[k]);
        });
    }

    private void StartAudioStrobeFX()
    {
        var count = 0;
        StartFXTimer(0.07 / Speed, () =>
        {
            count++;
            var vel = count % 3 == 0 ? (byte)3 : (byte)0;
            Frame(_ => vel);
        });
    }

    private void StartHeartbeatFX()
    {
        var step = 0;
        StartFXTimer(0.05 / Speed, () =>
        {
            step = (step + 1) % 24;
            byte vel = step switch { 0 => 72, 1 => 61, 2 => 83, 4 => 72, 5 => 61, 6 => 83, _ => 0 };
            Frame(_ => vel);
        });
    }

    private void StartPlasmaWaveFX()
    {
        var t = 0.0;
        var (interval, scale) = HighRate(0.06 / Speed, 16.0);
        byte[] pal = { 41, 67, 57, 78, 33, 87, 74, 61, 72 };
        StartScaledFXTimer(interval, steps =>
        {
            t += 0.16 * scale * steps;
            Frame(k =>
            {
                var (c, r) = BitchBoyKeyMap.KeyPositions[k];
                var norm = (Math.Sin(c * 0.7 + t) + Math.Cos(r * 0.8 + t * 0.9) + Math.Sin((c + r) * 0.5 + t * 1.1) + 3.0) / 6.0;
                return pal[Math.Clamp((int)(norm * (pal.Length - 1)), 0, pal.Length - 1)];
            });
        });
    }

    private void StartSpiralVortexFX()
    {
        var angle = 0.0;
        var (interval, scale) = HighRate(0.06 / Speed, 16.0);
        byte[] pal = { 0, 41, 67, 78, 33, 3 };
        StartScaledFXTimer(interval, steps =>
        {
            angle += 0.32 * scale * steps;
            Frame(k =>
            {
                var dx = BitchBoyKeyMap.KeyPositions[k].Col - 4.0;
                var dy = BitchBoyKeyMap.KeyPositions[k].Row - 2.0;
                var keyAngle = Math.Atan2(dy, dx);
                var diff = FMod(keyAngle - angle + Math.PI * 4, Math.PI * 2);
                var norm = Math.Max(0.0, 1.0 - diff / (Math.PI * 2));
                return pal[Math.Clamp((int)(norm * (pal.Length - 1)), 0, pal.Length - 1)];
            });
        });
    }

    /// <summary>C fmod semantics (result has the sign of the dividend), as Swift's fmod.</summary>
    private static double FMod(double a, double b) => a - b * Math.Truncate(a / b);

    private void StartEQDanceFX()
    {
        int[] heights = { 1, 2, 3, 4, 3, 2, 4, 2 };
        StartFXTimer(0.08 / Speed, () =>
        {
            for (var c = 0; c < 8; c++) heights[c] = Math.Clamp(heights[c] + _rnd.Next(-2, 3), 0, 5);
            Frame(k =>
            {
                var (col, row) = BitchBoyKeyMap.KeyPositions[k];
                if (col < 8)
                {
                    var level = 4 - row;
                    return level < heights[col] ? (byte)(40 + level * 20) : (byte)0;
                }
                return (byte)_rnd.Next(20, 71);
            });
        });
    }

    private void StartColorChaseFX()
    {
        var head = 0;
        byte[] trail = { 3, 78, 87, 74, 61, 72, 57 };
        StartFXTimer(0.05 / Speed, () =>
        {
            head = (head + 1) % 49;
            Frame(k =>
            {
                var dist = (head - k + 49) % 49;
                return dist < trail.Length ? trail[dist] : (byte)0;
            });
        });
    }

    // --- Mascot & panic -----------------------------------------------------------------------

    private static readonly string[] MascotQuotes =
    {
        "\"CORE TELEMETRY NOMINAL // 100%\"",
        "\"ALL 69 HARDWARE CONTROLS LIVE\"",
        "\"LOW LATENCY CORE AUDIO & MIDI ENGINE\"",
        "\"CALIBRATED 12-BIT ADC STREAMING\"",
        "\"HOLD SHIFT TO MULTI-SELECT CHANNELS\"",
        "\"USB BUFFER HEALTH: 0 DROPPED FRAMES\"",
        "\"TAYLOR FOSSEN ENGINEERING EDITION\"",
        "\"HARDWARE CONTROLLER SYNCHRONIZED\"",
        "\"DUAL USB-MIDI PIPELINE ONLINE\"",
        "\"DSP MATRIX CALIBRATION COMPLETE\"",
        "\"STUDIO MASTER ROUTING ENGAGED\"",
    };

    private int _mascotSpeechToken;

    public void TriggerMascotTap()
    {
        MascotScale = 1.1;
        Play(SoundEffect.MascotSqueak);
        MascotSpeech = MascotQuotes[_rnd.Next(MascotQuotes.Length)];
        MascotSpeechVisible = true;
        var token = ++_mascotSpeechToken;
        After(180, () => MascotScale = 1.0);
        After(180 + 6170, () =>
        {
            if (token == _mascotSpeechToken) MascotSpeechVisible = false;
        });
    }

    public void BlackoutPanic()
    {
        StopFXTimer();
        CurrentFXMode = LEDFXMode.StaticFX;
        for (var i = 0; i < 49; i++)
        {
            Controls[i].IdleVelocity = 0;
            Controls[i].CurrentLED = 0;
        }
        NotifyControls();
        SyncLEDDisplayFromControls(true);
        for (var i = 0; i < 49; i++) SendNoteOn(Controls[i].Number, 0);
        LastStreamMessage = "BLACKOUT / PANIC ALL LEDS OFF";
        Log("PANIC BLACKOUT TRIGGERED");
    }
}
