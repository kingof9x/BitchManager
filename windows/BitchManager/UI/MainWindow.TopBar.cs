using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BitchManager.Engine;
using BitchManager.Models;
using BitchManager.Platform;

namespace BitchManager.UI;

public sealed partial class MainWindow
{
    private static readonly Color BarFill = Pal.White(1, 0.10);

    /// <summary>A 30-pt top bar pill: rounded 7, hairline stroke.</summary>
    private static Border BarBox(UIElement content, Color? fill = null, double hPad = 11, double? width = null)
    {
        var b = Ui.Box(content, fill ?? BarFill, 7, Pal.White(1, 0.08), 1, Ui.Pad(hPad, 0), width, 30);
        return b;
    }

    private static FlexStack Row(double spacing, params UIElement?[] c) => Ui.H(spacing, c);

    private UIElement BuildTopBar()
    {
        var e = _e;
        var accent = e.CurrentTheme.AccentPrimary();
        var fg = Pal.White(0.92);

        // ZONE 1: brand & hardware status
        var badge = new Image { Source = AppImages.AppIcon, Width = 26, Height = 26 };
        RenderOptions.SetBitmapScalingMode(badge, BitmapScalingMode.NearestNeighbor);
        var brand = Row(8, badge, Ui.V(0,
            Ui.TB("BitchManager", 15, Pal.White(0.95)).Align(HorizontalAlignment.Left),
            Ui.T("Hardware · Protocol Engine", 12, null, Pal.White(0.62)).Align(HorizontalAlignment.Left)));

        var status = Ui.MenuButton(BarBox(Row(5, Ui.Dot(e.IsConnected ? Pal.SystemGreen : Pal.White(0.45), 7),
                Ui.TB(e.IsConnected ? "Online" : "Offline", 13, fg), Ui.Icon("chevron.down", 12, Pal.White(0.8))), null, 12),
            StatusMenu).Anchor("toolbar.status");

        Button? updatePill = null;
        if (e.UpdateAvailable && e.LatestRelease is { } rel)
        {
            updatePill = Ui.Btn(Ui.Box(Row(4, Ui.Icon("sparkles", 12, Colors.Black), Ui.T($"Update {rel.TagName}", 12, FontWeights.Medium, Colors.Black)),
                Pal.SystemOrange, 7, null, 1, Ui.Pad(11, 0), null, 30), () => e.ShowUpdateModal = true);
        }

        var hwOn = e.HardwareMIDISendEnabled;
        var hwMidi = Ui.Btn(BarBox(Row(5, Ui.Icon(hwOn ? "cable.connector" : "cable.connector.slash", 12, Colors.White),
                    Ui.T(hwOn ? "MIDI Out" : "MIDI Out Muted", 12, FontWeights.Medium, Colors.White)), hwOn ? BarFill : Pal.SystemRed.WithOpacity(0.85), 10),
                e.ToggleMasterHardwareMIDISend, "Toggle Master Hardware MIDI Output — Mute to prevent keybind confusion")
            .Anchor("toolbar.hwMIDI");

        var zone1 = Row(8, brand, status, updatePill, hwMidi);

        // ZONE 2: undo, copy/paste, fps, slots, modules, terminal, LED cycle, FX
        Button UndoBtn(bool redo)
        {
            var can = redo ? e.CanRedo : e.CanUndo;
            var count = redo ? e.RedoStepsCount : e.UndoStepsCount;
            var c = can ? Pal.White(0.92) : Pal.White(1, 0.38);
            var row = Row(3, Ui.Icon(redo ? "arrow.uturn.forward" : "arrow.uturn.backward", 12, c), count > 0 ? Ui.TB(count.ToString(), 12, c) : null);
            var last = redo ? e.LastRedoActionName : e.LastUndoActionName;
            var tip = (redo ? "Redo last change (Ctrl+Shift+Z)" : "Undo last change (Ctrl+Z)") + (last.Length == 0 ? "" : " — " + last);
            return Ui.Btn(BarBox(row, Pal.White(1, can ? 0.08 : 0.03), 9), redo ? e.Redo : e.Undo, tip, can);
        }
        var undo = Row(2, UndoBtn(false), UndoBtn(true)).Anchor("toolbar.undo");

        var hasCfg = e.HasCopiedConfig;
        var copyPaste = Row(2,
            Ui.Btn(BarBox(Row(3, Ui.Icon("doc.on.doc", 12, Colors.White), Ui.TB("Copy", 12, Colors.White)), null, 8),
                () => e.CopyControl(e.SelectedIndex), "Copy selected control configuration (Ctrl+C)"),
            Ui.Btn(BarBox(Row(3, Ui.Icon("doc.badge.arrow.up", 12, hasCfg ? Pal.White(0.92) : Pal.White(1, 0.38)),
                    Ui.TB(e.SelectedIndices.Count > 1 ? $"Paste ({e.SelectedIndices.Count})" : "Paste", 12, hasCfg ? Pal.White(0.92) : Pal.White(1, 0.38))),
                    hasCfg ? accent.WithOpacity(0.25) : Pal.White(1, 0.04), 8),
                e.PasteControlToSelected, "Paste configuration to selected control(s) (Ctrl+V)", hasCfg)).Anchor("toolbar.copyPaste");

        var fps = Ui.MenuButton(BarBox(Row(4, Ui.Dot(e.TargetFPS == 120 ? Pal.SystemGreen : Pal.SystemAccent, 7), Ui.TB($"{e.TargetFPS} FPS", 13, fg),
                Ui.Icon("chevron.down", 12, fg)), null, 9),
            () => new[]
            {
                MenuEntry.Header("Display Engine Frame Rate"),
                MenuEntry.Item("120 FPS // ProMotion Ultra", () => e.SetTargetFPS(120), null, e.TargetFPS == 120),
                MenuEntry.Item("60 FPS // Standard (Power Saver)", () => e.SetTargetFPS(60), null, e.TargetFPS == 60),
                MenuEntry.Separator(),
                MenuEntry.Header("Engine Telemetry"),
                MenuEntry.Label($"Active Engine Rate: {e.MeasuredFPS:0.0} FPS"),
                MenuEntry.Label($"Frame Interval: {e.FrameLatencyMs:0.00} ms"),
                MenuEntry.Label("Hardware MIDI Bus: 60Hz Throttled & Protected"),
            }, "Display Engine Quality: 120 FPS ProMotion / 60 FPS");

        string[] slotLetters = { "SLOT A", "SLOT B", "SLOT C", "SLOT D", "SLOT E", "SLOT F", "SLOT G", "SLOT H" };
        var slotIcon = e.ActiveSlot >= 0 && e.ActiveSlot < e.Slots.Count ? e.Slots[e.ActiveSlot].IconName : "folder.fill";
        var slot = Ui.MenuButton(BarBox(Row(4, Ui.Icon(slotIcon, 13, fg), Ui.TB(slotLetters[Math.Max(0, e.ActiveSlot) % 8], 13, fg), Ui.Icon("chevron.down", 12, fg))),
            SlotMenu).Anchor("toolbar.slot");

        var rearr = e.IsRearrangingModules;
        var modules = Row(2,
            Ui.Btn(BarBox(Row(4, Ui.Icon(rearr ? "checkmark.circle.fill" : "square.grid.2x2.fill", 13, rearr ? Colors.Black : fg),
                    Ui.TB(rearr ? "Done (Lock)" : "Modules", 13, rearr ? Colors.Black : fg)), rearr ? Pal.SystemYellow : BarFill, 12),
                e.ToggleRearrangeModulesMode, "Toggle Rearrange & Dynamic Resizing Mode"),
            Ui.MenuButton(Ui.Box(Ui.Icon("chevron.down", 12, fg), BarFill, 7, null, 1, null, 22, 30), LayoutMenu)).Anchor("toolbar.modules");

        var termActive = e.SpotlightModule == StudioModuleID.Terminal;
        var termDot = Ui.Reactive(e, () => Ui.Dot(e.ProtocolEvents.Count == 0 ? Pal.SystemGray : Pal.SystemGreen, 6.5), nameof(BitchBoyEngine.ProtocolEvents));
        var terminal = Ui.Btn(BarBox(Row(4, Ui.Icon("apple.terminal.fill", 13, termActive ? Pal.SystemAccent : Pal.White(0.88)),
                    Ui.TB("Terminal", 13, termActive ? Pal.SystemAccent : Pal.White(0.88)), termDot),
                termActive ? Pal.SystemAccent.WithOpacity(0.25) : BarFill), () =>
            {
                if (e.SpotlightModule == StudioModuleID.Terminal) e.SpotlightModule = null;
                else e.ToggleSpotlightModule(StudioModuleID.Terminal);
                e.Play(SoundEffect.KeyTap);
            }, "Toggle Protocol Terminal & Packet Monitor").Anchor("toolbar.terminal");

        var ledCycle = Ui.Btn(BarBox(Row(5, Ui.Icon("sparkles", 12, Colors.White), Ui.TB("LED Cycle", 13, Colors.White)), null, 12),
            e.RunRainbowWaveRefresh, "Trigger Full Hardware LED Calibration Cycle", !e.IsRainbowRunning).Anchor("toolbar.ledCycle");

        var fxIdle = e.CurrentFXMode == LEDFXMode.StaticFX && !e.IsPlayingCustomFX;
        var fxIcon = e.IsPlayingCustomFX ? "wand.and.stars" : (e.CurrentFXMode == LEDFXMode.StaticFX ? "sparkles" : e.CurrentFXMode.Icon());
        var fxLabel = e.IsPlayingCustomFX ? $"FX: {e.ActiveCustomFXName}" : $"FX: {e.CurrentFXMode.RawValue()}";
        var fxFg = fxIdle ? Pal.SystemAccent : Colors.White;
        var fxMenu = Ui.MenuButton(BarBox(Row(3, Ui.Icon(fxIcon, 13, fxFg), Ui.TB(fxLabel, 13, fxFg), Ui.Icon("chevron.down", 12, fxFg)),
            fxIdle ? Pal.White(0.21) : Pal.SystemOrange.WithOpacity(0.88)), FxMenu);
        var fx = Row(2, fxMenu, !fxIdle
            ? Ui.Btn(Ui.Box(Ui.Icon("stop.fill", 11, Colors.White), Pal.SystemRed.WithOpacity(0.85), 7, null, 1, null, 30, 30), StopFx, "Stop active FX and restore preset LEDs")
            : null).Anchor("toolbar.fx");

        var zone2 = Row(6, undo, copyPaste, fps, slot, modules, terminal, ledCycle, fx);

        // ZONE 3: zoom, theme & sounds, pop-out, pin, tutorial, creator badge
        var zoomPct = (int)Math.Round(e.LastComputedFitScale * 100, MidpointRounding.AwayFromZero);
        var zoom = Ui.Box(Row(1,
                Ui.Btn(Ui.Box(Ui.Icon("minus.magnifyingglass", 13, Colors.White), BarFill, 0, null, 1, null, 32, 30), e.ZoomOutUI, "Zoom Out Console"),
                Ui.MenuButton(Ui.Box(Ui.TB($"{zoomPct}%", 13, fg), e.AutoFitWindow ? accent.WithOpacity(0.22) : BarFill, 0, null, 1, Ui.Pad(12, 0), null, 30), ZoomMenu),
                Ui.Btn(Ui.Box(Ui.Icon("plus.magnifyingglass", 13, Colors.White), BarFill, 0, null, 1, null, 32, 30), e.ZoomInUI, "Zoom In Console")),
            null, 7, Pal.White(1, 0.08), 1);
        zoom.ClipToBounds = true;
        zoom.Anchor("toolbar.zoom");

        var themeName = e.CurrentTheme == ChassisTheme.CustomUser ? e.ActiveCustomTheme.Name : e.CurrentTheme.RawValue();
        var theme = Ui.MenuButton(BarBox(Row(3, Ui.Icon("paintpalette", 13, fg), Ui.TB(themeName, 13, fg), Ui.Icon("chevron.down", 12, fg))), ThemeMenu)
            .Anchor("toolbar.theme");

        var detachedCount = e.DetachedModules.Count;
        var popout = Ui.MenuButton(BarBox(Row(3, Ui.Icon("macwindow.on.rectangle", 12, fg), Ui.TB("Modules", 12, fg),
                    detachedCount > 0 ? Ui.Box(Ui.TB(detachedCount.ToString(), 12, Colors.White), accent, 8, null, 1, Ui.Pad(4.5, 1)) : null,
                    Ui.Icon("chevron.down", 12, fg)), null, 10),
                PopOutMenu, "Pop out any control into its own window or dock back")
            .Anchor("toolbar.popout");

        var pinIcon = Ui.Icon(e.IsWindowAlwaysOnTop ? "pin.fill" : "pin", 13, fg);
        if (!e.IsWindowAlwaysOnTop) pinIcon.RenderTransform = new RotateTransform(45, 6.5, 6.5);
        var pin = Ui.Btn(Ui.Box(pinIcon, e.IsWindowAlwaysOnTop ? accent : BarFill, 7, Pal.White(1, 0.08), 1, null, 30, 30),
            e.ToggleWindowAlwaysOnTop, "Toggle Window Always On Top").Anchor("toolbar.pin");

        var tutorial = Ui.Btn(BarBox(Row(4, Ui.Icon("graduationcap.fill", 13, fg), Ui.TB("Tutorial", 13, fg)), null, 10),
            ToggleTutorial, "Interactive step-by-step tutorial of every feature").Anchor("toolbar.tutorial");

        var creatorText = Ui.TB("Taylor Fossen", 12, fg);
        var creatorBox = Ui.Box(Row(5, Ui.Icon("cpu", 12, fg), creatorText), BarFill, 15, Pal.White(1, 0.08), 1, Ui.Pad(12, 0), null, 30);
        creatorBox.MouseEnter += (_, _) =>
        {
            creatorBox.Background = accent.WithOpacity(0.25).Brush();
            creatorText.Foreground = Brushes.White;
        };
        creatorBox.MouseLeave += (_, _) =>
        {
            creatorBox.Background = BarFill.Brush();
            creatorText.Foreground = fg.Brush();
        };
        var creator = Ui.Btn(creatorBox, ShowCreatorCard, "BitchBoy Hardware & DSP Architecture Designed by Taylor Fossen");

        var zone3 = Row(6, zoom, theme, popout, pin, tutorial, creator);

        var bar = Row(8, zone1, Ui.Spacer(4), zone2, Ui.Spacer(4), zone3);
        // MinWidth (window width - 32, Swift .frame(minWidth: width)) is set on the host in ApplyLayout so it follows resizes.
        bar.Height = ToolbarHeight;
        return bar;
    }

