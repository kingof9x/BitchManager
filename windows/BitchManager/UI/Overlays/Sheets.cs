using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>Shared look of the macOS sheets: a dark, borderless, rounded modal window centred on its owner.</summary>
internal static class SheetWindow
{
    public static Window Create(Window owner, UIElement content, double width, double? height)
    {
        var w = new Window
        {
            Owner = owner,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FontFamily = Ui.Sans,
            UseLayoutRounding = true,
            Width = width + 32,
            Topmost = owner.Topmost,
        };
        TextOptions.SetTextFormattingMode(w, TextFormattingMode.Display);
        if (height is { } h) w.Height = h + 32;
        else w.SizeToContent = SizeToContent.Height;

        var card = new Border
        {
            Child = content,
            Width = width,
            CornerRadius = new CornerRadius(12),
            Background = Pal.White(0.16).Brush(),
            BorderBrush = Pal.White(1, 0.14).Brush(),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(16),
            ClipToBounds = true,
            Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.6, BlurRadius = 18, ShadowDepth = 4, Direction = 270 },
        };
        if (height is { } hh) card.Height = hh;
        // Clip the content to the rounded card.
        card.SizeChanged += (_, _) =>
        {
            if (card.Child is FrameworkElement fe)
                fe.Clip = new RectangleGeometry(new Rect(0, 0, Math.Max(0, card.ActualWidth - 2), Math.Max(0, card.ActualHeight - 2)), 11, 11);
        };
        w.Content = card;
        card.MouseLeftButtonDown += (_, ev) =>
        {
            if (ev.OriginalSource == card) w.DragMove();
        };
        return w;
    }

    /// <summary>A macOS push button: default (accent) or plain bordered; destructive uses red text.</summary>
    public static Button PushButton(string title, Action act, bool isDefault = false, bool destructive = false)
    {
        var fg = isDefault ? Colors.White : destructive ? Pal.SystemRed : Pal.White(0.92);
        var box = Ui.Box(Ui.T(title, 13, FontWeights.Medium, fg).Align(HorizontalAlignment.Center),
            isDefault ? Pal.SystemAccent : Pal.White(1, 0.12), 6, isDefault ? null : Pal.White(1, 0.08), 1, Ui.Pad(12, 4));
        box.MinWidth = 64;
        return Ui.Btn(box, act);
    }
}

/// <summary>Swift ControlMappingEditorView, shown as a modal sheet window.</summary>
public static class MappingEditorSheet
{
    /// <summary>True while the editor is shown (the tutorial watches it).</summary>
    public static bool IsOpen { get; private set; }

    private static readonly Color Secondary = Pal.Secondary;

    public static void Show(BitchBoyEngine engine, int index, Window owner)
    {
        if (IsOpen) return;
        var e = engine;
        Window? win = null;
        double scrollOffset = 0;

        UIElement Body()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            if (index >= 0 && index < e.Controls.Count)
            {
                var item = e.Controls[index];
                Add(root, Header(e, item), 0);
                Add(root, Ui.HLine(Pal.White(1, 0.10)), 1);

                var form = Ui.VFill(18);
                form.Margin = new Thickness(20, 16, 20, 20);
                form.Children.Add(IdentitySection(e, index, item));
                if (item.HasLED) form.Children.Add(FeedbackSection(e, index, item));
                form.Children.Add(ActionSection(e, index, item));
                if (item.ActionType == ActionType.Osc || item.OscEnabled) form.Children.Add(OscSection(e, index, item));
                var scroll = Ui.Scroll(form);
                scroll.Background = Pal.White(0.12).Brush();
                scroll.Loaded += (_, _) => scroll.ScrollToVerticalOffset(scrollOffset);
                scroll.ScrollChanged += (_, a) =>
                {
                    if (scroll.IsLoaded) scrollOffset = a.VerticalOffset;
                };
                Add(root, scroll, 2);
            }
            else
            {
                var t = Ui.T("This control is no longer available.", 13, null, Secondary);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                Add(root, t, 2);
            }

            Add(root, Ui.HLine(Pal.White(1, 0.10)), 3);
            var footer = Ui.H(8,
                SheetWindow.PushButton("Reset to Factory Default", () => e.ResetControl(index), destructive: true),
                Ui.Spacer(),
                SheetWindow.PushButton("Done", () => win?.Close(), isDefault: true));
            footer.Margin = new Thickness(12);
            Add(root, footer, 4);
            return root;
        }

