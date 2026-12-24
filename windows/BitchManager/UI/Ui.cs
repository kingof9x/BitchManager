using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>One entry in a drop-down menu (Swift Menu { Button / Section / Divider }).</summary>
public sealed class MenuEntry
{
    public string Title = "";
    public string? Icon;
    public Action? Action;
    public bool IsChecked;
    public bool IsEnabled = true;
    public bool IsSeparator;
    public bool IsHeader;
    public List<MenuEntry>? Children;

    public static MenuEntry Item(string title, Action action, string? icon = null, bool isChecked = false, bool enabled = true) =>
        new() { Title = title, Action = action, Icon = icon, IsChecked = isChecked, IsEnabled = enabled };
    public static MenuEntry Separator() => new() { IsSeparator = true };
    public static MenuEntry Header(string title) => new() { Title = title, IsHeader = true };
    public static MenuEntry Sub(string title, IEnumerable<MenuEntry> children, string? icon = null) => new() { Title = title, Icon = icon, Children = children.ToList() };
    public static MenuEntry Label(string title) => new() { Title = title, IsEnabled = false };
}

/// <summary>
/// Small code-only view toolkit that mirrors the SwiftUI building blocks used by the Mac app
/// (Text, Image(systemName:), HStack/VStack/Spacer, RoundedRectangle backgrounds, plain buttons, Menus, Toggles).
/// </summary>
public static class Ui
{
    public static readonly FontFamily Sans = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas");
    public static Color Accent => Pal.SystemAccent;

    // ----- Text & icons ------------------------------------------------------------------------

    public static TextBlock T(string text, double size = 12, FontWeight? weight = null, Color? color = null, bool mono = false)
    {
        var t = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontFamily = mono ? Mono : Sans,
            FontWeight = weight ?? FontWeights.Normal,
            Foreground = (color ?? Pal.White(0.92)).Brush(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (!mono) System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular);
        return t;
    }

    /// <summary>Semibold text.</summary>
    public static TextBlock TB(string text, double size = 12, Color? color = null, bool mono = false) => T(text, size, FontWeights.SemiBold, color, mono);

    /// <summary>Text that wraps over several lines.</summary>
    public static TextBlock Wrap(string text, double size = 12, Color? color = null, FontWeight? weight = null, bool mono = false)
    {
        var t = T(text, size, weight, color, mono);
        t.TextWrapping = TextWrapping.Wrap;
        t.TextTrimming = TextTrimming.None;
        return t;
    }

    public static TextBlock Icon(string sfName, double size = 12, Color? color = null) => new()
    {
        Text = Icons.Glyph(sfName),
        FontFamily = Icons.Font,
        FontSize = size,
        Foreground = (color ?? Pal.White(0.92)).Brush(),
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
    };

    /// <summary>Icon followed by text (SwiftUI Label).</summary>
    public static FlexStack IconText(string icon, string text, double size = 12, Color? color = null, FontWeight? weight = null, double spacing = 4) =>
        H(spacing, Icon(icon, size, color), T(text, size, weight ?? FontWeights.SemiBold, color));

    // ----- Stacks ------------------------------------------------------------------------------

    public static FlexStack H(double spacing, params UIElement?[] children) => Stack(Orientation.Horizontal, spacing, children);
    public static FlexStack V(double spacing, params UIElement?[] children) => Stack(Orientation.Vertical, spacing, children);

    public static FlexStack Stack(Orientation o, double spacing, IEnumerable<UIElement?> children)
    {
        var s = new FlexStack { Orientation = o, Spacing = spacing };
        foreach (var c in children)
            if (c != null) s.Children.Add(c);
        return s;
    }

    /// <summary>VStack whose children stretch across the full width (alignment: .leading + maxWidth: .infinity).</summary>
    public static FlexStack VFill(double spacing, params UIElement?[] children)
    {
        var s = V(spacing, children);
        foreach (FrameworkElement c in s.Children.OfType<FrameworkElement>())
            if (c.HorizontalAlignment == HorizontalAlignment.Center) c.HorizontalAlignment = HorizontalAlignment.Stretch;
        return s;
    }

