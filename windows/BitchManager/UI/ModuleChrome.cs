using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>Module frames: header controls, the card container with its resize bar, drop targets, placeholders.</summary>
public static class ModuleChrome
{
    private const string DragFormat = "BitchManager.Module";

    /// <summary>
    /// The card the current drag last entered. WPF raises DragEnter again for every child element the pointer crosses
    /// (and for the rebuilt cards after each live reorder), while SwiftUI's dropEntered fires once per card; without
    /// this, repeated ReorderModuleLive calls on the same target swap the two modules back and forth.
    /// </summary>
    private static StudioModuleID? _lastDragTarget;

    private static void RunModuleDrag(BitchBoyEngine e, DependencyObject source, StudioModuleID m)
    {
        e.DraggingModule = m;
        _lastDragTarget = null;
        try
        {
            DragDrop.DoDragDrop(source, new DataObject(DragFormat, m.RawValue()), DragDropEffects.Move);
        }
        finally
        {
            _lastDragTarget = null;
            e.CommitModuleDrag();
        }
    }

    public static FrameworkElement HeaderControls(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var m = ctx.Module;
        var accent = ctx.Accent;
        var row = Ui.H(3);

        if (!m.IsHardwareModule() && !e.DetachedModules.Contains(m) && e.SpotlightModule != m)
        {
            var handle = Ui.Box(Ui.Icon("line.3.horizontal", 12, Pal.White(0.6)), Pal.White(1, 0.06), 5, null, 1, null, 24, 22);
            handle.Cursor = Cursors.SizeAll;
            handle.Tip("Drag to move this module to another position or column");
            handle.MouseMove += (_, ev) =>
            {
                if (ev.LeftButton != MouseButtonState.Pressed) return;
                RunModuleDrag(e, handle, m);
            };
            row.Children.Add(handle);
        }

        row.Children.Add(Ui.Btn(Ui.Box(Ui.H(2.5, Ui.Icon("arrow.up.and.down", 12, accent), Ui.TB(e.ModuleSizePresetLabel(m), 12, accent)),
                accent.WithOpacity(0.18), 3.5, accent.WithOpacity(0.4), 0.8, Ui.Pad(6, 0), null, 22),
            () => e.CycleModuleSizePreset(m), "Cycle Height: Compact (210) / Standard (340) / Expanded (480)"));

        if (e.CurrentZone(m) == ModuleZone.BottomRack)
        {
            row.Children.Add(Ui.Btn(Ui.Box(Ui.H(2.5, Ui.Icon("arrow.left.and.right", 12, Pal.SystemYellow), Ui.TB(e.ModuleWidthPresetLabel(m), 12, Pal.SystemYellow)),
                    Pal.SystemYellow.WithOpacity(0.18), 3.5, Pal.SystemYellow.WithOpacity(0.4), 0.8, Ui.Pad(6, 0), null, 22),
                () => e.CycleModuleWidthPreset(m), "Cycle Width in Rack: Compact / Half / Wide / Full Console"));
        }

        row.Children.Add(Ui.MenuButton(Ui.Box(Ui.Icon("square.split.bottomrightquarter", 12, Pal.White(0.9)), Pal.White(1, 0.1), 3.5, null, 1, null, 22, 22),
            () => PlacementMenu(e, m), "Move or Resize Module"));

        var spot = e.SpotlightModule == m;
        row.Children.Add(Ui.Btn(Ui.Box(Ui.Icon(spot ? "arrow.down.right.and.arrow.up.left" : "arrow.up.left.and.arrow.down.right", 12, spot ? Colors.White : accent),
                spot ? accent : Pal.White(1, 0.1), 3.5, null, 1, null, 22, 22),
            () => e.ToggleSpotlightModule(m), "Center Module on Screen with Blurred Background"));

        if (!ctx.IsStandalone)
        {
            row.Children.Add(Ui.Btn(Ui.Box(Ui.Icon("macwindow.badge.plus", 13, Pal.White(0.9)), Pal.White(1, 0.12), 4.5, null, 1, null, 28, 22),
                () => e.PopOutModuleToWindow(m), "Pop Out Module Into Its Own Window"));
        }
        return row;
    }