        var content = Ui.Reactive(e, Body, nameof(BitchBoyEngine.Controls),
            nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme), nameof(BitchBoyEngine.QwertyKeybindsEnabled),
            nameof(BitchBoyEngine.MidiToOSCMappingActive), nameof(BitchBoyEngine.CustomOSCHost));
        // Only edits of this control rebuild the form (not every fader move elsewhere, which would close open pickers).
        Action<int> onControl = i =>
        {
            if (i < 0 || i == index) content.Schedule();
        };
        e.ControlChanged += onControl;
        win = SheetWindow.Create(owner, content, 520, 620);
        win.Closed += (_, _) => e.ControlChanged -= onControl;
        win.Title = "Edit Mapping & Assignment";
        win.KeyDown += (_, ev) =>
        {
            if (ev.Key == Key.Escape || (ev.Key == Key.Enter && Keyboard.FocusedElement is not TextBox))
            {
                win.Close();
                ev.Handled = true;
            }
        };
        IsOpen = true;
        try
        {
            win.ShowDialog();
        }
        finally
        {
            IsOpen = false;
        }
    }

    private static void Add(Grid g, UIElement el, int row)
    {
        Grid.SetRow(el, row);
        g.Children.Add(el);
    }

    // ----- Layout -------------------------------------------------------------------------------

    private static FrameworkElement Header(BitchBoyEngine e, ControlItem item)
    {
        var row = Ui.H(10);
        if (item.HasLED)
            row.Children.Add(Ui.Box(null, BitchBoyHardwareColor.ColorFor(item.IdleVelocity), 4, Pal.White(1, 0.3), 1, null, 22, 22));
        var titles = Ui.V(2,
            Ui.T(item.CustomName.Length == 0 ? item.Label : item.CustomName, 15, FontWeights.Medium, e.CurrentTheme.AccentPrimary()),
            Ui.T($"{KindTitle(item.Kind)} · {NumberTitle(item)} · Zone {item.Zone}", 12, null, Secondary, true));
        foreach (FrameworkElement c in titles.Children) c.HorizontalAlignment = HorizontalAlignment.Left;
        row.Children.Add(titles);
        row.Children.Add(Ui.Spacer());
        row.Margin = new Thickness(14);
        return row;
    }

    /// <summary>A grouped-form section: title above a rounded box of rows separated by hairlines.</summary>
    private static FrameworkElement Section(string title, IEnumerable<UIElement?> rows, UIElement? footer = null)
    {
        var box = Ui.VFill(0);
        var first = true;
        foreach (var r in rows)
        {
            if (r == null) continue;
            if (!first) box.Children.Add(Ui.HLine(Pal.White(1, 0.07)).Margin(new Thickness(10, 0, 0, 0)));
            first = false;
            if (r is FrameworkElement fe)
            {
                fe.Margin = new Thickness(10, 7, 10, 7);
                fe.HorizontalAlignment = HorizontalAlignment.Stretch;
            }
            box.Children.Add(r);
        }
        var group = Ui.Box(box, Pal.White(1, 0.05), 8, Pal.White(1, 0.08), 1);
        var header = Ui.TB(title, 13, Pal.White(0.85));
        header.Margin = new Thickness(10, 0, 0, 6);
        header.HorizontalAlignment = HorizontalAlignment.Left;
        var v = Ui.VFill(0, header, group);
        if (footer is FrameworkElement ff)
        {
            ff.Margin = new Thickness(10, 6, 10, 0);
            ff.HorizontalAlignment = HorizontalAlignment.Stretch;
            v.Children.Add(ff);
        }
        return v;
    }

    private static FlexStack Row(string label, UIElement control) =>
        Ui.H(8, Ui.T(label, 13, null, Pal.White(0.92)), Ui.Spacer(), control);

    private static FlexStack Labeled(string label, string value)
    {
        var v = Ui.T(value, 13, null, Secondary);
        return Row(label, v);
    }

    private static TextBlock Caption(string text, Color? color = null) => Ui.Wrap(text, 11, color ?? Secondary);

    /// <summary>TextField in a form row: title on the left, field on the right with the prompt as placeholder.</summary>
    private static FlexStack FieldRow(string label, string value, Action<string> set, string prompt = "", double width = 260)
    {
        var tb = Ui.TextField(value, set, prompt, 13);
        tb.Width = width;
        return Row(label, tb);
    }

    private static FlexStack NumberRow(string label, double value, Action<double> set, double width = 260)
    {
        var tb = Ui.TextField(value.ToString(CultureInfo.InvariantCulture), s =>
        {
            if (double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) set(v);
        }, "", 13, commitOnEnterOnly: true);
        tb.Width = width;
        return Row(label, tb);
    }

    // ----- Sections -----------------------------------------------------------------------------

    private static FrameworkElement IdentitySection(BitchBoyEngine e, int index, ControlItem item)
    {
        var rows = new List<UIElement?>
        {
            Labeled("Hardware Label", item.Label),
            Labeled("Type", KindTitle(item.Kind)),
            Labeled(item.Kind == ControlKind.Key ? "MIDI Note" : "MIDI CC", $"{item.Number}"),
            Labeled("Zone", item.Zone),
            item.Kind != ControlKind.Key ? Labeled("Live Value", $"{e.LatestLiveValue(index)}") : null,
            FieldRow("Custom Name", item.CustomName, v => Set(e, index, "Rename Control", c => c.CustomName = v), item.Label),
        };
        return Section("Hardware Identity", rows);
    }

    private static FrameworkElement FeedbackSection(BitchBoyEngine e, int index, ControlItem item)
    {
        var modes = Enum.GetValues<FeedbackMode>().Select(m => (m, Capitalized(m.RawValue())));
        var rows = new List<UIElement?>
        {
            Row("Feedback Mode", Ui.Picker(modes, item.FeedbackMode, m => Set(e, index, "Change Feedback Mode", c => c.FeedbackMode = m), 13)),
            VelocityRow("Idle Color", item.IdleVelocity, v => SetIdleVelocity(e, index, v)),
            VelocityRow("Active Color", item.ActiveVelocity, v => Set(e, index, "Change Active Color", c => c.ActiveVelocity = v)),
            item.FeedbackMode == FeedbackMode.CustomVelocity
                ? VelocityRow("Custom Feedback Color", item.FeedbackCustomVelocity, v => Set(e, index, "Change Feedback Color", c => c.FeedbackCustomVelocity = v))
                : null,
            Row("Invert Feedback", Ui.Toggle(item.FeedbackInvert, v => Set(e, index, "Toggle Feedback Invert", c => c.FeedbackInvert = v))),
        };
        return Section("LED Feedback", rows);
    }

    private static FrameworkElement ActionSection(BitchBoyEngine e, int index, ControlItem item)
    {
        var types = Enum.GetValues<ActionType>().Select(t => (t, ActionTitle(t)));
        var rows = new List<UIElement?>
        {
            Row("Action", Ui.Picker(types, item.ActionType, t => Set(e, index, "Change Action", c => c.ActionType = t), 13)),
        };
        switch (item.ActionType)
        {
            case ActionType.Passthrough:
                rows.Add(Caption("Sends the raw MIDI message only. No extra action is triggered."));
                break;
            case ActionType.Qwerty:
                rows.AddRange(QwertyStepsEditor(e, index, item));
                break;
            case ActionType.Osc:
                break;
            case ActionType.AppleScript:
            {
                var ed = Ui.TextEditor(item.AppleScript, v => Set(e, index, "Edit AppleScript", c => c.AppleScript = v), 13);
                ed.MinHeight = 90;
                ed.Tag = "PowerShell script (prefix with cmd: to run through cmd.exe)";
                rows.Add(ed);
                break;
            }
            case ActionType.Msc:
            {
                var cmds = Enum.GetValues<MSCCommand>().Select(c => (c, c.Title()));
                rows.Add(Row("MSC Command", Ui.Picker(cmds, item.TypedMSCCommand, cmd =>
                {
                    e.RecordUndoSnapshot("Change MSC Command");
                    e.Controls[index].TypedMSCCommand = cmd;
                    e.NotifyControl(index);
                    e.SaveCurrentSlot();
                }, 13)));
                rows.Add(FieldRow("Cue Number", item.MscCueNumber, v => Set(e, index, "Edit MSC Cue", c => c.MscCueNumber = v), "e.g. 12.5"));
                break;
            }
            case ActionType.ArtNet:
            case ActionType.Sacn:
                rows.Add(Caption($"Broadcasts the full rig's DMX state using the global {(item.ActionType == ActionType.ArtNet ? "Art-Net" : "sACN")} settings."));
                break;
        }
        if (item.ActionType != ActionType.Osc)
            rows.Add(Row("Also Send OSC", Ui.Toggle(item.OscEnabled, v => Set(e, index, "Toggle OSC Send", c => c.OscEnabled = v))));
        return Section("Action Assignment", rows);
    }

    private static FrameworkElement OscSection(BitchBoyEngine e, int index, ControlItem item)
    {
        var argTypes = Enum.GetValues<OSCArgumentType>().Select(t => (t, t.Label()));
        var rows = new List<UIElement?>
        {
            FieldRow("Host", item.OscHost, v => Set(e, index, "Edit OSC Host", c => c.OscHost = v), e.CustomOSCHost),
            NumberRow("Port", item.OscPort, v => Set(e, index, "Edit OSC Port", c => c.OscPort = (ushort)Math.Clamp(Math.Round(v), 0, 65535))),
            FieldRow("Address", item.OscAddress, v => Set(e, index, "Edit OSC Address", c => c.OscAddress = v), $"/bitchboy/key/{index + 1}"),
            Row("Argument Type", Ui.Picker(argTypes, item.TypedOSCArgType, t =>
            {
                e.RecordUndoSnapshot("Change OSC Argument");
                e.Controls[index].TypedOSCArgType = t;
                e.NotifyControl(index);
                e.SaveCurrentSlot();
            }, 13)),
        };
        if (item.Kind == ControlKind.Key)
        {
            rows.Add(FieldRow("Press Value", item.OscArgValue, v => Set(e, index, "Edit OSC Value", c => c.OscArgValue = v)));
            rows.Add(Row("Send on Release", Ui.Toggle(item.OscSendRelease, v => Set(e, index, "Toggle OSC Release", c => c.OscSendRelease = v))));
            if (item.OscSendRelease)
                rows.Add(FieldRow("Release Value", item.OscReleaseVal, v => Set(e, index, "Edit OSC Release Value", c => c.OscReleaseVal = v)));
        }
        else
        {
            rows.Add(NumberRow("Range Min", item.OscMinVal, v => Set(e, index, "Edit OSC Range", c => c.OscMinVal = v)));
            rows.Add(NumberRow("Range Max", item.OscMaxVal, v => Set(e, index, "Edit OSC Range", c => c.OscMaxVal = v)));
        }
        var footer = !e.MidiToOSCMappingActive
            ? Ui.Wrap("MIDI → OSC mapping is currently turned off globally, so OSC won't be sent until it's enabled.", 11, Pal.SystemOrange)
            : null;
        return Section("OSC Output", rows, footer);
    }

    private static IEnumerable<UIElement?> QwertyStepsEditor(BitchBoyEngine e, int index, ControlItem item)
    {
        for (var i = 0; i < item.QwertySteps.Count; i++)
        {
            var stepIndex = i;
            var step = item.QwertySteps[i];
            var key = Ui.TextField(step.Key, v => SetStep(e, index, stepIndex, s => s.Key = v), "space", 13);
            key.Width = 80;
            var delay = Ui.TextField(step.DelayMs.ToString(CultureInfo.InvariantCulture), v =>
            {
                if (int.TryParse(v.Trim(), out var ms)) SetStep(e, index, stepIndex, s => s.DelayMs = ms);
            }, "Delay", 13, commitOnEnterOnly: true);
            delay.Width = 50;
            var remove = Ui.Btn(Ui.Icon("minus.circle", 14, Pal.SystemRed), () =>
            {
                e.RecordUndoSnapshot("Remove QWERTY Step");
                if (stepIndex < e.Controls[index].QwertySteps.Count) e.Controls[index].QwertySteps.RemoveAt(stepIndex);
                e.NotifyControl(index);
                e.SaveCurrentSlot();
            });
            // ⌘ is sent as Ctrl on Windows and ⌥ as Alt.
            yield return Ui.H(8,
                key,
                ModToggle("Ctrl", step.Cmd, v => SetStep(e, index, stepIndex, s => s.Cmd = v), "Ctrl (⌘ on the Mac)"),
                ModToggle("⇧", step.Shift, v => SetStep(e, index, stepIndex, s => s.Shift = v), "Shift"),
                ModToggle("Alt", step.Alt, v => SetStep(e, index, stepIndex, s => s.Alt = v), "Alt (⌥ on the Mac)"),
                ModToggle("⌃", step.Ctrl, v => SetStep(e, index, stepIndex, s => s.Ctrl = v), "Control (⌃ on the Mac)"),
                delay,
                Ui.T("ms", 13, null, Secondary),
                Ui.Spacer(),
                remove);
        }
        var add = Ui.Btn(Ui.H(4, Ui.Icon("plus.circle", 13, Pal.SystemAccent), Ui.T("Add Keystroke", 13, null, Pal.SystemAccent)), () =>
        {
            e.RecordUndoSnapshot("Add QWERTY Step");
            e.Controls[index].QwertySteps.Add(new QwertyStep { Key = "" });
            e.NotifyControl(index);
            e.SaveCurrentSlot();
        });
        add.HorizontalAlignment = HorizontalAlignment.Left;
        var addRow = Ui.H(0, add, Ui.Spacer());
        yield return addRow;
        if (!e.QwertyKeybindsEnabled)
            yield return Caption("QWERTY keybinds are currently turned off globally.", Pal.SystemOrange);
    }

    /// <summary>Toggle with .toggleStyle(.button): a push button that stays highlighted while on.</summary>
    private static Button ModToggle(string title, bool on, Action<bool> set, string tip) =>
        Ui.Btn(Ui.Box(Ui.T(title, 13, FontWeights.Medium, on ? Colors.White : Pal.White(0.92)).Align(HorizontalAlignment.Center),
            on ? Pal.SystemAccent : Pal.White(1, 0.12), 5, on ? null : Pal.White(1, 0.08), 1, Ui.Pad(8, 3)), () => set(!on), tip);

    private static FlexStack VelocityRow(string title, byte value, Action<byte> set)
    {
        var swatch = Ui.Box(null, BitchBoyHardwareColor.ColorFor(value), 3, Pal.White(1, 0.3), 1, null, 18, 18);
        var num = Ui.T($"{value}", 13, null, Pal.White(0.92), true);
        num.Width = 30;
        num.TextAlignment = TextAlignment.Right;
        Button Arrow(string icon, int delta) =>
            Ui.Btn(Ui.Box(Ui.Icon(icon, 8, Pal.White(0.85)), Colors.Transparent, 0, null, 1, null, 16, 10), () =>
            {
                var nv = Math.Clamp(value + delta, 0, 127);
                if (nv != value) set((byte)nv);
            });
        var stepper = Ui.Box(Ui.V(0, Arrow("chevron.up", 1), Ui.HLine(Pal.White(1, 0.1)), Arrow("chevron.down", -1)),
            Pal.White(1, 0.10), 5, Pal.White(1, 0.08), 1, null, 18, 22);
        return Ui.H(8, Ui.T(title, 13, null, Pal.White(0.92)), Ui.Spacer(), swatch, num, stepper);
    }

    // ----- Bindings -----------------------------------------------------------------------------

    /// <summary>Swift field(_:_:): records a debounced undo step, changes the control and saves the slot.</summary>
    private static void Set(BitchBoyEngine e, int index, string undoName, Action<ControlItem> change)
    {
        if (index < 0 || index >= e.Controls.Count) return;
        e.RecordUndoSnapshot(undoName, 1.0);
        change(e.Controls[index]);
        e.NotifyControl(index);
        e.SaveCurrentSlot();
    }

    /// <summary>The idle color is what the LED shows at rest, so push it to the hardware immediately.</summary>
    private static void SetIdleVelocity(BitchBoyEngine e, int index, byte value)
    {
        e.RecordUndoSnapshot("Change Idle Color", 1.0);
        var c = e.Controls[index];
        c.IdleVelocity = value;
        if (!c.IsPressed && !c.ToggleLatched)
        {
            c.CurrentLED = value;
            e.SendNoteOn(c.Number, value);
        }
        e.NotifyControl(index);
        e.SaveCurrentSlot();
    }

    private static void SetStep(BitchBoyEngine e, int index, int stepIndex, Action<QwertyStep> change)
    {
        if (stepIndex >= e.Controls[index].QwertySteps.Count) return;
        e.RecordUndoSnapshot("Edit QWERTY Step", 1.0);
        change(e.Controls[index].QwertySteps[stepIndex]);
        e.NotifyControl(index);
        e.SaveCurrentSlot();
    }

    // ----- Display names ------------------------------------------------------------------------

    private static string Capitalized(string s) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant());

    private static string KindTitle(ControlKind kind) => kind switch
    {
        ControlKind.Key => "Key",
        ControlKind.VFader => "Vertical Fader",
        ControlKind.HFader => "Horizontal Fader",
        _ => "Rotary Knob",
    };

    private static string NumberTitle(ControlItem item) => item.Kind == ControlKind.Key ? $"Note {item.Number}" : $"CC {item.Number}";

    private static string ActionTitle(ActionType type) => type switch
    {
        ActionType.Passthrough => "MIDI Passthrough",
        ActionType.Qwerty => "QWERTY Macro",
        ActionType.Osc => "OSC (UDP)",
        ActionType.AppleScript => "PowerShell / Script",
        ActionType.Msc => "MIDI Show Control",
        ActionType.ArtNet => "Art-Net DMX",
        _ => "sACN (E1.31)",
    };
}

