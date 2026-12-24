using System.IO;
using BitchManager.Models;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace BitchManager.Platform;

/// <summary>
/// Low-latency UI sound player. The Mac app plays the built-in macOS alert sounds (Tink, Pop, Glass…);
/// those are Apple's and don't exist on Windows, so this synthesises a similar-sounding short sound
/// for each name, and mixes them through one always-open output so sounds can overlap with no lag.
/// </summary>
public static class SoundEngine
{
    private const int Rate = 44100;
    private static readonly WaveFormat Format = WaveFormat.CreateIeeeFloatWaveFormat(Rate, 2);
    private static MixingSampleProvider? _mixer;
    private static WaveOutEvent? _out;
    private static readonly Dictionary<string, float[]> Cache = new();
    private static readonly object Lock = new();
    private static bool _failed;

    private static bool Ensure()
    {
        if (_failed) return false;
        if (_mixer != null) return true;
        try
        {
            _mixer = new MixingSampleProvider(Format) { ReadFully = true };
            _out = new WaveOutEvent { DesiredLatency = 60, NumberOfBuffers = 3 };
            _out.Init(_mixer);
            _out.Play();
            return true;
        }
        catch
        {
            _failed = true;
            return false;
        }
    }

    public static void PlaySamples(float[] stereo)
    {
        lock (Lock)
        {
            if (!Ensure()) return;
            _mixer!.AddMixerInput(new BufferProvider(stereo));
        }
    }

    public static void PlayNamed(string name)
    {
        float[] samples;
        lock (Lock)
        {
            if (!Cache.TryGetValue(name, out samples!))
            {
                samples = Synth(name);
                Cache[name] = samples;
            }
        }
        PlaySamples(samples);
    }

    public static void PlayNamedAfter(string name, int ms)
    {
        _ = Task.Delay(ms).ContinueWith(_ => PlayNamed(name));
    }

    /// <summary>Loads any audio file Windows can decode (wav, mp3, aiff, m4a…) into the mixer format.</summary>
    public static float[]? LoadFile(string path)
    {
        try
        {
            using var reader = new AudioFileReader(path);
            ISampleProvider sp = reader;
            if (sp.WaveFormat.Channels == 1) sp = new MonoToStereoSampleProvider(sp);
            else if (sp.WaveFormat.Channels > 2) return null;
            if (sp.WaveFormat.SampleRate != Rate) sp = new WdlResamplingSampleProvider(sp, Rate);
            var list = new List<float>();
            var buf = new float[Rate];
            int n;
            while ((n = sp.Read(buf, 0, buf.Length)) > 0 && list.Count < Rate * 2 * 30)
                list.AddRange(buf.AsSpan(0, n).ToArray());
            return list.ToArray();
        }
        catch
        {
            return null;
        }
    }

    private sealed class BufferProvider : ISampleProvider
    {
        private readonly float[] _data;
        private int _pos;
        public BufferProvider(float[] data) => _data = data;
        public WaveFormat WaveFormat => Format;

        public int Read(float[] buffer, int offset, int count)
        {
            var n = Math.Min(count, _data.Length - _pos);
            if (n <= 0) return 0;
            Array.Copy(_data, _pos, buffer, offset, n);
            _pos += n;
            return n;
        }
    }

    // --- Synthesis -------------------------------------------------------------------------------

    private static float[] Synth(string name) => name switch
    {
        "Tink" => Tone(new[] { (2600.0, 1.0), (5200.0, 0.3) }, 0.09, 45, 0.35),
        "Pop" => Sweep(900, 260, 0.06, 0.45),
        "Morse" => Tone(new[] { (1050.0, 1.0) }, 0.07, 6, 0.25, square: true),
        "Purr" => Tone(new[] { (110.0, 1.0), (220.0, 0.5) }, 0.22, 10, 0.3, tremolo: 32),
        "Glass" => Tone(new[] { (1568.0, 1.0), (2349.0, 0.5), (3136.0, 0.3) }, 0.55, 7, 0.3),
        "Hero" => Concat(Tone(new[] { (784.0, 1.0), (1568.0, 0.3) }, 0.12, 12, 0.25),
                         Tone(new[] { (1047.0, 1.0), (2093.0, 0.3) }, 0.12, 12, 0.25),
                         Tone(new[] { (1319.0, 1.0), (2637.0, 0.3) }, 0.4, 7, 0.28)),
        "Basso" => Tone(new[] { (98.0, 1.0), (196.0, 0.6), (294.0, 0.3) }, 0.45, 6, 0.45),
        "Blow" => Noise(0.25, 0.22),
        "Ping" => Tone(new[] { (1760.0, 1.0), (3520.0, 0.2) }, 0.45, 8, 0.3),
        "Sosumi" => Concat(Tone(new[] { (880.0, 1.0) }, 0.08, 20, 0.28), Tone(new[] { (660.0, 1.0) }, 0.18, 12, 0.28)),
        "Bottle" => Tone(new[] { (440.0, 1.0), (880.0, 0.15) }, 0.2, 14, 0.35, vibrato: 6),
        "Submarine" => Tone(new[] { (620.0, 1.0), (1240.0, 0.2) }, 0.8, 4, 0.3),
        _ => Tone(new[] { (1200.0, 1.0) }, 0.08, 20, 0.3),
    };