    private void StopFx()
    {
        _e.StopCustomEffect();
        _e.ApplyFXMode(LEDFXMode.StaticFX);
    }

    private IEnumerable<MenuEntry> StatusMenu()
    {
        var e = _e;
        var list = new List<MenuEntry>
        {
            MenuEntry.Header("BitchBoy Hardware Status"),
            MenuEntry.Item("Rescan for BitchBoy Hardware Now", e.ScanForBitchBoy, "arrow.clockwise"),
            MenuEntry.Separator(),
            MenuEntry.Header("On-Connect Notification FX"),
            MenuEntry.Item(e.ConnectEffectEnabled ? "On-Connect FX: ENABLED" : "On-Connect FX: DISABLED", e.ToggleConnectEffectEnabled,
                e.ConnectEffectEnabled ? "checkmark.circle.fill" : "circle"),
        };
        foreach (var fx in e.CustomEffects)
        {
            var active = fx.Name == e.ConnectCustomFXName;
            list.Add(MenuEntry.Item(active ? $"★ {fx.Name} (Active Connect FX)" : $"Set '{fx.Name}' as Connect FX", () => e.SetAsOnConnectFX(fx),
                active ? "bolt.fill" : "sparkles"));
        }
        list.Add(MenuEntry.Separator());
        list.Add(MenuEntry.Item("Preview On-Connect FX Now", () => e.TriggerBitchBoyConnectedNotificationFX(true), "play.fill"));
        list.Add(MenuEntry.Separator());
        list.Add(MenuEntry.Header("BitchManager Updates & GitHub Release"));
        list.Add(MenuEntry.Label($"Installed Version: v{e.CurrentAppVersion}"));
        if (e.LatestRelease is { } rel) list.Add(MenuEntry.Label($"Latest on GitHub: {rel.TagName}"));
        list.Add(MenuEntry.Item(e.IsCheckingForUpdates ? "Checking GitHub..." : "Check for Updates on GitHub...", () => e.CheckForUpdates(true),
            "arrow.triangle.2.circlepath", enabled: !e.IsCheckingForUpdates));
        return list;
    }

