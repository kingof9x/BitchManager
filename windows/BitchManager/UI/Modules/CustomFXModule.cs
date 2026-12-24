using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>
/// Swift rightWingStudioPanel(isSpotlight:): the Custom Lighting FX Studio with its three tabs
/// (rightWingFrameSequencerContent, rightWingWaveSynthContent, rightWingSavedLibraryContent).
/// </summary>
public static class CustomFXModule
{
    private static readonly (string label, byte vel)[] PaletteSwatches =
    {
        ("OFF", 0), ("WHT", 3), ("TRQ", 33), ("BLU", 41),
        ("ORG", 61), ("PRP", 67), ("RED", 72), ("YLW", 74),
        ("CYN", 78), ("BRN", 83), ("GRN", 87), ("PNK", 57), ("AMB", 96),
    };

    private const string EditingFX = nameof(BitchBoyEngine.EditingCustomFX);
    private const string FrameIdx = nameof(BitchBoyEngine.EditingFrameIndex);
    private const string Brush = nameof(BitchBoyEngine.CustomBrushVelocity);
    private const string Playing = nameof(BitchBoyEngine.IsPlayingCustomFX);

    public static FrameworkElement Build(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        if (!ctx.IsSpotlight)
        {
            var header = ctx.Reactive(() => ctx.StandardHeader("wand.and.stars", "Custom FX", e.IsPlayingCustomFX ? Pal.SystemGreen : Pal.White(0.4))
                                             ?? (UIElement)new Border(), Playing);
            header.Margin = new Thickness(0, 0, 0, 7);
            grid.Children.Add(header);
        }

        // 3-Tab Switcher: Frame Sequencer / Procedural Wave Synth / Saved Shows
        var tabs = ctx.Reactive(() =>
        {
            var row = Ui.H(4,
                ctx.TabButton("Sequencer", e.RightWingTab == "SEQUENCER", () =>
                {
                    e.EditingCustomFX.IsProcedural = false;
                    e.RightWingTab = "SEQUENCER";
                }),
                ctx.TabButton("Wave Synth", e.RightWingTab == "WAVESYNTH", () =>
                {
                    e.EditingCustomFX.IsProcedural = true;
                    e.RightWingTab = "WAVESYNTH";
                }),
                ctx.TabButton($"My Shows ({e.CustomEffects.Count})", e.RightWingTab == "LIBRARY", () => e.RightWingTab = "LIBRARY"));
            row.HorizontalAlignment = HorizontalAlignment.Stretch;
            return row;
        }, nameof(BitchBoyEngine.RightWingTab), nameof(BitchBoyEngine.CustomEffects));
        tabs.Margin = new Thickness(0, 0, 0, 7);
        Grid.SetRow(tabs, 1);
        grid.Children.Add(tabs);

        var body = ctx.Reactive(() => e.RightWingTab switch
        {
            "SEQUENCER" => FrameSequencer(ctx),
            "WAVESYNTH" => WaveSynth(ctx),
            _ => SavedLibrary(ctx),
        }, nameof(BitchBoyEngine.RightWingTab));
        var scroll = Ui.Scroll(body);
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        Grid.SetRow(scroll, 2);
        grid.Children.Add(scroll);

        return ctx.Card(grid);
    }

    private static string Trimmed(string s) => s.Trim(' ', '\t');

    // ----- Frame Sequencer -------------------------------------------------------------------------

