using System.Text.Json;
using System.Text.Json.Serialization;

namespace BitchManager.Models;

public sealed class CustomLightEffect
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public bool IsProcedural { get; set; }
    /// <summary>Each frame is 49 velocities (0..127).</summary>
    [JsonConverter(typeof(FrameListConverter))]
    public List<byte[]> Frames { get; set; } = new();
    public double Fps { get; set; } = 10.0;
    public CustomFXLoopMode LoopMode { get; set; } = CustomFXLoopMode.Loop;
    public CustomWaveShape WaveShape { get; set; } = CustomWaveShape.Sine;
    public CustomWaveDirection WaveDirection { get; set; } = CustomWaveDirection.LeftToRight;
    public double WaveFrequency { get; set; } = 1.0;
    public byte MinVelocity { get; set; }
    public byte MaxVelocity { get; set; } = 78;

    public CustomLightEffect Clone()
    {
        var c = (CustomLightEffect)MemberwiseClone();
        c.Frames = Frames.Select(f => (byte[])f.Clone()).ToList();
        return c;
    }

    public static byte[] EmptyFrame(byte fill = 0) => Enumerable.Repeat(fill, 49).ToArray();

    public static CustomLightEffect BuildDefaultConnectEffect()
    {
        var frames = new List<byte[]>();
        byte[] sweep = { 78, 87, 74, 57, 41, 67, 3 };
        for (var step = 0; step < 6; step++)
        {
            var f = EmptyFrame();
            var left = step * 2;
            var right = 10 - step * 2;
            for (var k = 0; k < 49; k++)
            {
                var p = BitchBoyKeyMap.KeyPositions[k];
                if (Math.Abs(p.Col - left) <= 1 || Math.Abs(p.Col - right) <= 1)
                    f[k] = sweep[(step + p.Row) % sweep.Length];
            }
            frames.Add(f);
        }
        frames.Add(EmptyFrame(87));
        frames.Add(EmptyFrame(0));
        var burst = EmptyFrame(78);
        for (var k = 40; k < 49; k++) burst[k] = 96;
        frames.Add(burst);
        frames.Add(EmptyFrame(3));
        return new CustomLightEffect { Name = "BITCHBOY CONNECT IGNITION", Frames = frames, Fps = 14.0, LoopMode = CustomFXLoopMode.OneShot };
    }

    public static List<CustomLightEffect> BuildStarterEffects()
    {
        var connect = BuildDefaultConnectEffect();

        var heart1 = EmptyFrame();
        var heart2 = EmptyFrame();
        (int, int)[] heartCoords =
        {
            (2, 0), (3, 0), (5, 0), (6, 0),
            (1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (6, 1), (7, 1),
            (2, 2), (3, 2), (4, 2), (5, 2), (6, 2),
            (3, 3), (4, 3), (5, 3),
            (4, 4),
        };
        for (var k = 0; k < 49; k++)
        {
            var p = BitchBoyKeyMap.KeyPositions[k];
            if (heartCoords.Contains((p.Col, p.Row)))
            {
                heart1[k] = 57;
                heart2[k] = 72;
            }
        }
        var heart = new CustomLightEffect
        {
            Name = "NEON HEART PULSE",
            Frames = new() { heart1, heart2, (byte[])heart1.Clone(), EmptyFrame() },
            Fps = 5.0,
            LoopMode = CustomFXLoopMode.Loop,
        };

        var xFrames = new List<byte[]>();
        byte[] pal = { 78, 41, 67, 57, 74, 87 };
        for (var step = 0; step < 6; step++)
        {
            var f = EmptyFrame();
            for (var k = 0; k < 49; k++)
            {
                var p = BitchBoyKeyMap.KeyPositions[k];
                if ((p.Col + p.Row + step) % 3 == 0 || (p.Col - p.Row + 10 + step) % 3 == 0)
                    f[k] = pal[(step + p.Col) % pal.Length];
            }
            xFrames.Add(f);
        }
        var cross = new CustomLightEffect { Name = "CYBER CROSS CHASE", Frames = xFrames, Fps = 8.0, LoopMode = CustomFXLoopMode.PingPong };

        var barFrames = new List<byte[]>();
        byte[] barColors = { 72, 61, 96, 74, 87, 33, 78, 41, 67, 57, 3 };
        for (var c = 0; c < 11; c++)
        {
            var f = EmptyFrame();
            for (var k = 0; k < 49; k++)
            {
                var col = BitchBoyKeyMap.KeyPositions[k].Col;
                if (col == c) f[k] = barColors[c];
                else if (Math.Abs(col - c) == 1) f[k] = 61;
            }
            barFrames.Add(f);
        }
        var bar = new CustomLightEffect { Name = "11-COL LASER SWEEP", Frames = barFrames, Fps = 14.0, LoopMode = CustomFXLoopMode.PingPong };

        var synth = new CustomLightEffect
        {
            Name = "RADIAL HYPERSPACE",
            IsProcedural = true,
            Frames = new() { EmptyFrame(78) },
            Fps = 15.0,
            LoopMode = CustomFXLoopMode.Loop,
            WaveShape = CustomWaveShape.Radial,
            WaveDirection = CustomWaveDirection.CenterOut,
            WaveFrequency = 1.4,
            MinVelocity = 0,
            MaxVelocity = 78,
        };

        return new() { connect, heart, cross, bar, synth };
    }
}

/// <summary>
/// Writes frames as arrays of numbers like Swift's [[UInt8]] (System.Text.Json would write byte[] as base64),
/// so clipboard FX JSON is interchangeable with the Mac app. Also reads base64 strings saved by older builds.
/// </summary>
public sealed class FrameListConverter : JsonConverter<List<byte[]>>
{
    public override List<byte[]> Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
    {
        var list = new List<byte[]>();
        if (r.TokenType == JsonTokenType.Null) return list;
        if (r.TokenType != JsonTokenType.StartArray) throw new JsonException();
        while (r.Read() && r.TokenType != JsonTokenType.EndArray)
        {
            if (r.TokenType == JsonTokenType.String)
            {
                list.Add(r.GetBytesFromBase64());
                continue;
            }
            if (r.TokenType != JsonTokenType.StartArray) throw new JsonException();
            var frame = new List<byte>(49);
            while (r.Read() && r.TokenType != JsonTokenType.EndArray)
                frame.Add((byte)Math.Clamp(r.GetInt32(), 0, 255));
            list.Add(frame.ToArray());
        }
        return list;
    }

    public override void Write(Utf8JsonWriter w, List<byte[]> value, JsonSerializerOptions o)
    {
        w.WriteStartArray();
        foreach (var frame in value)
        {
            w.WriteStartArray();
            foreach (var b in frame) w.WriteNumberValue(b);
            w.WriteEndArray();
        }
        w.WriteEndArray();
    }
}

public sealed class ReactivePulseEvent
{
    public Guid Id { get; } = Guid.NewGuid();
    public int OriginKeyIndex { get; init; }
    public double OriginCol { get; init; }
    public double OriginRow { get; init; }
    public ReactiveKeyFXMode Mode { get; init; }
    public byte BaseVelocity { get; init; }
    public double Age { get; set; }
    public HashSet<int> LightningTargets { get; set; } = new();
}
