using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BitchManager.Engine;
using BitchManager.Models;
using BitchManager.Platform;

namespace BitchManager.UI;

/// <summary>
/// The Mac app's menu bar (BitchManager / Edit / File / View / Modules / Presets / Lighting & FX / Window) as an
/// in-window menu, since Windows apps carry their menus inside the window. Shortcuts use Ctrl where the Mac uses ⌘.
/// </summary>
public static class AppMenuBar
{
    public static FrameworkElement Build(BitchBoyEngine e, MainWindow w)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Background = Pal.White(0.09).Brush(), Height = 26 };
        void Top(string title, Func<IEnumerable<MenuEntry>> items)
        {
            var label = new Border
            {
                Child = Ui.T(title, 12, FontWeights.Medium, Pal.White(0.85)),
                Padding = new Thickness(10, 0, 10, 0),
                Background = Brushes.Transparent,
            };
            var b = Ui.MenuButton(label, items);
            bar.Children.Add(b);
        }

        Top("BitchManager", () => new[]
        {
            MenuEntry.Item("About BitchManager...", () => ShowAbout(w)),
            MenuEntry.Item("Check for Updates on GitHub...", () => e.CheckForUpdates(true)),
            MenuEntry.Separator(),
            MenuEntry.Item("Quit BitchManager", () => Application.Current.Shutdown()),
        });
        Top("Edit", () => new[]
        {
            MenuEntry.Item(e.LastUndoActionName.Length == 0 ? "Undo\tCtrl+Z" : $"Undo {e.LastUndoActionName}\tCtrl+Z", e.Undo, enabled: e.CanUndo),
            MenuEntry.Item(e.LastRedoActionName.Length == 0 ? "Redo\tCtrl+Shift+Z" : $"Redo {e.LastRedoActionName}\tCtrl+Shift+Z", e.Redo, enabled: e.CanRedo),
            MenuEntry.Separator(),
            MenuEntry.Item("Cut\tCtrl+X", () =>
            {
                e.CopyControl(e.SelectedIndex);
                e.ResetControl(e.SelectedIndex);
            }),
            MenuEntry.Item("Copy Control Configuration\tCtrl+C", () => e.CopyControl(e.SelectedIndex)),
            MenuEntry.Item("Paste Control Configuration\tCtrl+V", e.PasteControlToSelected, enabled: e.HasCopiedConfig),
            MenuEntry.Item("Paste Color Only\tCtrl+Alt+V", e.PasteColorToSelected, enabled: e.HasCopiedColor),
            MenuEntry.Item("Duplicate Control Configuration\tCtrl+D", () => e.DuplicateControl(e.SelectedIndex)),
            MenuEntry.Separator(),
            MenuEntry.Item("Select All Controls\tCtrl+A", () => e.SelectedIndices = Enumerable.Range(0, e.Controls.Count).ToHashSet()),
            MenuEntry.Item("Deselect All\tEsc", () => e.SelectedIndices = new HashSet<int>()),
            MenuEntry.Separator(),
            MenuEntry.Item("Clear Undo History", e.ClearUndoHistory, enabled: e.CanUndo || e.CanRedo),
        });
        Top("File", () => new[]
        {
            MenuEntry.Item("Save Preset Slot to Internal Memory\tCtrl+S", () =>
            {
                e.SaveCurrentSlot();
                e.Log("Preset saved to internal memory.");
            }),
            MenuEntry.Item("Clone Current Preset to Next Slot\tCtrl+Shift+S", e.CloneCurrentSlot),
            MenuEntry.Item("Export Preset JSON to Clipboard\tCtrl+E", () => e.ExportPresetToJSON()),
            MenuEntry.Item("Import Preset JSON from Clipboard\tCtrl+I", e.ImportPresetFromClipboard),
            MenuEntry.Separator(),
            MenuEntry.Item("Panic Blackout (Kill All LEDs)\tCtrl+K", e.BlackoutPanic),
            MenuEntry.Item("Rescan BitchBoy Hardware\tCtrl+Shift+R", e.ScanForBitchBoy),
        });
        Top("View", () => new List<MenuEntry>
        {
            MenuEntry.Item("Zoom In (+10%)\tCtrl++", e.ZoomInUI),
            MenuEntry.Item("Zoom Out (-10%)\tCtrl+-", e.ZoomOutUI),
            MenuEntry.Item("Auto-Fit to Window\tCtrl+0", e.EnableAutoFitWindow),
            MenuEntry.Sub("Fixed Scale Presets", new[]
            {
                MenuEntry.Item("Scale 50%", () => e.SetManualZoom(0.5)),
                MenuEntry.Item("Scale 75%", () => e.SetManualZoom(0.75)),
                MenuEntry.Item("Scale 100% (Native)", () => e.SetManualZoom(1.0)),
                MenuEntry.Item("Scale 125%", () => e.SetManualZoom(1.25)),
                MenuEntry.Item("Scale 150%", () => e.SetManualZoom(1.5)),
                MenuEntry.Item("Scale 200%", () => e.SetManualZoom(2.0)),
            }),
            MenuEntry.Separator(),
            MenuEntry.Item(e.IsRearrangingModules ? "✓ Exit Rearrange Mode (Lock Layout)\tCtrl+Shift+M" : "Rearrange & Dynamic Layout Mode\tCtrl+Shift+M", e.ToggleRearrangeModulesMode),
            MenuEntry.Item("Reset Module Positions to Defaults", e.ResetModuleLayout),
            MenuEntry.Item("Compact Layout All Modules (210px)", () => AllHeights(e, 210)),
            MenuEntry.Item("Standard Layout All Modules (340px)", () => AllHeights(e, 340)),
            MenuEntry.Separator(),
            MenuEntry.Item("Rainbow Refresh Wave\tCtrl+R", e.RunRainbowWaveRefresh),
            MenuEntry.Separator(),
            MenuEntry.Sub("Chassis Glow Themes", Enum.GetValues<ChassisTheme>().Where(t => t != ChassisTheme.CustomUser)
                .Select(th => MenuEntry.Item(th.RawValue(), () =>
                {
                    e.CurrentTheme = th;
                    Prefs.Set("BitchBoy_ChassisTheme_v2", th.RawValue());
                    e.Play(SoundEffect.PresetSwitch);
                }, null, e.CurrentTheme == th))
                .Concat(e.CustomThemes.Count > 0 ? new[] { MenuEntry.Separator() } : Array.Empty<MenuEntry>())
                .Concat(e.CustomThemes.Select(ct => MenuEntry.Item(ct.Name, () => e.ApplyCustomTheme(ct))))),
            MenuEntry.Sub("Audio Feedback Sounds", Enum.GetValues<SoundPack>().Select(p => MenuEntry.Item(p.RawValue(), () => e.SetSoundPack(p), null, e.SoundPack == p))),
        });
        Top("Modules", () => new[]
        {
            MenuEntry.Item(e.SpotlightModule == StudioModuleID.Terminal ? "✓ Dismiss Protocol Terminal\tCtrl+T" : "Protocol Terminal & Packet Inspector\tCtrl+T",
                () => e.ToggleSpotlightModule(StudioModuleID.Terminal)),
            MenuEntry.Item("Pop Out Terminal into Floating Window\tCtrl+Shift+T", () => e.PopOutModuleToWindow(StudioModuleID.Terminal)),
            MenuEntry.Separator(),
            MenuEntry.Item("Spotlight: MIDI Router", () => e.ToggleSpotlightModule(StudioModuleID.MidiRouter)),
            MenuEntry.Item("Spotlight: Memory Slots", () => e.ToggleSpotlightModule(StudioModuleID.MemorySlots)),
            MenuEntry.Item("Spotlight: Custom FX Studio", () => e.ToggleSpotlightModule(StudioModuleID.CustomFXStudio)),
            MenuEntry.Item("Spotlight: Reactive Key FX", () => e.ToggleSpotlightModule(StudioModuleID.ReactiveKeyFX)),
            MenuEntry.Item("Spotlight: Show Control (OSC/DMX)", () => e.ToggleSpotlightModule(StudioModuleID.ShowControl)),
            MenuEntry.Separator(),
            MenuEntry.Item("Pop Out: MIDI Router Window", () => e.PopOutModuleToWindow(StudioModuleID.MidiRouter)),
            MenuEntry.Item("Pop Out: Memory Slots Window", () => e.PopOutModuleToWindow(StudioModuleID.MemorySlots)),
            MenuEntry.Item("Pop Out: Custom FX Window", () => e.PopOutModuleToWindow(StudioModuleID.CustomFXStudio)),
            MenuEntry.Item("Pop Out: Reactive Key FX Window", () => e.PopOutModuleToWindow(StudioModuleID.ReactiveKeyFX)),
            MenuEntry.Item("Pop Out: Show Control Window", () => e.PopOutModuleToWindow(StudioModuleID.ShowControl)),
            MenuEntry.Separator(),
            MenuEntry.Item("Dock All Floating Windows Back to Console\tCtrl+Shift+D", e.DockAllModules),
            MenuEntry.Separator(),
            MenuEntry.Item("Clear Protocol Terminal Logs\tCtrl+L", e.ClearProtocolLogs),
            MenuEntry.Item("Copy Protocol Logs to Clipboard\tCtrl+Shift+C", e.ExportProtocolLogsToClipboard),
            MenuEntry.Item("Inject Mock Test Protocol Packets", () => e.InjectTestProtocolPacket()),
            MenuEntry.Separator(),
            MenuEntry.Item("Increase Terminal Text Size\tCtrl+Alt+=", e.IncreaseTerminalFontSize),
            MenuEntry.Item("Decrease Terminal Text Size\tCtrl+Alt+-", e.DecreaseTerminalFontSize),
            MenuEntry.Item("Reset Terminal Text Size to Default\tCtrl+Alt+0", e.ResetTerminalFontSize),
            MenuEntry.Separator(),
            MenuEntry.Item("Unmute & Enable All Inputs\tCtrl+Shift+U", e.UnmuteAllInputs),
        });
        Top("Presets", () =>
        {
            var list = new List<MenuEntry>();
            for (var i = 0; i < 8; i++)
            {
                var idx = i;
                list.Add(MenuEntry.Item($"Slot {"ABCDEFGH"[i]} (Bank {(i < 4 ? 1 : 2)})\tCtrl+{i + 1}", () => e.SelectSlot(idx), null, e.ActiveSlot == i));
            }
            list.Add(MenuEntry.Separator());
            list.Add(MenuEntry.Item("Next Preset Slot\tCtrl+]", () => e.SelectSlot((e.ActiveSlot + 1) % e.Slots.Count)));
            list.Add(MenuEntry.Item("Previous Preset Slot\tCtrl+[", () => e.SelectSlot((e.ActiveSlot - 1 + e.Slots.Count) % e.Slots.Count)));
            return list;
        });
        Top("Lighting & FX", () =>
        {
            var list = Enum.GetValues<LEDFXMode>().Select(m => MenuEntry.Item(m.RawValue(), () => e.ApplyFXMode(m), null, e.CurrentFXMode == m && !e.IsPlayingCustomFX)).ToList();
            if (e.CustomEffects.Count > 0)
            {
                list.Add(MenuEntry.Separator());
                list.Add(MenuEntry.Sub("Custom Light Shows", e.CustomEffects.Select(c => MenuEntry.Item("★ " + c.Name, () => e.PlayCustomEffect(c)))));
            }
            list.Add(MenuEntry.Separator());
            list.Add(MenuEntry.Item("Stop FX & Restore Preset LEDs\tCtrl+.", () =>
            {
                e.StopCustomEffect();
                e.ApplyFXMode(LEDFXMode.StaticFX);
            }));
            return list;
        });
        Top("Window", () => new[]
        {
            MenuEntry.Item(e.IsWindowAlwaysOnTop ? "✓ Keep Window Always On Top\tCtrl+Alt+T" : "Keep Window Always On Top\tCtrl+Alt+T", e.ToggleWindowAlwaysOnTop),
            MenuEntry.Item("Auto-Fit Window Scale\tCtrl+0", e.EnableAutoFitWindow),
            MenuEntry.Item("Dock All Popped-Out Modules\tCtrl+Shift+D", e.DockAllModules),
        });
        return bar;
    }

    private static void AllHeights(BitchBoyEngine e, double h)
    {
        foreach (var m in Enum.GetValues<StudioModuleID>()) e.SetModuleHeight(m, h, false);
        e.SaveModuleSizes();
    }

    public static void ShowAbout(Window owner)
    {
        const string credits = """
BitchBoy Hardware Controller Manager & Studio Console
Release 3.0 • Created by Taylor Fossen
• 49-Pad LED Matrix & Reactive FX Engine
• Right-Click Mapping & Assignment Editor for every control
• Undo / Redo, Copy / Paste & Hardware MIDI Isolation Profiles
• Pop-out Standalone Floating Modules (Ctrl+W auto re-dock)
• Protocol Terminal & Network Traffic Monitor:
  - Live MIDI IN/OUT, OSC IN/OUT, Art-Net & sACN (E1.31) packet sniffer
  - Interactive CLI for instant MIDI, OSC & Panic command injection
  - Real-time network interface telemetry & throughput meters
• Modular Expansion Bays & Wing Racks
• Custom Sound & Theme Studio
• High-Speed MIDI, OSC & keystroke injection
• Direct LED Velocity Control & Slot Memory Banks

Windows port of the original macOS app.
""";
        MessageBox.Show(owner, credits, "About BitchManager — Version 3.0.0", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
