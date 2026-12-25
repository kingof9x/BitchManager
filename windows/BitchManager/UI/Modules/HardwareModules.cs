using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>
/// The hardware sections as studio modules (shown when popped out or spotlit): Swift keyGridStudioPanel,
/// keyStripStudioPanel, verticalFadersStudioPanel, horizontalFadersStudioPanel, rotaryKnobsStudioPanel,
/// keypadStudioPanel and colorPickerStudioPanel.
/// </summary>
public static class HardwareModules
{
    private static readonly string[] ChromeProps =
    {
        nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme), nameof(BitchBoyEngine.DetachedModules),
        nameof(BitchBoyEngine.SpotlightModule), nameof(BitchBoyEngine.ModuleCustomHeights), nameof(BitchBoyEngine.ModuleCustomWidths),
        nameof(BitchBoyEngine.LeftWingModules), nameof(BitchBoyEngine.RightWingModules), nameof(BitchBoyEngine.BottomRackModules),
        nameof(BitchBoyEngine.PinnedModuleWindows),
    };

    private static string[] Props(params string[] extra) => ChromeProps.Concat(extra).ToArray();

    /// <summary>The panel: VStack(alignment: .leading, spacing: 6) + header (not in the spotlight / own window) + padding 6, top-aligned.</summary>
    private static FrameworkElement Panel(ModuleContext ctx, string icon, string title, params UIElement?[] content)
    {
        var v = Ui.VFill(6, ctx.StandardHeader(icon, title, ctx.Accent, hideInStandalone: true, vPad: 2.5));
        foreach (var c in content)
            if (c != null)
            {
                if (c is FrameworkElement fe && fe.HorizontalAlignment == HorizontalAlignment.Center) fe.HorizontalAlignment = HorizontalAlignment.Stretch;
                v.Children.Add(c);
            }
        v.Margin = new Thickness(6);
        v.VerticalAlignment = VerticalAlignment.Stretch;
        return v;
    }

    /// <summary>Quick-action pill: 13·scale semibold, padding 6×2.5, white 12% fill, radius 3.5.</summary>
    private static Button QuickBtn(ModuleContext ctx, string title, Action act, Color? fg = null) =>
        Ui.Btn(Ui.Box(Ui.TB(title, 13 * ctx.Scale, fg ?? Colors.White), Pal.White(1, 0.12), 3.5, null, 1, Ui.Pad(6, 2.5)), act);

    /// <summary>ScrollView(showsIndicators: false) whose content is centred horizontally.</summary>
    private static ScrollViewer HiddenScroll(UIElement content, bool horizontal, bool vertical)
    {
        if (content is FrameworkElement fe) fe.HorizontalAlignment = HorizontalAlignment.Center;
        return new ScrollViewer
        {
            Content = content,
            HorizontalScrollBarVisibility = horizontal ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = vertical ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled,
            Focusable = false,
        };
    }

    /// <summary>The section well (fill, optional themed outline, radius 10, clipped).</summary>
    private static Border Well(ModuleContext ctx, UIElement content, Color fill, bool outline, Thickness? padding = null)
    {
        var b = new Border
        {
            Child = content,
            Background = fill.Brush(),
            CornerRadius = new CornerRadius(10),
            BorderBrush = outline ? ctx.SectionOutline.WithOpacity(0.85).Brush() : null,
            BorderThickness = outline ? new Thickness(1.2) : new Thickness(0),
            Padding = padding ?? new Thickness(0),
            ClipToBounds = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        return b;
    }

    private static FrameworkElement Key(ModuleContext ctx, int idx)
    {
        var k = new KeyCapView(ctx.Engine, idx);
        // onTap: isEditingNameBox = false, then the key press (KeyCapView handles the press itself).
        k.PreviewMouseLeftButtonDown += (_, _) => UiState.Shared.IsEditingNameBox = false;
        k.WithContextMenu(() => ctx.Host.ControlContextMenu(idx));
        return k;
    }

    // ----- 8x4 key grid ---------------------------------------------------------------------------

    public static FrameworkElement KeyGrid(ModuleContext ctx) => ctx.Reactive(() =>
    {
        var e = ctx.Engine;
        var scale = ctx.Scale;

        var swatches = Ui.H(3);
        foreach (var vel in new byte[] { 0, 3, 33, 41, 67, 72, 87, 57 })
        {
            var v = vel;
            var dot = new Ellipse { Width = 10 * scale, Height = 10 * scale, Fill = BitchBoyHardwareColor.ColorFor(v).Brush(), Cursor = Cursors.Hand };
            dot.MouseLeftButtonUp += (_, _) =>
            {
                var targets = e.SelectedIndices.Count == 0 ? Enumerable.Range(0, 32).ToList() : e.SelectedIndices.Where(i => i < 32).ToList();
                foreach (var idx in targets)
                {
                    e.Controls[idx].ActiveVelocity = v;
                    e.Controls[idx].IdleVelocity = v;
                    e.Controls[idx].CurrentLED = v;
                    e.SendNoteOn(e.Controls[idx].Number, v);
                }
                e.NotifyControls();
                e.SaveCurrentSlot();
                e.Play(SoundEffect.KnobTick);
            };
            swatches.Children.Add(dot);
        }

        var actions = Ui.H(4,
            QuickBtn(ctx, "Select All 32", () =>
            {
                e.SelectedIndices = new HashSet<int>(Enumerable.Range(0, 32));
                e.Play(SoundEffect.KnobTick);
            }),
            QuickBtn(ctx, "Deselect", () =>
            {
                e.SelectedIndices = new HashSet<int>();
                e.Play(SoundEffect.KnobTick);
            }, Pal.White(0.75)),
            Ui.Spacer(2),
            swatches);
        actions.Margin = new Thickness(4, 0, 4, 0);

        var rows = Ui.V(4);
        for (var r = 0; r < 4; r++)
        {
            var row = Ui.H(4);
            for (var c = 0; c < 8; c++) row.Children.Add(Key(ctx, r * 8 + c));
            rows.Children.Add(row);
        }
        rows.Margin = new Thickness(6);

        return Panel(ctx, "square.grid.4x3.fill", "8×4 Key Grid", actions,
            Well(ctx, HiddenScroll(rows, true, true), Pal.White(0.05, 0.85), true).Flex());
    }, Props());

    // ----- 1x8 key strip --------------------------------------------------------------------------

    public static FrameworkElement KeyStrip(ModuleContext ctx) => ctx.Reactive(() =>
    {
        var row = Ui.H(4);
        for (var i = 32; i < 40; i++) row.Children.Add(Key(ctx, i));
        row.Margin = new Thickness(6);
        return Panel(ctx, "rectangle.split.3x1.fill", "1×8 Key Strip",
            Well(ctx, HiddenScroll(row, true, false), Pal.White(0.05, 0.85), true).Flex());
    }, Props());

    // ----- 8 vertical faders ----------------------------------------------------------------------

    public static FrameworkElement VerticalFaders(ModuleContext ctx) => ctx.Reactive(() =>
    {
        var e = ctx.Engine;
        var scale = ctx.Scale;

        void SetAll(byte v)
        {
            for (var idx = 49; idx < 57; idx++) e.SetControlLiveValue(idx, v);
            e.Play(SoundEffect.KnobTick);
        }

        var vuOn = e.VuMeterLEDsEnabled;
        var vuFg = vuOn ? Pal.SystemAccent : Pal.White(0.6);
        var vu = Ui.Btn(Ui.Box(Ui.H(3, Ui.Icon("slider.vertical.3", 13 * scale, vuFg), Ui.T(vuOn ? "VU: On" : "VU: Off", 13 * scale, FontWeights.Medium, vuFg)),
            Pal.White(0, 0.5), 4, null, 1, Ui.Pad(6, 2.5)), () =>
        {
            e.VuMeterLEDsEnabled = !e.VuMeterLEDsEnabled;
            e.ApplyFXMode(e.VuMeterLEDsEnabled ? LEDFXMode.VuMeter : LEDFXMode.StaticFX);
        });

        var actions = Ui.H(4,
            QuickBtn(ctx, "Zero All (0)", () => SetAll(0)),
            QuickBtn(ctx, "Center (64)", () => SetAll(64)),
            QuickBtn(ctx, "Full (127)", () => SetAll(127)),
            Ui.Spacer(2),
            vu);
        actions.Margin = new Thickness(4, 0, 4, 0);

        var row = Ui.H(4);
        for (var i = 49; i < 57; i++)
        {
            var idx = i;
            var f = new VerticalFaderView(e, idx);
            f.WithContextMenu(() => ctx.Host.ControlContextMenu(idx));
            row.Children.Add(f);
        }
        row.Margin = new Thickness(6);

        return Panel(ctx, "slider.vertical.3", "8 Vertical Faders", actions,
            Well(ctx, HiddenScroll(row, true, false), Pal.White(0, 0.35), false).Flex());
    }, Props(nameof(BitchBoyEngine.VuMeterLEDsEnabled)));

    // ----- 4 horizontal faders --------------------------------------------------------------------

    public static FrameworkElement HorizontalFaders(ModuleContext ctx) => ctx.Reactive(() =>
    {
        var e = ctx.Engine;

        void SetAll(byte v)
        {
            for (var idx = 57; idx < 61; idx++) e.SetControlLiveValue(idx, v);
            e.Play(SoundEffect.KnobTick);
        }

        var actions = Ui.H(4, QuickBtn(ctx, "Zero All (0)", () => SetAll(0)), QuickBtn(ctx, "Center (64)", () => SetAll(64)), Ui.Spacer());
        actions.Margin = new Thickness(4, 0, 4, 0);

        var col = Ui.VFill(3);
        for (var i = 57; i < 61; i++)
        {
            var idx = i;
            var f = new HorizontalFaderView(e, idx);
            f.WithContextMenu(() => ctx.Host.ControlContextMenu(idx));
            col.Children.Add(f);
        }

        return Panel(ctx, "slider.horizontal.below.rectangle", "4 Horizontal Faders", actions,
            Well(ctx, col, Pal.White(0, 0.35), true, Ui.Pad(8, 6)));
    }, Props());

    // ----- 2x4 rotary knobs -----------------------------------------------------------------------

    public static FrameworkElement RotaryKnobs(ModuleContext ctx) => ctx.Reactive(() =>
    {
        var e = ctx.Engine;

        void SetAll(byte v)
        {
            for (var idx = 61; idx < 69; idx++) e.SetControlLiveValue(idx, v);
            e.Play(SoundEffect.KnobTick);
        }

        var actions = Ui.H(4, QuickBtn(ctx, "Center All (64)", () => SetAll(64)), QuickBtn(ctx, "Zero All (0)", () => SetAll(0)), Ui.Spacer());
        actions.Margin = new Thickness(4, 0, 4, 0);

        var rows = Ui.V(4);
        for (var r = 0; r < 4; r++)
        {
            var row = Ui.H(8);
            for (var c = 0; c < 2; c++)
            {
                var idx = 61 + r * 2 + c;
                var k = new KnobView(e, idx);
                k.WithContextMenu(() => ctx.Host.ControlContextMenu(idx));
                row.Children.Add(k);
            }
            rows.Children.Add(row);
        }
        rows.Margin = new Thickness(6);

        return Panel(ctx, "dial.low.fill", "2×4 Rotary Knobs", actions,
            Well(ctx, HiddenScroll(rows, false, true), Pal.White(0, 0.35), false).Flex());
    }, Props());

    // ----- 3x3 keypad & mascot --------------------------------------------------------------------

    public static FrameworkElement Keypad(ModuleContext ctx) => ctx.Reactive(() =>
    {
        var mascot = new MascotView(ctx.Engine) { HorizontalAlignment = HorizontalAlignment.Center };

        var rows = Ui.V(4);
        for (var r = 0; r < 3; r++)
        {
            var row = Ui.H(4);
            for (var c = 0; c < 3; c++) row.Children.Add(Key(ctx, 40 + r * 3 + c));
            rows.Children.Add(row);
        }
        rows.HorizontalAlignment = HorizontalAlignment.Center;

        var mascotRow = new Border { Child = mascot, HorizontalAlignment = HorizontalAlignment.Stretch };
        return Panel(ctx, "circle.grid.3x3.fill", "3×3 Keypad", mascotRow,
            Well(ctx, rows, Pal.White(0.05, 0.8), true, Ui.Pad(6)));
    }, Props());

    // ----- Colour picker · HUD --------------------------------------------------------------------

    public static FrameworkElement ColorPicker(ModuleContext ctx) => ctx.Reactive(() =>
    {
        var hud = InspectorHud.Build(ctx.Engine, ctx.Host);
        hud.Margin = new Thickness(4);
        var scroll = new ScrollViewer
        {
            Content = hud,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };
        return Panel(ctx, "paintpalette.fill", "Color Picker · HUD", scroll.Flex());
    }, Props());
}
