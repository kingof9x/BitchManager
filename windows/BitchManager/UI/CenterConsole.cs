using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>
/// The centre hardware deck: 8x4 grid, 1x8 strip, vertical faders (left column); horizontal faders, logo and
/// inspector HUD (middle); knobs, mascot and 3x3 keypad (right). Swift section1…section6 + centerInspectorHUD.
/// </summary>
public static class CenterConsole
{
    public static FrameworkElement Build(BitchBoyEngine e, IConsoleHost host)
    {
        var left = Ui.V(0,
            Section1KeyGrid(e, host).Anchor(StudioModuleID.KeyGrid8x4.AnchorID()).Margin(new Thickness(0, 0, 0, 8)),
            Section2KeyStrip(e, host).Anchor(StudioModuleID.KeyStrip1x8.AnchorID()).Margin(new Thickness(0, 0, 0, 16)),
            Ui.H(6, Ui.TB("Faders", 12, Pal.White(0.55)), Ui.HLine(Pal.White(1, 0.07)).Flex()).Margin(new Thickness(4, 0, 4, 10)).Stretch(),
            Section4VerticalFaders(e, host).Anchor(StudioModuleID.VerticalFaders.AnchorID()));
        left.Width = 486;
        left.VerticalAlignment = VerticalAlignment.Top;

        var logo = new LogoView(e) { Width = 280, Height = 58 };
        var hud = InspectorHud.Build(e, host);
        hud.Width = 280;
        hud.Height = 360;
        hud.Anchor("hud");
        var middle = Ui.V(10, Section5HorizontalFaders(e, host).Anchor(StudioModuleID.HorizontalFaders.AnchorID()), logo, hud);
        middle.Width = 280;
        middle.VerticalAlignment = VerticalAlignment.Top;

        var right = Ui.V(10,
            Section6RotaryKnobs(e, host).Anchor(StudioModuleID.RotaryKnobs.AnchorID()),
            Section3KeypadAndMascot(e, host).Anchor(StudioModuleID.Keypad3x3.AnchorID()));
        right.Width = 226;
        right.VerticalAlignment = VerticalAlignment.Top;

        var deck = Ui.H(0, left, new Border { Width = 16 }, middle, new Border { Width = 24 }, right);
        deck.VerticalAlignment = VerticalAlignment.Top;
        deck.HorizontalAlignment = HorizontalAlignment.Left;
        return new Border { Child = deck, VerticalAlignment = VerticalAlignment.Top };
    }

    // ----- Shared section chrome -------------------------------------------------------------

    private static Border Badge(string text, Color fg, Color bg) => Ui.Box(Ui.T(text, 12, FontWeights.Medium, fg), bg, 3, null, 1, Ui.Pad(4, 1));

    private static FrameworkElement SectionHeader(BitchBoyEngine e, string title, Border badge, StudioModuleID module, double width, double spacing = 6, UIElement? extra = null, string? popTip = null)
    {
        var popped = e.DetachedModules.Contains(module)
            ? Ui.Box(Ui.TB("Popped Out", 10, Pal.White(0.6)), Pal.White(1, 0.07), 8, null, 1, Ui.Pad(4, 1))
            : null;
        var pop = Ui.Btn(Ui.Box(Ui.Icon("macwindow.badge.plus", 13, e.CurrentTheme.AccentPrimary()), Pal.White(1, 0.12), 4.5, null, 1, null, 28, 22),
            () => e.PopOutModuleToWindow(module), popTip);
        var row = Ui.H(spacing, Ui.TB(title, 12, e.CurrentTheme.HeaderText()), badge, Ui.Spacer(4), popped, extra, pop);
        row.Width = width;
        return row;
    }

