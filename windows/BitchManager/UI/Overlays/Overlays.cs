using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using BitchManager.Engine;
using BitchManager.Models;
using BitchManager.Platform;

namespace BitchManager.UI;

/// <summary>Shared chrome of the centred studio / updater cards (dim backdrop + card with accent outline and drop shadow).</summary>
internal static class OverlayChrome
{
    /// <summary>The full overlay layer: a dimmed, click-to-close backdrop with the card centred over it.</summary>
    public static Grid Layer(double dim, Action onBackdropTap, UIElement card)
    {
        var backdrop = new Border { Background = Pal.White(0, dim).Brush() };
        backdrop.MouseLeftButtonDown += (_, e) =>
        {
            onBackdropTap();
            e.Handled = true;
        };
        if (card is FrameworkElement fe)
        {
            fe.HorizontalAlignment = HorizontalAlignment.Center;
            fe.VerticalAlignment = VerticalAlignment.Center;
        }
        return Ui.ZStack(backdrop, card);
    }

    /// <summary>.padding(18).frame(width:).background(white 0.12 @ 0.97, r16).overlay(stroke accent 1.8).shadow(...)</summary>
    public static Border Card(UIElement content, double width, Color accent)
    {
        var b = Ui.Box(content, Pal.White(0.12, 0.97), 16, accent, 1.8, Ui.Pad(18), width);
        b.Effect = new DropShadowEffect { BlurRadius = 34, ShadowDepth = 14, Direction = 270, Opacity = 0.9, Color = Colors.Black };
        return b;
    }

    /// <summary>Icon + text chip button: .font(size, semibold).padding(h, v).background(fill).foregroundColor(fg).clipShape(r).</summary>
    public static Button Chip(string? icon, string text, Color fill, Color fg, Action action, double size = 11, double h = 8, double v = 5,
        double radius = 6, double spacing = 4)
    {
        var row = Ui.H(spacing, icon != null ? Ui.Icon(icon, size, fg) : null, text.Length > 0 ? Ui.TB(text, size, fg) : null);
        var b = Ui.Btn(Ui.Box(row, fill, radius, null, 1, Ui.Pad(h, v)), action);
        b.VerticalAlignment = VerticalAlignment.Center;
        return b;
    }

    public static TextBlock Left(this TextBlock t)
    {
        t.HorizontalAlignment = HorizontalAlignment.Left;
        return t;
    }
}

