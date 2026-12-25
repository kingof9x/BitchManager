using System.Globalization;
using System.Windows.Media;

namespace BitchManager.Models;

/// <summary>Colour helpers mirroring SwiftUI's Color initialisers.</summary>
public static class Pal
{
    public static Color Rgb(double r, double g, double b, double a = 1) =>
        Color.FromArgb(B(a), B(r), B(g), B(b));

    public static Color White(double w, double a = 1) => Rgb(w, w, w, a);

    public static Color WithOpacity(this Color c, double a) => Color.FromArgb(B(a * c.A / 255.0), c.R, c.G, c.B);

    private static byte B(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);

    /// <summary>macOS dark-mode system accent (the Graphite theme follows the system accent on the Mac).</summary>
    public static readonly Color SystemAccent = Color.FromRgb(0x0A, 0x84, 0xFF);
    public static readonly Color SystemRed = Color.FromRgb(0xFF, 0x45, 0x3A);
    public static readonly Color SystemGreen = Color.FromRgb(0x30, 0xD1, 0x58);
    public static readonly Color SystemOrange = Color.FromRgb(0xFF, 0x9F, 0x0A);
    public static readonly Color SystemYellow = Color.FromRgb(0xFF, 0xD6, 0x0A);
    public static readonly Color SystemBlue = Color.FromRgb(0x0A, 0x84, 0xFF);
    public static readonly Color SystemPurple = Color.FromRgb(0xBF, 0x5A, 0xF2);
    public static readonly Color SystemPink = Color.FromRgb(0xFF, 0x37, 0x5F);
    public static readonly Color SystemCyan = Color.FromRgb(0x64, 0xD2, 0xFF);
    public static readonly Color SystemMint = Color.FromRgb(0x63, 0xE6, 0xE2);
    public static readonly Color SystemTeal = Color.FromRgb(0x40, 0xC8, 0xE0);
    public static readonly Color SystemIndigo = Color.FromRgb(0x5E, 0x5C, 0xE6);
    public static readonly Color SystemGray = Color.FromRgb(0x8E, 0x8E, 0x93);
    public static readonly Color Primary = Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
    public static readonly Color Secondary = Color.FromArgb(0x99, 0xEB, 0xEB, 0xF5);
    public static readonly Color Tertiary = Color.FromArgb(0x4D, 0xEB, 0xEB, 0xF5);

    public static Color FromHex(string hex, Color fallback)
    {
        var clean = new string(hex.Where(char.IsLetterOrDigit).ToArray());
        if (!ulong.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
            v = 0;
        switch (clean.Length)
        {
            case 3:
                return Color.FromArgb(255, (byte)((v >> 8) * 17), (byte)(((v >> 4) & 0xF) * 17), (byte)((v & 0xF) * 17));
            case 6:
                return Color.FromArgb(255, (byte)(v >> 16), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF));
            case 8:
                return Color.FromArgb((byte)(v >> 24), (byte)((v >> 16) & 0xFF), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF));
            default:
                return fallback;
        }
    }

    public static Color FromHex(string hex) => FromHex(hex, Rgb(0.22, 0.96, 0.85));

    public static string ToHex(this Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static SolidColorBrush Brush(this Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}

public sealed class CustomChassisTheme : IEquatable<CustomChassisTheme>
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string PcbHex { get; set; } = "";
    public string BezelStartHex { get; set; } = "";
    public string BezelEndHex { get; set; } = "";
    public string AccentGlowHex { get; set; } = "";
    public string OutlineHex { get; set; } = "";
    public string HeaderTextHex { get; set; } = "";

    public Color PcbBackground => Pal.FromHex(PcbHex, Pal.Rgb(0.04, 0.24, 0.21));
    public Color[] OuterBezelColors => new[] { Pal.FromHex(BezelStartHex, Pal.White(0.94)), Pal.FromHex(BezelEndHex, Pal.White(0.55)) };
    public Color AccentPrimary => Pal.FromHex(AccentGlowHex, Pal.Rgb(0.22, 0.96, 0.85));
    public Color SectionOutline => Pal.FromHex(OutlineHex, Pal.Rgb(0.96, 0.52, 0.25));
    public Color HeaderText => Pal.FromHex(HeaderTextHex, Pal.Rgb(0.98, 0.90, 0.65));

    public CustomChassisTheme Clone() => (CustomChassisTheme)MemberwiseClone();

    public bool Equals(CustomChassisTheme? o) => o != null && Id == o.Id && Name == o.Name && PcbHex == o.PcbHex &&
        BezelStartHex == o.BezelStartHex && BezelEndHex == o.BezelEndHex && AccentGlowHex == o.AccentGlowHex &&
        OutlineHex == o.OutlineHex && HeaderTextHex == o.HeaderTextHex;

    public override bool Equals(object? obj) => Equals(obj as CustomChassisTheme);
    public override int GetHashCode() => Id.GetHashCode();

    private static CustomChassisTheme Make(string name, string pcb, string b1, string b2, string accent, string outline, string header) =>
        new() { Name = name, PcbHex = pcb, BezelStartHex = b1, BezelEndHex = b2, AccentGlowHex = accent, OutlineHex = outline, HeaderTextHex = header };

    public static CustomChassisTheme DefaultCustom() =>
        Make("Space Gray", "#1C1C1E", "#3A3A3C", "#2C2C2E", "#0A84FF", "#3A3A3C", "#F2F2F7");

    public static List<CustomChassisTheme> StarterThemes() => new()
    {
        DefaultCustom(),
        Make("Silver", "#232325", "#48484A", "#2C2C2E", "#D1D1D6", "#48484A", "#F2F2F7"),
        Make("Midnight", "#15171C", "#2C3038", "#1E2128", "#5E5CE6", "#2C3038", "#E5E5EA"),
        Make("Starlight", "#1D1B19", "#3B3733", "#2A2724", "#E0B87A", "#3B3733", "#F5F0E8"),
    };
}