    private static float[] Tone((double Freq, double Amp)[] partials, double seconds, double decay, double gain,
        bool square = false, double tremolo = 0, double vibrato = 0)
    {
        var n = (int)(seconds * Rate);
        var data = new float[n * 2];
        for (var i = 0; i < n; i++)
        {
            var t = (double)i / Rate;
            var env = Math.Exp(-decay * t) * Math.Min(1.0, t * 800);
            if (tremolo > 0) env *= 0.6 + 0.4 * Math.Sin(2 * Math.PI * tremolo * t);
            double s = 0;
            foreach (var (f, a) in partials)
            {
                var ff = vibrato > 0 ? f * (1 + 0.01 * Math.Sin(2 * Math.PI * vibrato * t)) : f;
                var ph = Math.Sin(2 * Math.PI * ff * t);
                s += a * (square ? Math.Sign(ph) * 0.6 : ph);
            }
            var v = (float)(s * env * gain);
            data[i * 2] = v;
            data[i * 2 + 1] = v;
        }
        return data;
    }

    private static float[] Sweep(double f0, double f1, double seconds, double gain)
    {
        var n = (int)(seconds * Rate);
        var data = new float[n * 2];
        double phase = 0;
        for (var i = 0; i < n; i++)
        {
            var t = (double)i / Rate;
            var f = f0 + (f1 - f0) * (t / seconds);
            phase += 2 * Math.PI * f / Rate;
            var env = Math.Exp(-30 * t) * Math.Min(1.0, t * 1500);
            var v = (float)(Math.Sin(phase) * env * gain);
            data[i * 2] = v;
            data[i * 2 + 1] = v;
        }
        return data;
    }

    private static float[] Noise(double seconds, double gain)
    {
        var rnd = new Random(7);
        var n = (int)(seconds * Rate);
        var data = new float[n * 2];
        double lp = 0;
        for (var i = 0; i < n; i++)
        {
            var t = (double)i / Rate;
            lp += 0.08 * (rnd.NextDouble() * 2 - 1 - lp);
            var env = Math.Sin(Math.PI * t / seconds);
            var v = (float)(lp * 3 * env * gain);
            data[i * 2] = v;
            data[i * 2 + 1] = v;
        }
        return data;
    }

    private static float[] Concat(params float[][] parts) => parts.SelectMany(p => p).ToArray();
}

/// <summary>User-uploaded replacement sounds (Swift CustomSoundBank). Files are copied to %APPDATA%\BitchManager\CustomSounds.</summary>
public sealed class CustomSoundBank
{
    public static readonly CustomSoundBank Shared = new();
    private const string StorageKey = "BitchBoy_CustomSoundMap_v1";
    private Dictionary<string, string> _paths;
    private readonly Dictionary<string, float[]> _cache = new();

    private CustomSoundBank()
    {
        _paths = Prefs.Get<Dictionary<string, string>>(StorageKey) ?? new();
    }

    public IReadOnlyDictionary<string, string> SoundPaths => _paths;

    public string? PathFor(SoundEffect e) =>
        _paths.TryGetValue(e.RawValue(), out var p) && !string.IsNullOrEmpty(p) && File.Exists(p) ? p : null;

    public string? FileName(SoundEffect e) => PathFor(e) is { } p ? Path.GetFileName(p) : null;

