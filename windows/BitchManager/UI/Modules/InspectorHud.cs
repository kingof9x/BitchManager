using System.Windows;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>Swift centerInspectorHUD: the selected-control inspector in the middle of the console.</summary>
public static class InspectorHud
{
    public static FrameworkElement Build(BitchBoyEngine engine, IConsoleHost host) => Ui.Box(Ui.T("Inspector"), Pal.White(0.11), 12);
}
