using System.Windows;
using System.Windows.Controls;
using BitchManager.Engine;

namespace BitchManager.UI;

/// <summary>Swift InteractiveTutorialOverlay: placed over the whole console window while the tutorial runs.</summary>
public sealed class TutorialOverlay : Grid
{
    public TutorialOverlay(BitchBoyEngine engine, IConsoleHost host, Action onClose) { }
}
