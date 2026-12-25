using System.Windows;
using System.Windows.Media;

namespace BitchManager.Models;

public static class BitchBoyKeyMap
{
    // Static fields initialise in declaration order: the note arrays must come before
    // BuildNoteTable() reads them, or it sees null (the v3.0.0 port's launch crash).
    public static readonly byte[][] GridNotes =
    {
        new byte[] { 64, 65, 66, 67, 96, 97, 98, 99 },
        new byte[] { 60, 61, 62, 63, 92, 93, 94, 95 },
        new byte[] { 56, 57, 58, 59, 88, 89, 90, 91 },
        new byte[] { 52, 53, 54, 55, 84, 85, 86, 87 },
    };
    public static readonly byte[] StripNotes = { 48, 49, 50, 51, 80, 81, 82, 83 };
    public static readonly byte[] PadNotes = { 44, 45, 46, 40, 41, 42, 36, 37, 38 };

    public static readonly (int Col, int Row)[] KeyPositions = BuildPositions();
    public static readonly double[,] KeyDistances = BuildDistances();
    public static readonly int[] NoteToIndex = BuildNoteTable();
    public static readonly int[] CcToIndex = BuildCcTable();

    private static (int, int)[] BuildPositions()
    {
        var pos = new List<(int, int)>();
        for (var r = 0; r < 4; r++) for (var c = 0; c < 8; c++) pos.Add((c, r));
        for (var c = 0; c < 8; c++) pos.Add((c, 4));
        for (var r = 0; r < 3; r++) for (var c = 0; c < 3; c++) pos.Add((8 + c, r));
        return pos.ToArray();
    }

    private static double[,] BuildDistances()
    {
        var m = new double[49, 49];
        for (var i = 0; i < 49; i++)
        for (var j = 0; j < 49; j++)
        {
            var dx = KeyPositions[i].Col - KeyPositions[j].Col;
            var dy = KeyPositions[i].Row - KeyPositions[j].Row;
            m[i, j] = Math.Sqrt(dx * dx + dy * dy);
        }
        return m;
    }

    private static int[] BuildNoteTable()
    {
        var t = Enumerable.Repeat(-1, 128).ToArray();
        var idx = 0;
        for (var r = 0; r < 4; r++) for (var c = 0; c < 8; c++) t[GridNotes[r][c]] = idx++;
        foreach (var n in StripNotes) t[n] = idx++;
        foreach (var n in PadNotes) t[n] = idx++;
        return t;
    }

    private static int[] BuildCcTable()
    {
        var t = Enumerable.Repeat(-1, 128).ToArray();
        for (var i = 0; i < 8; i++) t[i] = 49 + i;
        for (var i = 0; i < 4; i++) t[8 + i] = 57 + i;
        for (var i = 0; i < 8; i++) t[20 + i] = 61 + i;
        return t;
    }
}

public enum StudioModuleID
{
    [Raw("MIDI ROUTER // OUT")] MidiRouter,
    [Raw("MEMORY SLOTS // BANK")] MemorySlots,
    [Raw("CUSTOM FX STUDIO")] CustomFXStudio,
    [Raw("REACTIVE KEY FX // LIVE")] ReactiveKeyFX,
    [Raw("SHOW CONTROL // OSC STUDIO")] ShowControl,
    [Raw("PROTOCOL TERMINAL // MONITOR")] Terminal,
    [Raw("8X4 KEY GRID // 32 KEYS")] KeyGrid8x4,
    [Raw("1X8 KEY STRIP // 8 KEYS")] KeyStrip1x8,
    [Raw("3X3 KEYPAD & MASCOT")] Keypad3x3,
    [Raw("8 VERTICAL FADERS // CC 0-7")] VerticalFaders,
    [Raw("4 HORIZONTAL FADERS // CC 8-11")] HorizontalFaders,
    [Raw("2X4 ROTARY KNOBS // CC 20-27")] RotaryKnobs,
    [Raw("COLOR PICKER // LED HUD")] ColorPickerHUD,
    [Raw("HARDWARE MIDI & MUTE // I/O")] HardwareMIDIFilter,
}