    public static Border Spacer(double min = 0)
    {
        var b = new Border { MinWidth = min, MinHeight = 0, Background = Brushes.Transparent, IsHitTestVisible = false };
        FlexStack.SetFlex(b, 1);
        return b;
    }

    public static T Flex<T>(this T e, double f = 1) where T : UIElement
    {
        FlexStack.SetFlex(e, f);
        return e;
    }

    public static Grid ZStack(params UIElement?[] children)
    {
        var g = new Grid();
        foreach (var c in children)
            if (c != null) g.Children.Add(c);
        return g;
    }

    public static Grid Columns(double spacing, params UIElement[] children)
    {
        var g = new Grid();
        for (var i = 0; i < children.Length; i++)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var c = children[i];
            if (c is FrameworkElement fe && i > 0) fe.Margin = new Thickness(spacing, fe.Margin.Top, fe.Margin.Right, fe.Margin.Bottom);
            Grid.SetColumn(c, i);
            g.Children.Add(c);
        }
        return g;
    }

    /// <summary>A fixed-column grid like LazyVGrid(columns: n flexible items).</summary>
    public static Grid GridOf(int columns, double hSpacing, double vSpacing, IEnumerable<UIElement> items)
    {
        var g = new Grid();
        for (var c = 0; c < columns; c++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var i = 0;
        foreach (var item in items)
        {
            var r = i / columns;
            var c = i % columns;
            while (g.RowDefinitions.Count <= r) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (item is FrameworkElement fe)
                fe.Margin = new Thickness(c > 0 ? hSpacing / 2 : 0, r > 0 ? vSpacing : 0, c < columns - 1 ? hSpacing / 2 : 0, 0);
            Grid.SetRow(item, r);
            Grid.SetColumn(item, c);
            g.Children.Add(item);
            i++;
        }
        return g;
    }

    // ----- Boxes -------------------------------------------------------------------------------

    public static Border Box(UIElement? child, Color? fill = null, double radius = 0, Color? stroke = null, double strokeWidth = 1,
        Thickness? padding = null, double? width = null, double? height = null)
    {
        var b = new Border
        {
            Child = child,
            Background = fill?.Brush() ?? Brushes.Transparent,
            CornerRadius = new CornerRadius(radius),
            BorderBrush = stroke?.Brush(),
            BorderThickness = stroke != null ? new Thickness(strokeWidth) : new Thickness(0),
            Padding = padding ?? new Thickness(0),
        };
        if (width is { } w) b.Width = w;
        if (height is { } h) b.Height = h;
        return b;
    }

    public static Thickness Pad(double all) => new(all);
    public static Thickness Pad(double h, double v) => new(h, v, h, v);
    public static Thickness Pad(double l, double t, double r, double b) => new(l, t, r, b);

    public static Ellipse Dot(Color c, double size = 7) => new() { Width = size, Height = size, Fill = c.Brush(), VerticalAlignment = VerticalAlignment.Center };

    public static Border HLine(Color? c = null, double thickness = 1) => new() { Height = thickness, Background = (c ?? Pal.White(1, 0.07)).Brush(), HorizontalAlignment = HorizontalAlignment.Stretch };
    public static Border VLine(Color? c = null, double thickness = 1) => new() { Width = thickness, Background = (c ?? Pal.White(1, 0.07)).Brush(), VerticalAlignment = VerticalAlignment.Stretch };

    public static T Tip<T>(this T e, string tip) where T : FrameworkElement
    {
        e.ToolTip = tip;
        ToolTipService.SetInitialShowDelay(e, 500);
        return e;
    }

    public static T Margin<T>(this T e, Thickness t) where T : FrameworkElement
    {
        e.Margin = t;
        return e;
    }

    public static T Align<T>(this T e, HorizontalAlignment h, VerticalAlignment v = VerticalAlignment.Center) where T : FrameworkElement
    {
        e.HorizontalAlignment = h;
        e.VerticalAlignment = v;
        return e;
    }

    public static T Stretch<T>(this T e) where T : FrameworkElement
    {
        e.HorizontalAlignment = HorizontalAlignment.Stretch;
        return e;
    }

    public static T Size<T>(this T e, double? w, double? h = null) where T : FrameworkElement
    {
        if (w is { } ww) e.Width = ww;
        if (h is { } hh) e.Height = hh;
        return e;
    }

    // ----- Buttons -----------------------------------------------------------------------------

    /// <summary>Plain (unstyled) button with a quiet hover highlight, like .buttonStyle(.plain).hoverGrow().</summary>
    public static Button Btn(UIElement content, Action? onClick, string? tip = null, bool enabled = true)
    {
        var b = new Button
        {
            Content = content,
            Style = PlainButtonStyle,
            IsEnabled = enabled,
            Cursor = Cursors.Hand,
            Focusable = false,
        };
        if (onClick != null) b.Click += (_, _) => onClick();
        if (tip != null) b.Tip(tip);
        return b;
    }

    /// <summary>The standard 30-pt toolbar / action pill: rounded rect, fill, hairline stroke, icon + text.</summary>
    public static Button Pill(string? icon, string? text, Action onClick, Color? fill = null, Color? fg = null, double height = 30,
        double hPad = 10, double radius = 7, double fontSize = 12, string? tip = null, bool enabled = true, bool stroke = true)
    {
        var fgc = fg ?? Pal.White(0.92);
        var row = H(4);
        if (icon != null) row.Children.Add(Icon(icon, fontSize, fgc));
        if (text != null) row.Children.Add(TB(text, fontSize, fgc));
        var box = Box(row, fill ?? Pal.White(1, 0.10), radius, stroke ? Pal.White(1, 0.08) : null, 1, Pad(hPad, 0));
        box.Height = height;
        return Btn(box, onClick, tip, enabled);
    }

    /// <summary>Small filled action button used throughout the studios.</summary>
    public static Button SmallBtn(string text, Action onClick, Color? fill = null, Color? fg = null, string? icon = null, double fontSize = 12,
        double hPad = 8, double vPad = 4, double radius = 5, string? tip = null, bool enabled = true)
    {
        var fgc = fg ?? Color.FromRgb(255, 255, 255);
        var row = H(4);
        if (icon != null) row.Children.Add(Icon(icon, fontSize, fgc));
        if (text.Length > 0) row.Children.Add(TB(text, fontSize, fgc));
        return Btn(Box(row, fill ?? Pal.White(1, 0.12), radius, null, 1, Pad(hPad, vPad)), onClick, tip, enabled);
    }

    private static Style? _plainButtonStyle;

    public static Style PlainButtonStyle => _plainButtonStyle ??= BuildPlainButtonStyle();

    private static Style BuildPlainButtonStyle()
    {
        var template = new ControlTemplate(typeof(Button));
        var grid = new FrameworkElementFactory(typeof(Grid));
        grid.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        cp.SetValue(ContentPresenter.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        grid.AppendChild(cp);
        var hover = new FrameworkElementFactory(typeof(Border), "Hover");
        hover.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(14, 255, 255, 255)));
        hover.SetValue(UIElement.IsHitTestVisibleProperty, false);
        hover.SetValue(UIElement.VisibilityProperty, Visibility.Hidden);
        hover.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        grid.AppendChild(hover);
        template.VisualTree = grid;
        var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        over.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "Hover"));
        template.Triggers.Add(over);
        var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.8));
        template.Triggers.Add(pressed);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
        template.Triggers.Add(disabled);
        var s = new Style(typeof(Button));
        s.Setters.Add(new Setter(Control.TemplateProperty, template));
        s.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        s.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Stretch));
        s.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        s.Seal();
        return s;
    }

    // ----- Menus -------------------------------------------------------------------------------

    /// <summary>A button that opens a drop-down menu (SwiftUI Menu). Items are built when the menu opens, so they are always current.</summary>
    public static Button MenuButton(UIElement label, Func<IEnumerable<MenuEntry>> items, string? tip = null)
    {
        var b = Btn(label, null, tip);
        b.Click += (_, _) =>
        {
            var cm = BuildContextMenu(items());
            cm.PlacementTarget = b;
            cm.Placement = PlacementMode.Bottom;
            cm.IsOpen = true;
        };
        return b;
    }

    /// <summary>Attach a right-click context menu that is rebuilt on every open.</summary>
    public static T WithContextMenu<T>(this T e, Func<IEnumerable<MenuEntry>> items) where T : FrameworkElement
    {
        e.ContextMenu = new ContextMenu();
        e.ContextMenuOpening += (_, args) =>
        {
            var cm = BuildContextMenu(items());
            if (cm.Items.Count == 0)
            {
                args.Handled = true;
                return;
            }
            e.ContextMenu = cm;
        };
        return e;
    }

    public static ContextMenu BuildContextMenu(IEnumerable<MenuEntry> entries)
    {
        var cm = new ContextMenu();
        foreach (var it in BuildMenuItems(entries)) cm.Items.Add(it);
        return cm;
    }

    private static IEnumerable<object> BuildMenuItems(IEnumerable<MenuEntry> entries)
    {
        foreach (var e in entries)
        {
            if (e.IsSeparator)
            {
                yield return new Separator();
                continue;
            }
            if (e.IsHeader)
            {
                yield return new MenuItem
                {
                    Header = new TextBlock { Text = e.Title, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Pal.White(0.55).Brush() },
                    IsEnabled = false,
                };
                continue;
            }
            var mi = new MenuItem { Header = e.Title, IsEnabled = e.IsEnabled, IsChecked = e.IsChecked };
            if (e.Icon != null) mi.Icon = Icon(e.Icon, 12);
            if (e.Children != null)
                foreach (var c in BuildMenuItems(e.Children)) mi.Items.Add(c);
            else if (e.Action is { } act) mi.Click += (_, _) => act();
            yield return mi;
        }
    }

    // ----- Inputs ------------------------------------------------------------------------------

    /// <summary>A text field. <paramref name="commitOnEnterOnly"/> sends the value only on Enter / focus loss.</summary>
    public static TextBox TextField(string value, Action<string> onChange, string placeholder = "", double fontSize = 12, bool mono = false,
        bool commitOnEnterOnly = false, Action? onSubmit = null)
    {
        var tb = new TextBox
        {
            Text = value,
            FontSize = fontSize,
            FontFamily = mono ? Mono : Sans,
            Style = TextFieldStyle,
            Tag = placeholder,
        };
        if (commitOnEnterOnly)
        {
            tb.LostKeyboardFocus += (_, _) => onChange(tb.Text);
        }
        else
        {
            tb.TextChanged += (_, _) => onChange(tb.Text);
        }
        tb.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                if (commitOnEnterOnly) onChange(tb.Text);
                onSubmit?.Invoke();
                Keyboard.ClearFocus();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                Keyboard.ClearFocus();
                e.Handled = true;
            }
        };
        return tb;
    }

    /// <summary>A multi-line text editor (SwiftUI TextEditor).</summary>
    public static TextBox TextEditor(string value, Action<string> onChange, double fontSize = 12, bool mono = true)
    {
        var tb = TextField(value, onChange, "", fontSize, mono);
        tb.AcceptsReturn = true;
        tb.TextWrapping = TextWrapping.Wrap;
        tb.VerticalContentAlignment = VerticalAlignment.Top;
        tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        return tb;
    }

    /// <summary>Numeric field that commits on Enter / focus loss.</summary>
    public static TextBox NumberField(int value, Action<int> onChange, int min = int.MinValue, int max = int.MaxValue, double fontSize = 12, double width = 60)
    {
        var tb = TextField(value.ToString(), s =>
        {
            if (int.TryParse(s.Trim(), out var v)) onChange(Math.Clamp(v, min, max));
        }, "", fontSize, true, commitOnEnterOnly: true);
        tb.Width = width;
        return tb;
    }

    private static Style? _textFieldStyle;
    public static Style TextFieldStyle => _textFieldStyle ??= BuildTextFieldStyle();

    private static Style BuildTextFieldStyle()
    {
        var s = new Style(typeof(TextBox));
        s.Setters.Add(new Setter(Control.BackgroundProperty, Pal.White(1, 0.06).Brush()));
        s.Setters.Add(new Setter(Control.ForegroundProperty, Pal.White(0.94).Brush()));
        s.Setters.Add(new Setter(Control.BorderBrushProperty, Pal.White(1, 0.12).Brush()));
        s.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        s.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(5, 3, 5, 3)));
        s.Setters.Add(new Setter(TextBoxBase.CaretBrushProperty, Brushes.White));
        s.Setters.Add(new Setter(TextBoxBase.SelectionBrushProperty, Pal.SystemAccent.Brush()));
        s.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        var template = new ControlTemplate(typeof(TextBox));
        var border = new FrameworkElementFactory(typeof(Border), "Bd");
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        var grid = new FrameworkElementFactory(typeof(Grid));
        var ph = new FrameworkElementFactory(typeof(TextBlock), "Placeholder");
        ph.SetValue(TextBlock.TextProperty, new TemplateBindingExtension(FrameworkElement.TagProperty));
        ph.SetValue(TextBlock.ForegroundProperty, Pal.White(1, 0.35).Brush());
        ph.SetValue(FrameworkElement.MarginProperty, new Thickness(7, 3, 5, 3));
        ph.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        ph.SetValue(UIElement.IsHitTestVisibleProperty, false);
        ph.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        grid.AppendChild(ph);
        var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        host.SetValue(Control.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        host.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        grid.AppendChild(host);
        border.AppendChild(grid);
        template.VisualTree = border;
        var empty = new Trigger { Property = TextBox.TextProperty, Value = "" };
        empty.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "Placeholder"));
        template.Triggers.Add(empty);
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, Pal.SystemAccent.WithOpacity(0.8).Brush(), "Bd"));
        template.Triggers.Add(focus);
        s.Setters.Add(new Setter(Control.TemplateProperty, template));
        s.Seal();
        return s;
    }

    /// <summary>macOS-style switch.</summary>
    public static ToggleSwitch Toggle(bool isOn, Action<bool> onChange, Color? onColor = null) => new(isOn, onChange, onColor ?? Pal.SystemAccent);

    /// <summary>A checkbox-style toggle row: switch + label.</summary>
    public static FlexStack ToggleRow(string label, bool isOn, Action<bool> onChange, double fontSize = 12, Color? onColor = null) =>
        H(8, T(label, fontSize, FontWeights.Medium, Pal.White(0.88)), Spacer(), Toggle(isOn, onChange, onColor));

    public static MiniSlider Slider(double value, double min, double max, Action<double> onChange, Color? tint = null, double step = 0) =>
        new(value, min, max, onChange, tint ?? Pal.SystemAccent, step);

    /// <summary>Segmented picker: one pill per option.</summary>
    public static Border Segmented<TV>(IEnumerable<(TV value, string label)> options, TV selected, Action<TV> onSelect, Color? accent = null, double fontSize = 12, double height = 24)
    {
        var row = new Grid();
        var list = options.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var (v, label) = list[i];
            var isSel = EqualityComparer<TV>.Default.Equals(v, selected);
            var cell = Box(TB(label, fontSize, isSel ? Colors.White : Pal.White(0.75)).Align(HorizontalAlignment.Center), isSel ? (accent ?? Pal.SystemAccent) : Colors.Transparent, 5, null, 1, Pad(6, 0));
            cell.Height = height - 4;
            var btn = Btn(cell, () => onSelect(v));
            Grid.SetColumn(btn, i);
            row.Children.Add(btn);
        }
        return Box(row, Pal.White(1, 0.06), 7, Pal.White(1, 0.08), 1, Pad(2));
    }

    /// <summary>Drop-down picker that shows the current value (SwiftUI Picker with .menu style).</summary>
    public static Button Picker<TV>(IEnumerable<(TV value, string label)> options, TV selected, Action<TV> onSelect, double fontSize = 12, double? width = null)
    {
        var list = options.ToList();
        var current = list.FirstOrDefault(o => EqualityComparer<TV>.Default.Equals(o.value, selected)).label ?? selected?.ToString() ?? "";
        var label = Box(H(4, T(current, fontSize, FontWeights.Medium), Spacer(), Icon("chevron.up.chevron.down", fontSize - 2, Pal.White(0.6))),
            Pal.White(1, 0.08), 5, Pal.White(1, 0.1), 1, Pad(8, 3));
        if (width is { } w) label.Width = w;
        return MenuButton(label, () => list.Select(o => MenuEntry.Item(o.label, () => onSelect(o.value), null,
            EqualityComparer<TV>.Default.Equals(o.value, selected))));
    }

    // ----- Scrolling ---------------------------------------------------------------------------

    public static ScrollViewer Scroll(UIElement content, bool horizontal = false, bool vertical = true) => new()
    {
        Content = content,
        VerticalScrollBarVisibility = vertical ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
        HorizontalScrollBarVisibility = horizontal ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
        Focusable = false,
    };

    // ----- Reactive regions --------------------------------------------------------------------

    /// <summary>
    /// A region that is rebuilt whenever one of the named properties on <paramref name="source"/> changes
    /// (the WPF stand-in for SwiftUI's automatic re-render). Pass "*" to rebuild on any change.
    /// Rebuilds are coalesced to one per frame and are deferred while a text box inside has keyboard focus.
    /// </summary>
    public static ReactiveHost Reactive(INotifyPropertyChanged source, Func<UIElement> build, params string[] properties) =>
        new(source, build, properties);
}

