using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>Swift leftWingMemorySlotsPanel(isSpotlight:): slot banks, slot pads, slot customizer and the memory deck action bar.</summary>
public static class MemorySlotsModule
{
    private static readonly string[] SlotLetters = { "A", "B", "C", "D", "E", "F", "G", "H" };

    private static readonly (string icon, string label)[] SlotIcons =
    {
        ("music.mic", "LIVE / VOCAL"),
        ("slider.horizontal.3", "DAW MIXER"),
        ("sparkles", "LIGHT SHOW / DMX"),
        ("square.grid.3x3.fill", "STREAM DECK"),
        ("pianokeys", "SYNTH / KEYS"),
        ("waveform.path.ecg", "DRUMS / FX"),
        ("tv.fill", "VJ / RESOLUME"),
        ("cpu.fill", "HARDWARE MACRO"),
        ("bolt.fill", "HIGH ENERGY"),
        ("flame.fill", "FIRE SET"),
    };

    private static readonly byte[] Swatches = { 72, 61, 96, 74, 87, 33, 78, 41, 67, 57, 83, 3 };

    private static int ActiveIdx(BitchBoyEngine e) => Math.Min(Math.Max(0, e.ActiveSlot), Math.Max(0, e.Slots.Count - 1));

    private static Color ActiveSlotColor(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var idx = ActiveIdx(e);
        return idx < e.Slots.Count ? BitchBoyHardwareColor.ColorFor(e.Slots[idx].AccentVelocity) : ctx.Accent;
    }

    public static FrameworkElement Build(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var st = UiState.Shared;
        var s = ctx.Scale;

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        if (!ctx.IsSpotlight)
        {
            var header = ctx.Reactive(() => Header(ctx), nameof(BitchBoyEngine.Slots), nameof(BitchBoyEngine.ActiveSlot));
            header.Margin = new Thickness(0, 0, 0, 6);
            grid.Children.Add(header);
        }

        // Dedicated Bank Switcher Bar
        var bankBar = ctx.Reactive(() => BankBar(ctx, s), nameof(BitchBoyEngine.Slots)).Also(st, nameof(UiState.ActiveMemoryBank));
        bankBar.Margin = new Thickness(0, 0, 0, 6);
        Grid.SetRow(bankBar, 1);
        grid.Children.Add(bankBar);

        // ControlsVersion changes ~20-60×/s under MIDI traffic; only rebuild the pads when what they show changes,
        // so a click on a pad isn't lost to a rebuild between mouse down and up.
        var slotGrid = StudioFx.Keyed(ctx, () => SlotGridKey(ctx), () => SlotGrid(ctx, s),
                nameof(BitchBoyEngine.Slots), nameof(BitchBoyEngine.ActiveSlot), nameof(BitchBoyEngine.ControlsVersion))
            .Also(st, nameof(UiState.ActiveMemoryBank));
        var customizer = ctx.Reactive(() => Customizer(ctx), nameof(BitchBoyEngine.Slots), nameof(BitchBoyEngine.ActiveSlot))
            .Also(st, nameof(UiState.ShowSlotCustomizer), nameof(UiState.IsEditingSlotName));
        var actions = ctx.Reactive(() => ActionBar(ctx), nameof(BitchBoyEngine.Slots), nameof(BitchBoyEngine.ActiveSlot));
        var scroll = Ui.Scroll(Ui.VFill(6, slotGrid, customizer, actions));
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        Grid.SetRow(scroll, 2);
        grid.Children.Add(scroll);

        var card = new Border
        {
            Child = grid,
            Padding = new Thickness(9),
            Background = (ctx.IsSpotlight ? Colors.Transparent : Pal.White(0, 0.46)).Brush(),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(ctx.IsSpotlight ? 0 : 1.2),
            ClipToBounds = true,
        };
        if (!ctx.IsSpotlight)
            StudioFx.Watch(card, e, () => card.BorderBrush = ActiveSlotColor(ctx).WithOpacity(0.75).Brush(),
                nameof(BitchBoyEngine.Slots), nameof(BitchBoyEngine.ActiveSlot));
        return card;
    }