public enum ChassisTheme
{
    [Raw("Graphite")] PetrolTeal,
    [Raw("Sage")] RetroMatrix,
    [Raw("Indigo")] NeonCyber,
    [Raw("Sierra")] RoyalGold,
    [Raw("Mono")] StealthBlack,
    [Raw("Pacific")] PrismRainbow,
    [Raw("Custom")] CustomUser,
}

public static class ChassisThemeExt
{
    /// <summary>The active custom theme (set by the engine); mirrors BitchBoyEngine.activeCustomThemeStatic.</summary>
    public static CustomChassisTheme ActiveCustom { get; set; } = CustomChassisTheme.DefaultCustom();

    public static ChassisTheme? FromStoredName(string name)
    {
        if (Raw.Parse<ChassisTheme>(name) is { } t) return t;
        return name switch
        {
            "PETROL TEAL" => ChassisTheme.PetrolTeal,
            "RETRO MATRIX" => ChassisTheme.RetroMatrix,
            "NEON CYBER" => ChassisTheme.NeonCyber,
            "ROYAL GOLD" => ChassisTheme.RoyalGold,
            "STEALTH NOIR" => ChassisTheme.StealthBlack,
            "PRISM RAINBOW 🌈" => ChassisTheme.PrismRainbow,
            "CUSTOM THEME" => ChassisTheme.CustomUser,
            _ => null,
        };
    }

    public static Color PcbBackground(this ChassisTheme t) => t switch
    {
        ChassisTheme.PetrolTeal => Pal.White(0.105),
        ChassisTheme.RetroMatrix => Pal.Rgb(0.098, 0.110, 0.104),
        ChassisTheme.NeonCyber => Pal.Rgb(0.098, 0.100, 0.122),
        ChassisTheme.RoyalGold => Pal.Rgb(0.114, 0.106, 0.100),
        ChassisTheme.StealthBlack => Pal.White(0.075),
        ChassisTheme.PrismRainbow => Pal.Rgb(0.094, 0.110, 0.122),
        _ => ActiveCustom.PcbBackground,
    };

    public static Color[] OuterBezelColors(this ChassisTheme t) => t == ChassisTheme.CustomUser
        ? ActiveCustom.OuterBezelColors
        : new[] { Pal.White(1, 0.14), Pal.White(1, 0.06) };

    public static Color AccentPrimary(this ChassisTheme t) => t switch
    {
        ChassisTheme.PetrolTeal => Pal.SystemAccent,
        ChassisTheme.RetroMatrix => Pal.Rgb(0.42, 0.78, 0.56),
        ChassisTheme.NeonCyber => Pal.Rgb(0.40, 0.42, 0.95),
        ChassisTheme.RoyalGold => Pal.Rgb(1.00, 0.62, 0.20),
        ChassisTheme.StealthBlack => Pal.White(0.58),
        ChassisTheme.PrismRainbow => Pal.Rgb(0.35, 0.72, 0.90),
        _ => ActiveCustom.AccentPrimary,
    };

    public static Color SectionOutline(this ChassisTheme t) =>
        t == ChassisTheme.CustomUser ? ActiveCustom.SectionOutline : Pal.White(1, 0.12);

    public static Color HeaderText(this ChassisTheme t) =>
        t == ChassisTheme.CustomUser ? ActiveCustom.HeaderText : Pal.White(0.93);
}

public static class DisplayText
{
    private static readonly HashSet<string> Acronyms = new()
    {
        "MIDI", "CC", "OSC", "IP", "UDP", "DMX", "FPS", "LED", "MSC", "FX", "RX", "TX", "CH", "ID", "HUD", "UI", "DAW",
        "RGB", "BPM", "EOS", "QWERTY", "VU", "EQ", "GO",
    };

    private static readonly Dictionary<string, string> Special = new()
    {
        ["LEDS"] = "LEDs", ["QLAB"] = "QLab", ["ART-NET"] = "Art-Net", ["SACN"] = "sACN", ["BITCHBOY"] = "BitchBoy",
        ["8X4"] = "8×4", ["1X8"] = "1×8", ["3X3"] = "3×3", ["2X4"] = "2×4",
    };

    private static readonly HashSet<string> Small = new() { "OF", "AND", "TO", "IN", "ON", "FOR", "THE", "OR", "AT", "BY", "VIA", "WITH" };

    /// <summary>Converts ALL-CAPS identifiers into Title Case for display, keeping protocol acronyms (Swift String.displayTitle).</summary>
    public static string DisplayTitle(this string s)
    {
        if (s.Any(char.IsLower)) return s;
        var cleaned = s.Replace(" // ", " · ");
        var isFirst = true;
        var words = cleaned.Split(' ');
        for (var i = 0; i < words.Length; i++)
        {
            var word = words[i];
            string result;
            if (Special.TryGetValue(word, out var mapped)) result = mapped;
            else if (Acronyms.Contains(word) || word.Length <= 1 || word.Any(char.IsDigit)) result = word;
            else if (Small.Contains(word) && !isFirst) result = word.ToLowerInvariant();
            else
                result = string.Join("-", word.Split('-').Select(p =>
                    Acronyms.Contains(p) || p.Length == 0 ? p : p[..1] + p[1..].ToLowerInvariant()));
            if (word.Length > 0) isFirst = false;
            words[i] = result;
        }
        return string.Join(" ", words);
    }
}