    private static UIElement FrameSequencer(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var st = UiState.Shared;

        // Show Name + Play/Save Row
        var nameRow = StudioFx.Keyed(ctx,
            () => $"{e.EditingCustomFX.Name}|{e.IsPlayingCustomFX}|{st.IsEditingShowName}|{e.EditingCustomFX.GetHashCode()}",
            () =>
            {
                FrameworkElement nameEl = st.IsEditingShowName
                    ? StudioFx.NameEditor(ctx, e.EditingCustomFX.Name, "Show Name", () => st.IsEditingShowName = false, Ui.Pad(6, 4))
                    : StudioFx.NameButton(e.EditingCustomFX.Name, "Click to Name Show...", "Click to rename show", Pal.White(0, 0.55), Ui.Pad(8, 4.5),
                        () => st.IsEditingShowName = true);
                var playing = e.IsPlayingCustomFX;
                var pfg = playing ? Colors.White : Colors.Black;
                var play = Ui.Btn(Ui.Box(Ui.H(3, Ui.Icon(playing ? "stop.fill" : "play.fill", 13, pfg), Ui.TB(playing ? "Stop" : "Play", 13, pfg)),
                    playing ? Pal.SystemRed : ctx.Accent, 5, null, 1, Ui.Pad(8, 5)), () =>
                {
                    if (e.IsPlayingCustomFX) e.StopCustomEffect();
                    else
                    {
                        e.EditingCustomFX.IsProcedural = false;
                        e.PlayCustomEffect(e.EditingCustomFX);
                    }
                });
                // Swift: background and foreground are both Color.accentColor.
                var save = Ui.Btn(Ui.Box(Ui.TB("Save", 13, Colors.White), Pal.SystemAccent, 5, null, 1, Ui.Pad(7, 5)), e.SaveEditingCustomFXToLibrary);
                var row = Ui.H(5, nameEl.Flex(), play, save);
                row.HorizontalAlignment = HorizontalAlignment.Stretch;
                return row;
            }, EditingFX, Playing).Also(st, nameof(UiState.IsEditingShowName));

        // Sub-row: ON-CONNECT Quick Action + Main 49 Keys Canvas Paint Toggle
        var connectRow = StudioFx.Keyed(ctx,
            () => $"{e.ConnectCustomFXName == e.EditingCustomFX.Name && e.ConnectEffectEnabled}|{e.PaintOnMainChassis}",
            () =>
            {
                var isCurrent = e.ConnectCustomFXName == e.EditingCustomFX.Name && e.ConnectEffectEnabled;
                var cfg = isCurrent ? Colors.Black : Pal.SystemYellow;
                var connect = Ui.Btn(Ui.Box(Ui.H(3, Ui.Icon(isCurrent ? "bolt.circle.fill" : "bolt.fill", 12, cfg), Ui.TB(isCurrent ? "On-Connect FX" : "Set as On-Connect", 12, cfg)),
                    isCurrent ? Pal.SystemYellow : Pal.White(1, 0.12), 5, null, 1, Ui.Pad(6, 4.5)), () =>
                {
                    e.SaveEditingCustomFXToLibrary();
                    e.SetAsOnConnectFX(e.EditingCustomFX);
                });
                var painting = e.PaintOnMainChassis;
                var pfg = painting ? Colors.Black : ctx.Accent;
                var paintRow = Ui.H(4, Ui.Icon(painting ? "paintbrush.pointed.fill" : "paintbrush", 12, pfg), Ui.TB(painting ? "Painting: On" : "Paint on 49 Keys", 12, pfg));
                paintRow.HorizontalAlignment = HorizontalAlignment.Center;
                var paint = Ui.Btn(Ui.Box(paintRow, painting ? Pal.SystemOrange : Pal.White(1, 0.08), 5, null, 1, Ui.Pad(0, 4.5)),
                    () => e.PaintOnMainChassis = !e.PaintOnMainChassis);
                paint.HorizontalAlignment = HorizontalAlignment.Stretch;
                var row = Ui.H(5, connect, paint.Flex());
                row.HorizontalAlignment = HorizontalAlignment.Stretch;
                return row;
            }, EditingFX, nameof(BitchBoyEngine.ConnectCustomFXName), nameof(BitchBoyEngine.ConnectEffectEnabled), nameof(BitchBoyEngine.PaintOnMainChassis));

        // Interactive 49-Key Mini Canvas Preview & Painter
        var frameLabel = StudioFx.Keyed(ctx,
            () => $"{Math.Clamp(e.EditingFrameIndex, 0, Math.Max(0, e.EditingCustomFX.Frames.Count - 1))}/{e.EditingCustomFX.Frames.Count}",
            () =>
            {
                var safe = Math.Clamp(e.EditingFrameIndex, 0, Math.Max(0, e.EditingCustomFX.Frames.Count - 1));
                return Ui.TB($"Frame {safe + 1}/{e.EditingCustomFX.Frames.Count} Canvas (Click to Paint)", 13, Pal.White(0.76));
            }, EditingFX, FrameIdx);
        var brushLabel = ctx.Reactive(() => Ui.TB($"Brush: {BitchBoyHardwareColor.FormattedLabel(e.CustomBrushVelocity)}", 13,
            BitchBoyHardwareColor.ColorFor(e.CustomBrushVelocity)), Brush);
        var brushField = ctx.Reactive(() => StudioFx.VelocityField(e.CustomBrushVelocity, v => e.CustomBrushVelocity = v, 1), Brush);
        var canvasHeader = Ui.H(8, frameLabel, Ui.Spacer(),
            Ui.H(3, brushLabel, Ui.H(1.5, Ui.T("V:", 12, FontWeights.Medium, Pal.White(0.66)), brushField)));
        canvasHeader.HorizontalAlignment = HorizontalAlignment.Stretch;

        var canvas = new MiniFXCanvas(e);
        var canvasBox = Ui.Box(canvas, Pal.White(0, 0.6), 8, Pal.White(1, 0.12), 1, Ui.Pad(6)).Stretch();
        var canvasSection = Ui.VFill(3, canvasHeader, canvasBox);

        // 13 Authentic BitchBoy Hardware Color Swatches
        var swatchGrid = ctx.Reactive(() =>
        {
            var items = PaletteSwatches.Select(item =>
            {
                var isSel = e.CustomBrushVelocity == item.vel;
                var row = Ui.H(3, Ui.Dot(item.vel == 0 ? Pal.White(0.35) : BitchBoyHardwareColor.ColorFor(item.vel), 7), Ui.TB(item.label, 13, Colors.White));
                row.HorizontalAlignment = HorizontalAlignment.Center;
                var b = Ui.Btn(Ui.Box(row, isSel ? Pal.White(1, 0.24) : Pal.White(0, 0.45), 4, isSel ? ctx.Accent : Pal.White(1, 0.1), 1, Ui.Pad(0, 4)),
                    () => e.CustomBrushVelocity = item.vel);
                b.HorizontalAlignment = HorizontalAlignment.Stretch;
                return (UIElement)b;
            });
            return Ui.GridOf(7, 3, 3, items);
        }, Brush);
        var paletteSection = Ui.VFill(3, Ui.TB("Authentic Hardware Color Palette", 13, ctx.HeaderText).Align(HorizontalAlignment.Left), swatchGrid);

        // Keyframe Timeline Strip
        Button Tool(string title, Action act, Color bg, Color fg, string? tip = null, bool enabled = true) =>
            Ui.Btn(Ui.Box(Ui.T(title, 12, FontWeights.Medium, fg), bg, 3, null, 1, Ui.Pad(5, 2)), act, tip, enabled);
        var timelineTools = ctx.Reactive(() =>
        {
            var has = e.HasCopiedFXFrame;
            var row = Ui.H(8,
                Ui.TB("Timeline Frames", 13, ctx.HeaderText),
                Ui.Spacer(),
                Tool("+ Add", e.AddCustomFXFrame, ctx.Accent.WithOpacity(0.25), ctx.Accent),
                Tool("Dup", e.DuplicateCustomFXFrame, Pal.White(1, 0.12), Colors.White),
                Tool("Copy", e.CopyCurrentFXFrame, Pal.White(1, 0.12), Colors.White, "Copy current frame LEDs"),
                Tool("Paste", e.PasteFXFrame, has ? ctx.Accent.WithOpacity(0.25) : Pal.White(1, 0.05), has ? ctx.Accent : Pal.White(1, 0.3),
                    "Paste copied frame LEDs", has),
                Tool("Del", e.DeleteCustomFXFrame, Pal.SystemRed.WithOpacity(0.25), Pal.SystemRed));
            row.HorizontalAlignment = HorizontalAlignment.Stretch;
            return row;
        }, nameof(BitchBoyEngine.CopiedFXFrame));
        var frameStrip = StudioFx.Keyed(ctx,
            () => $"{e.EditingFrameIndex}/{e.EditingCustomFX.Frames.Count}",
            () =>
            {
                var row = Ui.H(4);
                for (var f = 0; f < e.EditingCustomFX.Frames.Count; f++)
                {
                    var fIdx = f;
                    var isCur = e.EditingFrameIndex == fIdx;
                    row.Children.Add(Ui.Btn(Ui.Box(Ui.TB($"F{fIdx + 1}", 13, Colors.White), isCur ? ctx.Accent : Pal.White(0, 0.5), 4, null, 1, Ui.Pad(7, 4)), () =>
                    {
                        e.EditingFrameIndex = fIdx;
                        e.PreviewCurrentCustomFrameOnHardware();
                    }));
                }
                row.HorizontalAlignment = HorizontalAlignment.Left;
                var sv = Ui.Scroll(row, horizontal: true, vertical: false);
                sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
                StudioFx.ForwardWheelToParent(sv);
                return sv;
            }, EditingFX, FrameIdx);
        var timelineSection = Ui.VFill(3, timelineTools, frameStrip);

        // 1-Click Pattern Shifters & Frame Tools
        var shifters = Ui.VFill(3,
            Ui.TB("Pattern Shifters & Generators", 13, ctx.HeaderText).Align(HorizontalAlignment.Left),
            Ui.Columns(3,
                ModuleContext.MiniToolBtn("◀ L", () => e.ShiftCurrentFrame(-1, 0)),
                ModuleContext.MiniToolBtn("R ▶", () => e.ShiftCurrentFrame(1, 0)),
                ModuleContext.MiniToolBtn("▲ U", () => e.ShiftCurrentFrame(0, -1)),
                ModuleContext.MiniToolBtn("▼ D", () => e.ShiftCurrentFrame(0, 1)),
                ModuleContext.MiniToolBtn("Mir", e.MirrorCurrentFrameHorizontal)),
            Ui.Columns(3,
                ModuleContext.MiniToolBtn("Wave", e.ApplyRainbowToCurrentFrame),
                ModuleContext.MiniToolBtn("Spark", e.RandomizeCurrentFrameSparks),
                ModuleContext.MiniToolBtn("Inv", e.InvertCurrentFrame),
                ModuleContext.MiniToolBtn("Fill", () => e.FillCurrentCustomFXFrame(e.CustomBrushVelocity)),
                ModuleContext.MiniToolBtn("Clr", e.ClearCurrentCustomFXFrame)));

        // FPS & Loop Behavior
        var speedSection = StudioFx.Keyed(ctx,
            () => $"{e.EditingCustomFX.GetHashCode()}|{e.EditingCustomFX.Fps}|{e.EditingCustomFX.LoopMode}",
            () =>
            {
                var fx = e.EditingCustomFX;
                var label = Ui.T($"Speed: {(int)fx.Fps} FPS", 13, FontWeights.Medium, Pal.White(0.7));
                var slider = Ui.Slider(fx.Fps, 1, 24, v =>
                {
                    e.EditingCustomFX.Fps = v;
                    label.Text = $"Speed: {(int)v} FPS";
                }, ctx.Accent, 1);
                // Swift onEditingChanged: restart playback with the new speed when the drag ends.
                slider.PreviewMouseLeftButtonUp += (_, _) =>
                {
                    if (e.IsPlayingCustomFX) e.PlayCustomEffect(e.EditingCustomFX);
                };
                var speedRow = Ui.H(8, label, slider.Flex());
                speedRow.HorizontalAlignment = HorizontalAlignment.Stretch;

                var modeRow = Ui.H(4, Ui.T("Mode:", 13, FontWeights.Medium, Pal.White(0.7)), Ui.Spacer());
                foreach (var lm in Enum.GetValues<CustomFXLoopMode>())
                {
                    var m = lm;
                    modeRow.Children.Add(Ui.Btn(Ui.Box(Ui.T(m.RawValue(), 12, FontWeights.Medium, Colors.White),
                        fx.LoopMode == m ? ctx.Accent : Pal.White(1, 0.08), 4, null, 1, Ui.Pad(6, 3)), () =>
                    {
                        e.EditingCustomFX.LoopMode = m;
                        e.NotifyEditingCustomFX();
                    }));
                }
                modeRow.HorizontalAlignment = HorizontalAlignment.Stretch;
                return Ui.Box(Ui.VFill(3, speedRow, modeRow), Pal.White(0, 0.35), 6, null, 1, Ui.Pad(5));
            }, EditingFX);

        return Ui.VFill(6, nameRow, connectRow, canvasSection, paletteSection, timelineSection, shifters, speedSection);
    }

