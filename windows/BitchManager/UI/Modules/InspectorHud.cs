using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>Swift centerInspectorHUD: the selected-control inspector in the middle of the console.</summary>
public static class InspectorHud
{
    private static readonly byte[] QuickColors = { 0, 3, 33, 41, 57, 61, 67, 72, 74, 78, 83, 87, 96 };

    /// <summary>The HUD instance whose name field should take keyboard focus on its next rebuild.</summary>
    private static InspectorHost? _focusNameOwner;
    private static DateTime _popoverClosedAt = DateTime.MinValue;
    private static Popup? _openPopover;

    private static UiState S => UiState.Shared;

    public static FrameworkElement Build(BitchBoyEngine engine, IConsoleHost host)
    {
        var hud = new InspectorHost(engine, h => BuildContent(engine, h),
            nameof(BitchBoyEngine.SelectedIndex), nameof(BitchBoyEngine.SelectedIndices),
            nameof(BitchBoyEngine.Controls), nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.ActiveCustomTheme),
            nameof(BitchBoyEngine.DetachedModules), nameof(BitchBoyEngine.CopiedControlConfig), nameof(BitchBoyEngine.CopiedColorVelocity),
            nameof(BitchBoyEngine.UndoStepsCount), nameof(BitchBoyEngine.RedoStepsCount), nameof(BitchBoyEngine.CanUndo),
            nameof(BitchBoyEngine.CanRedo), nameof(BitchBoyEngine.LastUndoActionName), nameof(BitchBoyEngine.LastRedoActionName));
        hud.Also(S, nameof(UiState.InspectorTab), nameof(UiState.IsEditingNameBox));
        // .onChange(of: engine.selectedIndex) { isEditingNameBox = false }
        hud.OnEngineChange = name =>
        {
            if (name == nameof(BitchBoyEngine.SelectedIndex) && S.IsEditingNameBox)
            {
                S.IsEditingNameBox = false;
                // Drop focus so the stale name box (bound to the previous control) is replaced right away.
                if (hud.IsKeyboardFocusWithin) Keyboard.ClearFocus();
            }
        };
        // The HUD only shows the selected control, so only its own edits (or whole-array changes) rebuild it —
        // not every fader move / LED change elsewhere (ControlsVersion changes ~20-60×/s under MIDI traffic).
        Action<int> onControl = i =>
        {
            if (i < 0 || i == SelIdx(engine)) hud.Schedule();
        };
        hud.Loaded += (_, _) =>
        {
            engine.ControlChanged -= onControl;
            engine.ControlChanged += onControl;
        };
        hud.Unloaded += (_, _) => engine.ControlChanged -= onControl;
        return hud;
    }

    // ----- ContentView helpers (setQwertyKeyForSelection, applyIdleVelocity, ...) ---------------

    private static ControlItem Selected(BitchBoyEngine e) =>
        e.SelectedIndex >= 0 && e.SelectedIndex < e.Controls.Count ? e.Controls[e.SelectedIndex] : e.Controls[0];

    private static int SelIdx(BitchBoyEngine e) => e.SelectedIndex >= 0 && e.SelectedIndex < e.Controls.Count ? e.SelectedIndex : 0;

    private static List<int> Targets(BitchBoyEngine e) =>
        e.SelectedIndices.Count > 1 ? e.SelectedIndices.Where(i => i >= 0 && i < e.Controls.Count).ToList() : new List<int> { SelIdx(e) };

    private static void Notify(BitchBoyEngine e, List<int> targets)
    {
        if (targets.Count == 1) e.NotifyControl(targets[0]);
        else e.NotifyControls();
    }

    private static void SetQwertyKeyForSelection(BitchBoyEngine e, string key)
    {
        S.IsEditingNameBox = false;
        var targets = Targets(e);
        foreach (var idx in targets.Where(i => e.Controls[i].HasLED))
        {
            var c = e.Controls[idx];
            c.ActionType = ActionType.Qwerty;
            if (c.QwertySteps.Count == 0) c.QwertySteps = new List<QwertyStep> { new() { Key = key } };
            else c.QwertySteps[0].Key = key;
        }
        Notify(e, targets);
        e.SaveCurrentSlot();
    }

    private static void ToggleQwertyModifierForSelection(BitchBoyEngine e, Action<QwertyStep> modify)
    {
        var targets = Targets(e);
        foreach (var idx in targets.Where(i => e.Controls[i].HasLED))
        {
            var c = e.Controls[idx];
            if (c.QwertySteps.Count == 0) c.QwertySteps = new List<QwertyStep> { new() { Key = "space" } };
            modify(c.QwertySteps[0]);
        }
        Notify(e, targets);
        e.SaveCurrentSlot();
        e.Play(SoundEffect.KnobTick);
    }

    /// <summary>Applies an idle LED velocity to the current selection (or batch) and pushes it to hardware.</summary>
    private static void ApplyIdleVelocity(BitchBoyEngine e, byte vel)
    {
        var targets = Targets(e);
        foreach (var idx in targets.Where(i => e.Controls[i].HasLED))
        {
            e.Controls[idx].IdleVelocity = vel;
            e.Controls[idx].CurrentLED = vel;
            e.SendNoteOn(e.Controls[idx].Number, vel);
        }
        Notify(e, targets);
        e.SaveCurrentSlot();
    }

    /// <summary>Applies a pressed LED velocity to the current selection (or batch).</summary>
    private static void ApplyPressedVelocity(BitchBoyEngine e, byte vel)
    {
        var targets = Targets(e);
        foreach (var idx in targets.Where(i => e.Controls[i].HasLED))
            e.Controls[idx].ActiveVelocity = vel;
        Notify(e, targets);
        e.SaveCurrentSlot();
    }

    private static Color LedColor(byte vel) => BitchBoyHardwareColor.ColorFor(vel);

    /// <summary>Text that shrinks to fit its width (lineLimit(1) + minimumScaleFactor).</summary>
    private static Viewbox Fit(UIElement child, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        if (child is TextBlock t) t.TextTrimming = TextTrimming.None;
        return new Viewbox { Child = child, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = align };
    }

    // ----- Pop-out colour selector (ledColorPopover) ------------------------------------------

    private static void ToggleColorPopover(FrameworkElement anchor, BitchBoyEngine e, string title, byte current, Action<byte> apply)
    {
        // A click on the button that just closed the popover (StaysOpen = false) only closes it, like .popover toggling.
        if ((DateTime.Now - _popoverClosedAt).TotalMilliseconds < 250) return;
        if (_openPopover != null) _openPopover.IsOpen = false;

        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade,
            VerticalOffset = 4,
        };

        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        for (var c = 0; c < 4; c++)
        {
            if (c > 0) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });
        }
        var items = BitchBoyHardwareColor.AllItems;
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i];
            var r = i / 4;
            while (grid.RowDefinitions.Count <= r * 2)
            {
                if (grid.RowDefinitions.Count > 0) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            var isSel = current == item.Velocity;
            var swatch = Ui.Box(null, LedColor(item.Velocity), 5, isSel ? Colors.White : Pal.White(1, 0.2), isSel ? 2 : 1);
            swatch.Height = 26;
            swatch.HorizontalAlignment = HorizontalAlignment.Stretch;
            var label = Ui.TB($"{item.ShortName} {item.Velocity}", 12, isSel ? Colors.White : Pal.White(0.65));
            label.HorizontalAlignment = HorizontalAlignment.Center;
            var cell = Ui.VFill(3, swatch, label);
            cell.Background = Brushes.Transparent;
            var btn = Ui.Btn(cell, () =>
            {
                apply(item.Velocity);
                e.Play(SoundEffect.KnobTick);
                popup.IsOpen = false;
            }, BitchBoyHardwareColor.FormattedLabel(item.Velocity));
            Grid.SetRow(btn, r * 2);
            Grid.SetColumn(btn, (i % 4) * 2);
            grid.Children.Add(btn);
        }

        var header = Ui.H(8,
            Ui.TB(title, 12, Pal.White(0.80)),
            Ui.Spacer(),
            Ui.TB(BitchBoyHardwareColor.FormattedLabel(current), 12, LedColor(current)));
        header.HorizontalAlignment = HorizontalAlignment.Stretch;
        var body = Ui.VFill(8, header, grid);
        var box = Ui.Box(body, Pal.White(0.10), 10, Pal.White(1, 0.14), 1, Ui.Pad(12));
        box.Width = 300;
        box.Margin = new Thickness(6, 0, 6, 10);
        box.Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.5, BlurRadius = 12, ShadowDepth = 3, Direction = 270 };
        popup.Child = box;
        popup.Closed += (_, _) =>
        {
            _popoverClosedAt = DateTime.Now;
            if (_openPopover == popup) _openPopover = null;
        };
        _openPopover = popup;
        popup.IsOpen = true;
    }

    // ----- The HUD --------------------------------------------------------------------------------

    private static UIElement BuildContent(BitchBoyEngine e, InspectorHost hud)
    {
        var accent = e.CurrentTheme.AccentPrimary();
        var headerText = e.CurrentTheme.HeaderText();
        var sel = Selected(e);
        var selIdx = SelIdx(e);

        // Inspector bezel: dark slate chassis with gradient outer stroke and accent inner stroke.
        var shadow = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = Pal.White(0.11).Brush(),
            Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.55, BlurRadius = 16, ShadowDepth = 3, Direction = 270 },
        };
        var outer = new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1.5),
            BorderBrush = new LinearGradientBrush(Pal.White(1, 0.35), Pal.White(1, 0.10), new Point(0, 0), new Point(1, 1)),
            IsHitTestVisible = false,
        };
        var inner = new Border
        {
            CornerRadius = new CornerRadius(11),
            BorderThickness = new Thickness(1),
            BorderBrush = accent.WithOpacity(0.30).Brush(),
            Margin = new Thickness(1),
            IsHitTestVisible = false,
        };

        var col = Ui.VFill(6);

        // --- Header badge with stepper and pop-out ---
        Button Chevron(string icon, Action act, string tip) =>
            Ui.Btn(Ui.Box(Ui.Icon(icon, 12, Colors.White), Pal.White(1, 0.14), 4, null, 1, null, 20, 22), act, tip);

        var stepper = Ui.H(3,
            Chevron("chevron.left", () =>
            {
                if (e.SelectedIndex > 0)
                {
                    e.SelectedIndex -= 1;
                    e.Play(SoundEffect.KnobTick);
                }
            }, "Previous Key/Control"),
            Ui.Box(Ui.TB($"{sel.Label} // N{sel.Number}", 13, Colors.White), accent, 4.5, null, 1, Ui.Pad(7, 3)),
            Chevron("chevron.right", () =>
            {
                if (e.SelectedIndex < e.Controls.Count - 1)
                {
                    e.SelectedIndex += 1;
                    e.Play(SoundEffect.KnobTick);
                }
            }, "Next Key/Control"));

        var headerRow = Ui.H(5, stepper, Ui.Spacer());
        if (e.DetachedModules.Contains(StudioModuleID.ColorPickerHUD))
            headerRow.Children.Add(Ui.Box(Ui.TB("Popped Out", 12, Pal.White(0.6)), Pal.White(1, 0.07), 9, null, 1, Ui.Pad(5, 2)));
        headerRow.Children.Add(Ui.Btn(Ui.Box(Ui.Icon("macwindow.badge.plus", 13, accent), Pal.White(1, 0.12), 4.5, null, 1, null, 28, 22),
            () => e.PopOutModuleToWindow(StudioModuleID.ColorPickerHUD), "Pop Out Color Picker / HUD into Floating Window"));
        if (e.SelectedIndices.Count > 1)
            headerRow.Children.Add(Ui.Box(Ui.TB($"{e.SelectedIndices.Count} Sel", 12, Colors.Black), Pal.SystemAccent, 9, null, 1, Ui.Pad(5, 2.5)));
        var curColor = LedColor(sel.CurrentLED);
        var swatchLabel = Ui.TB(BitchBoyHardwareColor.FormattedLabel(sel.CurrentLED), 12, curColor);
        headerRow.Children.Add(Ui.H(4, Ui.Box(null, curColor, 3.5, Pal.White(1, 0.4), 1, null, 15, 15), swatchLabel));
        col.Children.Add(headerRow);

        // --- Quick actions toolbar: Copy, Paste, Paste Color, Undo, Redo, Reset ---
        var hasCfg = e.HasCopiedConfig;
        var hasColor = e.HasCopiedColor;
        var tools = Ui.H(3,
            Ui.Btn(Ui.Box(Ui.H(2.5, Ui.Icon("doc.on.doc", 12, Colors.White), Ui.TB("Copy", 12, Colors.White)), Pal.White(1, 0.10), 3.5, null, 1, Ui.Pad(5, 3)),
                () => e.CopyControl(e.SelectedIndex), "Copy control settings (Ctrl+C)"));
        var pasteFg = hasCfg ? accent : Pal.White(1, 0.3);
        tools.Children.Add(Ui.Btn(Ui.Box(Ui.H(2.5, Ui.Icon("doc.badge.arrow.up", 12, pasteFg),
                    Ui.TB(e.SelectedIndices.Count > 1 ? $"Paste ({e.SelectedIndices.Count})" : "Paste", 12, pasteFg)),
                hasCfg ? accent.WithOpacity(0.25) : Pal.White(1, 0.04), 3.5, hasCfg ? accent.WithOpacity(0.4) : null, 0.8, Ui.Pad(5, 3)),
            e.PasteControlToSelected, "Paste control settings (Ctrl+V)", hasCfg));
        if (sel.HasLED)
        {
            var colFg = hasColor ? Pal.SystemOrange : Pal.White(1, 0.3);
            tools.Children.Add(Ui.Btn(Ui.Box(Ui.H(2, Ui.Icon("paintbrush.fill", 12, colFg), Ui.TB("Color", 12, colFg)),
                    hasColor ? Pal.SystemOrange.WithOpacity(0.22) : Pal.White(1, 0.04), 3.5, null, 1, Ui.Pad(4.5, 3)),
                e.PasteColorToSelected, "Paste copied color velocity (Ctrl+Alt+V)", hasColor));
        }
        tools.Children.Add(Ui.Spacer(2));
        var undoFg = e.CanUndo ? accent : Pal.White(1, 0.25);
        var undoRow = Ui.H(2, Ui.Icon("arrow.uturn.backward", 12, undoFg));
        if (e.UndoStepsCount > 0) undoRow.Children.Add(Ui.TB($"{e.UndoStepsCount}", 12, undoFg));
        tools.Children.Add(Ui.Btn(Ui.Box(undoRow, Pal.White(1, e.CanUndo ? 0.10 : 0.04), 3.5, null, 1, Ui.Pad(5, 3)), e.Undo,
            $"Undo (Ctrl+Z) - {(e.LastUndoActionName.Length == 0 ? "None" : e.LastUndoActionName)}", e.CanUndo));
        var redoFg = e.CanRedo ? accent : Pal.White(1, 0.25);
        var redoRow = Ui.H(2, Ui.Icon("arrow.uturn.forward", 12, redoFg));
        if (e.RedoStepsCount > 0) redoRow.Children.Add(Ui.TB($"{e.RedoStepsCount}", 12, redoFg));
        tools.Children.Add(Ui.Btn(Ui.Box(redoRow, Pal.White(1, e.CanRedo ? 0.10 : 0.04), 3.5, null, 1, Ui.Pad(5, 3)), e.Redo,
            $"Redo (Ctrl+Shift+Z) - {(e.LastRedoActionName.Length == 0 ? "None" : e.LastRedoActionName)}", e.CanRedo));
        tools.Children.Add(Ui.Btn(Ui.Box(Ui.Icon("arrow.counterclockwise", 12, Pal.SystemRed), Pal.SystemRed.WithOpacity(0.18), 3.5, null, 1, Ui.Pad(4, 3)),
            e.ResetSelectedControls, "Reset selected control to factory default"));
        tools.Margin = new Thickness(0, 2, 0, 2);
        col.Children.Add(tools);

        // --- Custom name editor ---
        var nameRow = Ui.H(5, Ui.TB("Name:", 13, Pal.White(0.70)));
        if (S.IsEditingNameBox)
        {
            var tb = Ui.TextField(e.Controls[selIdx].CustomName, v =>
            {
                if (selIdx >= e.Controls.Count || e.Controls[selIdx].CustomName == v) return;
                e.Controls[selIdx].CustomName = v;
                e.NotifyControl(selIdx);
            }, "Custom Name", 13, onSubmit: () =>
            {
                S.IsEditingNameBox = false;
                e.SaveCurrentSlot();
            });
            tb.FontWeight = FontWeights.Medium;
            tb.Background = Pal.White(0, 0.85).Brush();
            tb.BorderBrush = accent.Brush();
            tb.BorderThickness = new Thickness(1.5);
            tb.Padding = new Thickness(4, 2, 4, 2);
            tb.LostKeyboardFocus += (_, _) =>
            {
                if (S.IsEditingNameBox)
                {
                    S.IsEditingNameBox = false;
                    e.SaveCurrentSlot();
                }
            };
            if (_focusNameOwner != null && _focusNameOwner == hud)
            {
                _focusNameOwner = null;
                tb.Loaded += (_, _) =>
                {
                    tb.Focus();
                    Keyboard.Focus(tb);
                    tb.CaretIndex = tb.Text.Length;
                };
            }
            nameRow.Children.Add(tb.Flex());
            var check = Ui.Box(Ui.Icon("checkmark", 12, Colors.White), accent, 10, null, 1, Ui.Pad(4));
            check.Width = 20;
            check.Height = 20;
            nameRow.Children.Add(Ui.Btn(check, () =>
            {
                Keyboard.ClearFocus();
                if (S.IsEditingNameBox)
                {
                    S.IsEditingNameBox = false;
                    e.SaveCurrentSlot();
                }
            }));
        }
        else
        {
            var custom = e.Controls[selIdx].CustomName;
            var nameText = Ui.T(custom.Length == 0 ? sel.Label : custom, 13, FontWeights.Medium, custom.Length == 0 ? Pal.White(0.55) : Colors.White);
            var display = Ui.Box(Ui.H(5, nameText, Ui.Spacer(), Ui.Icon("pencil", 12, Pal.White(0.70))), Pal.White(0, 0.55), 4, Pal.White(1, 0.22), 1, Ui.Pad(7, 3.5));
            display.Cursor = Cursors.IBeam;
            display.MouseLeftButtonUp += (_, ev) =>
            {
                _focusNameOwner = hud;
                S.IsEditingNameBox = true;
                ev.Handled = true;
            };
            nameRow.Children.Add(display.Flex());
        }
        col.Children.Add(nameRow);

        // --- Subtitle: zone location & feedback mode ---
        col.Children.Add(Ui.VFill(2,
            Fit(Ui.TB(sel.Zone, 12, headerText)),
            Fit(Ui.T($"Mode: {sel.FeedbackMode.RawValue()} · {sel.ActionType.RawValue()}", 12, FontWeights.Medium, Pal.SystemYellow))));

        if (sel.HasLED)
        {
            col.Children.Add(TabSwitcher(e, sel, accent));
            if (S.InspectorTab == 0) AddLedTab(e, col, selIdx, sel);
            else col.Children.Add(QwertyTab(e, selIdx));
        }
        else
        {
            var cc = Ui.T($"Analog CC Value: {e.LatestLiveValue(selIdx)}", 13, FontWeights.Medium, Pal.SystemYellow);
            cc.Margin = new Thickness(0, 10, 0, 10);
            cc.HorizontalAlignment = HorizontalAlignment.Left;
            col.Children.Add(cc);
        }

        col.Children.Add(Ui.Spacer());

        // --- RX stream telemetry (own small region: it changes with every message) ---
        var rx = Ui.Reactive(e, () =>
        {
            var msg = Ui.TB(e.LastStreamMessage, 12, accent);
            msg.TextAlignment = TextAlignment.Right;
            msg.HorizontalAlignment = HorizontalAlignment.Stretch;
            var row = Ui.H(8, Ui.TB("RX Stream:", 12, Pal.White(0.80)), msg.Flex());
            row.Margin = new Thickness(4, 0, 4, 0);
            return row;
        }, nameof(BitchBoyEngine.LastStreamMessage));
        col.Children.Add(rx);

        col.Margin = new Thickness(14, 10, 14, 10);
        col.ClipToBounds = true;
        var root = Ui.ZStack(shadow, outer, inner, col);
        return root;
    }

    private static FrameworkElement TabSwitcher(BitchBoyEngine e, ControlItem sel, Color accent)
    {
        var t0 = S.InspectorTab == 0;
        var tab0 = Ui.Btn(Ui.Box(Ui.TB("LED Colors", 12, t0 ? Colors.White : Pal.White(0.80)).Align(HorizontalAlignment.Center),
            t0 ? accent : Pal.White(1, 0.08), 4, null, 1, Ui.Pad(0, 4)), () =>
        {
            S.InspectorTab = 0;
            e.Play(SoundEffect.KnobTick);
        });
        var t1 = S.InspectorTab == 1;
        var t1Fg = t1 ? Colors.Black : Pal.White(0.80);
        var t1Row = Ui.H(3, Ui.TB("QWERTY Key", 12, t1Fg), sel.ActionType == ActionType.Qwerty ? Ui.Dot(Pal.SystemYellow, 5) : null);
        t1Row.HorizontalAlignment = HorizontalAlignment.Center;
        var tab1 = Ui.Btn(Ui.Box(t1Row, t1 ? Pal.SystemYellow : Pal.White(1, 0.08), 4, null, 1, Ui.Pad(0, 4)), () =>
        {
            S.InspectorTab = 1;
            e.Play(SoundEffect.KnobTick);
        });
        return Ui.H(4, tab0.Flex(), tab1.Flex());
    }

    private static TextBox VelocityField(byte value, Action<byte> set)
    {
        var tb = Ui.TextField(value.ToString(), val =>
        {
            var digits = new string(val.Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var num)) set((byte)Math.Clamp(num, 0, 127));
        }, "0", 12);
        tb.FontWeight = FontWeights.SemiBold;
        tb.Width = 34;
        tb.Height = 18;
        tb.Padding = new Thickness(0);
        tb.TextAlignment = TextAlignment.Center;
        tb.Background = Pal.White(0, 0.7).Brush();
        tb.BorderBrush = Pal.White(1, 0.35).Brush();
        return tb;
    }

    private static FrameworkElement VelocityBlock(BitchBoyEngine e, string label, string popTitle, byte value, Action<byte> apply)
    {
        var swatchRow = Ui.H(5,
            Ui.Dot(LedColor(value), 9),
            Ui.TB(BitchBoyHardwareColor.FormattedLabel(value), 12, LedColor(value)),
            Ui.Icon("chevron.down", 11, Pal.White(0.74)));
        swatchRow.Background = Brushes.Transparent;
        Button? colorBtn = null;
        colorBtn = Ui.Btn(swatchRow, () => ToggleColorPopover(colorBtn!, e, popTitle, value, apply), "Open color selector");
        var top = Ui.H(5,
            Ui.TB(label, 12, Pal.White(0.80)),
            Ui.Spacer(),
            Ui.H(3, Ui.TB("Vel:", 12, Pal.White(0.74)), VelocityField(value, apply)),
            colorBtn);
        var slider = Ui.Slider(value, 0, 127, v => apply((byte)Math.Clamp(Math.Round(v), 0, 127)), Pal.SystemRed, 1);
        slider.HorizontalAlignment = HorizontalAlignment.Stretch;
        return Ui.VFill(3, top, slider);
    }

    private static void AddLedTab(BitchBoyEngine e, FlexStack col, int selIdx, ControlItem sel)
    {
        var batch = e.SelectedIndices.Count > 1;
        var item = e.Controls[selIdx];

        // Idle velocity
        col.Children.Add(VelocityBlock(e, batch ? "Idle LED (Batch):" : "Idle LED:", batch ? "Idle LED Color (Batch)" : "Idle LED Color",
            item.IdleVelocity, v => ApplyIdleVelocity(e, v)));

        // Pressed velocity
        col.Children.Add(VelocityBlock(e, batch ? "Pressed LED (Batch):" : "Pressed LED:", batch ? "Pressed LED Color (Batch)" : "Pressed LED Color",
            item.ActiveVelocity, v => ApplyPressedVelocity(e, v)));

        // 13 hardware colours
        var dots = Ui.H(4);
        foreach (var vel in QuickColors)
        {
            var v = vel;
            var dot = new Ellipse
            {
                Width = 14,
                Height = 14,
                Fill = LedColor(v).Brush(),
                Stroke = Brushes.White,
                StrokeThickness = item.ActiveVelocity == v ? 2.0 : 0,
                Cursor = Cursors.Hand,
            };
            dot.MouseLeftButtonUp += (_, _) =>
            {
                var targets = Targets(e);
                foreach (var idx in targets.Where(i => e.Controls[i].HasLED))
                    e.Controls[idx].ActiveVelocity = v;
                Notify(e, targets);
                e.SaveCurrentSlot();
                e.Play(SoundEffect.KnobTick);
            };
            dots.Children.Add(dot);
        }
        dots.HorizontalAlignment = HorizontalAlignment.Left;
        var palette = Ui.VFill(3, Ui.TB("Quick Color Palette:", 12, Pal.White(0.76)), dots);
        palette.Margin = new Thickness(0, 2, 0, 0);
        col.Children.Add(palette);

        // Large fill buttons
        Button Fill(string title, int start, int end) =>
            Ui.Btn(Ui.TB(title, 12, Pal.SystemYellow), () => e.SetZoneLEDs(start, end, Selected(e).IdleVelocity));
        var fills = Ui.Box(Ui.H(5, Fill("Fill 8×4", 0, 32), Fill("Fill 1×8", 32, 40), Fill("Fill 3×3", 40, 49), Fill("All 49", 0, 49)),
            Pal.White(0, 0.55), 5, null, 1, Ui.Pad(6, 3.5));
        fills.HorizontalAlignment = HorizontalAlignment.Left;
        col.Children.Add(fills);
    }

    private static FrameworkElement QwertyTab(BitchBoyEngine e, int selIdx)
    {
        var item = e.Controls[selIdx];
        var isQwerty = item.ActionType == ActionType.Qwerty;
        var v = Ui.VFill(5);

        // Mode toggle: MIDI only vs QWERTY active
        var modeFg = isQwerty ? Pal.SystemYellow : Pal.White(0.70);
        var modeBtn = Ui.Btn(Ui.Box(Ui.H(4, Ui.Dot(isQwerty ? Pal.SystemYellow : Pal.White(0.4), 6), Ui.TB(isQwerty ? "QWERTY Active" : "MIDI Pass-Thru", 12, modeFg)),
            isQwerty ? Pal.SystemYellow.WithOpacity(0.2) : Pal.White(1, 0.08), 4, null, 1, Ui.Pad(7, 3.5)), () =>
        {
            var targets = Targets(e);
            var newType = e.Controls[SelIdx(e)].ActionType == ActionType.Qwerty ? ActionType.Passthrough : ActionType.Qwerty;
            foreach (var idx in targets.Where(i => e.Controls[i].HasLED))
            {
                e.Controls[idx].ActionType = newType;
                if (newType == ActionType.Qwerty && e.Controls[idx].QwertySteps.Count == 0)
                    e.Controls[idx].QwertySteps = new List<QwertyStep> { new() { Key = "space" } };
            }
            Notify(e, targets);
            e.SaveCurrentSlot();
            e.Play(SoundEffect.KnobTick);
        });
        v.Children.Add(Ui.H(8, Ui.TB("Key Mode:", 12, Pal.White(0.70)), Ui.Spacer(), modeBtn));

        if (isQwerty)
        {
            var curStep = item.QwertySteps.FirstOrDefault() ?? new QwertyStep { Key = "space" };
            var curKey = curStep.Key;

            // Key picker & live test
            IEnumerable<MenuEntry> KeyMenu()
            {
                yield return MenuEntry.Header("Common Keys");
                foreach (var k in new[] { "space", "return", "escape", "tab", "delete", "up", "down", "left", "right" })
                    yield return MenuEntry.Item(k.ToUpperInvariant(), () => SetQwertyKeyForSelection(e, k));
                yield return MenuEntry.Separator();
                yield return MenuEntry.Header("Function Keys (F1–f24)");
                foreach (var k in Enumerable.Range(1, 24).Select(n => $"f{n}"))
                    yield return MenuEntry.Item(k.ToUpperInvariant(), () => SetQwertyKeyForSelection(e, k));
                yield return MenuEntry.Separator();
                yield return MenuEntry.Header("Letters (A–z)");
                foreach (var k in "abcdefghijklmnopqrstuvwxyz".Select(c => c.ToString()))
                    yield return MenuEntry.Item(k.ToUpperInvariant(), () => SetQwertyKeyForSelection(e, k));
            }
            var menu = Ui.MenuButton(Ui.Box(Ui.H(3, Ui.TB(curKey.ToUpperInvariant(), 12, Pal.SystemYellow), Ui.Icon("chevron.up.chevron.down", 11, Pal.White(0.7))),
                Pal.White(0, 0.65), 4, null, 1, Ui.Pad(6, 3.5)), KeyMenu);

            var keyField = Ui.TextField(item.QwertySteps.FirstOrDefault()?.Key ?? "", val =>
            {
                var clean = val.ToLowerInvariant().Trim(' ', '\t');
                SetQwertyKeyForSelection(e, clean);
            }, "Key", 12);
            keyField.FontWeight = FontWeights.Medium;
            keyField.Width = 48 + 10;
            keyField.Padding = new Thickness(4, 1.5, 4, 1.5);
            keyField.Background = Pal.White(0, 0.65).Brush();
            keyField.BorderBrush = Brushes.Transparent;

            var test = Ui.Btn(Ui.Box(Ui.H(3, Ui.Icon("play.fill", 11, Pal.SystemGreen), Ui.TB("Test", 12, Pal.SystemGreen)),
                Pal.SystemGreen.WithOpacity(0.25), 4, null, 1, Ui.Pad(6, 3)), () =>
            {
                var c = e.Controls[SelIdx(e)];
                if (c.QwertySteps.FirstOrDefault() is { } step)
                    e.TriggerSingleQwerty(step.Key, step.Cmd, step.Shift, step.Alt, step.Ctrl);
            });
            v.Children.Add(Ui.H(5, Ui.TB("Key:", 12, Pal.White(0.70)), menu, keyField, Ui.Spacer(), test));

            // Modifiers row (⌘ is sent as Ctrl on Windows, ⌥ as Alt)
            Button Mod(string title, bool on, Action<QwertyStep> toggle, string tip) =>
                Ui.Btn(Ui.Box(Ui.TB(title, 12, on ? Colors.Black : Pal.White(0.80)), on ? Pal.SystemYellow : Pal.White(1, 0.08), 3.5, null, 1, Ui.Pad(5, 2.5)),
                    () => ToggleQwertyModifierForSelection(e, toggle), tip);
            var mods = Ui.H(4, Ui.TB("Mods:", 12, Pal.White(0.70)),
                Mod("Ctrl", curStep.Cmd, s => s.Cmd = !s.Cmd, "Ctrl (⌘ Cmd on the Mac)"),
                Mod("⇧ Shift", curStep.Shift, s => s.Shift = !s.Shift, "Shift"),
                Mod("Alt", curStep.Alt, s => s.Alt = !s.Alt, "Alt (⌥ Option on the Mac)"),
                Mod("⌃ Ctrl", curStep.Ctrl, s => s.Ctrl = !s.Ctrl, "Control (⌃ Ctrl on the Mac)"));
            v.Children.Add(Fit(mods));

            // Quick shortcut templates row
            Button Tpl(string title, Action act) => Ui.Btn(Ui.TB(title, 12, Pal.SystemYellow), act);
            var templates = Ui.Box(Ui.H(4,
                    Tpl("Space", () => SetQwertyKeyForSelection(e, "space")),
                    Tpl("Return", () => SetQwertyKeyForSelection(e, "return")),
                    Tpl("Esc", () => SetQwertyKeyForSelection(e, "escape")),
                    Tpl("Ctrl+C", () =>
                    {
                        SetQwertyKeyForSelection(e, "c");
                        ToggleQwertyModifierForSelection(e, s => s.Cmd = true);
                    }),
                    Tpl("Ctrl+V", () =>
                    {
                        SetQwertyKeyForSelection(e, "v");
                        ToggleQwertyModifierForSelection(e, s => s.Cmd = true);
                    }),
                    Tpl("Ctrl+Z", () =>
                    {
                        SetQwertyKeyForSelection(e, "z");
                        ToggleQwertyModifierForSelection(e, s => s.Cmd = true);
                    })),
                Pal.White(0, 0.55), 4, null, 1, Ui.Pad(5, 3));
            v.Children.Add(Fit(templates));
        }
        else
        {
            var t = Ui.Wrap("Key acts as standard physical MIDI Note On / Off message.", 12, Pal.White(0.70), FontWeights.Medium, true);
            t.Margin = new Thickness(0, 6, 0, 6);
            v.Children.Add(t);
        }

        return Ui.Box(v, Pal.White(1, 0.04), 5, null, 1, Ui.Pad(6));
    }
}