    private static UIElement Header(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var c = ActiveSlotColor(ctx);
        var titleRow = Ui.H(4, Ui.Icon("memorychip.fill", 13, c), Ui.TB("Memory Slots", 13, ctx.HeaderText), Ui.Dot(c, 5));
        titleRow.Background = Brushes.Transparent;
        titleRow.Cursor = Cursors.Hand;
        titleRow.MouseLeftButtonUp += (_, _) => e.ToggleSpotlightModule(StudioModuleID.MemorySlots);
        var row = Ui.H(4, titleRow, Ui.Spacer(2), ctx.HeaderControls());
        return Ui.Box(row, Pal.White(1, 0.04), 5, null, 1, Ui.Pad(4, 2.5)).Stretch();
    }

    private static UIElement BankBar(ModuleContext ctx, double s)
    {
        var e = ctx.Engine;
        var st = UiState.Shared;
        Button BankBtn(string title, int bank)
        {
            var on = st.ActiveMemoryBank == bank;
            var box = Ui.Box(Ui.TB(title, 13 * s, on ? Colors.White : Pal.White(0.75)).Align(HorizontalAlignment.Center),
                on ? ctx.Accent : Pal.White(1, 0.08), 4, null, 1, Ui.Pad(0, 3.5 * s));
            var b = Ui.Btn(box, () =>
            {
                st.ActiveMemoryBank = bank;
                e.Play(SoundEffect.KnobTick);
            });
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            return b.Flex();
        }
        var row = Ui.H(4, BankBtn("Bank A–d", 0), e.Slots.Count > 4 ? BankBtn("Bank E–h", 1) : null);
        row.HorizontalAlignment = HorizontalAlignment.Stretch;
        return row;
    }

    private static (int lo, int hi) BankRange(BitchBoyEngine e)
    {
        var n = e.Slots.Count;
        return UiState.Shared.ActiveMemoryBank == 0 ? (0, Math.Min(4, n)) : (Math.Min(4, n), Math.Min(8, n));
    }

    private static string SlotGridKey(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var (lo, hi) = BankRange(e);
        var sb = new System.Text.StringBuilder();
        sb.Append(UiState.Shared.ActiveMemoryBank).Append('|').Append(ctx.IsExpanded).Append('|').Append(ctx.Scale).Append('|').Append(e.ActiveSlot);
        for (var idx = lo; idx < hi; idx++)
        {
            var slot = e.Slots[idx];
            var source = e.ActiveSlot == idx ? e.Controls : slot.Controls;
            sb.Append('|').Append(slot.Name).Append('/').Append(slot.IconName).Append('/').Append(slot.AccentVelocity)
              .Append('/').Append(source.Take(49).Count(c => c.IdleVelocity > 0))
              .Append('/').Append(source.Count(c => c.ActionType != ActionType.Passthrough));
        }
        return sb.ToString();
    }

    private static UIElement SlotGrid(ModuleContext ctx, double s)
    {
        var e = ctx.Engine;
        var isExp = ctx.IsExpanded;
        var (lo, hi) = BankRange(e);
        var items = new List<UIElement>();
        for (var idx = lo; idx < hi; idx++)
        {
            var i = idx;
            var slot = e.Slots[idx];
            var isSelected = e.ActiveSlot == idx;
            var slotAccent = BitchBoyHardwareColor.ColorFor(slot.AccentVelocity);
            var source = isSelected ? e.Controls : slot.Controls;
            var litCount = source.Take(49).Count(c => c.IdleVelocity > 0);
            var macroCount = source.Count(c => c.ActionType != ActionType.Passthrough);
            var letter = SlotLetters[idx % 8];
            var shortTitle = slot.Name.Replace($"SLOT {letter} // ", "").Replace($"SLOT {letter} ", "");

            var badge = Ui.Box(Ui.TB($"Slot {letter}", 13 * s, isSelected ? Colors.Black : slotAccent),
                isSelected ? slotAccent : Pal.White(1, 0.12), 3, null, 1, Ui.Pad(4.5 * s, 1.5 * s));
            var top = Ui.H(4 * s, badge, Ui.Icon(slot.IconName, 13 * s, isSelected ? Colors.White : slotAccent), Ui.Spacer(),
                Ui.Dot(isSelected ? Pal.SystemGreen : slotAccent.WithOpacity(0.45), 6 * s));
            top.HorizontalAlignment = HorizontalAlignment.Stretch;
            var title = Ui.TB(shortTitle.Length == 0 ? slot.Name : shortTitle, 13 * s, isSelected ? Colors.White : Pal.White(0.85))
                .Align(HorizontalAlignment.Left);
            var stats = Ui.H(4 * s,
                Ui.T($"{litCount} LED", 12 * s, FontWeights.Medium, isSelected ? slotAccent : Pal.White(0.55)),
                Ui.TB("•", 12 * s, Pal.White(0.62)),
                Ui.T($"{macroCount} Act", 12 * s, FontWeights.Medium, macroCount > 0 ? Pal.SystemYellow.WithOpacity(0.9) : Pal.White(0.55)),
                Ui.Spacer());
            stats.HorizontalAlignment = HorizontalAlignment.Stretch;
            var col = Ui.VFill(3 * s, top, title, stats);
            col.VerticalAlignment = VerticalAlignment.Center;
            var box = Ui.Box(col, isSelected ? slotAccent.WithOpacity(0.22) : Pal.White(0, 0.5), 7,
                isSelected ? slotAccent : Pal.White(1, 0.14), isSelected ? 1.5 : 0.8, Ui.Pad(6 * s));
            box.MinHeight = isExp ? 74 : 36;
            var b = Ui.Btn(box, () => e.SelectSlot(i));
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            items.Add(b);
        }
        return Ui.GridOf(2, 6 * s, 6 * s, items);
    }