    /// <summary>The section well: rounded 10, dark fill, themed outline, and the blackout cover when its MIDI is muted.</summary>
    private static FrameworkElement Well(BitchBoyEngine e, UIElement content, Color fill, Thickness padding, bool enabled, string blackoutTitle, double iconSize, bool horizontalBlackout = false)
    {
        var well = new Border
        {
            Child = content,
            Padding = padding,
            Background = fill.Brush(),
            CornerRadius = new CornerRadius(10),
            BorderBrush = e.CurrentTheme.SectionOutline().WithOpacity(0.85).Brush(),
            BorderThickness = new Thickness(1.2),
            IsHitTestVisible = enabled,
        };
        if (enabled) return well;
        var label = Ui.T(blackoutTitle, 12, FontWeights.Medium, Pal.White(1, 0.30));
        var icon = Ui.Icon("poweroff", iconSize, Pal.White(1, 0.22));
        var cover = new Border
        {
            Background = Brushes.Black,
            CornerRadius = new CornerRadius(10),
            Child = horizontalBlackout ? Ui.H(6, icon, label).Align(HorizontalAlignment.Center) : Ui.V(5, icon, label).Align(HorizontalAlignment.Center),
        };
        return Ui.ZStack(well, cover);
    }

    private static FrameworkElement Key(BitchBoyEngine e, IConsoleHost host, int idx, double w, double h)
    {
        var k = new KeyCapView(e, idx, w, h);
        k.WithContextMenu(() => host.ControlContextMenu(idx));
        return k;
    }

    // ----- Section 1: 8x4 key grid -----------------------------------------------------------