    private IEnumerable<MenuEntry> SlotMenu()
    {
        var e = _e;
        var list = new List<MenuEntry>();
        for (var i = 0; i < e.Slots.Count; i++)
        {
            var idx = i;
            list.Add(MenuEntry.Item(e.Slots[i].Name, () =>
            {
                e.SelectSlot(idx);
                UiState.Shared.ActiveMemoryBank = idx / 4;
            }, null, e.ActiveSlot == i));
        }
        list.Add(MenuEntry.Separator());
        list.Add(MenuEntry.Item("Save Slot to Memory", () =>
        {
            e.SaveCurrentSlot();
            e.Log("Presets saved to internal memory.");
        }, "square.and.arrow.down"));
        list.Add(MenuEntry.Item("Clone to Next Slot", e.CloneCurrentSlot, "doc.on.doc"));
        list.Add(MenuEntry.Item("Export Slot JSON...", () => e.ExportPresetToJSON(), "square.and.arrow.up"));
        list.Add(MenuEntry.Item("Import Slot JSON...", e.ImportPresetFromClipboard, "square.and.arrow.down"));
        list.Add(MenuEntry.Separator());
        list.Add(MenuEntry.Item("Emergency Blackout (All Off)", e.BlackoutPanic, "bolt.fill"));
        return list;
    }

