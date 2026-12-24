using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>Hardware MIDI &amp; Mute filter studio module (Swift hardwareMIDIFilterStudioPanel + sectionToggleRow).</summary>
public static class MidiFilterModule
{
    private static readonly string[] FlagProps =
    {
        nameof(BitchBoyEngine.HardwareMIDISendEnabled), nameof(BitchBoyEngine.HardwareInputActionsEnabled),
        nameof(BitchBoyEngine.KeyGridMIDISendEnabled), nameof(BitchBoyEngine.VerticalFadersMIDISendEnabled),
        nameof(BitchBoyEngine.HorizontalFadersMIDISendEnabled), nameof(BitchBoyEngine.RotaryKnobsMIDISendEnabled),
        nameof(BitchBoyEngine.KeyStripMIDISendEnabled), nameof(BitchBoyEngine.KeypadMIDISendEnabled),
        nameof(BitchBoyEngine.HardwareLEDSyncEnabled), nameof(BitchBoyEngine.QwertyKeybindsEnabled),
        nameof(BitchBoyEngine.OscSendEnabled), nameof(BitchBoyEngine.UiClickSoundEnabled), nameof(BitchBoyEngine.CurrentTheme),
    };

    public static FrameworkElement Build(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var scale = ctx.Scale;

        var header = ctx.IsSpotlight || ctx.IsStandalone
            ? null
            : ctx.Reactive(() => Header(ctx), nameof(BitchBoyEngine.HardwareMIDISendEnabled), nameof(BitchBoyEngine.CurrentTheme),
                nameof(BitchBoyEngine.SpotlightModule), nameof(BitchBoyEngine.DetachedModules));

        var flags = ctx.Reactive(() => FlagSections(ctx, scale), FlagProps);
        var counters = ctx.Reactive(() => CountersRow(ctx, scale),
            nameof(BitchBoyEngine.RoutedMIDIPacketsCount), nameof(BitchBoyEngine.BlockedMIDIPacketsCount));

        var content = Ui.VFill(8, flags, counters);
        content.Margin = Ui.Pad(4);
        var scroll = Ui.Scroll(content);
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;

        var root = Ui.VFill(6, header, scroll.Flex());
        root.Margin = Ui.Pad(6);
        return root;
    }

    private static UIElement Header(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var on = e.HardwareMIDISendEnabled;
        var titleRow = Ui.H(4,
            Ui.Icon("switch.2", 13, on ? ctx.Accent : Pal.SystemRed),
            Ui.TB("Hardware MIDI & Mute · I/o", 13, ctx.HeaderText),
            Ui.Dot(on ? Pal.SystemAccent : Pal.SystemRed, 5));
        titleRow.Background = Brushes.Transparent;
        titleRow.Cursor = Cursors.Hand;
        titleRow.MouseLeftButtonUp += (_, _) => e.ToggleSpotlightModule(StudioModuleID.HardwareMIDIFilter);
        var row = Ui.H(4, titleRow, Ui.Spacer(2), ctx.HeaderControls());
        return Ui.Box(row, Pal.White(1, 0.04), 5, null, 1, Ui.Pad(4, 2.5)).Stretch();
    }

