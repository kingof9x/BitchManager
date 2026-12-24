namespace BitchManager.Models;

public enum ControlKind { [Raw("key")] Key, [Raw("vfader")] VFader, [Raw("hfader")] HFader, [Raw("knob")] Knob }

public enum FeedbackMode
{
    [Raw("MOMENTARY")] Momentary,
    [Raw("TOGGLE")] Toggle,
    [Raw("STATIC")] StaticLED,
    [Raw("CUSTOM COLOR")] CustomVelocity,
    [Raw("ECHO VELOCITY")] EchoInbound,
    [Raw("DISABLED")] Disabled,
}

public enum ActionType
{
    [Raw("PASSTHROUGH")] Passthrough,
    [Raw("QWERTY_MACRO")] Qwerty,
    [Raw("OSC_UDP")] Osc,
    [Raw("APPLESCRIPT")] AppleScript,
    [Raw("MSC_BROADCAST")] Msc,
    [Raw("ARTNET_DMX")] ArtNet,
    [Raw("SACN_E131")] Sacn,
}

public enum LEDFXMode
{
    [Raw("STATIC (PRESET)")] StaticFX,
    [Raw("RAINBOW WAVE")] RainbowContinuous,
    [Raw("CYLON SCANNER")] KnightRider,
    [Raw("DIGITAL MATRIX")] MatrixRain,
    [Raw("CYBERPUNK PULSE")] CyberPulse,
    [Raw("LIVE FADER VU")] VuMeter,
    [Raw("FIRE & EMBERS")] FireEmbers,
    [Raw("CENTER RIPPLE")] WaterRipple,
    [Raw("TWINKLE STARS")] Starfield,
    [Raw("STROBE FLASH")] AudioStrobe,
    [Raw("HEARTBEAT")] Heartbeat,
    [Raw("PLASMA FIELD")] PlasmaWave,
    [Raw("SPIRAL VORTEX")] SpiralVortex,
    [Raw("EQ DANCE")] EqDance,
    [Raw("COLOR RUNNER")] ColorChase,
}

public static class LEDFXModeExt
{
    public static string Icon(this LEDFXMode m) => m switch
    {
        LEDFXMode.StaticFX => "power",
        LEDFXMode.RainbowContinuous => "rainbow",
        LEDFXMode.KnightRider => "bolt.horizontal.fill",
        LEDFXMode.MatrixRain => "cloud.rain.fill",
        LEDFXMode.CyberPulse => "waveform.path",
        LEDFXMode.VuMeter => "slider.vertical.3",
        LEDFXMode.FireEmbers => "flame.fill",
        LEDFXMode.WaterRipple => "circle.dotted",
        LEDFXMode.Starfield => "sparkles",
        LEDFXMode.AudioStrobe => "bolt.fill",
        LEDFXMode.Heartbeat => "heart.fill",
        LEDFXMode.PlasmaWave => "wind",
        LEDFXMode.SpiralVortex => "circle.hexagonpath",
        LEDFXMode.EqDance => "chart.bar.xaxis",
        _ => "arrow.triangle.2.circlepath",
    };
}

public enum ModuleZone
{
    [Raw("LEFT WING")] LeftWing,
    [Raw("RIGHT WING")] RightWing,
    [Raw("BOTTOM RACK")] BottomRack,
    [Raw("FLOATING")] Floating,
}

public static class ModuleZoneExt
{
    public static string DisplayName(this ModuleZone z) => z.RawValue();
    public static string Icon(this ModuleZone z) => z switch
    {
        ModuleZone.LeftWing => "sidebar.left",
        ModuleZone.RightWing => "sidebar.right",
        ModuleZone.BottomRack => "rectangle.bottomthird.inset.filled",
        _ => "macwindow.badge.plus",
    };
}

public enum TerminalTab { [Raw("CONSOLE")] Console, [Raw("NETWORK")] Network, [Raw("SETTINGS")] Settings }