/// <summary>
/// Rebuilds the inspector when the engine changes, like <see cref="ReactiveHost"/>, but also holds the rebuild while a
/// slider inside it is being dragged (mouse captured) so the drag isn't cut off, and while its name/velocity text box has focus.
/// </summary>
internal sealed class InspectorHost : ContentControl
{
    private readonly INotifyPropertyChanged _source;
    private readonly Func<InspectorHost, UIElement> _build;
    private readonly HashSet<string> _props;
    private readonly List<(INotifyPropertyChanged src, PropertyChangedEventHandler h)> _extra = new();
    private bool _pending;
    private bool _dirty;
    private bool _built;
    private bool _wasUnloaded;

    public Action<string>? OnEngineChange;

    public InspectorHost(INotifyPropertyChanged source, Func<InspectorHost, UIElement> build, params string[] props)
    {
        _source = source;
        _build = build;
        _props = props.ToHashSet();
        Focusable = false;
        ClipToBounds = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Loaded += (_, _) =>
        {
            _source.PropertyChanged -= OnChanged;
            _source.PropertyChanged += OnChanged;
            foreach (var (src, h) in _extra)
            {
                src.PropertyChanged -= h;
                src.PropertyChanged += h;
            }
            if (!_built || _dirty || _wasUnloaded) Rebuild();
            _wasUnloaded = false;
        };
        Unloaded += (_, _) =>
        {
            _wasUnloaded = true;
            _source.PropertyChanged -= OnChanged;
            foreach (var (src, h) in _extra) src.PropertyChanged -= h;
        };
        LostKeyboardFocus += (_, _) =>
        {
            if (_dirty && !IsKeyboardFocusWithin) Schedule();
        };
        AddHandler(Mouse.LostMouseCaptureEvent, new MouseEventHandler((_, _) =>
        {
            if (_dirty) Schedule();
        }), true);
        Rebuild();
    }

    public InspectorHost Also(INotifyPropertyChanged other, params string[] properties)
    {
        var set = properties.ToHashSet();
        PropertyChangedEventHandler h = (_, a) =>
        {
            if (a.PropertyName == null || set.Contains(a.PropertyName)) Schedule();
        };
        _extra.Add((other, h));
        if (IsLoaded) other.PropertyChanged += h;
        return this;
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs a)
    {
        if (a.PropertyName != null) OnEngineChange?.Invoke(a.PropertyName);
        if (a.PropertyName == null || _props.Contains(a.PropertyName)) Schedule();
    }

    public void Schedule()
    {
        if (_pending) return;
        _pending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, Rebuild);
    }

    private void Rebuild()
    {
        _pending = false;
        var typing = IsKeyboardFocusWithin && Keyboard.FocusedElement is TextBox;
        var dragging = Mouse.Captured is Visual v && v != this && IsAncestorOf(v);
        if (_built && (typing || dragging))
        {
            _dirty = true;
            return;
        }
        _dirty = false;
        _built = true;
        Content = _build(this);
    }
}