    private static UIElement FlagSections(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var on = e.HardwareMIDISendEnabled;

        // MASTER HARDWARE MIDI TOGGLE BANNER
        var bannerText = Ui.VFill(2,
            Ui.H(5,
                Ui.Icon(on ? "cable.connector" : "cable.connector.slash", 13, on ? Pal.SystemAccent : Pal.SystemRed),
                Ui.TB("Master MIDI Output", 13 * scale, Colors.White)),
            Ui.Wrap(on ? "Hardware sends MIDI to DAW & OS" : "MUTED: Keys trigger Hotkeys ONLY with zero MIDI conflicts", 12 * scale, Pal.White(0.70)));
        var banner = Ui.Box(Ui.H(8, bannerText.Flex(), Ui.Toggle(on, val =>
            {
                e.HardwareMIDISendEnabled = val;
                if (val) e.HardwareInputActionsEnabled = true;
                e.Play(SoundEffect.KnobTick);
            })),
            on ? Pal.White(0.19, 0.85) : Pal.White(0.12, 0.85), 7, (on ? Pal.SystemAccent : Pal.SystemRed).WithOpacity(0.5), 1.2, Ui.Pad(8));

        // QUICK SCENARIO PROFILES
        var unmuteRow = Ui.H(5, Ui.Icon("speaker.wave.3.fill", 12, Pal.SystemAccent), Ui.TB("Unmute All Inputs · Restore", 12 * scale, Pal.SystemAccent));
        unmuteRow.HorizontalAlignment = HorizontalAlignment.Center;
        var unmute = Ui.Btn(Ui.Box(unmuteRow, Pal.SystemGreen, 4.5, Pal.SystemAccent.WithOpacity(0.6), 1, Ui.Pad(0, 6)), e.UnmuteAllInputs,
            "Instantly restores and unmutes all physical & software inputs, sliders, knobs, and routing").Stretch();

        Button Profile(string icon, string title, Color fill, Color fg, Action act, string tip)
        {
            var r = Ui.H(4, Ui.Icon(icon, 12, fg), Ui.TB(title, 12 * scale, fg));
            r.HorizontalAlignment = HorizontalAlignment.Center;
            return Ui.Btn(Ui.Box(r, fill, 4.5, null, 1, Ui.Pad(0, 5)), act, tip).Stretch();
        }

        var profiles = Ui.GridOf(2, 4, 4, new UIElement[]
        {
            Profile("keyboard.fill", "Hotkeys Only", Pal.White(1, 0.08), Colors.White, e.ApplyProfileHotkeysOnly,
                "Mutes all MIDI out so BitchBoy only triggers hotkeys & keybinds"),
            Profile("pianokeys", "DAW MIDI Only", Pal.White(1, 0.08), Colors.White, e.ApplyProfileDAWMIDIOnly,
                "Enables all MIDI and turns off OS keybinds for DAW work"),
            Profile("slider.horizontal.2.square", "Hybrid Studio", Pal.White(1, 0.08), Pal.SystemAccent, e.ApplyProfileHybrid,
                "Default: MIDI enabled with section routing and keybinds"),
            Profile("speaker.slash.fill", "Panic Mute All", Pal.SystemRed.WithOpacity(0.20), Pal.SystemRed, e.ApplyProfilePanicMute,
                "Mutes all outgoing MIDI and hotkeys immediately"),
        });

        var profilesSection = Ui.VFill(4,
            Ui.TB("Quick Workflow Profiles", 12 * scale, ctx.HeaderText.WithOpacity(0.85)),
            unmute, profiles);

        // SECTION ISOLATION SWITCHES
        var sections = Ui.VFill(3,
            SectionToggleRow(ctx, "4x8 MAIN KEY GRID", "Notes 1-32", "square.grid.3x3.fill", e.KeyGridMIDISendEnabled,
                v => e.KeyGridMIDISendEnabled = v, scale),
            SectionToggleRow(ctx, "Vertical Faders (8-CH)", "CC 0-7", "slider.vertical.3", e.VerticalFadersMIDISendEnabled,
                v => e.VerticalFadersMIDISendEnabled = v, scale),
            SectionToggleRow(ctx, "Horizontal Crossfaders (4-CH)", "CC 8-11", "slider.horizontal.below.rectangle", e.HorizontalFadersMIDISendEnabled,
                v => e.HorizontalFadersMIDISendEnabled = v, scale),
            SectionToggleRow(ctx, "Rotary Knobs (8 Encoders)", "CC 20-27", "dial.low.fill", e.RotaryKnobsMIDISendEnabled,
                v => e.RotaryKnobsMIDISendEnabled = v, scale),
            SectionToggleRow(ctx, "Macro Key Strip", "Notes 33-40", "rectangle.split.3x1.fill", e.KeyStripMIDISendEnabled,
                v => e.KeyStripMIDISendEnabled = v, scale),
            SectionToggleRow(ctx, "3x3 KEYPAD DECK", "Notes 41-49", "circle.grid.3x3.fill", e.KeypadMIDISendEnabled,
                v => e.KeypadMIDISendEnabled = v, scale));
        var sectionsBlock = Ui.VFill(4,
            Ui.TB("Per-Section MIDI Routing Switches", 12 * scale, ctx.HeaderText.WithOpacity(0.85)),
            Ui.Box(sections, Pal.White(0, 0.40), 6, null, 1, Ui.Pad(5)));

        // PROTOCOL & ENGINE BROADCAST SWITCHES
        var broadcast = Ui.VFill(3,
            SectionToggleRow(ctx, "Hardware Input Ingestion", "Accepts & processes incoming MIDI messages", "arrow.down.right.and.arrow.up.left",
                e.HardwareInputActionsEnabled, v => e.HardwareInputActionsEnabled = v, scale),
            SectionToggleRow(ctx, "Hardware LED Feedback Sync", "Sends color velocities back to hardware LEDs", "lightbulb.fill",
                e.HardwareLEDSyncEnabled, v => e.HardwareLEDSyncEnabled = v, scale),
            SectionToggleRow(ctx, "OS Keyboard Shortcuts / Macros", "Executes QWERTY keybinds on button press", "command.square.fill",
                e.QwertyKeybindsEnabled, v => e.QwertyKeybindsEnabled = v, scale),
            SectionToggleRow(ctx, "Network OSC Transmission", "Broadcasts OSC commands to QLab / DAWs", "antenna.radiowaves.left.and.right",
                e.OscSendEnabled, v => e.OscSendEnabled = v, scale),
            SectionToggleRow(ctx, "Studio UI Audio Clicks", "Mechanical feedback sound effects", "speaker.wave.2.fill",
                e.UiClickSoundEnabled, v => e.UiClickSoundEnabled = v, scale));
        var broadcastBlock = Ui.VFill(4,
            Ui.TB("Protocol & Engine Broadcast", 12 * scale, ctx.HeaderText.WithOpacity(0.85)),
            Ui.Box(broadcast, Pal.White(0, 0.40), 6, null, 1, Ui.Pad(5)));

        return Ui.VFill(8, banner, profilesSection, sectionsBlock, broadcastBlock);
    }