    private static UIElement Customizer(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var st = UiState.Shared;
        var activeIdx = ActiveIdx(e);
        if (activeIdx >= e.Slots.Count) return new Border();
        var slot = e.Slots[activeIdx];
        var c = ActiveSlotColor(ctx);

        // Cycle Icon Button / Menu
        var iconMenu = Ui.MenuButton(
            Ui.Box(Ui.Icon(slot.IconName, 15, c), Pal.White(1, 0.08), 4, null, 1, null, 20, 20),
            () => SlotIcons.Select(ic => MenuEntry.Item(ic.label, () =>
            {
                if (activeIdx >= e.Slots.Count) return;
                e.Slots[activeIdx].IconName = ic.icon;
                e.SaveCurrentSlot();
            }, ic.icon)));
        iconMenu.Width = 22;

        // Click-to-edit Slot Name
        FrameworkElement nameEl;
        if (st.IsEditingSlotName)
        {
            void Done()
            {
                st.IsEditingSlotName = false;
                Keyboard.ClearFocus();
            }
            var tb = StudioFx.PlainField(slot.Name, v =>
            {
                if (activeIdx >= e.Slots.Count) return;
                e.Slots[activeIdx].Name = v;
                e.SaveCurrentSlot();
            }, "SLOT NAME", 13, FontWeights.SemiBold, Colors.White, Done);
            var row = Ui.H(3, tb.Flex(), Ui.Btn(Ui.Icon("checkmark.circle.fill", 12, c), Done));
            nameEl = Ui.Box(row, Pal.White(0, 0.85), 4, c, 1.2, Ui.Pad(6, 3.5));
            StudioFx.FocusWhenLoaded(tb);
        }
        else
        {
            var row = Ui.H(4, Ui.TB(slot.Name, 13, Colors.White), Ui.Icon("pencil", 12, Pal.White(1, 0.60)), Ui.Spacer());
            var b = Ui.Btn(Ui.Box(row, Pal.White(0, 0.55), 4, c.WithOpacity(0.45), 0.8, Ui.Pad(6, 4)),
                () => st.IsEditingSlotName = true, "Click to rename memory slot");
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            nameEl = b;
        }

        // Toggle Color Swatch Bar
        var show = st.ShowSlotCustomizer;
        var paletteBtn = Ui.Btn(Ui.Box(Ui.Icon(show ? "paintpalette.fill" : "paintpalette", 13, show ? Colors.Black : c),
            show ? c : Pal.White(1, 0.08), 4, null, 1, null, 20, 20), () => st.ShowSlotCustomizer = !st.ShowSlotCustomizer);

        var topRow = Ui.H(5, iconMenu, nameEl.Flex(), paletteBtn);
        topRow.HorizontalAlignment = HorizontalAlignment.Stretch;
        var col = Ui.VFill(4, topRow);

        if (show)
        {
            col.Children.Add(Ui.H(4, Ui.TB($"Color: {BitchBoyHardwareColor.FormattedLabel(slot.AccentVelocity)}", 12, c), Ui.Spacer()).Stretch());
            var swRow = Ui.H(4);
            foreach (var vel in Swatches)
            {
                var v = vel;
                var dot = new System.Windows.Shapes.Ellipse
                {
                    Width = 13,
                    Height = 13,
                    Fill = BitchBoyHardwareColor.ColorFor(v).Brush(),
                    Stroke = Brushes.White,
                    StrokeThickness = slot.AccentVelocity == v ? 1.8 : 0,
                    Cursor = Cursors.Hand,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                dot.MouseLeftButtonUp += (_, _) =>
                {
                    if (activeIdx >= e.Slots.Count) return;
                    e.Slots[activeIdx].AccentVelocity = v;
                    e.SaveCurrentSlot();
                    e.Play(SoundEffect.KnobTick);
                };
                swRow.Children.Add(dot);
            }
            swRow.Children.Add(Ui.Spacer());
            swRow.Children.Add(Ui.Btn(Ui.Box(Ui.TB("Sync 49 LEDs", 12, c), c.WithOpacity(0.25), 3, null, 1, Ui.Pad(5, 2)),
                () => e.SetZoneLEDs(0, 49, e.Slots[ActiveIdx(e)].AccentVelocity)));
            swRow.HorizontalAlignment = HorizontalAlignment.Stretch;
            swRow.Margin = new Thickness(0, 2, 0, 0);
            col.Children.Add(swRow);
        }
        return Ui.Box(col, Pal.White(0, 0.38), 6, null, 1, Ui.Pad(5));
    }

    private static UIElement ActionBar(ModuleContext ctx)
    {
        var e = ctx.Engine;

        FlexStack Lbl(string icon, string text, Color fg) => Ui.H(2, Ui.Icon(icon, 12, fg), Ui.TB(text, 12, fg));

        // Save (Swift: background and foreground are both Color.accentColor)
        var saveRow = Ui.H(2, Ui.Icon("externaldrive.fill.badge.checkmark", 12, Colors.White), Ui.TB("Save", 12, Colors.White));
        saveRow.HorizontalAlignment = HorizontalAlignment.Center;
        var save = Ui.Btn(Ui.Box(saveRow, Pal.SystemAccent, 5, null, 1, Ui.Pad(0, 4.5)), () =>
        {
            e.SaveCurrentSlot();
            e.Play(SoundEffect.PresetSwitch);
            var i = ActiveIdx(e);
            if (i < e.Slots.Count) e.Log($"Saved {e.Slots[i].Name} to internal memory.");
        });
        save.HorizontalAlignment = HorizontalAlignment.Stretch;

        var cloneRow = Ui.H(2, Ui.Icon("doc.on.doc.fill", 13, Colors.White), Ui.TB("Clone", 12, Colors.White));
        cloneRow.HorizontalAlignment = HorizontalAlignment.Center;
        var clone = Ui.MenuButton(Ui.Box(cloneRow, Pal.White(1, 0.1), 5, null, 1, Ui.Pad(0, 4.5)), () =>
        {
            var cur = ActiveIdx(e);
            var list = new List<MenuEntry>();
            for (var t = 0; t < e.Slots.Count; t++)
            {
                if (t == cur) continue;
                var target = t;
                list.Add(MenuEntry.Item($"Clone into Slot {SlotLetters[t % 8]} ({e.Slots[t].Name})", () => e.CloneCurrentSlotTo(target)));
            }
            return list;
        });
        clone.HorizontalAlignment = HorizontalAlignment.Stretch;

        var exp = Ui.Btn(Ui.Box(Lbl("arrow.up.doc.fill", "Exp", ctx.Accent), Pal.White(1, 0.1), 5, null, 1, Ui.Pad(6, 4.5)), () =>
        {
            _ = e.ExportPresetToJSON();
            e.Play(SoundEffect.KeyTap);
        });
        var imp = Ui.Btn(Ui.Box(Lbl("arrow.down.doc.fill", "Imp", Pal.SystemYellow), Pal.White(1, 0.1), 5, null, 1, Ui.Pad(6, 4.5)), () =>
        {
            e.ImportPresetFromClipboard();
            e.Play(SoundEffect.PresetSwitch);
        });
        var reset = Ui.Btn(Ui.Box(Ui.Icon("arrow.counterclockwise", 13, Pal.White(0.92)), Pal.SystemRed, 5, null, 1, Ui.Pad(6, 4.5)),
            e.ResetCurrentSlotToDefault);

        var row = Ui.H(4, save.Flex(), clone.Flex(), exp, imp, reset);
        row.HorizontalAlignment = HorizontalAlignment.Stretch;
        return row;
    }
}
