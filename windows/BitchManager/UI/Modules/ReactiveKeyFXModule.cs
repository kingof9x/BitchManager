using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>Swift rightWingReactiveKeyFXPanel(isSpotlight:): the reactive mechanical-keyboard key-press FX engine.</summary>
public static class ReactiveKeyFXModule
{
    private static readonly ReactiveKeyFXMode[] Modes =
    {
        ReactiveKeyFXMode.Ripple, ReactiveKeyFXMode.CrossLaser, ReactiveKeyFXMode.Supernova,
        ReactiveKeyFXMode.HeatTrail, ReactiveKeyFXMode.MeteorRain, ReactiveKeyFXMode.ArcLightning,
    };

    private static readonly byte[] ColorSwatches = { 72, 61, 96, 74, 87, 33, 78, 41, 67, 57, 83, 3 };

    private static readonly string[] ColorProps =
    {
        nameof(BitchBoyEngine.ReactiveKeyFXMode), nameof(BitchBoyEngine.ReactiveFXRainbowColor), nameof(BitchBoyEngine.ReactiveFXColorVelocity),
    };

    private static bool IsEnabled(BitchBoyEngine e) => e.ReactiveKeyFXMode != ReactiveKeyFXMode.Off;

    private static Color ActiveColor(ModuleContext ctx) =>
        ctx.Engine.ReactiveFXRainbowColor ? ctx.Accent : BitchBoyHardwareColor.ColorFor(ctx.Engine.ReactiveFXColorVelocity);

    public static FrameworkElement Build(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var s = ctx.Scale;

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        if (!ctx.IsSpotlight)
        {
            var header = ctx.Reactive(() => Header(ctx), ColorProps);
            header.Margin = new Thickness(0, 0, 0, 6);
            grid.Children.Add(header);
        }

        var statusBar = StatusBar(ctx, s);
        statusBar.Margin = new Thickness(0, 0, 0, 6);
        Grid.SetRow(statusBar, 1);
        grid.Children.Add(statusBar);

        var modeGrid = ctx.Reactive(() => ModeGrid(ctx, s), ColorProps);
        var prism = ctx.Reactive(() => PrismBox(ctx, s), ColorProps);
        var test = TestRow(ctx, s);
        var scroll = Ui.Scroll(Ui.VFill(6, modeGrid, prism, test));
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        Grid.SetRow(scroll, 2);
        grid.Children.Add(scroll);

        var card = new Border
        {
            Child = grid,
            Padding = new Thickness(9),
            Background = (ctx.IsSpotlight ? Colors.Transparent : Pal.White(0, 0.46)).Brush(),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(ctx.IsSpotlight ? 0 : 1.2),
            ClipToBounds = true,
        };
        if (!ctx.IsSpotlight)
            StudioFx.Watch(card, e, () => card.BorderBrush =
                (IsEnabled(e) ? ActiveColor(ctx).WithOpacity(0.75) : ctx.SectionOutline.WithOpacity(0.5)).Brush(), ColorProps);
        return card;
    }

    private static UIElement Header(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var on = IsEnabled(e);
        var titleRow = Ui.H(4,
            Ui.Icon("waveform.circle.fill", 13, on ? ActiveColor(ctx) : Pal.White(0.5)),
            Ui.TB("Reactive FX", 13, ctx.HeaderText),
            Ui.Dot(on ? Pal.SystemGreen : Pal.White(0.4), 5));
        titleRow.Background = Brushes.Transparent;
        titleRow.Cursor = Cursors.Hand;
        titleRow.MouseLeftButtonUp += (_, _) => e.ToggleSpotlightModule(StudioModuleID.ReactiveKeyFX);
        var row = Ui.H(4, titleRow, Ui.Spacer(2), ctx.HeaderControls());
        return Ui.Box(row, Pal.White(1, 0.04), 5, null, 1, Ui.Pad(4, 2.5)).Stretch();
    }