    // ----- Procedural Wave Synth -------------------------------------------------------------------

    private static UIElement WaveSynth(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var st = UiState.Shared;

        var nameEl = StudioFx.Keyed(ctx,
            () => $"{e.EditingCustomFX.Name}|{st.IsEditingSynthName}|{e.EditingCustomFX.GetHashCode()}",
            () => st.IsEditingSynthName
                ? StudioFx.NameEditor(ctx, e.EditingCustomFX.Name, "Synth Show Name", () => st.IsEditingSynthName = false, Ui.Pad(5))
                : StudioFx.NameButton(e.EditingCustomFX.Name, "Click to Name Synth Show...", "Click to rename synth show", Pal.White(0, 0.5), Ui.Pad(8, 5),
                    () => st.IsEditingSynthName = true),
            EditingFX).Also(st, nameof(UiState.IsEditingSynthName));

        var settings = StudioFx.Keyed(ctx,
            () => $"{e.EditingCustomFX.GetHashCode()}|{e.EditingCustomFX.WaveShape}|{e.EditingCustomFX.WaveDirection}|{e.EditingCustomFX.WaveFrequency}|{e.EditingCustomFX.Fps}|{e.EditingCustomFX.MinVelocity}|{e.EditingCustomFX.MaxVelocity}",
            () =>
            {
                var fx = e.EditingCustomFX;
                var dim = Pal.White(0.7);
                TextBlock Lbl(string t, Color? c = null) => Ui.T(t, 13, FontWeights.Medium, c ?? dim);

                var shape = Ui.Picker(Enum.GetValues<CustomWaveShape>().Select(w => (w, w.RawValue())), fx.WaveShape, w =>
                {
                    e.EditingCustomFX.WaveShape = w;
                    e.NotifyEditingCustomFX();
                }, 13).Align(HorizontalAlignment.Left);
                var dir = Ui.Picker(Enum.GetValues<CustomWaveDirection>().Select(w => (w, w.RawValue())), fx.WaveDirection, w =>
                {
                    e.EditingCustomFX.WaveDirection = w;
                    e.NotifyEditingCustomFX();
                }, 13).Align(HorizontalAlignment.Left);

                var freqVal = Lbl(fx.WaveFrequency.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "x", ctx.Accent);
                var freqRow = Ui.H(8, Lbl("Density:"), Ui.Slider(fx.WaveFrequency, 0.3, 3.0, v =>
                {
                    e.EditingCustomFX.WaveFrequency = v;
                    freqVal.Text = v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "x";
                }, ctx.Accent, 0.1).Flex(), freqVal);

                var fpsVal = Lbl($"{(int)fx.Fps}", ctx.Accent);
                var fpsRow = Ui.H(8, Lbl("Speed FPS:"), Ui.Slider(fx.Fps, 2, 25, v =>
                {
                    e.EditingCustomFX.Fps = v;
                    fpsVal.Text = $"{(int)v}";
                }, ctx.Accent, 1).Flex(), fpsVal);

                var minLbl = Lbl($"Min Color: {BitchBoyHardwareColor.FormattedLabel(fx.MinVelocity)}", BitchBoyHardwareColor.ColorFor(fx.MinVelocity));
                var minRow = Ui.H(8, minLbl, Ui.Slider(fx.MinVelocity, 0, 127, v =>
                {
                    var b = (byte)Math.Clamp(v, 0, 127);
                    e.EditingCustomFX.MinVelocity = b;
                    minLbl.Text = $"Min Color: {BitchBoyHardwareColor.FormattedLabel(b)}";
                    minLbl.Foreground = BitchBoyHardwareColor.ColorFor(b).Brush();
                }, null, 1).Flex());

                var maxLbl = Lbl($"Max Color: {BitchBoyHardwareColor.FormattedLabel(fx.MaxVelocity)}", BitchBoyHardwareColor.ColorFor(fx.MaxVelocity));
                var maxRow = Ui.H(8, maxLbl, Ui.Slider(fx.MaxVelocity, 0, 127, v =>
                {
                    var b = (byte)Math.Clamp(v, 0, 127);
                    e.EditingCustomFX.MaxVelocity = b;
                    maxLbl.Text = $"Max Color: {BitchBoyHardwareColor.FormattedLabel(b)}";
                    maxLbl.Foreground = BitchBoyHardwareColor.ColorFor(b).Brush();
                }, null, 1).Flex());

                foreach (var r in new[] { freqRow, fpsRow, minRow, maxRow }) r.HorizontalAlignment = HorizontalAlignment.Stretch;
                var col = Ui.VFill(4,
                    Lbl("Waveform Formula:").Align(HorizontalAlignment.Left), shape,
                    Lbl("Vector Direction:").Align(HorizontalAlignment.Left), dir,
                    freqRow, fpsRow, minRow, maxRow);
                shape.HorizontalAlignment = HorizontalAlignment.Left;
                dir.HorizontalAlignment = HorizontalAlignment.Left;
                return Ui.Box(col, Pal.White(0, 0.4), 8, null, 1, Ui.Pad(6));
            }, EditingFX);

        Button Wide(string? icon, string text, Color bg, Color fg, double vPad, Action act)
        {
            var row = Ui.H(8);
            if (icon != null) row.Children.Add(Ui.Icon(icon, 13, fg));
            row.Children.Add(Ui.TB(text, 13, fg));
            row.HorizontalAlignment = HorizontalAlignment.Center;
            var b = Ui.Btn(Ui.Box(row, bg, 6, null, 1, Ui.Pad(0, vPad)), act);
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            return b;
        }

        var stream = Wide("play.circle.fill", "▶️ Stream Live Synth to BitchBoy", ctx.Accent, Colors.White, 6, () =>
        {
            e.EditingCustomFX.IsProcedural = true;
            e.PlayCustomEffect(e.EditingCustomFX);
        });
        var bake = Wide("film.stack", "Bake into 12 Keyframes for Editing", Pal.SystemOrange, Colors.Black, 6, e.BakeProceduralWaveToFrames);
        // Swift: background and foreground are both Color.accentColor.
        var save = Wide(null, "Save Procedural Show to My Shows", Pal.SystemAccent, Colors.White, 5, () =>
        {
            e.EditingCustomFX.IsProcedural = true;
            e.SaveEditingCustomFXToLibrary();
        });

        return Ui.VFill(7,
            Ui.TB("Procedural Lighting Synthesizer", 13, ctx.HeaderText).Align(HorizontalAlignment.Left),
            nameEl, settings, stream, bake, save);
    }

