using System.Windows.Controls;
using System.Windows.Input;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

public sealed partial class MainWindow
{
    private void OnPreviewKeyDown(object sender, KeyEventArgs ev) => HandleShortcut(ev);

    /// <summary>The Mac app's keyboard shortcuts, with Ctrl in place of ⌘ and Alt in place of ⌥.</summary>
    public void HandleShortcut(KeyEventArgs ev)
    {
        var e = _e;
        var mods = Keyboard.Modifiers;
        var key = ev.Key == Key.System ? ev.SystemKey : ev.Key;
        var inText = Keyboard.FocusedElement is TextBox;
        var ctrl = mods.HasFlag(ModifierKeys.Control);
        var shift = mods.HasFlag(ModifierKeys.Shift);
        var alt = mods.HasFlag(ModifierKeys.Alt);

        if (key == Key.Escape && mods == ModifierKeys.None)
        {
            if (inText) return;
            if (e.SpotlightModule != null) e.SpotlightModule = null;
            else if (e.ShowCustomSoundStudio) e.ShowCustomSoundStudio = false;
            else if (e.ShowCustomThemeStudio) e.ShowCustomThemeStudio = false;
            else if (e.ShowUpdateModal) e.ShowUpdateModal = false;
            else e.SelectedIndices = new HashSet<int>();
            ev.Handled = true;
            return;
        }
        if (!ctrl) return;
        // Text fields keep their own Ctrl+C / V / X / A / Z.
        if (inText && !shift && !alt && key is Key.C or Key.V or Key.X or Key.A or Key.Z) return;

        Action? act = (key, shift, alt) switch
        {
            (Key.Z, false, false) => e.Undo,
            (Key.Z, true, false) => e.Redo,
            (Key.Y, false, false) => e.Redo,
            (Key.X, false, false) => () =>
            {
                e.CopyControl(e.SelectedIndex);
                e.ResetControl(e.SelectedIndex);
            },
            (Key.C, false, false) => () => e.CopyControl(e.SelectedIndex),
            (Key.V, false, false) => e.PasteControlToSelected,
            (Key.V, false, true) => e.PasteColorToSelected,
            (Key.D, false, false) => () => e.DuplicateControl(e.SelectedIndex),
            (Key.A, false, false) => () => e.SelectedIndices = Enumerable.Range(0, e.Controls.Count).ToHashSet(),
            (Key.S, false, false) => () =>
            {
                e.SaveCurrentSlot();
                e.Log("Preset saved to internal memory.");
            },
            (Key.S, true, false) => e.CloneCurrentSlot,
            (Key.E, false, false) => () => e.ExportPresetToJSON(),
            (Key.I, false, false) => e.ImportPresetFromClipboard,
            (Key.K, false, false) => e.BlackoutPanic,
            (Key.R, true, false) => e.ScanForBitchBoy,
            (Key.R, false, false) => e.RunRainbowWaveRefresh,
            (Key.OemPlus or Key.Add, false, false) => e.ZoomInUI,
            (Key.OemMinus or Key.Subtract, false, false) => e.ZoomOutUI,
            (Key.D0 or Key.NumPad0, false, false) => e.EnableAutoFitWindow,
            (Key.M, true, false) => e.ToggleRearrangeModulesMode,
            (Key.T, false, false) => () => e.ToggleSpotlightModule(StudioModuleID.Terminal),
            (Key.T, true, false) => () => e.PopOutModuleToWindow(StudioModuleID.Terminal),
            (Key.T, false, true) => e.ToggleWindowAlwaysOnTop,
            (Key.D, true, false) => e.DockAllModules,
            (Key.L, false, false) => e.ClearProtocolLogs,
            (Key.C, true, false) => e.ExportProtocolLogsToClipboard,
            (Key.OemPlus, false, true) => e.IncreaseTerminalFontSize,
            (Key.OemMinus, false, true) => e.DecreaseTerminalFontSize,
            (Key.D0, false, true) => e.ResetTerminalFontSize,
            (Key.U, true, false) => e.UnmuteAllInputs,
            (Key.OemCloseBrackets, false, false) => () => e.SelectSlot((e.ActiveSlot + 1) % e.Slots.Count),
            (Key.OemOpenBrackets, false, false) => () => e.SelectSlot((e.ActiveSlot - 1 + e.Slots.Count) % e.Slots.Count),
            (Key.OemPeriod, false, false) => () =>
            {
                e.StopCustomEffect();
                e.ApplyFXMode(LEDFXMode.StaticFX);
            },
            (>= Key.D1 and <= Key.D8, false, false) => () => e.SelectSlot(key - Key.D1),
            _ => null,
        };
        if (act == null) return;
        act();
        ev.Handled = true;
    }
}