public sealed class ReactiveHost : ContentControl
{
    private readonly INotifyPropertyChanged _source;
    private readonly Func<UIElement> _build;
    private readonly HashSet<string> _props;
    private readonly bool _any;
    private bool _pending;
    private bool _dirtyWhileFocused;
    private readonly List<(INotifyPropertyChanged src, PropertyChangedEventHandler h)> _extra = new();

    public ReactiveHost(INotifyPropertyChanged source, Func<UIElement> build, string[] properties)
    {
        _source = source;
        _build = build;
        _props = properties.ToHashSet();
        _any = _props.Contains("*");
        Focusable = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = build();
        Loaded += (_, _) =>
        {
            _source.PropertyChanged -= OnChanged;
            _source.PropertyChanged += OnChanged;
            foreach (var (src, h) in _extra)
            {
                src.PropertyChanged -= h;
                src.PropertyChanged += h;
            }
            if (_dirtyWhileFocused) Schedule();
        };
        Unloaded += (_, _) =>
        {
            _source.PropertyChanged -= OnChanged;
            foreach (var (src, h) in _extra) src.PropertyChanged -= h;
        };
        LostKeyboardFocus += (_, _) =>
        {
            if (_dirtyWhileFocused && !IsKeyboardFocusWithin) Schedule();
        };
    }