    // ----- Saved Library ---------------------------------------------------------------------------

    private static UIElement SavedLibrary(ModuleContext ctx)
    {
        var e = ctx.Engine;

        Button Small(string text, double size, FontWeight w, Color bg, Color fg, double h, double v, double r, Action act) =>
            Ui.Btn(Ui.Box(Ui.T(text, size, w, fg), bg, r, null, 1, Ui.Pad(h, v)), act);

        var topRow = Ui.H(8,
            Small("+ New Blank Show", 13, FontWeights.SemiBold, ctx.Accent, Colors.White, 7, 4, 5, () =>
            {
                e.CreateNewBlankCustomFX();
                e.RightWingTab = "SEQUENCER";
            }),
            Small("Test Connect FX", 12, FontWeights.SemiBold, Pal.SystemYellow.WithOpacity(0.25), Pal.SystemYellow, 6, 4, 4,
                () => e.TriggerBitchBoyConnectedNotificationFX(isManualTest: true)),
            Ui.Spacer(),
            Small("⤓ Export", 12, FontWeights.Medium, Pal.White(1, 0.1), Colors.White, 5, 4, 4, e.ExportCustomFXToClipboard),
            Small("⤒ Import", 12, FontWeights.Medium, Pal.White(1, 0.1), Colors.White, 5, 4, 4, e.ImportCustomFXFromClipboard));
        topRow.HorizontalAlignment = HorizontalAlignment.Stretch;

        var list = ctx.Reactive(() =>
        {
            var col = Ui.VFill(5);
            foreach (var fx in e.CustomEffects)
            {
                var item = fx;
                var isRunning = e.IsPlayingCustomFX && e.ActiveCustomFXName == fx.Name;
                var isConnectFX = e.ConnectEffectEnabled && e.ConnectCustomFXName == fx.Name;

                var nameRow = Ui.H(4, Ui.TB(fx.Name, 13, Colors.White),
                    isConnectFX ? Ui.Box(Ui.TB("On-Connect", 12, Colors.Black), Pal.SystemYellow, 9, null, 1, Ui.Pad(4, 1)) : null);
                var sub = Ui.T(fx.IsProcedural ? $"Wave Synth · {fx.WaveShape.RawValue()}" : $"{fx.Frames.Count} Frames · {(int)fx.Fps} FPS · {fx.LoopMode.RawValue()}",
                    12, null, Pal.White(0.74), mono: true);
                var info = Ui.V(2, nameRow.Align(HorizontalAlignment.Left), sub.Align(HorizontalAlignment.Left));

                var bolt = Ui.Btn(Ui.Box(Ui.Icon(isConnectFX ? "bolt.circle.fill" : "bolt.fill", 13, isConnectFX ? Colors.Black : Pal.SystemYellow),
                    isConnectFX ? Pal.SystemYellow : Pal.White(1, 0.12), 4, null, 1, Ui.Pad(4)), () => e.SetAsOnConnectFX(item));
                var run = Small(isRunning ? "" : "▶️ Run", 13, FontWeights.SemiBold, isRunning ? Pal.SystemRed : ctx.Accent,
                    isRunning ? Colors.White : Colors.Black, 6, 4, 4, () =>
                    {
                        if (isRunning) e.StopCustomEffect();
                        else e.PlayCustomEffect(item.Clone());
                    });
                var edit = Ui.Btn(Ui.Box(Ui.Icon("pencil", 13, Colors.White), Pal.White(1, 0.12), 4, null, 1, Ui.Pad(4)), () => e.SelectCustomFXForEditing(item));
                var del = Ui.Btn(Ui.Box(Ui.Icon("trash", 13, Colors.White), Pal.SystemRed.WithOpacity(0.22), 4, null, 1, Ui.Pad(4)), () => e.DeleteSavedCustomFX(item));

                var row = Ui.H(6, info, Ui.Spacer(), bolt, run, edit, del);
                row.HorizontalAlignment = HorizontalAlignment.Stretch;
                col.Children.Add(Ui.Box(row, isRunning ? ctx.Accent.WithOpacity(0.18) : Pal.White(0, 0.45), 6,
                    isRunning ? ctx.Accent : Pal.White(1, 0.1), 1, Ui.Pad(7)));
            }
            return col;
        }, nameof(BitchBoyEngine.CustomEffects), Playing, nameof(BitchBoyEngine.ActiveCustomFXName),
            nameof(BitchBoyEngine.ConnectEffectEnabled), nameof(BitchBoyEngine.ConnectCustomFXName));
        var scroll = Ui.Scroll(list);
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        scroll.Height = 196;

        return Ui.VFill(6, topRow, scroll);
    }
}