public static class StudioModuleIDExt
{
    public static StudioModuleID Parse(string? s)
    {
        if (s == "SHOW CONTROL // MSC OSC DMX") return StudioModuleID.ShowControl;
        return Raw.Parse<StudioModuleID>(s) ?? StudioModuleID.ShowControl;
    }

    public static string ShortName(this StudioModuleID m) => m switch
    {
        StudioModuleID.MidiRouter => "MIDI ROUTER",
        StudioModuleID.MemorySlots => "MEMORY SLOTS",
        StudioModuleID.CustomFXStudio => "CUSTOM FX",
        StudioModuleID.ReactiveKeyFX => "REACTIVE FX",
        StudioModuleID.ShowControl => "SHOW CTRL",
        StudioModuleID.Terminal => "TERMINAL",
        StudioModuleID.KeyGrid8x4 => "KEY GRID",
        StudioModuleID.KeyStrip1x8 => "KEY STRIP",
        StudioModuleID.Keypad3x3 => "3X3 KEYPAD",
        StudioModuleID.VerticalFaders => "V-FADERS",
        StudioModuleID.HorizontalFaders => "H-FADERS",
        StudioModuleID.RotaryKnobs => "KNOBS",
        StudioModuleID.ColorPickerHUD => "COLOR PICKER",
        _ => "HW MIDI",
    };

    public static string Icon(this StudioModuleID m) => m switch
    {
        StudioModuleID.MidiRouter => "point.3.connected.trianglepath.dotted",
        StudioModuleID.MemorySlots => "memorychip.fill",
        StudioModuleID.CustomFXStudio => "wand.and.stars",
        StudioModuleID.ReactiveKeyFX => "waveform.circle.fill",
        StudioModuleID.ShowControl => "dot.radiowaves.left.and.right",
        StudioModuleID.Terminal => "apple.terminal.fill",
        StudioModuleID.KeyGrid8x4 => "square.grid.4x3.fill",
        StudioModuleID.KeyStrip1x8 => "rectangle.split.3x1.fill",
        StudioModuleID.Keypad3x3 => "circle.grid.3x3.fill",
        StudioModuleID.VerticalFaders => "slider.vertical.3",
        StudioModuleID.HorizontalFaders => "slider.horizontal.below.rectangle",
        StudioModuleID.RotaryKnobs => "dial.low.fill",
        StudioModuleID.ColorPickerHUD => "paintpalette.fill",
        _ => "switch.2",
    };

    public static Size IdealWindowSize(this StudioModuleID m) => m switch
    {
        StudioModuleID.MidiRouter => new(375, 490),
        StudioModuleID.MemorySlots => new(375, 285),
        StudioModuleID.CustomFXStudio => new(375, 520),
        StudioModuleID.ReactiveKeyFX => new(375, 265),
        StudioModuleID.ShowControl => new(420, 560),
        StudioModuleID.Terminal => new(460, 430),
        StudioModuleID.KeyGrid8x4 => new(460, 270),
        StudioModuleID.KeyStrip1x8 => new(460, 160),
        StudioModuleID.Keypad3x3 => new(280, 380),
        StudioModuleID.VerticalFaders => new(460, 260),
        StudioModuleID.HorizontalFaders => new(340, 220),
        StudioModuleID.RotaryKnobs => new(280, 360),
        StudioModuleID.ColorPickerHUD => new(360, 400),
        _ => new(380, 530),
    };