    /// <summary>Dedicated FX Status & Speed Bar.</summary>
    private static FrameworkElement StatusBar(ModuleContext ctx, double s)
    {
        var e = ctx.Engine;
        var toggle = ctx.Reactive(() =>
        {
            var on = IsEnabled(e);
            var fg = on ? Pal.SystemGreen : Pal.White(0.6);
            return Ui.Btn(Ui.Box(Ui.H(3, Ui.Dot(on ? Pal.SystemGreen : Pal.White(0.4), 5), Ui.TB(on ? "FX Active" : "FX Off", 13 * s, fg)),
                on ? Pal.SystemGreen.WithOpacity(0.18) : Pal.White(1, 0.08), 4, null, 1, Ui.Pad(5 * s, 3 * s)), () =>
            {
                if (e.ReactiveKeyFXMode == ReactiveKeyFXMode.Off) e.ReactiveKeyFXMode = ReactiveKeyFXMode.Ripple;
                else
                {
                    e.ReactiveKeyFXMode = ReactiveKeyFXMode.Off;
                    e.ClearReactiveKeyFX();
                }
                e.Play(SoundEffect.KnobTick);
            });
        }, nameof(BitchBoyEngine.ReactiveKeyFXMode));

        // The slider and its value label are updated in place so a drag is never interrupted by a rebuild.
        var slider = Ui.Slider(e.ReactiveFXSpeed, 0.4, 3.0, v => e.ReactiveFXSpeed = v, ActiveColor(ctx), 0.1);
        slider.MinWidth = 0;
        slider.Width = 50 * s;
        var value = Ui.TB(e.ReactiveFXSpeed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "x", 13 * s, ActiveColor(ctx));
        // MiniSlider bakes its tint in, so a colour change swaps the slider; speed changes only move the thumb.
        var sliderHost = new ContentControl { Content = slider, Focusable = false, VerticalAlignment = VerticalAlignment.Center };
        var tint = ActiveColor(ctx);
        StudioFx.Watch(sliderHost, e, () =>
        {
            var c = ActiveColor(ctx);
            if (c != tint)
            {
                tint = c;
                slider = Ui.Slider(e.ReactiveFXSpeed, 0.4, 3.0, v => e.ReactiveFXSpeed = v, c, 0.1);
                slider.MinWidth = 0;
                slider.Width = 50 * s;
                sliderHost.Content = slider;
            }
            else if (!slider.IsMouseCaptured && Math.Abs(slider.Value - e.ReactiveFXSpeed) > 1e-9)
            {
                slider.Value = e.ReactiveFXSpeed;
            }
            value.Text = e.ReactiveFXSpeed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "x";
            value.Foreground = c.Brush();
        }, nameof(BitchBoyEngine.ReactiveFXSpeed), nameof(BitchBoyEngine.ReactiveFXRainbowColor), nameof(BitchBoyEngine.ReactiveFXColorVelocity));

        var speed = Ui.H(3, Ui.T("Speed:", 12 * s, FontWeights.Medium, Pal.White(0.7)), sliderHost, value);
        var row = Ui.H(4, toggle, Ui.Spacer(), speed);
        row.HorizontalAlignment = HorizontalAlignment.Stretch;
        return row;
    }

    /// <summary>6 Interactive Mechanical Keyboard FX Mode Pads (2x3 Grid).</summary>
    private static UIElement ModeGrid(ModuleContext ctx, double s)
    {
        var e = ctx.Engine;
        var activeColor = ActiveColor(ctx);
        var isExp = ctx.IsExpanded;
        var items = Modes.Select(mode =>
        {
            var m = mode;
            var isSel = e.ReactiveKeyFXMode == m;
            var col = Ui.V(3 * s,
                Ui.Icon(m.Icon(), 13 * s, isSel ? Colors.Black : activeColor),
                Ui.TB(m.RawValue(), 13 * s, isSel ? Colors.Black : Colors.White));
            col.HorizontalAlignment = HorizontalAlignment.Center;
            col.VerticalAlignment = VerticalAlignment.Center;
            var box = Ui.Box(col, isSel ? activeColor : Pal.White(0, 0.5), 6,
                isSel ? Pal.White(1, 0.75) : activeColor.WithOpacity(0.28), isSel ? 1.3 : 0.8, Ui.Pad(0, 5.5 * s));
            box.MinHeight = (isExp ? 48 : 34) + 11 * s;
            var b = Ui.Btn(box, () =>
            {
                e.ReactiveKeyFXMode = m;
                e.TriggerRandomDemoReactiveFX();
            });
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            return (UIElement)b;
        });
        return Ui.GridOf(3, 5 * s, 5 * s, items);
    }