    private void SetAllModuleHeights(double h)
    {
        foreach (var m in Enum.GetValues<StudioModuleID>()) _e.SetModuleHeight(m, h, false);
        _e.SaveModuleSizes();
    }

    private IEnumerable<MenuEntry> LayoutMenu()
    {
        var e = _e;
        return new[]
        {
            MenuEntry.Item(e.IsRearrangingModules ? "Lock Layout (Exit Rearrange Mode)" : "Rearrange Mode (Drag or Move into Slots)", e.ToggleRearrangeModulesMode,
                e.IsRearrangingModules ? "lock.fill" : "hand.draw.fill"),
            MenuEntry.Item("Dock All Floating Windows Back to Console", e.DockAllModules, "macwindow"),
            MenuEntry.Separator(),
            MenuEntry.Header("Layout Presets"),
            MenuEntry.Item("Reset All Modules to Default Positions", e.ResetModuleLayout, "arrow.counterclockwise"),
            MenuEntry.Item("Compact All Modules (210px)", () => SetAllModuleHeights(210), "arrow.down.right.and.arrow.up.left"),
            MenuEntry.Item("Standard Size All Modules (380px)", () => SetAllModuleHeights(380), "arrow.up.left.and.arrow.down.right"),
            MenuEntry.Item("Expanded Size All Modules (490px)", () => SetAllModuleHeights(490), "arrow.up.and.down"),
        };
    }

