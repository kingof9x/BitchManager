using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BitchManager.Engine;
using BitchManager.Models;
using BitchManager.Platform;

namespace BitchManager.UI;

/// <summary>The main console window (Swift ContentView.mainConsoleWindowBody + BitchBoyNativeApp commands).</summary>
public sealed partial class MainWindow : Window, IConsoleHost
{
    private readonly BitchBoyEngine _e;
    private readonly Grid _root = new();
    private readonly Border _consoleScaleHost = new();
    private readonly ScaleTransform _consoleScale = new(1, 1);
    private readonly ScrollViewer _consoleScroll = new();
    private readonly Grid _consoleContainer = new();
    private readonly ContentControl _faceplateHost = new() { Focusable = false };
    private readonly Viewbox _topBarBox = new() { StretchDirection = StretchDirection.DownOnly, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Grid _overlayLayer = new();
    private readonly Grid _chromeLayer = new();
    private FrameworkElement? _centerDeck;
    // Kept across faceplate rebuilds: a wing-width drag rebuilds the faceplate on every move, and a new divider
    // would lose the mouse capture after the first step.
    private WingResizeDivider? _leftDivider, _rightDivider;
    private readonly Dictionary<StudioModuleID, ModuleWindow> _moduleWindows = new();
    private TutorialOverlay? _tutorial;
    private bool _layoutPending;
    private double _effLeftW = -1, _effRightW = -1;
    private const double ToolbarHeight = 52;

    public MainWindow(BitchBoyEngine engine)
    {
        _e = engine;
        Title = "BitchManager";
        Width = 1540;
        Height = 860;
        MinWidth = 380;
        MinHeight = 260;
        Background = Pal.White(0.07).Brush();
        FontFamily = Ui.Sans;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        if (AppImages.WindowIcon is { } icon) Icon = icon;

        BuildLayout();
        Content = _root;

        _e.PropertyChanged += OnEnginePropertyChanged;
        _e.LayoutChanged += ScheduleLayout;
        _e.ThemeChanged += () =>
        {
            Background = Pal.White(0.07).Brush();
            _centerDeck = null;
            // Force a faceplate rebuild: SaveAndApplyActiveCustomTheme raises only ThemeChanged (no property change).
            _effLeftW = -1;
            ScheduleLayout();
        };
        _e.ModuleWindowRequested += OpenModuleWindow;
        _e.ModuleWindowCloseRequested += CloseModuleWindow;
        _e.ModuleWindowTopMostChanged += m =>
        {
            if (_moduleWindows.TryGetValue(m, out var w)) w.Topmost = _e.IsModuleWindowTopMost(m);
        };
        SizeChanged += (_, _) => ScheduleLayout();
        PreviewKeyDown += OnPreviewKeyDown;
        Loaded += (_, _) =>
        {
            Topmost = _e.IsWindowAlwaysOnTop;
            ScheduleLayout();
            foreach (var m in _e.DetachedModules.ToList()) OpenModuleWindow(m);
        };
        Closing += (_, _) =>
        {
            foreach (var w in _moduleWindows.Values.ToList()) w.CloseFromMain();
        };
    }

    // ----- Layout --------------------------------------------------------------------------------

    private void BuildLayout()
    {
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ToolbarHeight) });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var menu = AppMenuBar.Build(_e, this);
        _root.Children.Add(menu);

        var topBar = Ui.Reactive(_e, BuildTopBar,
            nameof(BitchBoyEngine.IsConnected), nameof(BitchBoyEngine.UpdateAvailable), nameof(BitchBoyEngine.LatestRelease),
            nameof(BitchBoyEngine.HardwareMIDISendEnabled), nameof(BitchBoyEngine.UndoStepsCount), nameof(BitchBoyEngine.RedoStepsCount),
            nameof(BitchBoyEngine.LastUndoActionName), nameof(BitchBoyEngine.LastRedoActionName), nameof(BitchBoyEngine.SelectedIndices),
            nameof(BitchBoyEngine.CopiedControlConfig), nameof(BitchBoyEngine.TargetFPS), nameof(BitchBoyEngine.ActiveSlot),
            nameof(BitchBoyEngine.Slots), nameof(BitchBoyEngine.IsRearrangingModules), nameof(BitchBoyEngine.SpotlightModule),
            nameof(BitchBoyEngine.DetachedModules), nameof(BitchBoyEngine.IsRainbowRunning), nameof(BitchBoyEngine.CurrentFXMode),
            nameof(BitchBoyEngine.IsPlayingCustomFX), nameof(BitchBoyEngine.ActiveCustomFXName), nameof(BitchBoyEngine.AutoFitWindow),
            nameof(BitchBoyEngine.LastComputedFitScale), nameof(BitchBoyEngine.UiScale), nameof(BitchBoyEngine.CurrentTheme),
            nameof(BitchBoyEngine.ActiveCustomTheme), nameof(BitchBoyEngine.IsWindowAlwaysOnTop));
        _topBarBox.Child = topBar;
        var topBarHost = new Border
        {
            Child = _topBarBox,
            Padding = new Thickness(16, 0, 16, 0),
            BorderBrush = Pal.White(1, 0.06).Brush(),
            BorderThickness = new Thickness(0, 0, 0, 1),
        };
        Grid.SetRow(topBarHost, 1);
        _root.Children.Add(topBarHost);
        _blurTargets.Add(topBarHost);

        _consoleScaleHost.LayoutTransform = _consoleScale;
        _consoleScaleHost.Child = _consoleContainer;
        _consoleScaleHost.HorizontalAlignment = HorizontalAlignment.Center;
        _consoleScaleHost.VerticalAlignment = VerticalAlignment.Top;
        _faceplateHost.Margin = new Thickness(16, 14, 16, 10);
        _faceplateHost.VerticalAlignment = VerticalAlignment.Top;
        _consoleContainer.Children.Add(_faceplateHost);
        _consoleContainer.Children.Add(BuildNotices());
        _consoleScroll.Content = _consoleScaleHost;
        _consoleScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        _consoleScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _consoleScroll.Focusable = false;
        Grid.SetRow(_consoleScroll, 2);
        _root.Children.Add(_consoleScroll);
        _blurTargets.Add(_consoleScroll);

        Grid.SetRow(_chromeLayer, 1);
        Grid.SetRowSpan(_chromeLayer, 2);
        _chromeLayer.Children.Add(Ui.Reactive(_e, BuildRearrangeBanner, nameof(BitchBoyEngine.IsRearrangingModules)));
        _root.Children.Add(_chromeLayer);

        Grid.SetRow(_overlayLayer, 1);
        Grid.SetRowSpan(_overlayLayer, 2);
        _root.Children.Add(_overlayLayer);
        RefreshOverlays();
    }

    private readonly List<FrameworkElement> _blurTargets = new();

    private void OnEnginePropertyChanged(object? s, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(BitchBoyEngine.LeftWingModules):
            case nameof(BitchBoyEngine.RightWingModules):
            case nameof(BitchBoyEngine.BottomRackModules):
            case nameof(BitchBoyEngine.IsRearrangingModules):
            case nameof(BitchBoyEngine.DetachedModules):
            case nameof(BitchBoyEngine.ModuleCustomHeights):
            case nameof(BitchBoyEngine.ModuleCustomWidths):
            case nameof(BitchBoyEngine.LeftWingWidth):
            case nameof(BitchBoyEngine.RightWingWidth):
            case nameof(BitchBoyEngine.AutoFitWindow):
            case nameof(BitchBoyEngine.UiScale):
            case nameof(BitchBoyEngine.CurrentTheme):
            case nameof(BitchBoyEngine.ActiveCustomTheme):
                if (e.PropertyName is nameof(BitchBoyEngine.CurrentTheme) or nameof(BitchBoyEngine.ActiveCustomTheme)) _centerDeck = null;
                _effLeftW = -1;
                ScheduleLayout();
                break;
            case nameof(BitchBoyEngine.SpotlightModule):
            case nameof(BitchBoyEngine.ShowCustomSoundStudio):
            case nameof(BitchBoyEngine.ShowCustomThemeStudio):
            case nameof(BitchBoyEngine.ShowUpdateModal):
                RefreshOverlays();
                if (e.PropertyName == nameof(BitchBoyEngine.SpotlightModule))
                {
                    _effLeftW = -1;
                    ScheduleLayout();
                }
                break;
            case nameof(BitchBoyEngine.IsWindowAlwaysOnTop):
                Topmost = _e.IsWindowAlwaysOnTop;
                foreach (var (m, w) in _moduleWindows) w.Topmost = _e.IsModuleWindowTopMost(m);
                break;
        }
    }

    private void ScheduleLayout()
    {
        if (_layoutPending) return;
        _layoutPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, ApplyLayout);
    }

    private void ApplyLayout()
    {
        _layoutPending = false;
        var e = _e;
        var winW = Math.Max(1, _root.ActualWidth > 0 ? _root.ActualWidth : Width);
        var winH = Math.Max(1, _consoleScroll.ActualHeight > 0 ? _consoleScroll.ActualHeight : Height - ToolbarHeight);
        var baseChassisBaseW = (e.HasLeftWing ? e.LeftWingWidth + 24 : 0) + e.CenterConsoleWidth + (e.HasRightWing ? e.RightWingWidth + 24 : 0) + 44;
        var baseWidth = baseChassisBaseW + 32;
        var consoleBaseHeight = e.EffectiveConsoleHeight - 62;
        var fitH = Math.Clamp(winH / consoleBaseHeight, 0.15, 2.5);
        var fitW = Math.Clamp(winW / baseWidth, 0.15, 2.5);
        var fitScale = e.AutoFitWindow ? Math.Max(0.9, Math.Min(fitW, fitH)) : Math.Min(BitchBoyEngine.MaxZoom, Math.Max(BitchBoyEngine.MinZoom, e.UiScale));
        var availableUnscaledWidth = Math.Max(baseChassisBaseW, winW / fitScale - 32);
        var extra = Math.Max(0, availableUnscaledWidth - baseChassisBaseW);
        var effLeftW = !e.HasLeftWing ? 0 : e.LeftWingWidth + (e.HasRightWing ? extra / 2 : extra);
        var effRightW = !e.HasRightWing ? 0 : e.RightWingWidth + (e.HasLeftWing ? extra / 2 : extra);
        effLeftW = Math.Floor(effLeftW);
        effRightW = Math.Floor(effRightW);
        var chassisWidth = (e.HasLeftWing ? effLeftW + 24 : 0) + e.CenterConsoleWidth + (e.HasRightWing ? effRightW + 24 : 0) + 44;
        var containerW = chassisWidth + 32;

        if (Math.Abs(effLeftW - _effLeftW) >= 1 || Math.Abs(effRightW - _effRightW) >= 1 || _faceplateHost.Content == null)
        {
            _effLeftW = effLeftW;
            _effRightW = effRightW;
            _faceplateHost.Content = BuildFaceplate(effLeftW, effRightW, chassisWidth);
        }
        _consoleContainer.Width = containerW;
        // Swift frames the console at consoleBaseHeight (= chassis + 44 + 24); a taller container overflowed the
        // auto-fit height by 4 pt and always showed both scroll bars when the fit was height-limited.
        _consoleContainer.Height = consoleBaseHeight;
        if (_topBarBox.Child is FrameworkElement topBar) topBar.MinWidth = Math.Max(0, winW - 32);
        _consoleScale.ScaleX = fitScale;
        _consoleScale.ScaleY = fitScale;
        if (Math.Abs(e.LastComputedFitScale - fitScale) >= 0.005) e.LastComputedFitScale = fitScale;
        MinWidth = Math.Max(380, baseWidth * 0.15);
        MinHeight = Math.Max(260, e.EffectiveConsoleHeight * 0.15);
    }

    // ----- Faceplate -----------------------------------------------------------------------------

    private FrameworkElement BuildFaceplate(double effLeftW, double effRightW, double chassisWidth)
    {
        var e = _e;
        var row = Ui.H(0);
        row.VerticalAlignment = VerticalAlignment.Top;
        if (e.HasLeftWing)
        {
            var wing = BuildWing(ModuleZone.LeftWing, e.LeftWingModules, effLeftW);
            var div = Reuse(ref _leftDivider, () => new WingResizeDivider(e, true));
            var w = Ui.H(10, wing, div);
            w.VerticalAlignment = VerticalAlignment.Top;
            row.Children.Add(new Border { Child = w, Width = effLeftW + 24, VerticalAlignment = VerticalAlignment.Top });
        }

        var center = Ui.V(12);
        center.VerticalAlignment = VerticalAlignment.Top;
        if (_centerDeck != null && _centerDeck.Parent is Panel oldParent) oldParent.Children.Remove(_centerDeck);
        _centerDeck ??= CenterConsole.Build(e, this);
        _centerDeck.Width = e.CenterConsoleWidth;
        _centerDeck.Height = e.CenterDeckHeight;
        center.Children.Add(_centerDeck);
        var rackMods = e.BottomRackModules.Where(m => !m.IsHardwareModule()).ToList();
        if (rackMods.Count > 0 || e.IsRearrangingModules) center.Children.Add(BuildBottomRack(rackMods));
        row.Children.Add(new Border { Child = center, Width = e.CenterConsoleWidth, Height = e.ChassisContentHeight, VerticalAlignment = VerticalAlignment.Top });

        if (e.HasRightWing)
        {
            var wing = BuildWing(ModuleZone.RightWing, e.RightWingModules, effRightW);
            var div = Reuse(ref _rightDivider, () => new WingResizeDivider(e, false));
            var w = Ui.H(10, div, wing);
            w.VerticalAlignment = VerticalAlignment.Top;
            row.Children.Add(new Border { Child = w, Width = effRightW + 24, VerticalAlignment = VerticalAlignment.Top });
        }

        var inner = new Border { Child = row, Padding = new Thickness(22, 24, 22, 20) };
        var plate = new Border
        {
            Child = inner,
            Width = chassisWidth,
            Height = e.ChassisContentHeight + 44,
            CornerRadius = new CornerRadius(14),
            Background = e.CurrentTheme.PcbBackground().Brush(),
            BorderBrush = Pal.White(1, 0.08).Brush(),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        return plate;
    }

    private static T Reuse<T>(ref T? field, Func<T> make) where T : FrameworkElement
    {
        if (field?.Parent is Panel p) p.Children.Remove(field);
        return field ??= make();
    }

    private FrameworkElement BuildWing(ModuleZone zone, List<StudioModuleID> modules, double width)
    {
        var e = _e;
        var col = Ui.VFill(10);
        foreach (var m in modules.Where(m => !m.IsHardwareModule()))
            col.Children.Add(ModuleChrome.Container(e, this, m, zone, width));
        if (e.IsRearrangingModules) col.Children.Add(ModuleChrome.DropTargetCard(e, zone));
        col.Margin = new Thickness(0, 2, 0, 2);
        var scroll = Ui.Scroll(col);
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        scroll.Width = width;
        scroll.Height = e.ChassisContentHeight;
        scroll.VerticalAlignment = VerticalAlignment.Top;
        scroll.Background = Brushes.Transparent;
        ModuleChrome.MakeZoneDropTarget(scroll, e, zone);
        return scroll;
    }

    private FrameworkElement BuildBottomRack(List<StudioModuleID> nonHw)
    {
        var e = _e;
        var accent = e.CurrentTheme.AccentPrimary();
        var header = Ui.H(5, Ui.Icon("rectangle.bottomthird.inset.filled", 13, accent),
            Ui.TB("Console Expansion Bay · Bottom Rack", 12, e.CurrentTheme.HeaderText()), Ui.Spacer());
        header.Margin = new Thickness(4, 0, 4, 0);
        var availableW = Math.Max(760, e.CenterConsoleWidth - 20);
        var effectiveSlots = nonHw.Count + (e.IsRearrangingModules && nonHw.Count < 2 ? 1 : 0);
        double CardW(StudioModuleID m) => effectiveSlots <= 1 ? availableW : (availableW - (effectiveSlots - 1) * 12) / effectiveSlots;
        var slots = Ui.H(12);
        slots.VerticalAlignment = VerticalAlignment.Top;
        foreach (var m in nonHw) slots.Children.Add(ModuleChrome.Container(e, this, m, ModuleZone.BottomRack, CardW(m)));
        if (e.IsRearrangingModules && nonHw.Count < 2)
        {
            var slotW = (availableW - 12) / 2;
            var t = ModuleChrome.DropTargetCard(e, ModuleZone.BottomRack);
            t.Width = nonHw.Count == 0 ? availableW : slotW;
            slots.Children.Add(t);
        }
        var slotsHost = new Border { Child = slots, Padding = new Thickness(2, 4, 2, 4), MaxWidth = availableW, HorizontalAlignment = HorizontalAlignment.Left };
        var box = Ui.Box(Ui.VFill(6, header, slotsHost), Pal.White(0, 0.35), 10, e.CurrentTheme.SectionOutline().WithOpacity(0.4), 1, Ui.Pad(8));
        box.ClipToBounds = true;
        ModuleChrome.MakeZoneDropTarget(box, e, ModuleZone.BottomRack);
        return box;
    }

    // ----- Toasts & banners ----------------------------------------------------------------------

    private FrameworkElement BuildNotices()
    {
        var e = _e;
        var host = Ui.Reactive(e, () =>
        {
            var accent = e.CurrentTheme.AccentPrimary();
            var g = new Grid { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center };
            if (e.ToastNotification is { } toast)
            {
                var t = Ui.Box(Ui.H(8, Ui.Icon(toast.Icon, 13, accent), Ui.TB(toast.Message, 13, Colors.White)),
                    Pal.White(0, 0.92), 18, accent.WithOpacity(0.8), 1.2, Ui.Pad(16, 8));
                t.Margin = new Thickness(0, 48, 0, 0);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                t.VerticalAlignment = VerticalAlignment.Top;
                Panel.SetZIndex(t, 999);
                g.Children.Add(t);
            }
            if (e.ShowConnectionBanner)
            {
                var badge = new Image { Source = AppImages.AppIcon, Width = 32, Height = 32 };
                RenderOptions.SetBitmapScalingMode(badge, BitmapScalingMode.NearestNeighbor);
                var b = Ui.Box(Ui.H(12, badge,
                        Ui.V(2, Ui.TB(e.ConnectionBannerTitle, 12, Pal.SystemGreen).Align(HorizontalAlignment.Left),
                            Ui.T(e.ConnectionBannerSubtitle, 12, FontWeights.Medium, Colors.White).Align(HorizontalAlignment.Left)),
                        Ui.Btn(Ui.Icon("xmark.circle.fill", 13, Pal.White(1, 0.75)), () => e.ShowConnectionBanner = false, "Dismiss connection banner")),
                    Pal.White(0.13, 0.96), 14, Pal.SystemGreen, 1.8, Ui.Pad(18, 10));
                b.Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 8, Direction = 270, Opacity = 0.35 };
                b.Margin = new Thickness(0, 54, 0, 0);
                b.VerticalAlignment = VerticalAlignment.Top;
                g.Children.Add(b);
            }
            if (e.ShowUpToDateNotice)
            {
                var b = Ui.Box(Ui.H(10, Ui.Icon("checkmark.seal.fill", 13, Pal.SystemGreen), Ui.T(e.UpdateCheckResultNotice, 12, FontWeights.Medium, Colors.White),
                        Ui.Btn(Ui.Icon("xmark.circle.fill", 13, Pal.White(1, 0.75)), () => e.ShowUpToDateNotice = false, "Dismiss update notice")),
                    Pal.White(0.13, 0.96), 12, Pal.SystemGreen.WithOpacity(0.8), 1.5, Ui.Pad(16, 9));
                b.Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 8, Direction = 270, Opacity = 0.35 };
                b.Margin = new Thickness(0, 54, 0, 0);
                b.VerticalAlignment = VerticalAlignment.Top;
                g.Children.Add(b);
            }
            return g;
        }, nameof(BitchBoyEngine.ToastNotification), nameof(BitchBoyEngine.ShowConnectionBanner), nameof(BitchBoyEngine.ConnectionBannerTitle),
            nameof(BitchBoyEngine.ConnectionBannerSubtitle), nameof(BitchBoyEngine.ShowUpToDateNotice), nameof(BitchBoyEngine.UpdateCheckResultNotice),
            nameof(BitchBoyEngine.CurrentTheme));
        host.VerticalAlignment = VerticalAlignment.Top;
        host.HorizontalAlignment = HorizontalAlignment.Center;
        return host;
    }

    private UIElement BuildRearrangeBanner()
    {
        if (!_e.IsRearrangingModules) return new Border { IsHitTestVisible = false };
        var lockBtn = Ui.Btn(Ui.Box(Ui.H(4, Ui.Icon("checkmark.circle.fill", 12, Colors.Black), Ui.TB("Lock Layout", 12, Colors.Black)),
            Pal.SystemYellow, 12, null, 1, Ui.Pad(11, 5)), _e.ToggleRearrangeModulesMode);
        var row = Ui.H(12,
            Ui.H(6, Ui.Icon("hand.draw.fill", 12, Pal.SystemYellow), Ui.TB("Rearrange & Resize Mode Active", 12, Colors.White)),
            Ui.T("• Drag cards or use [⇦ LW] [⇨ RW] [⇩ RACK] pills", 12, FontWeights.Medium, Pal.White(0.85)),
            lockBtn);
        var pill = Ui.Box(row, Pal.White(0.1, 0.96), 18, Pal.SystemYellow.WithOpacity(0.85), 1.2, Ui.Pad(16, 7));
        pill.Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 4, Direction = 270, Opacity = 0.65 };
        pill.HorizontalAlignment = HorizontalAlignment.Center;
        pill.VerticalAlignment = VerticalAlignment.Top;
        pill.Margin = new Thickness(0, ToolbarHeight + 14, 0, 0);
        return pill;
    }

    // ----- Overlays (spotlight, studios, updater, tutorial) --------------------------------------

    private void RefreshOverlays()
    {
        _overlayLayer.Children.Clear();
        var e = _e;
        var active = e.SpotlightModule != null || e.ShowCustomSoundStudio || e.ShowCustomThemeStudio || e.ShowUpdateModal;
        foreach (var t in _blurTargets) t.Effect = active ? new BlurEffect { Radius = 14 } : null;
        _consoleScaleHost.RenderTransformOrigin = new Point(0.5, 0.5);
        _consoleScaleHost.RenderTransform = active ? new ScaleTransform(0.97, 0.97) : Transform.Identity;

        if (e.SpotlightModule is { } spot) _overlayLayer.Children.Add(BuildSpotlight(spot));
        if (e.ShowCustomSoundStudio) _overlayLayer.Children.Add(SoundStudioOverlay.Build(e));
        if (e.ShowCustomThemeStudio) _overlayLayer.Children.Add(ThemeStudioOverlay.Build(e));
        if (e.ShowUpdateModal) _overlayLayer.Children.Add(UpdateOverlay.Build(e));
        if (_tutorial != null) _overlayLayer.Children.Add(_tutorial);
    }

    private FrameworkElement BuildSpotlight(StudioModuleID spot)
    {
        var e = _e;
        var accent = e.CurrentTheme.AccentPrimary();
        var backdrop = new Border { Background = Pal.White(0, 0.68).Brush() };
        backdrop.MouseLeftButtonDown += (_, _) => e.SpotlightModule = null;

        Button Preset(string t, double h) => Ui.Btn(Ui.Box(Ui.TB(t, 11, Pal.White(0.85)), Pal.White(1, 0.10), 4, null, 1, Ui.Pad(7, 4)),
            () => e.SetModuleHeight(spot, h, true));
        var strip = Ui.H(8,
            Ui.Icon(spot.Icon(), 15, accent),
            Ui.V(2,
                Ui.H(6, Ui.TB($"Center Spotlight · {spot.RawValue().DisplayTitle()}", 12, Colors.White), Ui.Dot(Pal.SystemGreen, 6), Ui.TB("Live", 11, Pal.SystemGreen)).Align(HorizontalAlignment.Left),
                Ui.T("Enlarged studio view • Edit settings or pop out to floating window", 12, null, Pal.White(0.72)).Align(HorizontalAlignment.Left)),
            Ui.Spacer(),
            Ui.H(3, Preset("Compact", 210), Preset("Standard", 340), Preset("Expanded", 480)),
            Ui.Btn(Ui.Box(Ui.H(4, Ui.Icon("macwindow.badge.plus", 12, accent), Ui.TB("Open in Own Window", 12, accent)), Pal.White(1, 0.14), 6, null, 1, Ui.Pad(10, 6)),
                () => e.PopOutModuleToWindow(spot)),
            Ui.Btn(Ui.Box(Ui.H(4, Ui.Icon("xmark.circle.fill", 12, Colors.White), Ui.TB("Return to Dock (Esc)", 12, Colors.White)), accent, 6, null, 1, Ui.Pad(10, 6)),
                () => e.SpotlightModule = null));
        var stripBox = new Border
        {
            Child = strip,
            Padding = new Thickness(14, 10, 14, 10),
            Background = Pal.White(0.09, 0.98).Brush(),
            BorderBrush = accent.WithOpacity(0.3).Brush(),
            BorderThickness = new Thickness(0, 0, 0, 1),
        };
        var ctx = new ModuleContext { Engine = e, Module = spot, Host = this, IsSpotlight = true };
        var content = ModuleViews.Build(ctx);
        content.Anchor(spot.AnchorID());
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(stripBox);
        var contentHost = new Border { Child = content, ClipToBounds = true };
        Grid.SetRow(contentHost, 1);
        grid.Children.Add(contentHost);
        var w = Math.Min(880, Math.Max(520, ActualWidth - 32));
        var h = Math.Min(720, Math.Max(420, _overlayLayer.ActualHeight > 0 ? _overlayLayer.ActualHeight - 32 : ActualHeight - 100));
        var panel = new Border
        {
            Child = grid,
            Width = w,
            Height = h,
            CornerRadius = new CornerRadius(14),
            Background = Pal.White(0.05, 0.98).Brush(),
            BorderBrush = accent.Brush(),
            BorderThickness = new Thickness(1.5),
            ClipToBounds = true,
            Effect = new DropShadowEffect { BlurRadius = 36, ShadowDepth = 14, Direction = 270, Opacity = 0.9 },
        };
        return Ui.ZStack(backdrop, panel);
    }

    public void ToggleTutorial()
    {
        if (_tutorial != null)
        {
            _tutorial = null;
        }
        else
        {
            _tutorial = new TutorialOverlay(_e, this, () =>
            {
                _tutorial = null;
                UiState.Shared.ShowTutorial = false;
                RefreshOverlays();
            });
        }
        UiState.Shared.ShowTutorial = _tutorial != null;
        RefreshOverlays();
    }

    public void OpenMappingEditor(int index) => MappingEditorSheet.Show(_e, index, this);

    public void ShowCreatorCard() => CreatorCardSheet.Show(_e.CurrentTheme.AccentPrimary(), this);

    // ----- Pop-out module windows ----------------------------------------------------------------

    private void OpenModuleWindow(StudioModuleID m)
    {
        if (_moduleWindows.TryGetValue(m, out var existing))
        {
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }
        var w = new ModuleWindow(_e, m, this);
        _moduleWindows[m] = w;
        w.Closed += (_, _) =>
        {
            _moduleWindows.Remove(m);
            if (!w.ClosedByEngine && _e.DetachedModules.Contains(m)) _e.DockModuleBackFromWindow(m, true);
        };
        w.Show();
    }

    private void CloseModuleWindow(StudioModuleID m)
    {
        if (_moduleWindows.TryGetValue(m, out var w)) w.CloseFromMain();
    }

    // ----- Control context menu (Swift controlContextMenu) ---------------------------------------

    public IEnumerable<MenuEntry> ControlContextMenu(int index)
    {
        var e = _e;
        if (index < 0 || index >= e.Controls.Count) yield break;
        var item = e.Controls[index];
        yield return MenuEntry.Item("Edit Mapping & Assignment…", () => OpenMappingEditor(index), "slider.horizontal.3");
        yield return MenuEntry.Separator();
        yield return MenuEntry.Item("Copy Configuration (Ctrl+C)", () => e.CopyControl(index), "doc.on.doc");
        yield return MenuEntry.Item("Paste Configuration (Ctrl+V)", () => e.PasteControl(index), "doc.badge.arrow.up", enabled: e.HasCopiedConfig);
        yield return MenuEntry.Item("Duplicate to Adjacent Key", () => e.DuplicateControl(index), "plus.square.on.square.fill");
        if (item.HasLED)
        {
            yield return MenuEntry.Separator();
            yield return MenuEntry.Item("Copy LED Color", () => e.CopyColor(index), "paintpalette");
            yield return MenuEntry.Item("Paste LED Color (Ctrl+Alt+V)", () => e.PasteColor(index), "paintbrush.pointed.fill", enabled: e.HasCopiedColor);
            (string, byte)[] swatches =
            {
                ("OFF", 0), ("WHITE", 3), ("TURQUOISE", 33), ("BLUE", 41), ("ORANGE", 61), ("PURPLE", 67), ("RED", 72), ("YELLOW", 74),
                ("CYAN", 78), ("BROWN", 83), ("GREEN", 87), ("PINK", 57), ("AMBER", 96),
            };
            yield return MenuEntry.Sub("Set Authentic Hardware Color", swatches.Select(sw => MenuEntry.Item(sw.Item1, () =>
            {
                e.RecordUndoSnapshot($"Set Color {sw.Item1}");
                var c = e.Controls[index];
                c.ActiveVelocity = sw.Item2;
                c.IdleVelocity = sw.Item2;
                c.CurrentLED = sw.Item2;
                e.NotifyControl(index);
                e.SendNoteOn(c.Number, sw.Item2);
                e.SaveCurrentSlot();
                e.Play(SoundEffect.KnobTick);
            }, null, item.ActiveVelocity == sw.Item2)));
        }
        yield return MenuEntry.Separator();
        yield return MenuEntry.Item("Reset to Factory Default", () => e.ResetControl(index), "arrow.counterclockwise");
        yield return MenuEntry.Separator();
        var isSel = e.SelectedIndices.Contains(index);
        yield return MenuEntry.Item(isSel ? "Deselect Control" : "Select Control (Multi-Select)", () =>
        {
            var s = new HashSet<int>(e.SelectedIndices);
            if (isSel) s.Remove(index);
            else
            {
                s.Add(index);
                e.SelectedIndex = index;
            }
            e.SelectedIndices = s;
        }, isSel ? "checkmark.circle.fill" : "circle");
        if (e.SelectedIndices.Count > 1)
        {
            yield return MenuEntry.Item($"Paste Config to All {e.SelectedIndices.Count} Selected", e.PasteControlToSelected, "square.on.square", enabled: e.HasCopiedConfig);
            if (item.HasLED)
                yield return MenuEntry.Item($"Paste Color to All {e.SelectedIndices.Count} Selected", e.PasteColorToSelected, "paintbrush.fill", enabled: e.HasCopiedColor);
        }
        yield return MenuEntry.Item($"Select All {item.Kind.RawValue()}s", () => e.SelectAllOfKind(item.Kind), "square.grid.2x2.fill");
        yield return MenuEntry.Separator();
        yield return MenuEntry.Item("Trigger / Test Control", () => e.SimulateKeyPress(index), "bolt.fill");
    }
}

