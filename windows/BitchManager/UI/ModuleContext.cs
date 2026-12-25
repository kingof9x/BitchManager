using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BitchManager.Engine;
using BitchManager.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.UI;

/// <summary>What the console window offers to the module views (Swift ContentView members they call).</summary>
public interface IConsoleHost
{
    /// <summary>Open the right-click "Edit Mapping & Assignment" sheet for a control.</summary>
    void OpenMappingEditor(int index);
    /// <summary>The right-click menu every hardware control gets (Swift controlContextMenu).</summary>
    IEnumerable<MenuEntry> ControlContextMenu(int index);
    void ShowCreatorCard();
    void ToggleTutorial();
}

/// <summary>
/// View state that SwiftUI kept in ContentView @State and that must survive view rebuilds.
/// Module files may add their own static state instead of adding fields here.
/// </summary>
public sealed partial class UiState : ObservableObject
{
    public static UiState Shared { get; } = new();

    [ObservableProperty] private int _activeMemoryBank;          // 0 = Bank 1 (A-D), 1 = Bank 2 (E-H)
    [ObservableProperty] private bool _showSlotCustomizer;
    [ObservableProperty] private int _inspectorTab;               // 0 = LEDs, 1 = QWERTY
    [ObservableProperty] private bool _isEditingNameBox;
    [ObservableProperty] private bool _isEditingSlotName;
    [ObservableProperty] private bool _isEditingShowName;
    [ObservableProperty] private bool _isEditingSynthName;
    [ObservableProperty] private string _terminalQuickCommand = "";
    [ObservableProperty] private bool _showTutorial;
}

/// <summary>Everything a module view needs: the engine, where it is shown, and the shared chrome.</summary>
public sealed class ModuleContext
{
    public required BitchBoyEngine Engine { get; init; }
    public required StudioModuleID Module { get; init; }
    /// <summary>Shown enlarged in the centre spotlight overlay.</summary>
    public bool IsSpotlight { get; init; }
    /// <summary>Shown in its own pop-out window (Swift standaloneModule != nil).</summary>
    public bool IsStandalone { get; init; }
    public required IConsoleHost Host { get; init; }

    public UiState State => UiState.Shared;

    private bool Big => IsSpotlight || Engine.SpotlightModule == Module || IsStandalone;

    /// <summary>Swift currentScale(for:isSpotlight:) — multiply font sizes and paddings by this.</summary>
    public double Scale => Engine.ModuleTextScale(Module, Big);

    /// <summary>Swift isExpanded(module:isSpotlight:).</summary>
    public bool IsExpanded => Engine.IsModuleExpanded(Module, Big);

    public Color Accent => Engine.CurrentTheme.AccentPrimary();
    public Color HeaderText => Engine.CurrentTheme.HeaderText();
    public Color SectionOutline => Engine.CurrentTheme.SectionOutline();

    /// <summary>The module header controls strip (drag handle, size cycle, placement menu, spotlight, pop-out).</summary>
    public FrameworkElement HeaderControls() => ModuleChrome.HeaderControls(this);

    /// <summary>
    /// The uniform module header row used by every studio module: icon + title + status dot (click = spotlight)
    /// and the header controls on the right. Returns null when the module is in the spotlight or its own window,
    /// matching the Swift `if !isSpotlight` / `standaloneModule == nil` checks — callers that only hide it in the
    /// spotlight can pass hideInStandalone: false.
    /// </summary>
    public FrameworkElement? StandardHeader(string icon, string title, Color? dot = null, bool hideInStandalone = false, double vPad = 2)
    {
        if (IsSpotlight || (hideInStandalone && IsStandalone)) return null;
        var titleRow = Ui.H(4,
            Ui.Icon(icon, 13, Accent),
            Ui.TB(title, 13, HeaderText),
            dot is { } d ? Ui.Dot(d, 5) : null);
        titleRow.Background = Brushes.Transparent;
        titleRow.Cursor = Cursors.Hand;
        titleRow.MouseLeftButtonUp += (_, _) => Engine.ToggleSpotlightModule(Module);
        var row = Ui.H(4, titleRow, Ui.Spacer(2), HeaderControls());
        return Ui.Box(row, Pal.White(1, 0.04), 5, null, 1, Ui.Pad(4, vPad)).Stretch();
    }