public static class TerminalTabExt
{
    public static string Icon(this TerminalTab t) => t switch
    {
        TerminalTab.Console => "apple.terminal.fill",
        TerminalTab.Network => "network",
        _ => "slider.horizontal.3",
    };
}

public enum SoundPack
{
    [Raw("8-BIT ARCADE")] Arcade8Bit,
    [Raw("CHERRY MX BLUE")] MechanicalClick,
    [Raw("SCI-FI SYNTH")] SciFiBeeps,
    [Raw("CUSTOM SOUNDS")] CustomUser,
    [Raw("MUTE SOUNDS")] Mute,
}

public enum SoundEffect
{
    [Raw("keyTap")] KeyTap,
    [Raw("faderSlide")] FaderSlide,
    [Raw("knobTick")] KnobTick,
    [Raw("mascotSqueak")] MascotSqueak,
    [Raw("presetSwitch")] PresetSwitch,
    [Raw("hardwareConnected")] HardwareConnected,
    [Raw("hardwareDisconnected")] HardwareDisconnected,
}

public static class SoundEffectExt
{
    public static string DisplayName(this SoundEffect e) => e switch
    {
        SoundEffect.KeyTap => "49-KEY MECHANICAL PRESS",
        SoundEffect.FaderSlide => "VERTICAL / HORIZ FADER SLIDE",
        SoundEffect.KnobTick => "ROTARY KNOB DETENT TICK",
        SoundEffect.MascotSqueak => "BITCHBOY MASCOT & LOGO TAP",
        SoundEffect.PresetSwitch => "MEMORY SLOT / PRESET SWITCH",
        SoundEffect.HardwareConnected => "BITCHBOY HARDWARE CONNECTED",
        _ => "BITCHBOY HARDWARE DISCONNECTED",
    };

    public static string Icon(this SoundEffect e) => e switch
    {
        SoundEffect.KeyTap => "keyboard.fill",
        SoundEffect.FaderSlide => "slider.vertical.3",
        SoundEffect.KnobTick => "dial.medium.fill",
        SoundEffect.MascotSqueak => "sparkles",
        SoundEffect.PresetSwitch => "memorychip.fill",
        SoundEffect.HardwareConnected => "cable.connector",
        _ => "cable.connector.slash",
    };
}

public enum LEDPaletteMode
{
    [Raw("VELOCITY MULTI-COLOR")] MultiVelocity,
    [Raw("CYBER CYAN")] CyberCyan,
    [Raw("MATRIX GREEN")] MatrixGreen,
    [Raw("SOLAR AMBER")] SolarAmber,
    [Raw("SYNTH MAGENTA")] SynthMagenta,
    [Raw("ARCTIC WHITE")] ArcticWhite,
}

public enum HardwareSection
{
    [Raw("GRID")] Grid8x4,
    [Raw("STRIP")] Strip1x8,
    [Raw("PAD")] Keypad3x3,
    [Raw("VFADERS")] VerticalFaders,
    [Raw("HFADERS")] HorizontalFaders,
    [Raw("MASTER_KNOBS")] RotaryKnobs,
}

public static class HardwareSectionExt
{
    public static string DisplayName(this HardwareSection s) => s switch
    {
        HardwareSection.Grid8x4 => "8X4 KEY GRID (32 KEYS)",
        HardwareSection.Strip1x8 => "1X8 KEY STRIP (8 KEYS)",
        HardwareSection.Keypad3x3 => "3X3 KEYPAD (9 KEYS)",
        HardwareSection.VerticalFaders => "8 VERTICAL FADERS (CC 0-7)",
        HardwareSection.HorizontalFaders => "4 HORIZONTAL FADERS (CC 8-11)",
        _ => "2X4 ROTARY KNOBS (CC 20-27)",
    };

    public static (int Start, int End) IndexRange(this HardwareSection s) => s switch
    {
        HardwareSection.Grid8x4 => (0, 32),
        HardwareSection.Strip1x8 => (32, 40),
        HardwareSection.Keypad3x3 => (40, 49),
        HardwareSection.VerticalFaders => (49, 57),
        HardwareSection.HorizontalFaders => (57, 61),
        _ => (61, 69),
    };