    /// <summary>Swift sectionToggleRow(title:subtitle:icon:isOn:scale:). The engine persists each flag under its Swift key.</summary>
    private static UIElement SectionToggleRow(ModuleContext ctx, string title, string subtitle, string icon, bool isOn, Action<bool> set, double scale)
    {
        var iconView = Ui.Icon(icon, 12 * scale, isOn ? ctx.Accent : Pal.White(1, 0.35));
        iconView.Width = 16;
        var texts = Ui.V(1,
            Ui.TB(title, 12 * scale, isOn ? Colors.White : Pal.White(1, 0.55)).Align(HorizontalAlignment.Left),
            Ui.T(subtitle, 11 * scale, null, Pal.White(1, 0.60)).Align(HorizontalAlignment.Left));
        var toggle = Ui.Toggle(isOn, set);
        toggle.RenderTransformOrigin = new Point(0.5, 0.5);
        toggle.RenderTransform = new ScaleTransform(0.75, 0.75);
        var row = Ui.H(6, iconView, texts, Ui.Spacer(4), toggle);
        return Ui.Box(row, isOn ? Pal.White(1, 0.04) : Colors.Transparent, 4, null, 1, Ui.Pad(6, 3.5)).Stretch();
    }

    private static UIElement CountersRow(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;

        Border Counter(string title, int value, Color color) =>
            Ui.Box(Ui.V(1,
                    Ui.TB(title, 10 * scale, Pal.White(0.74)).Align(HorizontalAlignment.Left),
                    Ui.TB($"{value}", 13 * scale, color).Align(HorizontalAlignment.Left)).Align(HorizontalAlignment.Left),
                Pal.White(0, 0.4), 4.5, null, 1, Ui.Pad(6));

        var reset = Ui.Btn(Ui.Box(Ui.Icon("arrow.counterclockwise", 12, Colors.White), Pal.White(1, 0.08), 4.5, null, 1, Ui.Pad(8)), () =>
        {
            e.RoutedMIDIPacketsCount = 0;
            e.BlockedMIDIPacketsCount = 0;
            e.Play(SoundEffect.KnobTick);
        }, "Reset Packet Diagnostics");

        return Ui.H(6,
            Counter("Routed", e.RoutedMIDIPacketsCount, Pal.SystemAccent).Flex(),
            Counter("Muted / Blocked", e.BlockedMIDIPacketsCount, Pal.SystemRed).Flex(),
            reset);
    }
}