    private IEnumerable<MenuEntry> FxMenu()
    {
        var e = _e;
        var list = Enum.GetValues<LEDFXMode>().Select(m => MenuEntry.Item(m.RawValue(), () => e.ApplyFXMode(m), m.Icon(), e.CurrentFXMode == m)).ToList();
        list.Add(MenuEntry.Separator());
        list.Add(MenuEntry.Header("★ User Custom Light Shows"));
        foreach (var cfx in e.CustomEffects)
            list.Add(MenuEntry.Item($"★ {cfx.Name}", () => e.PlayCustomEffect(cfx), cfx.IsProcedural ? "waveform.path.ecg" : "film.stack",
                e.IsPlayingCustomFX && e.ActiveCustomFXName == cfx.Name));
        list.Add(MenuEntry.Separator());
        list.Add(MenuEntry.Item("Stop FX (Restore Preset)", StopFx));
        return list;
    }

    private IEnumerable<MenuEntry> ZoomMenu()
    {
        var e = _e;
        var list = new List<MenuEntry>
        {
            MenuEntry.Item("Auto-Fit to Window", e.EnableAutoFitWindow, "arrow.up.left.and.arrow.down.right", e.AutoFitWindow),
            MenuEntry.Separator(),
        };
        foreach (var pct in new[] { 50, 75, 90, 100, 110, 125, 150, 175, 200 })
            list.Add(MenuEntry.Item($"{pct}%", () => e.SetManualZoom(pct / 100.0), null,
                !e.AutoFitWindow && (int)Math.Round(e.UiScale * 100, MidpointRounding.AwayFromZero) == pct));
        return list;
    }