/// <summary>Swift customSoundStudioOverlay.</summary>
public static class SoundStudioOverlay
{
    public static FrameworkElement Build(BitchBoyEngine engine)
    {
        void Close() => engine.ShowCustomSoundStudio = false;
        var card = Ui.Reactive(engine, () => BuildCard(engine, Close),
            nameof(BitchBoyEngine.CustomSoundUpdateToken), nameof(BitchBoyEngine.SoundPack),
            nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme));
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Center;
        return OverlayChrome.Layer(0.58, Close, card);
    }

    private static UIElement BuildCard(BitchBoyEngine engine, Action close)
    {
        var accent = engine.CurrentTheme.AccentPrimary();
        var headerText = engine.CurrentTheme.HeaderText();

        // Header
        var header = Ui.H(10,
            Ui.Icon("waveform.badge.plus", 15, accent),
            Ui.V(2,
                Ui.TB("Custom Sound Studio · Upload Your Own Audio", 12, Colors.White).Left(),
                Ui.T("Upload .WAV, .MP3, .AIFF, or .M4A sounds for any BitchBoy hardware or UI event", 11, FontWeights.Medium, Pal.White(0.78), mono: true).Left()),
            Ui.Spacer(),
            OverlayChrome.Chip("arrow.counterclockwise", "Reset All", Pal.SystemRed.WithOpacity(0.22), Pal.White(0.92), engine.ClearAllCustomSoundFiles),
            OverlayChrome.Chip("xmark.circle.fill", "Done", accent, Colors.White, close, h: 10));

        // Active Sound Pack Selector Row
        var packRow = Ui.H(6, Ui.TB("Active Sound Mode:", 11, headerText));
        foreach (var pack in Enum.GetValues<SoundPack>())
        {
            var p = pack;
            packRow.Children.Add(OverlayChrome.Chip(null, p.RawValue(), engine.SoundPack == p ? accent : Pal.White(1, 0.1), Colors.White,
                () => engine.SetSoundPack(p)));
        }
        packRow.HorizontalAlignment = HorizontalAlignment.Left;
        var packBox = Ui.Box(packRow, Pal.White(0, 0.45), 8, null, 1, Ui.Pad(8));

        // Sound Event Slots
        var slots = Ui.VFill(6);
        foreach (var effect in Enum.GetValues<SoundEffect>())
        {
            var sfx = effect;
            var uploadedName = CustomSoundBank.Shared.FileName(sfx);
            var has = uploadedName != null;

            var iconBox = Ui.Box(Ui.Icon(sfx.Icon(), 13, has ? accent : Pal.White(0.6)), Pal.White(1, 0.08), 6, null, 1, null, 24, 24);

            var status = Ui.T(has ? $"Custom File: {uploadedName}" : "Built-in Synth Default", 11, FontWeights.Medium, has ? Pal.SystemAccent : Pal.White(0.55));
            var info = Ui.V(2,
                Ui.TB(sfx.DisplayName(), 12, Colors.White).Left(),
                Ui.H(4, Ui.Dot(has ? Pal.SystemGreen : Pal.SystemGray, 5), status).Align(HorizontalAlignment.Left));
            info.Flex();

            var preview = OverlayChrome.Chip("play.fill", "Preview", Pal.White(1, 0.12), Colors.White,
                () => sfx.Play(has ? SoundPack.CustomUser : engine.SoundPack), size: 10, radius: 5, spacing: 3);
            var upload = OverlayChrome.Chip("folder.fill.badge.plus", has ? "Change Audio..." : "Upload Audio...", accent, Colors.White,
                () => UploadAudio(engine, sfx), size: 10, h: 9, radius: 5);
            Button? trash = null;
            if (has)
            {
                trash = Ui.Btn(Ui.Box(Ui.Icon("trash.fill", 11, Pal.White(0.92)), Pal.SystemRed.WithOpacity(0.25), 5, null, 1, Ui.Pad(5)),
                    () => engine.ClearCustomSoundFile(sfx));
                trash.VerticalAlignment = VerticalAlignment.Center;
                AutomationPropertiesHelper.SetName(trash, $"Delete custom sound for {sfx.DisplayName()}");
            }

            var row = Ui.H(10, iconBox, info, preview, upload, trash);
            slots.Children.Add(Ui.Box(row, has ? accent.WithOpacity(0.12) : Pal.White(0, 0.48), 8,
                has ? accent.WithOpacity(0.6) : Pal.White(1, 0.1), 1, Ui.Pad(10, 7)).Stretch());
        }

        var content = Ui.VFill(12, header, packBox, slots);
        return OverlayChrome.Card(content, 560, accent);
    }

    /// <summary>Swift uploadCustomSoundFile(for:) — NSOpenPanel becomes the Windows open-file dialog.</summary>
    private static void UploadAudio(BitchBoyEngine engine, SoundEffect sfx)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = $"Select Custom Audio File for {sfx.DisplayName()}",
            Filter = "Audio Files (*.wav;*.mp3;*.aiff;*.aif;*.m4a)|*.wav;*.mp3;*.aiff;*.aif;*.m4a|All Files (*.*)|*.*",
            Multiselect = false,
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(Application.Current?.MainWindow) == true)
            engine.UploadCustomSoundFile(sfx, dlg.FileName);
    }
}

internal static class AutomationPropertiesHelper
{
    public static void SetName(DependencyObject d, string name) => System.Windows.Automation.AutomationProperties.SetName(d, name);
}