    public static FrameworkElement Section1KeyGrid(BitchBoyEngine e, IConsoleHost host) => Ui.Reactive(e, () =>
    {
        var rows = Ui.V(7);
        for (var r = 0; r < 4; r++)
        {
            var row = Ui.H(7);
            for (var c = 0; c < 8; c++) row.Children.Add(Key(e, host, r * 8 + c, 52, 45));
            rows.Children.Add(row);
        }
        var v = Ui.V(4,
            SectionHeader(e, "8×4 Key Grid", Badge("32 Keys", Pal.White(0.6), Pal.White(1, 0.07)), StudioModuleID.KeyGrid8x4, 486, popTip: "Pop Out 8x4 Key Grid into Floating Window"),
            Well(e, rows, Pal.White(0.05, 0.8), Ui.Pad(10, 8), e.IsSectionEnabled(0), "Key Grid · Blackout", 22));
        v.Width = 486;
        return v;
    }, nameof(BitchBoyEngine.DetachedModules), nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme), nameof(BitchBoyEngine.KeyGridMIDISendEnabled));

    // ----- Section 2: 1x8 key strip ----------------------------------------------------------

    public static FrameworkElement Section2KeyStrip(BitchBoyEngine e, IConsoleHost host) => Ui.Reactive(e, () =>
    {
        var row = Ui.H(7);
        for (var i = 32; i < 40; i++) row.Children.Add(Key(e, host, i, 52, 45));
        var v = Ui.V(4,
            SectionHeader(e, "1×8 Key Strip", Badge("8 Keys", Pal.SystemYellow, Pal.SystemYellow.WithOpacity(0.12)), StudioModuleID.KeyStrip1x8, 486, popTip: "Pop Out 1x8 Key Strip into Floating Window"),
            Well(e, row, Pal.White(0.05, 0.8), Ui.Pad(10, 8), e.IsSectionEnabled(32), "Key Strip · Blackout", 15, true));
        v.Width = 486;
        return v;
    }, nameof(BitchBoyEngine.DetachedModules), nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme), nameof(BitchBoyEngine.KeyStripMIDISendEnabled));

    // ----- Section 4: vertical faders --------------------------------------------------------

    public static FrameworkElement Section4VerticalFaders(BitchBoyEngine e, IConsoleHost host) => Ui.Reactive(e, () =>
    {
        var row = Ui.H(7);
        for (var i = 49; i < 57; i++)
        {
            var idx = i;
            var f = new VerticalFaderView(e, i, 52, 210);
            f.WithContextMenu(() => host.ControlContextMenu(idx));
            row.Children.Add(f);
        }
        var vuOn = e.VuMeterLEDsEnabled;
        var vuColor = vuOn ? Pal.SystemAccent : Pal.White(0.6);
        var vu = Ui.Btn(Ui.Box(Ui.H(3, Ui.Icon("slider.vertical.3", 10, vuColor), Ui.TB(vuOn ? "VU LEDs: On" : "VU LEDs: Off", 12, vuColor)),
            Pal.White(0, 0.5), 5, Pal.SystemAccent.WithOpacity(0.5), 1, Ui.Pad(5, 2)), () =>
        {
            e.VuMeterLEDsEnabled = !e.VuMeterLEDsEnabled;
            e.ApplyFXMode(e.VuMeterLEDsEnabled ? LEDFXMode.VuMeter : LEDFXMode.StaticFX);
        });
        var v = Ui.V(4,
            SectionHeader(e, "8 V-Faders", Badge("CC 0–7", Pal.SystemAccent, Pal.SystemAccent.WithOpacity(0.12)), StudioModuleID.VerticalFaders, 486, extra: vu,
                popTip: "Pop Out Vertical Faders into Floating Window"),
            Well(e, row, Pal.White(0, 0.35), Ui.Pad(10, 6), e.IsSectionEnabled(49), "V-Faders · Blackout", 22));
        v.Width = 486;
        return v;
    }, nameof(BitchBoyEngine.DetachedModules), nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme),
        nameof(BitchBoyEngine.VerticalFadersMIDISendEnabled), nameof(BitchBoyEngine.VuMeterLEDsEnabled));

    // ----- Section 5: horizontal faders ------------------------------------------------------

    public static FrameworkElement Section5HorizontalFaders(BitchBoyEngine e, IConsoleHost host) => Ui.Reactive(e, () =>
    {
        var col = Ui.VFill(3);
        for (var i = 57; i < 61; i++)
        {
            var idx = i;
            var f = new HorizontalFaderView(e, i);
            f.WithContextMenu(() => host.ControlContextMenu(idx));
            col.Children.Add(f);
        }
        var v = Ui.VFill(5,
            SectionHeader(e, "4 H-Faders", Badge("CC 8–11", Pal.White(1, 0.70), Pal.White(1, 0.06)), StudioModuleID.HorizontalFaders, 280, 5,
                popTip: "Pop Out Horizontal Faders into Floating Window"),
            Well(e, col, Pal.White(0, 0.35), Ui.Pad(8, 6), e.IsSectionEnabled(57), "H-Faders · Blackout", 15));
        v.Width = 280;
        return v;
    }, nameof(BitchBoyEngine.DetachedModules), nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme), nameof(BitchBoyEngine.HorizontalFadersMIDISendEnabled));

    // ----- Section 6: rotary knobs -----------------------------------------------------------

    public static FrameworkElement Section6RotaryKnobs(BitchBoyEngine e, IConsoleHost host) => Ui.Reactive(e, () =>
    {
        var rows = Ui.V(6);
        for (var r = 0; r < 4; r++)
        {
            var row = Ui.H(20);
            for (var c = 0; c < 2; c++)
            {
                var idx = 61 + r * 2 + c;
                var k = new KnobView(e, idx);
                k.WithContextMenu(() => host.ControlContextMenu(idx));
                row.Children.Add(k);
            }
            rows.Children.Add(row);
        }
        var well = Well(e, rows, Pal.White(0, 0.35), Ui.Pad(10, 8), e.IsSectionEnabled(61), "Knobs · Blackout", 22);
        if (well is FrameworkElement fe) fe.Width = 226;
        var v = Ui.V(5,
            SectionHeader(e, "2×4 Knobs", Badge("CC 20–27", Pal.White(1, 0.70), Pal.White(1, 0.06)), StudioModuleID.RotaryKnobs, 226, 5,
                popTip: "Pop Out Rotary Knobs into Floating Window"),
            well);
        v.Width = 226;
        return v;
    }, nameof(BitchBoyEngine.DetachedModules), nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme), nameof(BitchBoyEngine.RotaryKnobsMIDISendEnabled));

    // ----- Section 3: mascot + 3x3 keypad ----------------------------------------------------

    public static FrameworkElement Section3KeypadAndMascot(BitchBoyEngine e, IConsoleHost host)
    {
        var mascot = new MascotView(e);
        var keypad = Ui.Reactive(e, () =>
        {
            var rows = Ui.V(7);
            for (var r = 0; r < 3; r++)
            {
                var row = Ui.H(7);
                for (var c = 0; c < 3; c++) row.Children.Add(Key(e, host, 40 + r * 3 + c, 58, 44));
                rows.Children.Add(row);
            }
            return Ui.V(6,
                SectionHeader(e, "3×3 Keypad", Badge("9 Keys", Pal.White(1, 0.70), Pal.White(1, 0.06)), StudioModuleID.Keypad3x3, 226, 5,
                    popTip: "Pop Out 3x3 Keypad into Floating Window"),
                Well(e, rows, Pal.White(0.05, 0.8), Ui.Pad(10, 6), e.IsSectionEnabled(40), "Keypad · Blackout", 17));
        }, nameof(BitchBoyEngine.DetachedModules), nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme), nameof(BitchBoyEngine.KeypadMIDISendEnabled));
        var footer = Ui.V(2,
            Ui.H(4, Ui.TB("Ce", 11, Pal.White(0.76)), Ui.Icon("trash.fill", 11, Pal.White(0.76)), Ui.T("•", 11, null, Pal.White(0.76)), Ui.TB("BitchBoy", 11, Pal.White(0.76))),
            Ui.TB("Block System Hardware", 12, Pal.White(0.66)));
        footer.Margin = new Thickness(0, 4, 0, 0);
        return Ui.V(6, mascot, keypad, footer);
    }
}