    public string SetCustomSound(string sourcePath, SoundEffect e)
    {
        var dir = Path.Combine(Prefs.AppDir, "CustomSounds");
        Directory.CreateDirectory(dir);
        var ext = Path.GetExtension(sourcePath);
        if (string.IsNullOrEmpty(ext)) ext = ".wav";
        var safeKey = e.RawValue().Replace(" ", "_");
        var dest = Path.Combine(dir, $"{safeKey}_{Path.GetFileNameWithoutExtension(sourcePath)}{ext}");
        string stored;
        try
        {
            // Re-picking the already-stored copy must not delete it before copying it onto itself.
            if (!string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                File.Copy(sourcePath, dest, overwrite: true);
            stored = dest;
        }
        catch
        {
            stored = sourcePath;
        }
        _cache.Remove(stored);
        _paths[e.RawValue()] = stored;
        Prefs.Set(StorageKey, _paths);
        return stored;
    }

    public void ClearCustomSound(SoundEffect e)
    {
        if (_paths.TryGetValue(e.RawValue(), out var p)) _cache.Remove(p);
        _paths.Remove(e.RawValue());
        Prefs.Set(StorageKey, _paths);
    }

    public void ClearAll()
    {
        _cache.Clear();
        _paths.Clear();
        Prefs.Remove(StorageKey);
    }

    public bool PlayCustomIfAvailable(SoundEffect e)
    {
        var p = PathFor(e);
        if (p == null) return false;
        if (!_cache.TryGetValue(p, out var samples))
        {
            samples = SoundEngine.LoadFile(p)!;
            if (samples == null) return false;
            _cache[p] = samples;
        }
        SoundEngine.PlaySamples(samples);
        return true;
    }
}

public static class SoundEffectPlayer
{
    public static void Play(this SoundEffect e, SoundPack pack)
    {
        if (pack == SoundPack.Mute) return;
        if (pack == SoundPack.CustomUser && CustomSoundBank.Shared.PlayCustomIfAvailable(e)) return;

        switch (pack)
        {
            case SoundPack.Arcade8Bit:
            case SoundPack.CustomUser:
                switch (e)
                {
                    case SoundEffect.KeyTap: SoundEngine.PlayNamed("Tink"); break;
                    case SoundEffect.FaderSlide: SoundEngine.PlayNamed("Pop"); break;
                    case SoundEffect.KnobTick: SoundEngine.PlayNamed("Morse"); break;
                    case SoundEffect.MascotSqueak: SoundEngine.PlayNamed("Purr"); break;
                    case SoundEffect.PresetSwitch: SoundEngine.PlayNamed("Glass"); break;
                    case SoundEffect.HardwareConnected: SoundEngine.PlayNamed("Glass"); SoundEngine.PlayNamedAfter("Hero", 140); break;
                    case SoundEffect.HardwareDisconnected: SoundEngine.PlayNamed("Basso"); break;
                }
                break;
            case SoundPack.MechanicalClick:
                switch (e)
                {
                    case SoundEffect.KeyTap: SoundEngine.PlayNamed("Pop"); break;
                    case SoundEffect.FaderSlide: SoundEngine.PlayNamed("Tink"); break;
                    case SoundEffect.KnobTick: SoundEngine.PlayNamed("Tink"); break;
                    case SoundEffect.MascotSqueak: SoundEngine.PlayNamed("Blow"); break;
                    case SoundEffect.PresetSwitch: SoundEngine.PlayNamed("Ping"); break;
                    case SoundEffect.HardwareConnected: SoundEngine.PlayNamed("Ping"); SoundEngine.PlayNamedAfter("Glass", 140); break;
                    case SoundEffect.HardwareDisconnected: SoundEngine.PlayNamed("Sosumi"); break;
                }
                break;
            case SoundPack.SciFiBeeps:
                switch (e)
                {
                    case SoundEffect.KeyTap: SoundEngine.PlayNamed("Morse"); break;
                    case SoundEffect.FaderSlide: SoundEngine.PlayNamed("Purr"); break;
                    case SoundEffect.KnobTick: SoundEngine.PlayNamed("Bottle"); break;
                    case SoundEffect.MascotSqueak: SoundEngine.PlayNamed("Hero"); break;
                    case SoundEffect.PresetSwitch: SoundEngine.PlayNamed("Submarine"); break;
                    case SoundEffect.HardwareConnected: SoundEngine.PlayNamed("Submarine"); SoundEngine.PlayNamedAfter("Hero", 140); break;
                    case SoundEffect.HardwareDisconnected: SoundEngine.PlayNamed("Blow"); break;
                }
                break;
        }
    }
}