    public static bool Contains(this HardwareSection s, int index)
    {
        var (a, b) = s.IndexRange();
        return index >= a && index < b;
    }

    public static HardwareSection? SectionFor(int index) =>
        Enum.GetValues<HardwareSection>().Cast<HardwareSection?>().FirstOrDefault(s => s!.Value.Contains(index));
}

public enum OSCArgumentType
{
    [Raw("NONE")] None,
    [Raw("FLOAT")] Float,
    [Raw("INT")] Int,
    [Raw("STRING")] String,
    [Raw("BOOLEAN")] Boolean,
    [Raw("BOOLEAN_TRUE")] BooleanTrue,
    [Raw("BOOLEAN_FALSE")] BooleanFalse,
}

public static class OSCArgumentTypeExt
{
    public static string Label(this OSCArgumentType t) => t switch
    {
        OSCArgumentType.None => "BANG / NONE",
        OSCArgumentType.Float => "FLOAT",
        OSCArgumentType.Int => "INT",
        OSCArgumentType.String => "STRING",
        OSCArgumentType.Boolean => "BOOL",
        OSCArgumentType.BooleanTrue => "BOOL (TRUE)",
        _ => "BOOL (FALSE)",
    };
}

public enum MSCCommand : byte
{
    Go = 0x01, Stop = 0x02, Resume = 0x03, TimedGo = 0x04, Load = 0x05, Set = 0x06, Fire = 0x07,
    AllOff = 0x08, Restore = 0x09, Reset = 0x0A, GoOff = 0x0B, GoJam = 0x11, StandbyPlus = 0x12, StandbyMinus = 0x13,
}

public static class MSCCommandExt
{
    public static string Title(this MSCCommand c) => c switch
    {
        MSCCommand.Go => "GO",
        MSCCommand.Stop => "STOP",
        MSCCommand.Resume => "RESUME",
        MSCCommand.TimedGo => "TIMED GO",
        MSCCommand.Load => "LOAD",
        MSCCommand.Set => "SET",
        MSCCommand.Fire => "FIRE MACRO",
        MSCCommand.AllOff => "ALL OFF / PANIC",
        MSCCommand.Restore => "RESTORE",
        MSCCommand.Reset => "RESET",
        MSCCommand.GoOff => "GO OFF",
        MSCCommand.GoJam => "GO JAM",
        MSCCommand.StandbyPlus => "STANDBY +",
        _ => "STANDBY -",
    };

    public static string Icon(this MSCCommand c) => c switch
    {
        MSCCommand.Go => "play.fill",
        MSCCommand.Stop => "stop.fill",
        MSCCommand.Resume => "playpause.fill",
        MSCCommand.TimedGo => "timer",
        MSCCommand.Load => "arrow.down.doc.fill",
        MSCCommand.Set => "slider.horizontal.3",
        MSCCommand.Fire => "flame.fill",
        MSCCommand.AllOff => "exclamationmark.octagon.fill",
        MSCCommand.Restore => "arrow.uturn.backward",
        MSCCommand.Reset => "arrow.clockwise",
        MSCCommand.GoOff => "xmark.circle",
        MSCCommand.GoJam => "bolt.horizontal.fill",
        MSCCommand.StandbyPlus => "plus.circle.fill",
        _ => "minus.circle.fill",
    };

    public static MSCCommand FromByte(byte b) => Enum.IsDefined(typeof(MSCCommand), b) ? (MSCCommand)b : MSCCommand.Go;
}

public enum MSCCommandFormat : byte
{
    LightingGeneral = 0x01, MovingLights = 0x02, ColorChangers = 0x03, SoundGeneral = 0x10, SoundPlayback = 0x11,
    SoundEffects = 0x12, Machinery = 0x20, VideoGeneral = 0x30, Projection = 0x40, ProcessControl = 0x50, Pyro = 0x60, AllTypes = 0x7F,
}

