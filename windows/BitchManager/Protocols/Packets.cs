using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using BitchManager.Models;

namespace BitchManager.Protocols;

public static class ArtNetPacketBuilder
{
    public static byte[] BuildDMXPacket(ushort universe, IReadOnlyList<byte> channels, byte sequence = 0)
    {
        var d = new List<byte>(18 + 512);
        d.AddRange(new byte[] { 0x41, 0x72, 0x74, 0x2D, 0x4E, 0x65, 0x74, 0x00 }); // "Art-Net\0"
        d.AddRange(new byte[] { 0x00, 0x50 }); // OpDmx, little endian
        d.AddRange(new byte[] { 0x00, 0x0E }); // ProtVer 14
        d.Add(sequence);
        d.Add(0x00); // physical
        d.Add((byte)(universe & 0xFF));
        d.Add((byte)((universe >> 8) & 0x7F));
        d.AddRange(new byte[] { 0x02, 0x00 }); // length 512
        for (var i = 0; i < 512; i++) d.Add(i < channels.Count ? channels[i] : (byte)0);
        return d.ToArray();
    }
}

public static class SACNPacketBuilder
{
    public static readonly byte[] SenderCID =
    {
        0x42, 0x42, 0x4D, 0x41, 0x4E, 0x41, 0x47, 0x45,
        0x52, 0x2D, 0x53, 0x41, 0x43, 0x4E, 0x30, 0x31,
    };

    public static byte[] BuildDMXPacket(ushort universe, IReadOnlyList<byte> channels, byte sequence = 0, byte priority = 100,
        string sourceName = "BitchManager Pro Show Control")
    {
        var d = new List<byte>(638);
        d.AddRange(new byte[] { 0x00, 0x10, 0x00, 0x00 });
        d.AddRange(new byte[] { 0x41, 0x53, 0x43, 0x2D, 0x45, 0x31, 0x2E, 0x31, 0x37, 0x00, 0x00, 0x00 });
        d.AddRange(new byte[] { 0x72, 0x6E });
        d.AddRange(new byte[] { 0x00, 0x00, 0x00, 0x04 });
        d.AddRange(SenderCID);
        d.AddRange(new byte[] { 0x72, 0x58 });
        d.AddRange(new byte[] { 0x00, 0x00, 0x00, 0x02 });
        var name = Encoding.UTF8.GetBytes(sourceName).Take(63).ToList();
        while (name.Count < 64) name.Add(0);
        d.AddRange(name);
        d.Add(priority);
        d.AddRange(new byte[] { 0x00, 0x00 });
        d.Add(sequence);
        d.Add(0x00);
        d.Add((byte)((universe >> 8) & 0xFF));
        d.Add((byte)(universe & 0xFF));
        d.AddRange(new byte[] { 0x72, 0x0B, 0x02, 0xA1, 0x00, 0x00, 0x00, 0x01, 0x02, 0x01, 0x00 });
        for (var i = 0; i < 512; i++) d.Add(i < channels.Count ? channels[i] : (byte)0);
        return d.ToArray();
    }
}

public static class OSCPacketBuilder
{
    private static void Pad(List<byte> d)
    {
        while (d.Count % 4 != 0) d.Add(0);
    }

    private static void AddString(List<byte> d, string s)
    {
        d.AddRange(Encoding.UTF8.GetBytes(s));
        d.Add(0);
        Pad(d);
    }

    public static byte[] BuildMessage(string address, OSCArgumentType argType, string argValue) =>
        BuildMessage(address, argType.RawValue(), argValue);

    public static byte[] BuildMessage(string address, string argType, string argValue)
    {
        var d = new List<byte>();
        AddString(d, address);
        switch (argType)
        {
            case "FLOAT":
            {
                AddString(d, ",f");
                var f = float.TryParse(argValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var fv) ? fv : 1.0f;
                var b = new byte[4];
                BinaryPrimitives.WriteInt32BigEndian(b, BitConverter.SingleToInt32Bits(f));
                d.AddRange(b);
                break;
            }
            case "INT":
            {
                AddString(d, ",i");
                var i = int.TryParse(argValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var iv) ? iv : 1;
                var b = new byte[4];
                BinaryPrimitives.WriteInt32BigEndian(b, i);
                d.AddRange(b);
                break;
            }
            case "STRING":
                AddString(d, ",s");
                AddString(d, argValue);
                break;
            case "BOOLEAN_TRUE":
                AddString(d, ",T");
                break;
            case "BOOLEAN_FALSE":
                AddString(d, ",F");
                break;
            default:
                d.AddRange(new byte[] { 0x2C, 0, 0, 0 });
                break;
        }
        return d.ToArray();
    }

    /// <summary>Minimal OSC decoder for inbound packets: address plus a readable argument list.</summary>
    public static (string Address, string Args)? Parse(byte[] data)
    {
        try
        {
            var pos = 0;
            string ReadStr()
            {
                var start = pos;
                while (pos < data.Length && data[pos] != 0) pos++;
                var s = Encoding.UTF8.GetString(data, start, pos - start);
                pos++;
                while (pos % 4 != 0) pos++;
                return s;
            }
            var addr = ReadStr();
            if (!addr.StartsWith('/')) return null;
            if (pos >= data.Length) return (addr, "");
            var tags = ReadStr();
            var args = new List<string>();
            foreach (var t in tags.TrimStart(','))
            {
                switch (t)
                {
                    case 'f':
                        args.Add(BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(pos, 4))).ToString("0.###", CultureInfo.InvariantCulture));
                        pos += 4;
                        break;
                    case 'i':
                        args.Add(BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(pos, 4)).ToString(CultureInfo.InvariantCulture));
                        pos += 4;
                        break;
                    case 's':
                        args.Add($"\"{ReadStr()}\"");
                        break;
                    case 'T': args.Add("TRUE"); break;
                    case 'F': args.Add("FALSE"); break;
                    default: args.Add(t.ToString()); break;
                }
            }
            return (addr, string.Join(" ", args));
        }
        catch
        {
            return null;
        }
    }
}

public static class Hex
{
    public static string Dump(IEnumerable<byte> bytes) => string.Join(" ", bytes.Select(b => b.ToString("X2")));
}