/// <summary>Swift CreatorCardView, shown as a modal sheet window.</summary>
public static class CreatorCardSheet
{
    private const string CoffeeURL = "https://buymeacoffee.com/fossen";

    public static void Show(Color accent, Window owner)
    {
        Window? win = null;

        // Square artwork cropped to a circle with an accent ring.
        var img = new Image { Source = AppImages.Squirrel, Stretch = Stretch.UniformToFill, Width = 220, Height = 220 };
        img.Clip = new EllipseGeometry(new Point(110, 110), 110, 110);
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        var ring = new Ellipse { Width = 220, Height = 220, Stroke = accent.WithOpacity(0.85).Brush(), StrokeThickness = 2, IsHitTestVisible = false };
        var logo = Ui.ZStack(img, ring);
        logo.Width = 220;
        logo.Height = 220;
        logo.HorizontalAlignment = HorizontalAlignment.Center;
        AutomationProperties_SetName(logo, "Taylor Fossen squirrel logo");

        var made = Ui.H(6,
            Ui.TB("Made with", 15),
            Ui.Icon("heart.fill", 15, Pal.SystemPink),
            Ui.TB("by Taylor Fossen", 15));
        made.HorizontalAlignment = HorizontalAlignment.Center;

        // "cup.and.saucer.fill" has no Segoe glyph: use the hot-beverage emoji as a monochrome glyph.
        var cup = new TextBlock { Text = "\u2615", FontFamily = new FontFamily("Segoe UI Emoji, Segoe UI Symbol"), FontSize = 13, Foreground = Pal.White(0.92).Brush(), VerticalAlignment = VerticalAlignment.Center };
        var coffeeLabel = Ui.H(6, cup, Ui.TB("Buy Me a Coffee", 13));
        var coffee = Ui.Btn(Ui.Box(coffeeLabel, accent.WithOpacity(0.22), 17, accent, 1, Ui.Pad(16, 8)), () =>
        {
            try
            {
                Process.Start(new ProcessStartInfo(CoffeeURL) { UseShellExecute = true });
            }
            catch { }
        }, "buymeacoffee.com/fossen");
        coffee.HorizontalAlignment = HorizontalAlignment.Center;

        var urlText = new TextBox
        {
            Text = "buymeacoffee.com/fossen",
            IsReadOnly = true,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Foreground = Pal.Secondary.Brush(),
            FontFamily = Ui.Mono,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            CaretBrush = Brushes.Transparent,
            SelectionBrush = Pal.SystemAccent.Brush(),
        };

        var close = SheetWindow.PushButton("Close", () => win?.Close(), isDefault: true);
        close.HorizontalAlignment = HorizontalAlignment.Center;

        var col = Ui.V(16, logo, made, coffee, urlText, close);
        col.Margin = new Thickness(24);

        win = SheetWindow.Create(owner, col, 408, null);
        win.Title = "Taylor Fossen";
        win.KeyDown += (_, ev) =>
        {
            if (ev.Key is Key.Escape or Key.Enter)
            {
                win.Close();
                ev.Handled = true;
            }
        };
        win.ShowDialog();
    }

    private static void AutomationProperties_SetName(DependencyObject d, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(d, name);
}