/// <summary>
/// The 49-key mini canvas of the frame sequencer (Swift miniCanvasKey × 49). Built once; painting a key only
/// recolours the key cells, so the rest of the studio is not rebuilt while painting.
/// </summary>
public sealed class MiniFXCanvas : ContentControl
{
    private readonly BitchBoyEngine _e;
    private readonly Border[] _keys = new Border[49];

    public MiniFXCanvas(BitchBoyEngine e)
    {
        _e = e;
        Focusable = false;
        HorizontalContentAlignment = HorizontalAlignment.Center;

        // Mini 8x4 + 1x8
        var left = Ui.V(3);
        for (var r = 0; r < 4; r++)
        {
            var row = Ui.H(2);
            for (var c = 0; c < 8; c++) row.Children.Add(Key(r * 8 + c));
            left.Children.Add(row);
        }
        left.Children.Add(Ui.HLine(Pal.White(1, 0.2)));
        var strip = Ui.H(2);
        for (var k = 32; k < 40; k++) strip.Children.Add(Key(k));
        left.Children.Add(strip);

        // Mini 3x3 Keypad
        var right = Ui.V(2, Ui.T("3x3", 12, FontWeights.Medium, Pal.White(0.66)));
        for (var r = 0; r < 3; r++)
        {
            var row = Ui.H(2);
            for (var c = 0; c < 3; c++) row.Children.Add(Key(40 + r * 3 + c));
            right.Children.Add(row);
        }

        var sep = new Border { Width = 1, Height = 75, Background = Pal.White(1, 0.12).Brush() };
        var all = Ui.H(18, left, sep, right);
        all.HorizontalAlignment = HorizontalAlignment.Center;
        Content = all;

        PropertyChangedEventHandler onProp = (_, a) =>
        {
            if (a.PropertyName is nameof(BitchBoyEngine.EditingCustomFX) or nameof(BitchBoyEngine.EditingFrameIndex) or null) Refresh();
        };
        Action onFrames = Refresh;
        Loaded += (_, _) =>
        {
            _e.PropertyChanged -= onProp;
            _e.PropertyChanged += onProp;
            _e.EditingFXChanged -= onFrames;
            _e.EditingFXChanged += onFrames;
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            _e.PropertyChanged -= onProp;
            _e.EditingFXChanged -= onFrames;
        };
        Refresh();
    }

