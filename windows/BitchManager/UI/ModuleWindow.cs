using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>A module popped out into its own window (Swift DetachedModuleWindow + standaloneModuleWindowBody).</summary>
public sealed class ModuleWindow : Window
{
    private readonly BitchBoyEngine _e;
    private readonly StudioModuleID _m;
    public bool ClosedByEngine { get; private set; }

    public ModuleWindow(BitchBoyEngine e, StudioModuleID m, MainWindow host)
    {
        _e = e;
        _m = m;
        Title = m.RawValue().DisplayTitle();
        var ideal = m.IdealWindowSize();
        var min = m.MinWindowSize();
        Width = ideal.Width;
        Height = ideal.Height + 40;
        MinWidth = min.Width;
        MinHeight = min.Height;
        FontFamily = Ui.Sans;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Topmost = e.IsModuleWindowTopMost(m);
        ShowActivated = true;
        try
        {
            Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico"));
        }
        catch { }
        Content = Ui.Reactive(e, () => Build(host), nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme),
            nameof(BitchBoyEngine.PinnedModuleWindows), nameof(BitchBoyEngine.IsWindowAlwaysOnTop));
        PreviewKeyDown += (_, ev) =>
        {
            if (ev.Key == Key.W && Keyboard.Modifiers == ModifierKeys.Control)
            {
                _e.DockModuleBackFromWindow(_m);
                ev.Handled = true;
            }
            else
            {
                host.HandleShortcut(ev);
            }
        };
    }

    private UIElement Build(MainWindow host)
    {
        Background = _e.CurrentTheme.PcbBackground().Brush();
        var pinned = _e.IsModuleWindowTopMost(_m);
        var header = Ui.H(8,
            Ui.Icon(_m.Icon(), 13, Pal.White(0.6)),
            Ui.TB(_m.RawValue().DisplayTitle(), 13, Pal.White(0.92)),
            Ui.Spacer(),
            Ui.Btn(Ui.Box(Ui.H(4, Ui.Icon(pinned ? "pin.fill" : "pin", 12, Colors.White), Ui.T(pinned ? "Pinned" : "Pin", 12, FontWeights.Medium, Colors.White)),
                pinned ? Pal.SystemAccent : Pal.White(1, 0.08), 6, null, 1, Ui.Pad(8, 0), null, 22), () => _e.ToggleModuleWindowTopMost(_m), "Keep this window on top"),
            Ui.Btn(Ui.Box(Ui.H(4, Ui.Icon("arrow.down.left.square.fill", 12, Colors.White), Ui.T("Dock", 12, FontWeights.Medium, Colors.White)),
                Pal.White(1, 0.08), 6, null, 1, Ui.Pad(8, 0), null, 22), () => _e.DockModuleBackFromWindow(_m), "Return this module to the console (Ctrl+W)"));
        var headerBox = new Border
        {
            Child = header,
            Padding = new Thickness(12, 8, 12, 8),
            BorderBrush = Pal.White(1, 0.08).Brush(),
            BorderThickness = new Thickness(0, 0, 0, 1),
        };
        var ctx = new ModuleContext { Engine = _e, Module = _m, Host = host, IsStandalone = true };
        var content = ModuleViews.Build(ctx);
        var g = new Grid();
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        g.Children.Add(headerBox);
        var ch = new Border { Child = content, ClipToBounds = true };
        Grid.SetRow(ch, 1);
        g.Children.Add(ch);
        return g;
    }

    /// <summary>Closed because the module was docked or the app is closing (not by the user).</summary>
    public void CloseFromMain()
    {
        ClosedByEngine = true;
        Close();
    }
}