    /// <summary>The standard module card: padding 10, black 42% background and themed outline (clear in the spotlight).</summary>
    public Border Card(UIElement content, double padding = 10, double radius = 12)
    {
        var b = Ui.Box(content, IsSpotlight ? Colors.Transparent : Pal.White(0, 0.42), radius,
            IsSpotlight ? null : SectionOutline.WithOpacity(0.75), 1.2, Ui.Pad(padding));
        b.ClipToBounds = true;
        return b;
    }

    /// <summary>Swift wingTabButton: full-width tab, accent when active.</summary>
    public Button TabButton(string title, bool active, Action action)
    {
        var s = Scale;
        var box = Ui.Box(Ui.TB(title, 13 * s, active ? Colors.White : Pal.White(0.88)).Align(HorizontalAlignment.Center),
            active ? Accent : Pal.White(1, 0.08), 5, null, 1, Ui.Pad(4, 6.5 * s));
        var b = Ui.Btn(box, action);
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        return b.Flex();
    }

    /// <summary>Swift filterTogglePill.</summary>
    public Button FilterTogglePill(string label, bool isOn, Action<bool> set)
    {
        var s = Scale;
        var fg = isOn ? Accent : Pal.White(0.78);
        var row = Ui.H(3 * s, Ui.Icon(isOn ? "checkmark.circle.fill" : "circle", 12 * s, fg), Ui.TB(label, 12 * s, fg));
        row.HorizontalAlignment = HorizontalAlignment.Center;
        var b = Ui.Btn(Ui.Box(row, isOn ? Accent.WithOpacity(0.24) : Pal.White(1, 0.08), 4, null, 1, Ui.Pad(4, 4 * s)), () => set(!isOn));
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        return b.Flex();
    }

    /// <summary>Swift macroTriggerPad.</summary>
    public Button MacroTriggerPad(string title, string icon, Action action)
    {
        var s = Scale;
        var t = Ui.Wrap(title, 13 * s, Colors.White, FontWeights.SemiBold);
        t.TextAlignment = TextAlignment.Center;
        t.MaxHeight = 13 * s * 2.8;
        var col = Ui.V(4 * s, Ui.Icon(icon, 13 * s, Accent), t);
        var b = Ui.Btn(Ui.Box(col, Pal.White(0, 0.45), 7, Accent.WithOpacity(0.35), 1, Ui.Pad(4, 10 * s)), action);
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        return b;
    }

    /// <summary>Swift miniToolBtn.</summary>
    public static Button MiniToolBtn(string title, Action action)
    {
        var b = Ui.Btn(Ui.Box(Ui.TB(title, 13, Colors.White).Align(HorizontalAlignment.Center), Pal.White(1, 0.12), 4, null, 1, Ui.Pad(4, 4)), action);
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        return b;
    }

    /// <summary>Region rebuilt when the listed engine properties change (see <see cref="Ui.Reactive"/>).</summary>
    public ReactiveHost Reactive(Func<UIElement> build, params string[] engineProperties) => Ui.Reactive(Engine, build, engineProperties);
}

/// <summary>Registry of named elements the interactive tutorial can highlight (Swift .tutorialAnchor).</summary>
public static class TutorialAnchors
{
    private static readonly Dictionary<string, WeakReference<FrameworkElement>> Map = new();

    public static T Anchor<T>(this T e, string id) where T : FrameworkElement
    {
        Map[id] = new WeakReference<FrameworkElement>(e);
        return e;
    }

    public static FrameworkElement? Find(string id) =>
        Map.TryGetValue(id, out var w) && w.TryGetTarget(out var e) && e.IsLoaded && e.IsVisible ? e : null;

    public static string AnchorID(this StudioModuleID m) => "module." + m.RawValue();
}