    public static Size MinWindowSize(this StudioModuleID m) => m switch
    {
        StudioModuleID.MidiRouter => new(320, 420),
        StudioModuleID.MemorySlots => new(320, 245),
        StudioModuleID.CustomFXStudio => new(320, 450),
        StudioModuleID.ReactiveKeyFX => new(320, 225),
        StudioModuleID.ShowControl => new(340, 460),
        StudioModuleID.Terminal => new(320, 240),
        StudioModuleID.KeyGrid8x4 => new(360, 210),
        StudioModuleID.KeyStrip1x8 => new(360, 120),
        StudioModuleID.Keypad3x3 => new(220, 290),
        StudioModuleID.VerticalFaders => new(360, 190),
        StudioModuleID.HorizontalFaders => new(260, 160),
        StudioModuleID.RotaryKnobs => new(210, 280),
        StudioModuleID.ColorPickerHUD => new(280, 300),
        _ => new(320, 430),
    };

    public static double DefaultSlotHeight(this StudioModuleID m) => m switch
    {
        StudioModuleID.CustomFXStudio => 490,
        StudioModuleID.ReactiveKeyFX => 300,
        StudioModuleID.MidiRouter => 440,
        StudioModuleID.MemorySlots => 240,
        StudioModuleID.ShowControl => 480,
        StudioModuleID.Terminal => 340,
        StudioModuleID.KeyGrid8x4 => 250,
        StudioModuleID.KeyStrip1x8 => 140,
        StudioModuleID.Keypad3x3 => 330,
        StudioModuleID.VerticalFaders => 240,
        StudioModuleID.HorizontalFaders => 180,
        StudioModuleID.RotaryKnobs => 320,
        StudioModuleID.ColorPickerHUD => 350,
        _ => 460,
    };

    public static bool IsHardwareModule(this StudioModuleID m) => HardwareModules.Contains(m);

    public static readonly StudioModuleID[] ExpansionModules =
    {
        StudioModuleID.ShowControl, StudioModuleID.MemorySlots, StudioModuleID.MidiRouter, StudioModuleID.CustomFXStudio,
        StudioModuleID.ReactiveKeyFX, StudioModuleID.Terminal, StudioModuleID.HardwareMIDIFilter,
    };

    public static readonly StudioModuleID[] HardwareModules =
    {
        StudioModuleID.KeyGrid8x4, StudioModuleID.KeyStrip1x8, StudioModuleID.Keypad3x3, StudioModuleID.VerticalFaders,
        StudioModuleID.HorizontalFaders, StudioModuleID.RotaryKnobs, StudioModuleID.ColorPickerHUD,
    };

    public const double MinHeight = 160;
    public const double MaxHeight = 650;
}

public static class BitchBoyHardwareColor
{
    /// <summary>The hardware's fixed 128-entry velocity → RGB LED palette (Launchpad / APC mini mk2 chart).</summary>
    public static readonly uint[] PaletteRGB =
    {
        0x000000, 0x1E1E1E, 0x7F7F7F, 0xFFFFFF, 0xFF4C4C, 0xFF0000, 0x590000, 0x190000,
        0xFFBD6C, 0xFF5400, 0x591D00, 0x271B00, 0xFFFF4C, 0xFFFF00, 0x595900, 0x191900,
        0x88FF4C, 0x54FF00, 0x1D5900, 0x142B00, 0x4CFF4C, 0x00FF00, 0x005900, 0x001900,
        0x4CFF5E, 0x00FF19, 0x00590D, 0x001902, 0x4CFF88, 0x00FF55, 0x00591D, 0x001F12,
        0x4CFFB7, 0x00FF99, 0x005935, 0x001912, 0x4CC3FF, 0x00A9FF, 0x004152, 0x001019,
        0x4C88FF, 0x0055FF, 0x001D59, 0x000819, 0x4C4CFF, 0x0000FF, 0x000059, 0x000019,
        0x874CFF, 0x5400FF, 0x190064, 0x0F0030, 0xFF4CFF, 0xFF00FF, 0x590059, 0x190019,
        0xFF4C87, 0xFF0054, 0x59001D, 0x220013, 0xFF1500, 0x993500, 0x795100, 0x436400,
        0x033900, 0x005735, 0x00547F, 0x0000FF, 0x00454F, 0x2500CC, 0x7F7F7F, 0x202020,
        0xFF0000, 0xBDFF2D, 0xAFED06, 0x64FF09, 0x108B00, 0x00FF87, 0x00A9FF, 0x002AFF,
        0x3F00FF, 0x7A00FF, 0xB21A7D, 0x402100, 0xFF4A00, 0x88E106, 0x72FF15, 0x00FF00,
        0x3BFF26, 0x59FF71, 0x38FFCC, 0x5B8AFF, 0x3151C6, 0x877FE9, 0xD31DFF, 0xFF005D,
        0xFF7F00, 0xB9B000, 0x90FF00, 0x835D07, 0x392B00, 0x144C10, 0x0D5038, 0x15152A,
        0x16205A, 0x693C1C, 0xA8000A, 0xDE513D, 0xD86A1C, 0xFFE126, 0x9EE12F, 0x67B50F,
        0x1E1E30, 0xDCFF6B, 0x80FFBD, 0x9A99FF, 0x8E66FF, 0x404040, 0x757575, 0xE0FFFF,
        0xA00000, 0x350000, 0x1AD000, 0x074200, 0xB9B000, 0x3F3100, 0xB35F00, 0x4B1502,
    };