    /// <summary>Clean 2-Row PRISM & Color Palette Box.</summary>
    private static UIElement PrismBox(ModuleContext ctx, double s)
    {
        var e = ctx.Engine;
        var rainbow = e.ReactiveFXRainbowColor;

        var prism = Ui.Btn(Ui.Box(Ui.H(3, Ui.Icon("sparkles", 13 * s, Colors.White), Ui.TB("Prism Rainbow", 13 * s, Colors.White)),
            rainbow ? ctx.Accent : Pal.White(1, 0.1), 4, null, 1, Ui.Pad(6 * s, 2.5 * s)), () =>
        {
            e.ReactiveFXRainbowColor = true;
            e.TriggerRandomDemoReactiveFX();
            e.Play(SoundEffect.KnobTick);
        });

        UIElement right;
        if (!rainbow)
        {
            var vel = e.ReactiveFXColorVelocity;
            right = Ui.H(3,
                Ui.T(BitchBoyHardwareColor.FormattedLabel(vel), 13 * s, FontWeights.Medium, BitchBoyHardwareColor.ColorFor(vel)),
                Ui.H(1.5,
                    Ui.T("V:", 12 * s, FontWeights.Medium, Pal.White(0.66)),
                    StudioFx.VelocityField(vel, v => e.ReactiveFXColorVelocity = v, s)));
        }
        else
        {
            right = Ui.T("Multi-Color", 13 * s, FontWeights.Medium, ctx.Accent);
        }
        var top = Ui.H(8, prism, Ui.Spacer(), right);
        top.HorizontalAlignment = HorizontalAlignment.Stretch;

        // 12 Color Swatches
        var swatches = Ui.H(4 * s);
        foreach (var vel in ColorSwatches)
        {
            var v = vel;
            var picked = !rainbow && e.ReactiveFXColorVelocity == v;
            var dot = new System.Windows.Shapes.Ellipse
            {
                Width = 13 * s,
                Height = 13 * s,
                Fill = BitchBoyHardwareColor.ColorFor(v).Brush(),
                Stroke = Brushes.White,
                StrokeThickness = picked ? 1.6 : 0,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
            };
            dot.MouseLeftButtonUp += (_, _) =>
            {
                e.ReactiveFXRainbowColor = false;
                e.ReactiveFXColorVelocity = v;
                e.TriggerRandomDemoReactiveFX();
                e.Play(SoundEffect.KnobTick);
            };
            swatches.Children.Add(dot);
        }
        swatches.HorizontalAlignment = HorizontalAlignment.Left;

        return Ui.Box(Ui.VFill(4 * s, top, swatches), Pal.White(0, 0.4), 6, null, 1, Ui.Pad(5 * s));
    }

    /// <summary>Interactive Test Pulse Button + Live Active Wave Counter.</summary>
    private static UIElement TestRow(ModuleContext ctx, double s)
    {
        var e = ctx.Engine;
        var button = ctx.Reactive(() =>
        {
            var c = ActiveColor(ctx);
            var row = Ui.H(4 * s, Ui.Icon("hand.tap.fill", 13 * s, c), Ui.TB("Test Ripple Pulse", 13 * s, c));
            row.HorizontalAlignment = HorizontalAlignment.Center;
            var b = Ui.Btn(Ui.Box(row, c.WithOpacity(0.24), 5, c.WithOpacity(0.55), 1, Ui.Pad(0, 5 * s)), e.TriggerRandomDemoReactiveFX);
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            return b;
        }, ColorProps);
        // High-frequency counter in its own small region.
        var counter = ctx.Reactive(() =>
        {
            var n = e.ReactiveWaveCount;
            return Ui.Box(Ui.TB(n == 0 ? "Press Any Key" : $"{n} Waves", 12 * s, n == 0 ? Pal.White(0.55) : Pal.SystemYellow),
                Pal.White(0, 0.5), 5, null, 1, Ui.Pad(6 * s, 5 * s));
        }, nameof(BitchBoyEngine.ReactiveWaveCount));
        var r = Ui.H(6, button.Flex(), counter);
        r.HorizontalAlignment = HorizontalAlignment.Stretch;
        return r;
    }
}