/// <summary>Swift customThemeStudioOverlay + themeColorPickerCard.</summary>
public static class ThemeStudioOverlay
{
    public static FrameworkElement Build(BitchBoyEngine engine)
    {
        void Close() => engine.ShowCustomThemeStudio = false;
        ReactiveHost? host = null;
        UIElement? last = null;
        host = Ui.Reactive(engine, () =>
        {
            // While a colour popup is open, keep the current card so the popup isn't torn down mid-drag.
            if (ColorPickerPopup.IsOpen && last != null) return last;
            last = BuildCard(engine, Close, () => host?.Schedule());
            return last;
        }, nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme), nameof(BitchBoyEngine.CustomThemes));
        host.HorizontalAlignment = HorizontalAlignment.Center;
        host.VerticalAlignment = VerticalAlignment.Center;
        return OverlayChrome.Layer(0.62, Close, host);
    }

    private static UIElement BuildCard(BitchBoyEngine engine, Action close, Action refresh)
    {
        var accent = engine.CurrentTheme.AccentPrimary();
        var headerText = engine.CurrentTheme.HeaderText();
        var active = engine.ActiveCustomTheme;

        // Header
        Button? deleteBtn = null;
        if (engine.CustomThemes.Count > 1)
        {
            deleteBtn = Ui.Btn(Ui.Box(Ui.Icon("trash.fill", 12, Pal.White(0.92)), Pal.SystemRed.WithOpacity(0.25), 6, null, 1, Ui.Pad(5)),
                engine.DeleteActiveCustomTheme);
            deleteBtn.VerticalAlignment = VerticalAlignment.Center;
            AutomationPropertiesHelper.SetName(deleteBtn, "Delete active custom theme");
        }
        var header = Ui.H(10,
            Ui.Icon("paintpalette.fill", 15, accent),
            Ui.V(2,
                Ui.TB("Custom Theme Studio · Glow Cyber Chassis Builder", 12, Colors.White).Left(),
                Ui.T("Craft custom glowing PCB, bezel gradients, and neon silkscreen aesthetics", 11, FontWeights.Medium, Pal.White(0.78), mono: true).Left()),
            Ui.Spacer(),
            OverlayChrome.Chip("plus.circle.fill", "New Theme", Pal.White(1, 0.12), Colors.White, engine.CreateNewCustomTheme, spacing: 3),
            OverlayChrome.Chip("doc.on.doc.fill", "Duplicate", Pal.White(1, 0.12), Colors.White, engine.DuplicateActiveCustomTheme, spacing: 3),
            deleteBtn,
            OverlayChrome.Chip("xmark.circle.fill", "Done", accent, Colors.White, close, h: 10));

        // Theme Name & Starter Presets Bar
        var nameField = Ui.TextField(active.Name, engine.UpdateCustomThemeName, "Theme Name", 12);
        nameField.FontWeight = FontWeights.Medium;
        nameField.Background = Pal.White(0, 0.6).Brush();
        nameField.Foreground = Brushes.White;
        nameField.BorderBrush = accent.WithOpacity(0.4).Brush();
        nameField.Padding = new Thickness(8, 4, 8, 4);
        nameField.Width = 175;

        Button Preset(string title, int idx) =>
            Ui.Btn(Ui.TB(title, 10, accent), () => engine.LoadPresetToActiveTheme(idx)).Align(HorizontalAlignment.Center);
        var nameRow = Ui.H(10,
            Ui.H(6, Ui.TB("Theme Name:", 11, headerText), nameField),
            Ui.Spacer(),
            Ui.T("Starter Presets:", 11, FontWeights.Medium, Pal.White(0.74)),
            Ui.H(4, Preset("Neo Tokyo", 0), Preset("Acid Overdrive", 1), Preset("Cyber Inferno", 2), Preset("Void Ice", 3)));
        var nameBox = Ui.Box(nameRow, Pal.White(0, 0.45), 8, null, 1, Ui.Pad(8));

        // Live Mini Hardware Preview
        var bezel = active.OuterBezelColors;
        var outer = new Border
        {
            Height = 70,
            CornerRadius = new CornerRadius(12),
            Background = new LinearGradientBrush(bezel[0], bezel[1], new Point(0, 0), new Point(1, 1)),
        };
        var pcb = Ui.Box(null, active.PcbBackground, 8, active.SectionOutline, 1.2);
        pcb.Margin = new Thickness(6);
        var leds = Ui.H(4);
        for (var i = 0; i < 8; i++)
            leds.Children.Add(Ui.Box(null, i % 2 == 0 ? active.AccentPrimary : Pal.White(0.18), 3, null, 1, null, 14, 14));
        leds.Margin = new Thickness(0, 0, 18, 0);
        var silk = Ui.V(2,
            Ui.TB("BitchBoy V1", 12, active.AccentPrimary).Left(),
            Ui.T("Custom Silkscreen Glow", 10, FontWeights.Medium, active.HeaderText).Left());
        silk.Margin = new Thickness(18, 0, 0, 0);
        var previewRow = Ui.H(12, silk, Ui.Spacer(), leds);
        previewRow.VerticalAlignment = VerticalAlignment.Center;
        var preview = Ui.ZStack(outer, pcb, previewRow);
        preview.Height = 70;
        var previewBlock = Ui.VFill(4, Ui.TB("Live Hardware Chassis Preview:", 11, headerText).Left(), preview);

        // 6 Glow Color Pickers Grid
        UIElement Picker(string title, string subtitle, Func<CustomChassisTheme, string> get, Action<CustomChassisTheme, string> set) =>
            ColorPickerCard(engine, accent, title, subtitle, get(engine.ActiveCustomTheme),
                hex => engine.UpdateCustomThemeColor(t => set(t, hex)), refresh);

        var row1 = Ui.Columns(10,
            Picker("PCB Inner Backplane", "Main circuit board surface", t => t.PcbHex, (t, v) => t.PcbHex = v),
            Picker("Bezel Gradient Start", "Outer chassis metal rim", t => t.BezelStartHex, (t, v) => t.BezelStartHex = v),
            Picker("Bezel Gradient End", "Outer chassis bottom shadow", t => t.BezelEndHex, (t, v) => t.BezelEndHex = v));
        var row2 = Ui.Columns(10,
            Picker("Neon Accent & Glow", "Primary buttons, active status, badges", t => t.AccentGlowHex, (t, v) => t.AccentGlowHex = v),
            Picker("Section Outlines", "Module frames & silkscreen dividers", t => t.OutlineHex, (t, v) => t.OutlineHex = v),
            Picker("Silkscreen Headers", "Labels, legends & subheaders", t => t.HeaderTextHex, (t, v) => t.HeaderTextHex = v));
        var pickers = Ui.VFill(8, row1, row2);

        var content = Ui.VFill(14, header, nameBox, previewBlock, pickers);
        return OverlayChrome.Card(content, 590, accent);
    }

    private static readonly Regex HexRx = new("^#?([0-9A-Fa-f]{6}|[0-9A-Fa-f]{3})$");

    /// <summary>Normalises a typed hex value to #RRGGBB, or null when it isn't a colour.</summary>
    internal static string? NormalizeHex(string s)
    {
        s = s.Trim();
        if (!HexRx.IsMatch(s)) return null;
        return Pal.FromHex(s).ToHex();
    }

    /// <summary>
    /// Swift themeColorPickerCard. The macOS ColorPicker well becomes a 24-pt swatch that opens a colour popup
    /// (saturation/brightness square, hue bar, swatch grid, hex field); the hex line is an editable text field.
    /// </summary>
    private static UIElement ColorPickerCard(BitchBoyEngine engine, Color accent, string title, string subtitle, string hex,
        Action<string> setHex, Action refresh)
    {
        var col = Pal.FromHex(hex);

        var well = new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(5),
            Background = col.Brush(),
            BorderBrush = Pal.White(1, 0.35).Brush(),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
        };
        well.ToolTip = subtitle;

        var hexField = Ui.TextField(hex, _ => { }, "#RRGGBB", 12, commitOnEnterOnly: true);
        hexField.FontWeight = FontWeights.Medium;
        hexField.Foreground = accent.Brush();
        hexField.Background = Brushes.Transparent;
        hexField.BorderThickness = new Thickness(0);
        hexField.Padding = new Thickness(0);
        hexField.Margin = new Thickness(-2, 0, 0, 0);
        hexField.HorizontalAlignment = HorizontalAlignment.Left;
        hexField.MinWidth = 70;
        hexField.ToolTip = subtitle;

        var outer = Ui.Box(null, Pal.White(0, 0.55), 7, col.WithOpacity(0.65), 1.2, Ui.Pad(8, 6));

        // Live update of this card's own visuals while the popup is dragged (the region itself rebuilds on close).
        void ShowLocal(string h)
        {
            var c = Pal.FromHex(h);
            well.Background = c.Brush();
            outer.BorderBrush = c.WithOpacity(0.65).Brush();
            if (!hexField.IsKeyboardFocused) hexField.Text = h;
        }

        hexField.LostKeyboardFocus += (_, _) =>
        {
            var n = NormalizeHex(hexField.Text);
            if (n == null)
            {
                hexField.Text = hex;
                return;
            }
            if (n != hex)
            {
                hex = n;
                ShowLocal(n);
                setHex(n);
            }
        };

        well.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            ColorPickerPopup.Open(well, Pal.FromHex(hex), accent, c =>
            {
                var h = c.ToHex();
                if (h == hex) return;
                hex = h;
                ShowLocal(h);
                setHex(h);
            }, refresh);
        };

        var titleT = Ui.TB(title, 12, Colors.White).Left();
        titleT.ToolTip = subtitle;
        var row = Ui.H(8, well, Ui.V(1, titleT, hexField).Align(HorizontalAlignment.Left), Ui.Spacer());
        outer.Child = row;
        outer.HorizontalAlignment = HorizontalAlignment.Stretch;
        return outer;
    }
}