    public static IEnumerable<MenuEntry> PlacementMenu(BitchBoyEngine e, StudioModuleID m)
    {
        var list = new List<MenuEntry>
        {
            MenuEntry.Header("Placement Zone"),
            MenuEntry.Item("Left Wing", () => e.MoveModuleToZone(m, ModuleZone.LeftWing), "sidebar.left"),
            MenuEntry.Item("Right Wing", () => e.MoveModuleToZone(m, ModuleZone.RightWing), "sidebar.right"),
            MenuEntry.Item("Bottom Console Rack", () => e.MoveModuleToZone(m, ModuleZone.BottomRack), "rectangle.bottomthird.inset.filled"),
            MenuEntry.Separator(),
            MenuEntry.Item("Pop Out into Floating Window", () => e.PopOutModuleToWindow(m), "macwindow.badge.plus"),
            MenuEntry.Item("Center in Spotlight", () => e.ToggleSpotlightModule(m), "arrow.up.left.and.arrow.down.right"),
            MenuEntry.Separator(),
            MenuEntry.Header("Reorder in Zone"),
            MenuEntry.Item("Move Up / Left", () => e.MoveModuleWithinZone(m, -1), "arrow.up"),
            MenuEntry.Item("Move Down / Right", () => e.MoveModuleWithinZone(m, 1), "arrow.down"),
            MenuEntry.Separator(),
            MenuEntry.Header("Height Presets"),
            MenuEntry.Item("Compact (210 px)", () => e.SetModuleHeight(m, 210, true)),
            MenuEntry.Item("Standard (340 px)", () => e.SetModuleHeight(m, 340, true)),
            MenuEntry.Item("Expanded (480 px)", () => e.SetModuleHeight(m, 480, true)),
            MenuEntry.Item("Reset to Default", () => e.ResetModuleHeight(m)),
        };
        if (e.CurrentZone(m) == ModuleZone.BottomRack)
        {
            list.Add(MenuEntry.Separator());
            list.Add(MenuEntry.Header("Width Presets (Bottom Rack)"));
            list.Add(MenuEntry.Item("Compact (320 px)", () => e.SetModuleWidth(m, 320, true)));
            list.Add(MenuEntry.Item("Half Rack (435 px)", () => e.SetModuleWidth(m, 435, true)));
            list.Add(MenuEntry.Item("Wide (620 px)", () => e.SetModuleWidth(m, 620, true)));
            list.Add(MenuEntry.Item("Full Console (894 px)", () => e.SetModuleWidth(m, 894, true)));
        }
        return list;
    }

    public static IEnumerable<MenuEntry> ModuleContextMenu(BitchBoyEngine e, StudioModuleID m) => new[]
    {
        MenuEntry.Sub("Move Module To...", new[]
        {
            MenuEntry.Item("Left Wing", () => e.MoveModuleToZone(m, ModuleZone.LeftWing)),
            MenuEntry.Item("Right Wing", () => e.MoveModuleToZone(m, ModuleZone.RightWing)),
            MenuEntry.Item("Bottom Console Rack", () => e.MoveModuleToZone(m, ModuleZone.BottomRack)),
            MenuEntry.Item("Floating Window", () => e.PopOutModuleToWindow(m)),
        }),
        MenuEntry.Sub("Module Height...", new[]
        {
            MenuEntry.Item("Compact (210 px)", () => e.SetModuleHeight(m, 210, true)),
            MenuEntry.Item("Standard (340 px)", () => e.SetModuleHeight(m, 340, true)),
            MenuEntry.Item("Tall (480 px)", () => e.SetModuleHeight(m, 480, true)),
            MenuEntry.Item("Reset to Default", () => e.ResetModuleHeight(m)),
        }),
        MenuEntry.Separator(),
        MenuEntry.Item("Center Module on Screen (Blur Background)", () => e.ToggleSpotlightModule(m), "arrow.up.left.and.arrow.down.right"),
        MenuEntry.Item("Open Module in Own Window", () => e.PopOutModuleToWindow(m), "macwindow.badge.plus"),
        MenuEntry.Separator(),
        MenuEntry.Item(e.IsRearrangingModules ? "Lock Module Layout" : "Rearrange Modules & Spaces", e.ToggleRearrangeModulesMode, "square.grid.2x2.fill"),
        MenuEntry.Item("Reset Module Positions to Default", e.ResetModuleLayout, "arrow.counterclockwise"),
    };