    /// <summary>Also rebuild when these properties change on another object.</summary>
    public ReactiveHost Also(INotifyPropertyChanged other, params string[] properties)
    {
        var set = properties.ToHashSet();
        PropertyChangedEventHandler h = (_, e) =>
        {
            if (set.Contains("*") || e.PropertyName == null || set.Contains(e.PropertyName)) Schedule();
        };
        _extra.Add((other, h));
        if (IsLoaded) other.PropertyChanged += h;
        return this;
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_any || e.PropertyName == null || _props.Contains(e.PropertyName)) Schedule();
    }

    public void Schedule()
    {
        if (_pending) return;
        _pending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, Rebuild);
    }

    public void Rebuild()
    {
        _pending = false;
        if (IsKeyboardFocusWithin && Keyboard.FocusedElement is TextBox)
        {
            _dirtyWhileFocused = true;
            return;
        }
        _dirtyWhileFocused = false;
        Content = _build();
    }
}

/// <summary>macOS-style switch (SwiftUI Toggle with .switch style).</summary>
public sealed class ToggleSwitch : FrameworkElement
{
    private bool _isOn;
    private readonly Action<bool> _onChange;
    private readonly Color _onColor;

    public ToggleSwitch(bool isOn, Action<bool> onChange, Color onColor)
    {
        _isOn = isOn;
        _onChange = onChange;
        _onColor = onColor;
        Width = 32;
        Height = 18;
        Cursor = Cursors.Hand;
        VerticalAlignment = VerticalAlignment.Center;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        _isOn = !_isOn;
        InvalidateVisual();
        _onChange(_isOn);
        e.Handled = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var r = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRoundedRectangle((_isOn ? _onColor : Pal.White(1, 0.18)).Brush(), null, r, r.Height / 2, r.Height / 2);
        var d = r.Height - 4;
        var x = _isOn ? r.Width - d - 2 : 2;
        dc.DrawEllipse(Brushes.White, null, new Point(x + d / 2, r.Height / 2), d / 2, d / 2);
    }
}