/// <summary>
/// Shared images. They are embedded resources read straight from the exe, not pack:// URIs, so they
/// load the same way in a single-file publish. A failed load returns a 1x1 transparent bitmap:
/// a half-initialised BitmapImage throws "No information was found about this pixel format" at
/// render time, which took down the whole window.
/// </summary>
public static class AppImages
{
    private static BitmapSource? _appIcon;
    private static BitmapSource? _squirrel;
    private static BitmapSource? _windowIcon;
    private static bool _windowIconTried;

    public static BitmapSource AppIcon => _appIcon ??= Load("appicon.png") ?? Blank();
    public static BitmapSource Squirrel => _squirrel ??= Load("squirrel.png") ?? Blank();

    /// <summary>The .ico for window title bars, or null if it can't be read.</summary>
    public static BitmapSource? WindowIcon
    {
        get
        {
            if (!_windowIconTried) { _windowIconTried = true; _windowIcon = Load("app.ico", largestFrame: true); }
            return _windowIcon;
        }
    }

    /// <summary>Decodes an embedded asset (Assets/name) to a frozen Pbgra32 bitmap, or null.</summary>
    public static BitmapSource? Load(string name, bool largestFrame = false)
    {
        try
        {
            using var stream = typeof(AppImages).Assembly.GetManifestResourceStream("Assets." + name);
            if (stream == null) { Report(name, new FileNotFoundException("embedded resource missing", name)); return null; }
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            BitmapSource frame = decoder.Frames[0];
            if (largestFrame)
                foreach (var f in decoder.Frames)
                    if (f.PixelWidth > frame.PixelWidth) frame = f;
            BitmapSource result = frame.Format == PixelFormats.Pbgra32
                ? frame
                : new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0);
            // Copy the pixels so nothing is decoded lazily at render time.
            var copy = new WriteableBitmap(result);
            copy.Freeze();
            return copy;
        }
        catch (Exception ex)
        {
            Report(name, ex);
            return null;
        }
    }

    private static void Report(string name, Exception ex)
    {
        if (App.SelfTest.Active) App.SelfTest.Fail($"load image {name}", ex);
        try
        {
            var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BitchManager");
            Directory.CreateDirectory(dir);
            File.AppendAllText(System.IO.Path.Combine(dir, "crash.log"), $"[{DateTime.Now:O}] could not load image {name}: {ex}\n\n");
        }
        catch { }
    }

    private static BitmapSource Blank()
    {
        var b = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Pbgra32, null, new byte[4], 4);
        b.Freeze();
        return b;
    }
}

