using System.Windows;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>Swift customSoundStudioOverlay.</summary>
public static class SoundStudioOverlay
{
    public static FrameworkElement Build(BitchBoyEngine engine) => Ui.Box(Ui.T("Sound Studio"), Pal.White(0.1), 14, null, 1, Ui.Pad(20));
}

/// <summary>Swift customThemeStudioOverlay.</summary>
public static class ThemeStudioOverlay
{
    public static FrameworkElement Build(BitchBoyEngine engine) => Ui.Box(Ui.T("Theme Studio"), Pal.White(0.1), 14, null, 1, Ui.Pad(20));
}

/// <summary>Swift updateSheetOverlay.</summary>
public static class UpdateOverlay
{
    public static FrameworkElement Build(BitchBoyEngine engine) => Ui.Box(Ui.T("Update"), Pal.White(0.1), 14, null, 1, Ui.Pad(20));
}