/// <summary>
/// Windows stand-in for the macOS system colour panel: a popup with a saturation/brightness square, a hue bar,
/// a swatch grid and a hex field. Every change is reported live through onChange.
/// </summary>
internal static class ColorPickerPopup
{
    public static bool IsOpen { get; private set; }

    private static readonly string[] Swatches =
    {
        "#FF453A", "#FF9F0A", "#FFD60A", "#30D158", "#63E6E2", "#40C8E0", "#64D2FF", "#0A84FF",
        "#5E5CE6", "#BF5AF2", "#FF375F", "#AC8E68", "#FFFFFF", "#D1D1D6", "#8E8E93", "#48484A",
        "#3A3A3C", "#2C2C2E", "#1C1C1E", "#000000", "#0A3D36", "#39F5D9", "#F5843F", "#FAE6A6",
    };

    public static void Open(FrameworkElement target, Color initial, Color accent, Action<Color> onChange, Action onClosed)
    {
        var (h, s, v) = ToHsv(initial);
        const double W = 200, H = 130;

        var hueFill = new Border { Width = W, Height = H, CornerRadius = new CornerRadius(4) };
        var whiteGrad = new Border
        {
            Width = W, Height = H, CornerRadius = new CornerRadius(4),
            Background = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), new Point(0, 0.5), new Point(1, 0.5)),
        };
        var blackGrad = new Border
        {
            Width = W, Height = H, CornerRadius = new CornerRadius(4),
            Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, new Point(0.5, 0), new Point(0.5, 1)),
        };
        var svMarker = new Ellipse { Width = 12, Height = 12, Stroke = Brushes.White, StrokeThickness = 2, IsHitTestVisible = false };
        var svCanvas = new Canvas { Width = W, Height = H, Background = Brushes.Transparent, ClipToBounds = false, Cursor = Cursors.Cross };
        svCanvas.Children.Add(svMarker);
        var sv = Ui.ZStack(hueFill, whiteGrad, blackGrad, svCanvas);

        var hueStops = new GradientStopCollection();
        for (var i = 0; i <= 6; i++) hueStops.Add(new GradientStop(FromHsv(i * 60 % 360, 1, 1), i / 6.0));
        var hueBar = new Border
        {
            Width = W, Height = 14, CornerRadius = new CornerRadius(4),
            Background = new LinearGradientBrush(hueStops, new Point(0, 0.5), new Point(1, 0.5)),
        };
        var hueMarker = new Border { Width = 6, Height = 18, CornerRadius = new CornerRadius(2), BorderBrush = Brushes.White, BorderThickness = new Thickness(2), IsHitTestVisible = false };
        var hueCanvas = new Canvas { Width = W, Height = 14, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        hueCanvas.Children.Add(hueMarker);
        var hue = Ui.ZStack(hueBar, hueCanvas);

        var preview = new Border { Width = 28, Height = 22, CornerRadius = new CornerRadius(4), BorderBrush = Pal.White(1, 0.3).Brush(), BorderThickness = new Thickness(1) };
        var hexBox = Ui.TextField(initial.ToHex(), _ => { }, "#RRGGBB", 12, mono: true, commitOnEnterOnly: true);
        hexBox.Width = 100;

        var updating = false;
        void Sync(bool report, bool fromHexBox = false)
        {
            var c = FromHsv(h, s, v);
            hueFill.Background = FromHsv(h, 1, 1).Brush();
            Canvas.SetLeft(svMarker, s * W - 6);
            Canvas.SetTop(svMarker, (1 - v) * H - 6);
            Canvas.SetLeft(hueMarker, h / 360.0 * W - 3);
            Canvas.SetTop(hueMarker, -2);
            preview.Background = c.Brush();
            if (!fromHexBox)
            {
                updating = true;
                hexBox.Text = c.ToHex();
                updating = false;
            }
            if (report) onChange(c);
        }

        void SvAt(Point p)
        {
            s = Math.Clamp(p.X / W, 0, 1);
            v = 1 - Math.Clamp(p.Y / H, 0, 1);
            Sync(true);
        }
        svCanvas.MouseLeftButtonDown += (_, e) => { svCanvas.CaptureMouse(); SvAt(e.GetPosition(svCanvas)); e.Handled = true; };
        svCanvas.MouseMove += (_, e) => { if (svCanvas.IsMouseCaptured) SvAt(e.GetPosition(svCanvas)); };
        svCanvas.MouseLeftButtonUp += (_, _) => svCanvas.ReleaseMouseCapture();

        void HueAt(Point p)
        {
            h = Math.Clamp(p.X / W, 0, 1) * 360.0;
            if (h >= 360) h = 359.999;
            Sync(true);
        }
        hueCanvas.MouseLeftButtonDown += (_, e) => { hueCanvas.CaptureMouse(); HueAt(e.GetPosition(hueCanvas)); e.Handled = true; };
        hueCanvas.MouseMove += (_, e) => { if (hueCanvas.IsMouseCaptured) HueAt(e.GetPosition(hueCanvas)); };
        hueCanvas.MouseLeftButtonUp += (_, _) => hueCanvas.ReleaseMouseCapture();

        void CommitHex()
        {
            if (updating) return;
            var n = ThemeStudioOverlay.NormalizeHex(hexBox.Text);
            if (n == null) return;
            (h, s, v) = ToHsv(Pal.FromHex(n));
            Sync(true, fromHexBox: true);
        }
        hexBox.LostKeyboardFocus += (_, _) => CommitHex();
        hexBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) CommitHex(); };

        var grid = new UniformGrid { Columns = 8, Width = W };
        foreach (var sw in Swatches)
        {
            var c = Pal.FromHex(sw);
            var cell = new Border
            {
                Height = 20, Margin = new Thickness(2), CornerRadius = new CornerRadius(4), Background = c.Brush(),
                BorderBrush = Pal.White(1, 0.25).Brush(), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = sw,
            };
            cell.MouseLeftButtonUp += (_, e) =>
            {
                (h, s, v) = ToHsv(c);
                Sync(true);
                e.Handled = true;
            };
            grid.Children.Add(cell);
        }

        var content = Ui.VFill(8,
            sv,
            hue,
            grid,
            Ui.H(8, preview, hexBox, Ui.Spacer()));
        var panel = Ui.Box(content, Pal.White(0.1, 0.98), 10, accent.WithOpacity(0.7), 1.2, Ui.Pad(10));
        panel.Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 6, Direction = 270, Opacity = 0.6 };
        panel.Margin = new Thickness(0, 4, 12, 12);

        var popup = new Popup
        {
            Child = panel,
            PlacementTarget = target,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade,
        };
        popup.Closed += (_, _) =>
        {
            IsOpen = false;
            onClosed();
        };
        Sync(false);
        IsOpen = true;
        popup.IsOpen = true;
    }

    public static (double h, double s, double v) ToHsv(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        double h = 0;
        if (d > 0)
        {
            if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
        }
        if (h < 0) h += 360;
        return (h, max == 0 ? 0 : d / max, max);
    }

    public static Color FromHsv(double h, double s, double v)
    {
        var c = v * s;
        var x = c * (1 - Math.Abs(h / 60 % 2 - 1));
        var m = v - c;
        (double r, double g, double b) = (h % 360) switch
        {
            < 60 => (c, x, 0d),
            < 120 => (x, c, 0d),
            < 180 => (0d, c, x),
            < 240 => (0d, x, c),
            < 300 => (x, 0d, c),
            _ => (c, 0d, x),
        };
        return Pal.Rgb(r + m, g + m, b + m);
    }
}