    /// <summary>Swift dynamicModuleContainer: the card that hosts a module in a wing or the bottom rack.</summary>
    public static FrameworkElement Container(BitchBoyEngine e, IConsoleHost host, StudioModuleID mod, ModuleZone zone, double cardWidth)
    {
        var isDetached = e.DetachedModules.Contains(mod);
        var targetHeight = e.ModuleHeight(mod);
        var stack = Ui.VFill(0);
        if (e.IsRearrangingModules) stack.Children.Add(RearrangeActionBar(e, mod, zone).Margin(new Thickness(0, 0, 0, 3)));

        if (isDetached)
        {
            stack.Children.Add(DetachedPlaceholder(e, mod));
        }
        else
        {
            var ctx = new ModuleContext { Engine = e, Module = mod, Host = host };
            var content = ModuleViews.Build(ctx);
            content.Anchor(mod.AnchorID());
            var grid = new Grid { Height = targetHeight, ClipToBounds = true };
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var contentHost = new Border { Child = content, ClipToBounds = true };
            grid.Children.Add(contentHost);
            var bar = ResizeHandleBar(e, mod, zone, grid);
            Grid.SetRow(bar, 1);
            grid.Children.Add(bar);
            var card = new Border
            {
                Child = grid,
                Background = Pal.White(1, 0.035).Brush(),
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true,
            };
            var outline = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                IsHitTestVisible = false,
                BorderBrush = (e.IsRearrangingModules ? Pal.SystemAccent.WithOpacity(0.8) : Pal.White(1, 0.08)).Brush(),
            };
            stack.Children.Add(Ui.ZStack(card, e.IsRearrangingModules ? DashedOutline(Pal.SystemAccent.WithOpacity(0.8), 10, 1, 5, 4) : outline));
        }