public static class MSCCommandFormatExt
{
    public static string Label(this MSCCommandFormat f) => f switch
    {
        MSCCommandFormat.LightingGeneral => "Lighting (General)",
        MSCCommandFormat.MovingLights => "Moving Lights",
        MSCCommandFormat.ColorChangers => "Color Changers",
        MSCCommandFormat.SoundGeneral => "Sound (General)",
        MSCCommandFormat.SoundPlayback => "Sound Playback",
        MSCCommandFormat.SoundEffects => "Sound FX",
        MSCCommandFormat.Machinery => "Machinery",
        MSCCommandFormat.VideoGeneral => "Video (General)",
        MSCCommandFormat.Projection => "Projection",
        MSCCommandFormat.ProcessControl => "Process Control",
        MSCCommandFormat.Pyro => "Pyrotechnics",
        _ => "All Types (Universal Broadcast)",
    };

    public static MSCCommandFormat FromByte(byte b) => Enum.IsDefined(typeof(MSCCommandFormat), b) ? (MSCCommandFormat)b : MSCCommandFormat.AllTypes;
}

public enum MIDIVelocityCurve { [Raw("LINEAR")] Linear, [Raw("SOFT")] Soft, [Raw("HARD")] Hard, [Raw("MAX 127")] Fixed127 }

public static class MIDIVelocityCurveExt
{
    public static byte Transform(this MIDIVelocityCurve c, byte v)
    {
        if (v == 0) return 0;
        var norm = v / 127.0;
        return c switch
        {
            MIDIVelocityCurve.Linear => v,
            MIDIVelocityCurve.Soft => (byte)Math.Clamp((int)Math.Round(Math.Pow(norm, 1.65) * 127.0, MidpointRounding.AwayFromZero), 0, 255),
            MIDIVelocityCurve.Hard => (byte)Math.Clamp((int)Math.Round(Math.Pow(norm, 0.55) * 127.0, MidpointRounding.AwayFromZero), 0, 255),
            _ => 127,
        };
    }
}

public enum CustomFXLoopMode { [Raw("LOOP")] Loop, [Raw("BOUNCE")] PingPong, [Raw("1-SHOT")] OneShot }

public enum CustomWaveShape
{
    [Raw("SINE WAVE")] Sine,
    [Raw("SAWTOOTH")] Sawtooth,
    [Raw("TRIANGLE")] Triangle,
    [Raw("SQUARE PULSE")] Square,
    [Raw("RADIAL RING")] Radial,
    [Raw("SPIRAL VORTEX")] Spiral,
    [Raw("NOISE SPARK")] Sparkle,
}

public enum CustomWaveDirection
{
    [Raw("LEFT → RIGHT")] LeftToRight,
    [Raw("TOP → BOTTOM")] TopToBottom,
    [Raw("DIAGONAL 45°")] Diagonal,
    [Raw("CENTER → OUT")] CenterOut,
    [Raw("OUTER → CENTER")] OuterIn,
}

public enum ReactiveKeyFXMode
{
    [Raw("RIPPLE RING")] Ripple,
    [Raw("LASER CROSS")] CrossLaser,
    [Raw("SUPERNOVA")] Supernova,
    [Raw("HEAT TRAIL")] HeatTrail,
    [Raw("METEOR DROP")] MeteorRain,
    [Raw("ARC LIGHTNING")] ArcLightning,
    [Raw("OFF")] Off,
}

public static class ReactiveKeyFXModeExt
{
    public static string Icon(this ReactiveKeyFXMode m) => m switch
    {
        ReactiveKeyFXMode.Ripple => "dot.radiowaves.left.and.right",
        ReactiveKeyFXMode.CrossLaser => "scope",
        ReactiveKeyFXMode.Supernova => "sun.max.fill",
        ReactiveKeyFXMode.HeatTrail => "flame.fill",
        ReactiveKeyFXMode.MeteorRain => "cloud.bolt.rain.fill",
        ReactiveKeyFXMode.ArcLightning => "bolt.fill",
        _ => "poweroff",
    };
}