    private UIElement Key(int keyIndex)
    {
        var cell = new Border { Width = 17, Height = 15, CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(0.8) };
        _keys[keyIndex] = cell;
        var b = Ui.Btn(cell, () => _e.PaintCustomFXKey(keyIndex, _e.CustomBrushVelocity));
        StudioFx.HoverGrow(b, 1.15);
        return b;
    }

    public void Refresh()
    {
        var fx = _e.EditingCustomFX;
        var safe = Math.Clamp(_e.EditingFrameIndex, 0, Math.Max(0, fx.Frames.Count - 1));
        for (var k = 0; k < 49; k++)
        {
            byte vel = fx.Frames.Count > 0 && k < fx.Frames[safe].Length ? fx.Frames[safe][k] : (byte)0;
            _keys[k].Background = (vel == 0 ? Pal.White(0.14) : BitchBoyHardwareColor.ColorFor(vel)).Brush();
            _keys[k].BorderBrush = (vel > 0 ? Pal.White(1, 0.6) : Pal.White(1, 0.15)).Brush();
        }
    }
}

/// <summary>Small helpers shared by the Custom FX, Reactive Key FX and Memory Slots module views.</summary>
public static class StudioFx
{
    /// <summary>
    /// A reactive region that only rebuilds when <paramref name="key"/> changes, so frequent engine notifications
    /// (e.g. painting a key) leave unaffected parts untouched.
    /// </summary>
    public static ReactiveHost Keyed(ModuleContext ctx, Func<string> key, Func<UIElement> build, params string[] props)
    {
        string? last = null;
        UIElement? el = null;
        return ctx.Reactive(() =>
        {
            var k = key();
            if (el == null || k != last)
            {
                last = k;
                el = build();
            }
            return el;
        }, props);
    }