        var root = new Border { Child = stack, Width = cardWidth, ClipToBounds = true, Background = Brushes.Transparent };
        root.WithContextMenu(() => ModuleContextMenu(e, mod));
        root.AllowDrop = true;
        root.DragEnter += (_, ev) =>
        {
            if (e.DraggingModule is { } dragged && _lastDragTarget != mod)
            {
                _lastDragTarget = mod;
                e.ReorderModuleLive(dragged, mod);
            }
            ev.Effects = DragDropEffects.Move;
            ev.Handled = true;
        };
        root.DragOver += (_, ev) =>
        {
            ev.Effects = e.DraggingModule != null ? DragDropEffects.Move : DragDropEffects.None;
            ev.Handled = true;
        };
        root.Drop += (_, ev) =>
        {
            e.CommitModuleDrag();
            ev.Handled = true;
        };
        if (e.IsRearrangingModules)
        {
            Point? down = null;
            root.PreviewMouseLeftButtonDown += (_, ev) => down = ev.GetPosition(root);
            root.PreviewMouseMove += (_, ev) =>
            {
                if (down is not { } d || ev.LeftButton != MouseButtonState.Pressed) return;
                var p = ev.GetPosition(root);
                if (Math.Abs(p.X - d.X) < 6 && Math.Abs(p.Y - d.Y) < 6) return;
                down = null;
                RunModuleDrag(e, root, mod);
            };
            root.PreviewMouseLeftButtonUp += (_, _) => down = null;
        }
        return root;
    }

    /// <summary>Makes a panel accept a module dropped into a zone (Swift ZoneDropDelegate).</summary>
    public static void MakeZoneDropTarget(UIElement el, BitchBoyEngine e, ModuleZone zone)
    {
        el.AllowDrop = true;
        el.DragOver += (_, ev) =>
        {
            ev.Effects = e.DraggingModule != null ? DragDropEffects.Move : DragDropEffects.None;
        };
        el.Drop += (_, ev) =>
        {
            if (ev.Handled) return;
            if (e.DraggingModule is { } dragged && !dragged.IsHardwareModule() && e.CurrentZone(dragged) != zone)
                e.MoveModuleToZone(dragged, zone);
            e.CommitModuleDrag();
            ev.Handled = true;
        };
    }

    private static FrameworkElement ResizeHandleBar(BitchBoyEngine e, StudioModuleID mod, ModuleZone zone, Grid card)
    {
        var accent = e.CurrentTheme.AccentPrimary();
        var heightLabel = Ui.TB($"{(int)e.ModuleHeight(mod)} px", 12, accent.WithOpacity(0.95));
        var row = Ui.H(4,
            Ui.TB("↕ Resize", 12, Pal.White(0.7)),
            Ui.Spacer(),
            new Border { Width = 28, Height = 3, CornerRadius = new CornerRadius(1.5), Background = Pal.White(1, 0.22).Brush() },
            Ui.Spacer(),
            zone == ModuleZone.BottomRack
                ? Ui.Btn(Ui.Box(Ui.TB($"Width: {e.ModuleWidthPresetLabel(mod)}", 12, Pal.SystemYellow), Pal.White(1, 0.14), 3, null, 1, Ui.Pad(5, 1.5)),
                    () => e.CycleModuleWidthPreset(mod), "Cycle width preset in Bottom Rack (Compact / Half / Wide / Full)")
                : null,
            heightLabel,
            Ui.Icon("arrow.up.left.and.arrow.down.right", 12, accent));
        var bar = Ui.Box(row, Pal.White(0, 0.75), 0, null, 1, Ui.Pad(8, 3));
        bar.Cursor = Cursors.SizeNS;
        bar.Tip("Drag vertically to dynamically resize module. Double-click to cycle presets (Compact / Standard / Tall).");
        double startY = 0, startH = 0;
        var dragging = false;
        bar.MouseLeftButtonDown += (_, ev) =>
        {
            if (ev.ClickCount == 2)
            {
                e.CycleModuleSizePreset(mod);
                ev.Handled = true;
                return;
            }
            dragging = true;
            startY = ev.GetPosition(null).Y;
            startH = card.Height;
            bar.CaptureMouse();
            ev.Handled = true;
        };
        bar.MouseMove += (_, ev) =>
        {
            if (!dragging) return;
            var scale = e.LastComputedFitScale > 0 ? e.LastComputedFitScale : 1;
            var h = Math.Round(Math.Clamp(startH + (ev.GetPosition(null).Y - startY) / scale, 160, 650));
            card.Height = h;
            heightLabel.Text = $"{(int)h} px";
        };
        void EndResize()
        {
            if (!dragging) return;
            dragging = false;
            bar.ReleaseMouseCapture();
            e.SetModuleHeight(mod, card.Height, true);
        }
        bar.MouseLeftButtonUp += (_, _) => EndResize();
        // Capture can be taken away mid-drag (Alt+Tab, another window); commit instead of resizing on plain hover later.
        bar.LostMouseCapture += (_, _) => EndResize();
        return bar;
    }

    private static FrameworkElement RearrangeActionBar(BitchBoyEngine e, StudioModuleID mod, ModuleZone current)
    {
        Button ZoneBtn(string t, ModuleZone z) => Ui.Btn(Ui.Box(Ui.TB(t, 12, current == z ? Colors.Black : Colors.White),
            current == z ? Pal.SystemYellow : Pal.White(1, 0.12), 3, null, 1, Ui.Pad(4.5, 2)), () => e.MoveModuleToZone(mod, z));
        var accent = e.CurrentTheme.AccentPrimary();
        var row = Ui.H(3,
            Ui.Icon("hand.draw.fill", 12, Pal.SystemYellow),
            Ui.TB("Move:", 12, Pal.SystemYellow),
            Ui.Spacer(2),
            ZoneBtn("⇦ LW", ModuleZone.LeftWing),
            ZoneBtn("⇨ RW", ModuleZone.RightWing),
            ZoneBtn("⇩ Rack", ModuleZone.BottomRack),
            Ui.Btn(Ui.Box(Ui.Icon("macwindow.badge.plus", 12, accent), accent.WithOpacity(0.28), 3.5, null, 1, Ui.Pad(6, 3.5)), () => e.PopOutModuleToWindow(mod)));
        return Ui.Box(row, Pal.White(0, 0.78), 5, Pal.SystemYellow, 0.8, Ui.Pad(5, 2.5));
    }

    public static FrameworkElement DropTargetCard(BitchBoyEngine e, ModuleZone zone)
    {
        var col = Ui.V(4,
            Ui.Icon("plus.circle.dashed", 15, Pal.SystemYellow),
            Ui.TB($"+ Expansion Slot: {zone.DisplayName()}", 12, Pal.SystemYellow),
            Ui.T("Drag module here or tap ⇦ LW / ⇨ RW / ⇩ RACK on any card", 12, null, Pal.White(1, 0.6)));
        var box = Ui.Box(col, Pal.SystemYellow.WithOpacity(0.06), 10, null, 1, Ui.Pad(10, 16));
        var g = Ui.ZStack(box, DashedOutline(Pal.SystemYellow.WithOpacity(0.75), 10, 1.4, 6, 4));
        var b = Ui.Btn(g, () =>
        {
            if (e.DraggingModule is { } d) e.MoveModuleToZone(d, zone);
        });
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        MakeZoneDropTarget(b, e, zone);
        return b;
    }

    public static FrameworkElement DetachedPlaceholder(BitchBoyEngine e, StudioModuleID mod)
    {
        var accent = e.CurrentTheme.AccentPrimary();
        var header = Ui.H(6, Ui.Icon(mod.Icon(), 12, accent), Ui.TB(mod.RawValue(), 12, e.CurrentTheme.HeaderText()), Ui.Spacer(),
            Ui.Box(Ui.TB("Popped Out", 12, accent), accent.WithOpacity(0.22), 4, null, 1, Ui.Pad(6, 2.5)));
        var inner = Ui.V(6,
            Ui.Icon("macwindow.on.rectangle", 22, accent.WithOpacity(0.85)),
            Ui.TB("Active in Floating Window", 12, Colors.White),
            Ui.H(6,
                Ui.SmallBtn("Focus Window", () => e.PopOutModuleToWindow(mod), Pal.White(1, 0.12), Colors.White, "macwindow"),
                Ui.SmallBtn("Dock Back Here", () => e.DockModuleBackFromWindow(mod), accent, Colors.White, "arrow.down.left.square.fill")));
        var innerBox = Ui.Box(inner, Pal.White(0, 0.35), 8, null, 1, Ui.Pad(0, 12)).Stretch();
        var content = Ui.VFill(8, header, innerBox);
        return Ui.ZStack(Ui.Box(content, Pal.White(0, 0.42), 12, null, 1, Ui.Pad(10)), DashedOutline(accent.WithOpacity(0.65), 12, 1.2, 5, 4));
    }

    public static System.Windows.Shapes.Rectangle DashedOutline(Color c, double radius, double width, double dash, double gap) => new()
    {
        RadiusX = radius,
        RadiusY = radius,
        Stroke = c.Brush(),
        StrokeThickness = width,
        StrokeDashArray = new DoubleCollection { dash / width, gap / width },
        IsHitTestVisible = false,
    };
}