    private IEnumerable<MenuEntry> ThemeMenu()
    {
        var e = _e;
        var list = new List<MenuEntry> { MenuEntry.Header("Appearance") };
        foreach (var th in Enum.GetValues<ChassisTheme>().Where(t => t != ChassisTheme.CustomUser))
            list.Add(MenuEntry.Item(th.RawValue(), () =>
            {
                e.CurrentTheme = th;
                Prefs.Set("BitchBoy_ChassisTheme_v2", th.RawValue());
                e.Play(SoundEffect.PresetSwitch);
            }, null, e.CurrentTheme == th));
        foreach (var ct in e.CustomThemes)
            list.Add(MenuEntry.Item(ct.Name, () => e.ApplyCustomTheme(ct), null, e.CurrentTheme == ChassisTheme.CustomUser && e.ActiveCustomTheme.Id == ct.Id));
        list.Add(MenuEntry.Item("Custom Theme Studio...", () =>
        {
            e.SpotlightModule = null;
            e.ShowCustomSoundStudio = false;
            e.ShowCustomThemeStudio = true;
        }, "paintpalette.fill"));
        list.Add(MenuEntry.Separator());
        list.Add(MenuEntry.Header("Audio Feedback Sound Packs"));
        foreach (var pack in Enum.GetValues<SoundPack>())
            list.Add(MenuEntry.Item(pack.RawValue(), () => e.SetSoundPack(pack), null, e.SoundPack == pack));
        list.Add(MenuEntry.Item("Manage Custom Sounds...", () =>
        {
            e.SpotlightModule = null;
            e.ShowCustomSoundStudio = true;
        }, "waveform.badge.plus"));
        return list;
    }

    private IEnumerable<MenuEntry> PopOutMenu()
    {
        var e = _e;
        MenuEntry Pop(StudioModuleID m, string title, string icon) =>
            MenuEntry.Item(title, () => e.PopOutModuleToWindow(m), icon, e.DetachedModules.Contains(m));
        return new[]
        {
            MenuEntry.Header("Hardware Modules"),
            Pop(StudioModuleID.KeyGrid8x4, "8x4 Key Grid (32 Keys)", "square.grid.4x3.fill"),
            Pop(StudioModuleID.KeyStrip1x8, "1x8 Key Strip (8 Keys)", "rectangle.split.3x1.fill"),
            Pop(StudioModuleID.Keypad3x3, "3x3 Keypad & Mascot", "circle.grid.3x3.fill"),
            Pop(StudioModuleID.VerticalFaders, "8 Vertical Faders (CC 0-7)", "slider.vertical.3"),
            Pop(StudioModuleID.HorizontalFaders, "4 Horizontal Faders (CC 8-11)", "slider.horizontal.below.rectangle"),
            Pop(StudioModuleID.RotaryKnobs, "2x4 Rotary Knobs (CC 20-27)", "dial.low.fill"),
            Pop(StudioModuleID.ColorPickerHUD, "Color Picker // LED Inspector", "paintpalette.fill"),
            MenuEntry.Separator(),
            MenuEntry.Header("Expansion Modules"),
            Pop(StudioModuleID.Terminal, "Protocol Terminal", "apple.terminal.fill"),
            Pop(StudioModuleID.ShowControl, "Show Control // OSC Studio", "dot.radiowaves.left.and.right"),
            Pop(StudioModuleID.MidiRouter, "MIDI Router // Out", "point.3.connected.trianglepath.dotted"),
            Pop(StudioModuleID.CustomFXStudio, "Custom FX Studio", "wand.and.stars"),
            Pop(StudioModuleID.ReactiveKeyFX, "Reactive Key FX", "waveform.circle.fill"),
            Pop(StudioModuleID.MemorySlots, "Memory Slots Bank", "memorychip.fill"),
            Pop(StudioModuleID.HardwareMIDIFilter, "Hardware MIDI & Mute", "switch.2"),
            MenuEntry.Separator(),
            MenuEntry.Item("Dock All Floating Windows", e.DockAllModules, "arrow.down.left.square.fill"),
            MenuEntry.Item(e.IsRearrangingModules ? "Done Rearranging" : "Rearrange Rack & Wings...", e.ToggleRearrangeModulesMode, "arrow.up.and.down"),
        };
    }
}