/// <summary>Compact slider in the Mac style (thin track, round thumb).</summary>
public sealed class MiniSlider : FrameworkElement
{
    private double _value;
    private readonly double _min, _max, _step;
    private readonly Action<double> _onChange;
    private readonly Color _tint;

    public MiniSlider(double value, double min, double max, Action<double> onChange, Color tint, double step)
    {
        _value = value;
        _min = min;
        _max = max;
        _onChange = onChange;
        _tint = tint;
        _step = step;
        Height = 18;
        MinWidth = 60;
        Cursor = Cursors.Hand;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public double Value
    {
        get => _value;
        set
        {
            _value = value;
            InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 120 : availableSize.Width, 18);

    private void SetFromX(double x)
    {
        var frac = Math.Clamp((x - 7) / Math.Max(1, ActualWidth - 14), 0, 1);
        var v = _min + frac * (_max - _min);
        if (_step > 0) v = Math.Round(v / _step, MidpointRounding.AwayFromZero) * _step;
        v = Math.Clamp(v, _min, _max);
        if (Math.Abs(v - _value) < 1e-9) return;
        _value = v;
        InvalidateVisual();
        _onChange(v);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        CaptureMouse();
        SetFromX(e.GetPosition(this).X);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured) SetFromX(e.GetPosition(this).X);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ReleaseMouseCapture();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var y = ActualHeight / 2;
        var w = Math.Max(1, ActualWidth - 14);
        var frac = _max > _min ? Math.Clamp((_value - _min) / (_max - _min), 0, 1) : 0;
        dc.DrawRoundedRectangle(Pal.White(1, 0.14).Brush(), null, new Rect(7, y - 2, w, 4), 2, 2);
        dc.DrawRoundedRectangle(_tint.Brush(), null, new Rect(7, y - 2, w * frac, 4), 2, 2);
        dc.DrawEllipse(Pal.White(0.92).Brush(), new Pen(Pal.White(0, 0.3).Brush(), 0.5), new Point(7 + w * frac, y), 7, 7);
    }
}