    public static Color PaletteColor(byte vel)
    {
        var rgb = PaletteRGB[Math.Min((int)vel, 127)];
        return Color.FromRgb((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF));
    }

    public static readonly Color Off = Pal.White(0.14);
    public static readonly Color White = PaletteColor(3);
    public static readonly Color Turquoise = PaletteColor(33);
    public static readonly Color Blue = PaletteColor(41);
    public static readonly Color Orange = PaletteColor(61);
    public static readonly Color Purple = PaletteColor(67);
    public static readonly Color Red = PaletteColor(72);
    public static readonly Color Yellow = PaletteColor(74);
    public static readonly Color Cyan = PaletteColor(78);
    public static readonly Color Brown = PaletteColor(83);
    public static readonly Color Green = PaletteColor(87);
    public static readonly Color Pink = PaletteColor(57);
    public static readonly Color Amber = PaletteColor(96);

    public sealed record Item(string Name, string ShortName, byte Velocity, Color Color);

    public static readonly Item[] AllItems =
    {
        new("OFF", "OFF", 0, Off), new("WHITE", "WHT", 3, White), new("TURQUOISE", "TRQ", 33, Turquoise),
        new("BLUE", "BLU", 41, Blue), new("ORANGE", "ORG", 61, Orange), new("PURPLE", "PRP", 67, Purple),
        new("RED", "RED", 72, Red), new("YELLOW", "YLW", 74, Yellow), new("CYAN", "CYN", 78, Cyan),
        new("BROWN", "BRN", 83, Brown), new("GREEN", "GRN", 87, Green), new("PINK", "PNK", 57, Pink),
        new("AMBER", "AMB", 96, Amber),
    };

    public static readonly byte[] KnownVelocities = { 0, 3, 33, 41, 57, 61, 67, 72, 74, 78, 83, 87, 96 };

    public static byte ClosestHardwareVelocity(byte vel) =>
        vel == 0 ? (byte)0 : KnownVelocities.OrderBy(k => Math.Abs(k - vel)).First();

    public static Color ColorFor(byte vel) => vel == 0 ? Off : PaletteColor(vel);

    public static string Label(byte vel) => vel switch
    {
        0 => "OFF",
        3 => "WHITE",
        33 => "TURQUOISE",
        41 => "BLUE",
        61 => "ORANGE",
        67 => "PURPLE",
        72 => "RED",
        74 => "YELLOW",
        78 => "CYAN",
        83 => "BROWN",
        87 => "GREEN",
        57 or 95 => "PINK",
        96 => "AMBER",
        _ => Label(KnownVelocities.OrderBy(k => Math.Abs(k - vel)).First()),
    };

    public static string FormattedLabel(byte vel) => vel == 0 ? "OFF (0)" : $"{Label(vel)} ({vel})";
}

public static class MidiText
{
    private static readonly string[] Names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
    public static string NoteName(byte note) => $"{Names[note % 12]}{note / 12 - 1}";
}