/// <summary>Swift BitchBoyGlowingLogoView (text fallback, since the Mac app ships no wordmark image).</summary>
public sealed class LogoView : Border
{
    public LogoView(BitchBoyEngine e)
    {
        var t = Ui.TB("BitchBoy", 22, Pal.White(0.94));
        t.HorizontalAlignment = HorizontalAlignment.Center;
        Child = t;
        Opacity = 0.9;
        Background = Brushes.Transparent;
        Cursor = Cursors.Hand;
        MouseEnter += (_, _) => Opacity = 1;
        MouseLeave += (_, _) => Opacity = 0.9;
        MouseLeftButtonUp += (_, _) =>
        {
            e.Play(SoundEffect.MascotSqueak);
            e.Log("BITCHBOY LOGO ACTIVATED");
        };
        ToolTip = "BitchBoy logo";
    }
}

/// <summary>Swift BitchBoyOfficialMascotView + speech bubble and tap bounce.</summary>
public sealed class MascotView : Grid
{
    public MascotView(BitchBoyEngine e)
    {
        Width = 226;
        Height = 84;
        var label = Ui.TB("BitchBoy", 15, Pal.White(0.88));
        label.HorizontalAlignment = HorizontalAlignment.Center;
        var body = new Border { Child = label, Background = Brushes.Transparent, Cursor = Cursors.Hand, Opacity = 0.88 };
        var scale = new ScaleTransform(1, 1);
        body.RenderTransformOrigin = new Point(0.5, 0.5);
        body.RenderTransform = scale;
        body.MouseEnter += (_, _) => body.Opacity = 1;
        body.MouseLeave += (_, _) => body.Opacity = 0.88;
        body.MouseLeftButtonUp += (_, _) => e.TriggerMascotTap();
        Children.Add(body);
        var bubbleText = Ui.T("", 11, FontWeights.Medium, Pal.White(0.95));
        var bubble = Ui.Box(bubbleText, Pal.White(0.16), 12, Pal.White(1, 0.10), 1, Ui.Pad(10, 4));
        bubble.MaxWidth = 216;
        bubble.VerticalAlignment = VerticalAlignment.Top;
        bubble.HorizontalAlignment = HorizontalAlignment.Center;
        bubble.IsHitTestVisible = false;
        Children.Add(bubble);
        void Sync()
        {
            scale.ScaleX = scale.ScaleY = e.MascotScale;
            bubble.Visibility = e.MascotSpeechVisible ? Visibility.Visible : Visibility.Collapsed;
            bubbleText.Text = e.MascotSpeech.DisplayTitle();
        }
        Sync();
        void OnChanged(object? _, System.ComponentModel.PropertyChangedEventArgs a)
        {
            if (a.PropertyName is nameof(BitchBoyEngine.MascotScale) or nameof(BitchBoyEngine.MascotSpeechVisible) or nameof(BitchBoyEngine.MascotSpeech)) Sync();
        }
        // Subscribe only while shown, so a rebuilt centre deck (theme change) is not kept alive by the engine.
        Loaded += (_, _) =>
        {
            e.PropertyChanged -= OnChanged;
            e.PropertyChanged += OnChanged;
            Sync();
        };
        Unloaded += (_, _) => e.PropertyChanged -= OnChanged;
    }
}