/// <summary>Swift WingHorizontalResizeDivider: drag to resize a wing, double-click to reset.</summary>
public sealed class WingResizeDivider : FrameworkElement
{
    private readonly BitchBoyEngine _e;
    private readonly bool _isLeft;
    private bool _hover;
    private double _startX, _startW;
    private bool _drag;

    public WingResizeDivider(BitchBoyEngine e, bool isLeft)
    {
        _e = e;
        _isLeft = isLeft;
        Width = 14;
        Cursor = Cursors.SizeWE;
        VerticalAlignment = VerticalAlignment.Stretch;
        ToolTip = "Grab and drag horizontally to resize wing smoothly. Double-click to reset width.";
        MouseEnter += (_, _) => { _hover = true; InvalidateVisual(); };
        MouseLeave += (_, _) => { _hover = false; InvalidateVisual(); };
    }

    protected override Size MeasureOverride(Size availableSize) => new(14, double.IsInfinity(availableSize.Height) ? 200 : availableSize.Height);

    private string Key => _isLeft ? "BitchBoy_LeftWingWidth_v2" : "BitchBoy_RightWingWidth_v2";

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs ev)
    {
        if (ev.ClickCount == 2)
        {
            if (_isLeft) _e.LeftWingWidth = 380;
            else _e.RightWingWidth = 380;
            Prefs.Set(Key, 380.0);
            return;
        }
        _drag = true;
        _startX = ev.GetPosition(null).X;
        _startW = _isLeft ? _e.LeftWingWidth : _e.RightWingWidth;
        CaptureMouse();
        ev.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs ev)
    {
        if (!_drag) return;
        var scale = _e.LastComputedFitScale > 0 ? _e.LastComputedFitScale : 1;
        var dx = (ev.GetPosition(null).X - _startX) / scale;
        var target = Math.Clamp(_startW + (_isLeft ? dx : -dx), 350, 1200);
        if (_isLeft) _e.LeftWingWidth = target;
        else _e.RightWingWidth = target;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs ev) => EndDrag();

    protected override void OnLostMouseCapture(MouseEventArgs ev) => EndDrag();

    private void EndDrag()
    {
        if (!_drag) return;
        _drag = false;
        ReleaseMouseCapture();
        Prefs.Set(Key, _isLeft ? _e.LeftWingWidth : _e.RightWingWidth);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var h = ActualHeight;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 14, h));
        var c = _hover ? Pal.SystemAccent.WithOpacity(0.9) : Pal.White(1, 0.12);
        var lw = _hover ? 2 : 1;
        dc.DrawRectangle(c.Brush(), null, new Rect(7 - lw / 2.0, 0, lw, h));
        var dotC = _hover ? Pal.SystemAccent : Pal.White(1, 0.35);
        var capC = _hover ? Pal.SystemAccent : Pal.White(1, 0.25);
        var cy = h / 2;
        dc.DrawEllipse(dotC.Brush(), null, new Point(7, cy - 13 - 3 - 1.5), 1.5, 1.5);
        dc.DrawRoundedRectangle(capC.Brush(), null, new Rect(5.5, cy - 13, 3, 26), 1.5, 1.5);
        dc.DrawEllipse(dotC.Brush(), null, new Point(7, cy + 13 + 3 + 1.5), 1.5, 1.5);
    }
}
