using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>Base for the drawn hardware controls: keeps itself in sync with one control of the engine.</summary>
public abstract class HardwareControlView : FrameworkElement
{
    protected readonly BitchBoyEngine Engine;
    protected readonly int Index;
    protected bool Hovered;

    protected HardwareControlView(BitchBoyEngine engine, int index)
    {
        Engine = engine;
        Index = index;
        Focusable = false;
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
        MouseEnter += (_, _) => { Hovered = true; InvalidateVisual(); };
        MouseLeave += (_, _) => { Hovered = false; InvalidateVisual(); };
        ToolTipService.SetInitialShowDelay(this, 700);
    }

    protected ControlItem Item => Index < Engine.Controls.Count ? Engine.Controls[Index] : Engine.Controls[0];
    protected bool IsSelected => Engine.SelectedIndex == Index || Engine.SelectedIndices.Contains(Index);

    protected virtual void Attach()
    {
        // Loaded can fire again without Unloaded when an element is re-parented; never subscribe twice.
        Detach();
        Engine.ControlChanged += OnControlChanged;
        Engine.PropertyChanged += OnEnginePropertyChanged;
        InvalidateVisual();
    }

    protected virtual void Detach()
    {
        Engine.ControlChanged -= OnControlChanged;
        Engine.PropertyChanged -= OnEnginePropertyChanged;
    }

    private void OnControlChanged(int i)
    {
        if (i == -1 || i == Index) Refresh();
    }