    /// <summary>Run <paramref name="update"/> whenever one of the listed properties changes while <paramref name="el"/> is loaded.</summary>
    public static void Watch(FrameworkElement el, INotifyPropertyChanged src, Action update, params string[] props)
    {
        var set = props.ToHashSet();
        PropertyChangedEventHandler h = (_, a) =>
        {
            if (a.PropertyName != null && !set.Contains(a.PropertyName)) return;
            if (el.Dispatcher.CheckAccess()) update();
            else el.Dispatcher.BeginInvoke(update);
        };
        el.Loaded += (_, _) =>
        {
            src.PropertyChanged -= h;
            src.PropertyChanged += h;
            update();
        };
        el.Unloaded += (_, _) => src.PropertyChanged -= h;
        update();
    }

    /// <summary>SwiftUI .hoverGrow(scale).</summary>
    public static void HoverGrow(FrameworkElement el, double scale)
    {
        var t = new ScaleTransform(1, 1);
        el.RenderTransform = t;
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        el.MouseEnter += (_, _) => t.ScaleX = t.ScaleY = scale;
        el.MouseLeave += (_, _) => t.ScaleX = t.ScaleY = 1;
    }

    /// <summary>A borderless text field (SwiftUI TextField with .textFieldStyle(.plain)).</summary>
    public static TextBox PlainField(string value, Action<string> onChange, string placeholder, double size, FontWeight weight, Color fg, Action onSubmit)
    {
        var tb = Ui.TextField(value, onChange, placeholder, size, onSubmit: onSubmit);
        tb.Background = Brushes.Transparent;
        tb.BorderThickness = new Thickness(0);
        tb.Padding = new Thickness(0);
        tb.FontWeight = weight;
        tb.Foreground = fg.Brush();
        return tb;
    }