/// <summary>Swift updateSheetOverlay (GitHub auto-updater, centred over the blurred console).</summary>
public static class UpdateOverlay
{
    public static FrameworkElement Build(BitchBoyEngine engine)
    {
        void Close() => engine.ShowUpdateModal = false;
        var card = Ui.Reactive(engine, () => BuildCard(engine, Close),
            nameof(BitchBoyEngine.LatestRelease), nameof(BitchBoyEngine.IsDownloadingUpdate), nameof(BitchBoyEngine.UpdateError),
            nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme));
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Center;
        return OverlayChrome.Layer(0.65, () =>
        {
            if (!engine.IsDownloadingUpdate) Close();
        }, card);
    }

    private static UIElement BuildCard(BitchBoyEngine engine, Action close)
    {
        var accent = engine.CurrentTheme.AccentPrimary();
        var headerText = engine.CurrentTheme.HeaderText();
        var downloading = engine.IsDownloadingUpdate;
        var content = Ui.VFill(14);

        // Header Bar
        var titleRow = Ui.H(6, Ui.TB("BitchManager GitHub Auto-Updater", 12, Colors.White));
        if (engine.LatestRelease is { } rel0)
            titleRow.Children.Add(Ui.Box(Ui.TB(rel0.TagName, 11, Colors.Black), Pal.SystemOrange, 999, null, 1, Ui.Pad(6, 2)));
        titleRow.HorizontalAlignment = HorizontalAlignment.Left;
        Button? closeX = null;
        if (!downloading)
            closeX = Ui.Btn(Ui.Icon("xmark.circle.fill", 15, Pal.White(1, 0.75)), close).Align(HorizontalAlignment.Center);
        content.Children.Add(Ui.H(10,
            Ui.Icon("sparkles", 15, Pal.SystemOrange),
            Ui.V(2, titleRow,
                Ui.T($"Installed Version: v{engine.CurrentAppVersion} • Repository: {BitchBoyEngine.UpdateRepo}", 11, FontWeights.Medium, Pal.White(0.78), mono: true).Left()),
            Ui.Spacer(),
            closeX));

        // Release Title & Date Box
        if (engine.LatestRelease is { } release)
        {
            var info = Ui.VFill(4, Ui.H(0,
                Ui.TB(release.Name ?? release.TagName, 12, accent),
                Ui.Spacer(),
                Ui.T(release.FormattedPublishDate, 11, FontWeights.Medium, Pal.White(0.74))));
            if (release.BestAsset is { } asset)
                info.Children.Add(Ui.H(4,
                    Ui.Icon("shippingbox.fill", 11),
                    Ui.T($"Asset: {asset.Name} ({asset.FormattedSize})", 11, FontWeights.Medium, Pal.White(0.7), mono: true)).Align(HorizontalAlignment.Left));
            content.Children.Add(Ui.Box(info, Pal.White(0, 0.45), 8, null, 1, Ui.Pad(8)));

            // Release Notes Body
            var body = Ui.Wrap(release.Body ?? "No release notes provided for this version.", 11, Pal.White(0.88));
            body.Margin = new Thickness(8);
            var scroll = Ui.Scroll(body);
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            var notesBox = Ui.Box(scroll, Pal.White(0, 0.6), 6, accent.WithOpacity(0.3), 1, null, null, 120);
            notesBox.ClipToBounds = true;
            content.Children.Add(Ui.VFill(4, Ui.TB("Release Notes & Changelog:", 11, headerText).Left(), notesBox));
        }

        // Download Progress / Status Bar (own region: it updates many times a second)
        if (downloading)
        {
            content.Children.Add(Ui.Reactive(engine, () =>
            {
                var progress = Math.Clamp(engine.UpdateDownloadProgress, 0, 1);
                var bar = new Grid { Height = 6 };
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(progress, GridUnitType.Star) });
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - progress, GridUnitType.Star) });
                var track = new Border { CornerRadius = new CornerRadius(3), Background = Pal.White(1, 0.12).Brush() };
                Grid.SetColumnSpan(track, 2);
                var fill = new Border
                {
                    CornerRadius = new CornerRadius(3),
                    Background = new LinearGradientBrush(Pal.SystemOrange, accent, new Point(0, 0.5), new Point(1, 0.5)),
                };
                bar.Children.Add(track);
                bar.Children.Add(fill);
                var col = Ui.VFill(6,
                    Ui.H(0,
                        Ui.TB(engine.UpdateStatusMessage, 11, accent),
                        Ui.Spacer(),
                        Ui.TB($"{(int)(engine.UpdateDownloadProgress * 100)}%", 12, Colors.White)),
                    bar);
                return Ui.Box(col, Pal.White(0, 0.45), 8, null, 1, Ui.Pad(8));
            }, nameof(BitchBoyEngine.UpdateDownloadProgress), nameof(BitchBoyEngine.UpdateStatusMessage)));
        }

        // Error Display (if any)
        if (engine.UpdateError is { } err)
        {
            var t = Ui.Wrap(err, 11, Pal.SystemRed, FontWeights.Medium);
            content.Children.Add(Ui.Box(t, Pal.SystemRed.WithOpacity(0.2), 6, null, 1, Ui.Pad(6)).Align(HorizontalAlignment.Left));
        }

        // Action Buttons Bar
        var actions = Ui.H(8);
        if (!downloading)
        {
            actions.Children.Add(OverlayChrome.Chip("arrow.down.circle.fill", "Update & Restart Now", Pal.SystemOrange, Colors.Black,
                engine.InstallUpdateFromGitHub, size: 12, h: 12, v: 7, spacing: 5));
            if (engine.LatestRelease is { } rel && Uri.TryCreate(rel.HtmlURL, UriKind.Absolute, out var url))
                actions.Children.Add(OverlayChrome.Chip("safari", "View on GitHub", Pal.White(1, 0.12), Colors.White, () =>
                {
                    try { Process.Start(new ProcessStartInfo(url.ToString()) { UseShellExecute = true }); } catch { }
                }, h: 10, v: 7));
            actions.Children.Add(Ui.Spacer());
            actions.Children.Add(OverlayChrome.Chip(null, "Later", Pal.White(1, 0.08), Pal.White(0.7), close, h: 10, v: 7));
        }
        else
        {
            actions.Children.Add(Ui.Spacer());
            actions.Children.Add(OverlayChrome.Chip(null, "Cancel Download", Pal.SystemRed.WithOpacity(0.25), Pal.White(0.92),
                engine.CancelUpdateDownload, h: 10, v: 6));
        }
        content.Children.Add(actions);

        return OverlayChrome.Card(content, 520, accent);
    }
}