    private void OnEnginePropertyChanged(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BitchBoyEngine.SelectedIndex) or nameof(BitchBoyEngine.SelectedIndices) or nameof(BitchBoyEngine.Controls))
            Refresh();
    }

    protected virtual void Refresh() => InvalidateVisual();

    // ----- Drawing helpers ---------------------------------------------------------------------

    protected static readonly Typeface Regular = new(Ui.Sans, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    protected static readonly Typeface Medium = new(Ui.Sans, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
    protected static readonly Typeface Semibold = new(Ui.Sans, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    protected static readonly Typeface IconFace = new(Icons.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    protected FormattedText Text(string s, double size, Typeface face, Color c) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, c.Brush(), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    /// <summary>Draws text centred on (cx, y-top); shrinks it (down to 60%) to fit maxWidth like minimumScaleFactor.</summary>
    protected void DrawCentered(DrawingContext dc, string s, double size, Typeface face, Color c, double cx, double top, double maxWidth, double minScale = 0.6)
    {
        var ft = Text(s, size, face, c);
        var scale = ft.WidthIncludingTrailingWhitespace > maxWidth ? Math.Max(minScale, maxWidth / ft.WidthIncludingTrailingWhitespace) : 1;
        if (scale < 1)
        {
            ft = Text(s, size * scale, face, c);
            if (ft.WidthIncludingTrailingWhitespace > maxWidth)
            {
                ft.MaxTextWidth = Math.Max(1, maxWidth);
                ft.Trimming = TextTrimming.CharacterEllipsis;
                ft.MaxLineCount = 1;
            }
        }
        var w = Math.Min(maxWidth, ft.WidthIncludingTrailingWhitespace);
        dc.DrawText(ft, new Point(cx - w / 2, top + (size - size * scale) / 2));
    }

    protected static Brush B(Color c) => c.Brush();
}

/// <summary>A BitchBoy key with its LED (HardwareKeyCap + LiveLEDKeyCap).</summary>
public sealed class KeyCapView : HardwareControlView
{
    private readonly LEDCell _cell;

    public KeyCapView(BitchBoyEngine engine, int index, double width = 52, double height = 45) : base(engine, index)
    {
        _cell = engine.LedDisplay.Cell(index);
        Width = width;
        Height = height;
        Cursor = Cursors.Hand;
    }

    protected override void Attach()
    {
        base.Attach();
        _cell.PropertyChanged -= OnCell;
        _cell.PropertyChanged += OnCell;
    }

    protected override void Detach()
    {
        base.Detach();
        _cell.PropertyChanged -= OnCell;
    }

    private void OnCell(object? s, PropertyChangedEventArgs e) => InvalidateVisual();

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Keyboard.ClearFocus();
        UiState.Shared.IsEditingNameBox = false;
        Engine.HandleKeyPressWithModifiers(Index, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        e.Handled = true;
    }

    private static string ActionIcon(ActionType t) => t switch
    {
        ActionType.Passthrough => "pianokeys",
        ActionType.Qwerty => "command",
        ActionType.Osc => "antenna.radiowaves.left.and.right",
        ActionType.AppleScript => "applescript",
        ActionType.Msc => "dot.radiowaves.left.and.right",
        ActionType.ArtNet => "lightbulb",
        ActionType.Sacn => "wave.3.right",
        _ => "pianokeys",
    };

    public static string KeyDisplay(QwertyStep step)
    {
        var mod = (step.Cmd ? "Ctrl+" : "") + (step.Ctrl && !step.Cmd ? "Ctrl+" : "") + (step.Shift ? "⇧" : "") + (step.Alt ? "Alt+" : "");
        var key = step.Key.ToLowerInvariant() switch
        {
            "space" => "␣",
            "return" or "enter" => "↵",
            "escape" or "esc" => "esc",
            "tab" => "⇥",
            "delete" or "backspace" => "⌫",
            "up" => "↑",
            "down" => "↓",
            "left" => "←",
            "right" => "→",
            _ => step.Key.ToUpperInvariant(),
        };
        return mod + key;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var item = Item;
        var w = ActualWidth;
        var h = ActualHeight;
        var vel = _cell.Velocity;
        var lit = vel > 0;
        var color = BitchBoyHardwareColor.ColorFor(vel);
        var pressed = item.IsPressed;
        var s = pressed ? 0.97 : 1.0;
        dc.PushTransform(new ScaleTransform(s, s, w / 2, h / 2));
        var rect = new Rect(0, 0, w, h);
        dc.DrawRoundedRectangle(B(Pal.White(pressed ? 0.21 : 0.165)), null, rect, 7, 7);
        if (lit) dc.DrawRoundedRectangle(B(color.WithOpacity(0.14)), null, rect, 7, 7);
        var sel = IsSelected;
        var strokeW = sel ? 1.5 : 1;
        var stroke = sel ? Pal.SystemAccent : Pal.White(1, Hovered ? 0.22 : 0.07);
        dc.DrawRoundedRectangle(null, new Pen(B(stroke), strokeW), new Rect(strokeW / 2, strokeW / 2, w - strokeW, h - strokeW), 7, 7);

        if (item.ActionType != ActionType.Passthrough && item.ActionType != ActionType.Qwerty)
        {
            var ic = Text(Icons.Glyph(ActionIcon(item.ActionType)), 8, IconFace, Pal.White(0.5));
            dc.DrawText(ic, new Point(4, 4));
        }
        if (lit) dc.DrawEllipse(B(color), null, new Point(w - 4 - 3, 4 + 3), 3, 3);

        var name = string.IsNullOrEmpty(item.CustomName) ? item.Label : item.CustomName;
        var top = 7 + (h - 7 - 30) / 2;
        DrawCentered(dc, name, 12, Medium, Pal.White(0.94), w / 2, top, w - 12);
        if (item.ActionType == ActionType.Qwerty && item.QwertySteps.Count > 0)
        {
            var label = KeyDisplay(item.QwertySteps[0]);
            var ft = Text(label, 10, Medium, Pal.White(0.88));
            var maxW = w - 12;
            var sc = ft.Width + 8 > maxW ? Math.Max(0.6, maxW / (ft.Width + 8)) : 1;
            if (sc < 1) ft = Text(label, 10 * sc, Medium, Pal.White(0.88));
            var bw = Math.Min(maxW, ft.Width + 8);
            var by = top + 16;
            dc.DrawRoundedRectangle(B(Pal.White(1, 0.10)), null, new Rect(w / 2 - bw / 2, by, bw, 14), 3, 3);
            if (ft.Width > bw - 8)
            {
                ft.MaxTextWidth = Math.Max(1, bw - 8);
                ft.Trimming = TextTrimming.CharacterEllipsis;
                ft.MaxLineCount = 1;
            }
            dc.DrawText(ft, new Point(w / 2 - Math.Min(ft.Width, bw - 8) / 2, by + (14 - ft.Height) / 2));
        }
        else
        {
            DrawCentered(dc, item.Number.ToString(), 10, Regular, Pal.White(0.5), w / 2, top + 16, w - 12);
        }
        dc.Pop();
    }
}

/// <summary>Drag-tracking helper shared by faders and knobs (dragValue / releaseDragValue in Swift).</summary>
public abstract class ValueControlView : HardwareControlView
{
    protected byte? DragValue;
    protected bool Dragging;
    private byte? _lastSent;

    protected ValueControlView(BitchBoyEngine engine, int index) : base(engine, index)
    {
        Cursor = Cursors.Hand;
    }

    protected byte Shown => DragValue ?? Engine.LatestLiveValue(Index);

    protected override void Attach()
    {
        base.Attach();
        Engine.LiveValueChanged -= OnLive;
        Engine.LiveValueChanged += OnLive;
    }

    protected override void Detach()
    {
        base.Detach();
        Engine.LiveValueChanged -= OnLive;
    }

    private void OnLive(int i, byte v)
    {
        if (i == Index && !Dragging) InvalidateVisual();
    }

    protected void Select()
    {
        Keyboard.ClearFocus();
        if (Engine.SelectedIndex != Index) Engine.SelectedIndex = Index;
    }

    protected void Send(byte v)
    {
        if (v == _lastSent || v == Shown) return;
        _lastSent = v;
        DragValue = v;
        InvalidateVisual();
        Engine.SetControlLiveValue(Index, v);
    }

    protected void SetDirect(byte v)
    {
        DragValue = null;
        Engine.SetControlLiveValue(Index, v);
        InvalidateVisual();
    }

    protected void EndDrag()
    {
        Dragging = false;
        _lastSent = null;
        ReleaseMouseCapture();
        Engine.After(120, () =>
        {
            if (!Dragging)
            {
                DragValue = null;
                InvalidateVisual();
            }
        });
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (Dragging) EndDrag();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if (Dragging) EndDrag();
    }
}

/// <summary>Channel fader (HardwareVerticalFader): label, dB readout, scale, track and cap.</summary>
public sealed class VerticalFaderView : ValueControlView
{
    private const double CapH = 20;
    private const double TrackTop = 41;
    private double TrackHeight => Math.Max(60, ActualHeight - 62);

    public VerticalFaderView(BitchBoyEngine engine, int index, double width = 52, double height = 210) : base(engine, index)
    {
        Width = width;
        Height = height;
    }

    private string DbReadout
    {
        get
        {
            var v = Shown;
            if (v == 0) return "-∞ dB";
            if (v >= 126) return "+6.0 dB";
            var db = 20.0 * Math.Log10(Math.Max(0.01, v / 100.0));
            return Math.Min(6.0, db).ToString("+0.0;-0.0;+0.0", CultureInfo.InvariantCulture) + " dB";
        }
    }

    private void SetFromY(double y)
    {
        var travel = Math.Max(10, TrackHeight - CapH);
        var clampedY = Math.Min(Math.Max(0, y - TrackTop - CapH / 2), travel);
        var fraction = travel > 0 ? 1.0 - clampedY / travel : 0;
        byte v = clampedY <= 0.5 ? (byte)127 : clampedY >= travel - 0.5 ? (byte)0 : (byte)Math.Clamp((int)Math.Round(fraction * 127.0, MidpointRounding.AwayFromZero), 0, 127);
        Send(v);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ClickCount == 2)
        {
            SetDirect(Shown == 100 ? (byte)0 : (byte)100);
            return;
        }
        var p = e.GetPosition(this);
        Select();
        if (p.Y >= TrackTop && p.Y <= TrackTop + TrackHeight)
        {
            Dragging = true;
            CaptureMouse();
            SetFromY(p.Y);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (Dragging) SetFromY(e.GetPosition(this).Y);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var item = Item;
        var sel = Engine.SelectedIndex == Index;
        var w = ActualWidth;
        var h = ActualHeight;
        var rect = new Rect(0, 0, w, h);
        dc.DrawRoundedRectangle(B(Pal.White(1, sel ? 0.06 : 0.025)), new Pen(B(sel ? Pal.SystemAccent.WithOpacity(0.6) : Pal.White(1, 0.05)), 1), new Rect(0.5, 0.5, w - 1, h - 1), 8, 8);
        var v = Shown;
        DrawCentered(dc, item.Label, 12, Semibold, sel ? Pal.SystemAccent : Pal.White(0.90), w / 2, 6, w - 4, 0.7);
        DrawCentered(dc, DbReadout, 11, Regular, Pal.White(0.50), w / 2, 22, w - 4, 0.8);

        var th = TrackHeight;
        var travel = Math.Max(10, th - CapH);
        var norm = v / 127.0;
        var groupW = 17 + 2 + 26;
        var gx = (w - groupW) / 2;
        // Scale markings
        string[] marks = { "+6", "0", "-6", "-12", "-24", "-∞" };
        var markTop = TrackTop + 6;
        var markSpan = th - 12 - 13;
        for (var i = 0; i < marks.Length; i++)
        {
            var bold = marks[i] == "0";
            var ft = Text(marks[i], bold ? 10 : 10, bold ? Semibold : Regular, Pal.White(bold ? 0.70 : 0.38));
            if (ft.Width > 17) ft = Text(marks[i], 10 * 17 / ft.Width, bold ? Semibold : Regular, Pal.White(bold ? 0.70 : 0.38));
            dc.DrawText(ft, new Point(gx + 17 - ft.Width, markTop + markSpan * i / (marks.Length - 1)));
        }
        var tx = gx + 19 + 13;
        dc.DrawRoundedRectangle(B(Pal.White(1, 0.08)), null, new Rect(tx - 2, TrackTop, 4, th), 2, 2);
        var fillH = Math.Max(0, norm * th);
        dc.DrawRoundedRectangle(B(sel ? Pal.SystemAccent : Pal.White(0.55)), null, new Rect(tx - 2, TrackTop + th - fillH, 4, fillH), 2, 2);
        var capY = TrackTop + (1.0 - norm) * travel;
        var capRect = new Rect(tx - 12, capY, 24, CapH);
        dc.DrawRoundedRectangle(B(Pal.White(0, 0.35)), null, new Rect(capRect.X, capRect.Y + 1, capRect.Width, capRect.Height), 4, 4);
        dc.DrawRoundedRectangle(B(Pal.White(Dragging ? 0.95 : 0.86)), null, capRect, 4, 4);
        dc.DrawRectangle(B(Pal.White(0.35)), null, new Rect(tx - 7, capY + CapH / 2 - 0.5, 14, 1));

        var cc = Text($"CC{item.Number}", 11, Medium, Pal.White(0.45));
        var val = Text(v.ToString(), 11, Medium, Pal.White(0.85));
        var total = cc.Width + 3 + val.Width;
        var sc = total > w - 4 ? (w - 4) / total : 1;
        if (sc < 1)
        {
            cc = Text($"CC{item.Number}", 11 * sc, Medium, Pal.White(0.45));
            val = Text(v.ToString(), 11 * sc, Medium, Pal.White(0.85));
            total = cc.Width + 3 + val.Width;
        }
        var fy = h - 4 - 2 - cc.Height;
        dc.DrawText(cc, new Point(w / 2 - total / 2, fy));
        dc.DrawText(val, new Point(w / 2 - total / 2 + cc.Width + 3, fy));
        ToolTip = $"{item.Label} CC{item.Number}: {v} ({DbReadout}) - Double-click for Unity (100) / 0";
    }
}

/// <summary>Crossfader-style horizontal fader (HardwareHorizontalFader).</summary>
public sealed class HorizontalFaderView : ValueControlView
{
    private const double CapW = 20;
    private const double TrackX = 6 + 34 + 8;
    private double TrackW => Math.Max(30, ActualWidth - TrackX - 8 - 52 - 6);

    public HorizontalFaderView(BitchBoyEngine engine, int index) : base(engine, index)
    {
        Height = 32;
        HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    protected override Size MeasureOverride(Size availableSize) => new(double.IsInfinity(availableSize.Width) ? 264 : availableSize.Width, 32);

    private void SetFromX(double x)
    {
        var travel = Math.Max(10, TrackW - CapW);
        var clampedX = Math.Min(Math.Max(0, x - TrackX - CapW / 2), travel);
        var fraction = travel > 0 ? clampedX / travel : 0;
        byte v = clampedX >= travel - 0.5 ? (byte)127 : clampedX <= 0.5 ? (byte)0 : (byte)Math.Clamp((int)Math.Round(fraction * 127.0, MidpointRounding.AwayFromZero), 0, 127);
        Send(v);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ClickCount == 2)
        {
            SetDirect(0);
            return;
        }
        var p = e.GetPosition(this);
        Select();
        if (p.X >= TrackX && p.X <= TrackX + TrackW)
        {
            Dragging = true;
            CaptureMouse();
            SetFromX(p.X);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (Dragging) SetFromX(e.GetPosition(this).X);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var item = Item;
        var sel = Engine.SelectedIndex == Index;
        var w = ActualWidth;
        var h = ActualHeight;
        dc.DrawRoundedRectangle(B(Pal.White(1, sel ? 0.06 : 0.025)), new Pen(B(sel ? Pal.SystemAccent.WithOpacity(0.6) : Pal.White(1, 0.05)), 1), new Rect(0.5, 0.5, w - 1, h - 1), 8, 8);
        DrawCentered(dc, item.Label, 12, Semibold, sel ? Pal.SystemAccent : Pal.White(0.90), 6 + 17, h / 2 - 8, 34, 0.7);
        var v = Shown;
        var tw = TrackW;
        var travel = Math.Max(10, tw - CapW);
        var norm = v / 127.0;
        var cy = h / 2;
        dc.DrawRoundedRectangle(B(Pal.White(1, 0.08)), null, new Rect(TrackX, cy - 2, tw, 4), 2, 2);
        dc.DrawRoundedRectangle(B(sel ? Pal.SystemAccent : Pal.White(0.55)), null, new Rect(TrackX, cy - 2, Math.Max(0, norm * tw), 4), 2, 2);
        var capX = TrackX + norm * travel;
        var cap = new Rect(capX, cy - 11, CapW, 22);
        dc.DrawRoundedRectangle(B(Pal.White(0, 0.35)), null, new Rect(cap.X, cap.Y + 1, cap.Width, cap.Height), 4, 4);
        dc.DrawRoundedRectangle(B(Pal.White(Dragging ? 0.95 : 0.86)), null, cap, 4, 4);
        dc.DrawRectangle(B(Pal.White(0.35)), null, new Rect(capX + CapW / 2 - 0.5, cy - 6, 1, 12));
        var cc = Text($"CC{item.Number}", 11, Medium, Pal.White(0.45));
        var val = Text(v.ToString(), 11, Medium, Pal.White(0.85));
        var right = w - 6;
        dc.DrawText(val, new Point(right - val.Width, cy - val.Height / 2));
        dc.DrawText(cc, new Point(right - val.Width - 3 - cc.Width, cy - cc.Height / 2));
        ToolTip = $"{item.Label} CC{item.Number}: {v} (Double-click to reset 0)";
    }
}

/// <summary>Rotary encoder with a 270° value arc (HardwareKnob).</summary>
public sealed class KnobView : ValueControlView
{
    private double _dragStartY;
    private double _dragInitial;

    public KnobView(BitchBoyEngine engine, int index) : base(engine, index)
    {
        Width = 62;
        Height = 66;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ClickCount == 2)
        {
            SetDirect(64);
            return;
        }
        Select();
        var p = e.GetPosition(this);
        if (p.Y <= 48)
        {
            Dragging = true;
            CaptureMouse();
            _dragStartY = p.Y;
            _dragInitial = Shown / 127.0;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!Dragging) return;
        var delta = -(e.GetPosition(this).Y - _dragStartY) / 140.0;
        var clamped = Math.Clamp(_dragInitial + delta, 0, 1);
        var v = (byte)Math.Round(clamped * 127.0, MidpointRounding.AwayFromZero);
        if (v != Shown)
        {
            DragValue = v;
            InvalidateVisual();
            Engine.SetControlLiveValue(Index, v);
        }
    }

    private static Geometry Arc(Point c, double r, double fromDeg, double sweepDeg)
    {
        Point P(double deg) => new(c.X + r * Math.Cos(deg * Math.PI / 180), c.Y + r * Math.Sin(deg * Math.PI / 180));
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(P(fromDeg), false, false);
            ctx.ArcTo(P(fromDeg + sweepDeg), new Size(r, r), 0, sweepDeg > 180, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        return g;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var item = Item;
        var sel = Engine.SelectedIndex == Index;
        var w = ActualWidth;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, ActualHeight));
        var v = Shown;
        var c = new Point(w / 2, 2 + 22);
        var bg = new Pen(B(Pal.White(1, 0.08)), 2.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawGeometry(null, bg, Arc(c, 20, 135, 270));
        var frac = v / 127.0;
        if (frac > 0.001)
        {
            var fg = new Pen(B(sel ? Pal.SystemAccent : Pal.White(0.60)), 2.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawGeometry(null, fg, Arc(c, 20, 135, 270 * frac));
        }
        dc.DrawEllipse(B(Pal.White(0, 0.35)), null, new Point(c.X, c.Y + 1), 15, 15);
        dc.DrawEllipse(B(Pal.White(0.20)), new Pen(B(Pal.White(1, 0.08)), 1), c, 15, 15);
        var angle = frac * 270.0 - 135.0;
        dc.PushTransform(new RotateTransform(angle, c.X, c.Y));
        dc.DrawRoundedRectangle(B(Pal.White(0.92)), null, new Rect(c.X - 1, c.Y - 9 - 4, 2, 8), 1, 1);
        dc.Pop();
        var label = Text(item.Label, 12, Semibold, sel ? Pal.SystemAccent : Pal.White(0.88));
        var cc = Text($"CC{item.Number}", 11, Regular, Pal.White(0.45));
        var total = label.Width + 3 + cc.Width;
        if (total > w)
        {
            var s = w / total;
            label = Text(item.Label, 12 * s, Semibold, sel ? Pal.SystemAccent : Pal.White(0.88));
            cc = Text($"CC{item.Number}", 11 * s, Regular, Pal.White(0.45));
            total = label.Width + 3 + cc.Width;
        }
        var y = 2 + 44 + 4;
        dc.DrawText(label, new Point(w / 2 - total / 2, y));
        dc.DrawText(cc, new Point(w / 2 - total / 2 + label.Width + 3, y + (label.Height - cc.Height) / 2));
        ToolTip = $"{item.Label} CC{item.Number}: {v} (Double-click to center 64)";
    }
}