    public static void FocusWhenLoaded(TextBox tb)
    {
        tb.Loaded += (_, _) => tb.Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            tb.Focus();
            Keyboard.Focus(tb);
            tb.CaretIndex = tb.Text.Length;
        });
    }

    /// <summary>The click-to-edit show name field (editing state) used by the sequencer and the wave synth.</summary>
    public static FrameworkElement NameEditor(ModuleContext ctx, string value, string placeholder, Action stopEditing, Thickness padding)
    {
        var e = ctx.Engine;
        void Done()
        {
            stopEditing();
            Keyboard.ClearFocus();
        }
        var tb = PlainField(value, v =>
        {
            e.EditingCustomFX.Name = v;
            e.NotifyEditingCustomFX();
        }, placeholder, 13, FontWeights.Medium, Colors.White, Done);
        FocusWhenLoaded(tb);
        var row = Ui.H(4, tb.Flex(), Ui.Btn(Ui.Icon("checkmark.circle.fill", 12, ctx.Accent), Done));
        row.HorizontalAlignment = HorizontalAlignment.Stretch;
        return Ui.Box(row, Pal.White(0, 0.85), 5, ctx.Accent, 1.2, padding);
    }

    /// <summary>The click-to-edit show name field (display state).</summary>
    public static FrameworkElement NameButton(string name, string emptyText, string tip, Color bg, Thickness padding, Action startEditing)
    {
        var empty = name.Trim(' ', '\t').Length == 0;
        var row = Ui.H(5, Ui.Icon("pencil", 12, Pal.White(1, 0.62)), Ui.T(empty ? emptyText : name, 13, FontWeights.Medium, empty ? Pal.White(1, 0.40) : Colors.White),
            Ui.Spacer());
        row.HorizontalAlignment = HorizontalAlignment.Stretch;
        var b = Ui.Btn(Ui.Box(row, bg, 5, Pal.White(1, 0.18), 1, padding), startEditing, tip);
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        return b;
    }

    /// <summary>The tiny "V:" velocity entry box (digits only, clamped 0…127).</summary>
    public static TextBox VelocityField(byte value, Action<byte> set, double scale)
    {
        var tb = Ui.TextField(value.ToString(), v =>
        {
            var digits = new string(v.Where(char.IsDigit).ToArray());
            if (digits.Length > 0 && long.TryParse(digits.Length > 9 ? digits[..9] : digits, out var num))
                set((byte)Math.Clamp(num, 0, 127));
        }, "78", 12 * scale);
        tb.FontWeight = FontWeights.SemiBold;
        tb.TextAlignment = TextAlignment.Center;
        tb.Width = 24 * scale;
        tb.Height = 16 * scale;
        tb.Padding = new Thickness(0);
        tb.Background = Pal.White(0, 0.6).Brush();
        tb.BorderBrush = Pal.White(1, 0.2).Brush();
        tb.BorderThickness = new Thickness(0.8);
        return tb;
    }

    /// <summary>Lets the mouse wheel scroll the enclosing vertical scroll view when over a horizontal-only one.</summary>
    public static void ForwardWheelToParent(ScrollViewer sv)
    {
        sv.PreviewMouseWheel += (_, a) =>
        {
            if (a.Handled) return;
            a.Handled = true;
            var fwd = new MouseWheelEventArgs(a.MouseDevice, a.Timestamp, a.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = sv };
            (VisualTreeHelper.GetParent(sv) as UIElement)?.RaiseEvent(fwd);
        };
    }
}
