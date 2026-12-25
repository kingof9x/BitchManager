using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>
/// Show Control studio (Swift showControlStudioPanel and its sub-views): the OSC studio (key &amp; fader mapping matrix and
/// manual packet tester) and the hardware feedback tab, plus the MSC / Art-Net / sACN panels the Mac file also defines.
/// </summary>
public static class ShowControlModule
{
    public static FrameworkElement Build(ModuleContext ctx)
    {
        var e = ctx.Engine;

        UIElement? header = ctx.StandardHeader("dot.radiowaves.left.and.right", "Show Control", Pal.SystemGreen);

        // Sub-Tab Switcher: OSC STUDIO & HARDWARE FEEDBACK
        var tabs = ctx.Reactive(() => Ui.H(3,
                ctx.TabButton("OSC Studio", e.ShowControlSubTab != "FEEDBACK", () => e.ShowControlSubTab = "OSC"),
                ctx.TabButton("Feedback", e.ShowControlSubTab == "FEEDBACK", () => e.ShowControlSubTab = "FEEDBACK")).Stretch(),
            nameof(BitchBoyEngine.ShowControlSubTab));

        var body = ctx.Reactive(() => e.ShowControlSubTab == "FEEDBACK" ? FeedbackContent(ctx) : UnifiedOSCContent(ctx),
            nameof(BitchBoyEngine.ShowControlSubTab));
        body.VerticalContentAlignment = VerticalAlignment.Top;
        var scroll = Ui.Scroll(body);
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        scroll.VerticalAlignment = VerticalAlignment.Stretch;

        var col = Ui.VFill(7, header, tabs, scroll.Flex());
        col.VerticalAlignment = VerticalAlignment.Stretch;
        var card = ctx.Card(col);
        card.VerticalAlignment = VerticalAlignment.Stretch;
        return card;
    }

    // ----- Shared little pieces ----------------------------------------------------------------

    private static readonly Color FieldLabel = Pal.White(0.74);

    private static TextBlock Lbl(string text, double size = 12, Color? color = null) => Ui.T(text, size, FontWeights.Medium, color ?? FieldLabel);

    /// <summary>Swift TextField(...).textFieldStyle(.plain) on a black rounded background.</summary>
    private static TextBox Field(string value, Action<string> onChange, string placeholder, double size, double vPad = 3, double hPad = 4,
        double bg = 0.5, double radius = 4, bool mono = false, bool commitOnEnterOnly = false)
    {
        var tb = Ui.TextField(value, onChange, placeholder, size, mono, commitOnEnterOnly);
        tb.Background = Pal.White(0, bg).Brush();
        tb.BorderThickness = new Thickness(0);
        tb.Padding = new Thickness(hPad, vPad, hPad, vPad);
        return tb;
    }

    /// <summary>Swift TextField(value:formatter: NumberFormatter()) — commits a number on Enter / focus loss.</summary>
    private static TextBox NumField<T>(T value, Func<string, T?> parse, Action<T> set, string placeholder, double size, double vPad = 3,
        double hPad = 4, double bg = 0.5, double radius = 4, bool mono = false) where T : struct
    {
        TextBox? tb = null;
        tb = Field(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "", s =>
        {
            if (parse(s.Trim()) is { } v) set(v);
            else if (tb != null) tb.Text = Convert.ToString(value, CultureInfo.InvariantCulture);
        }, placeholder, size, vPad, hPad, bg, radius, mono, commitOnEnterOnly: true);
        return tb;
    }

    private static FlexStack LabeledField(string label, UIElement field, double spacing = 1, double labelSize = 12, Color? labelColor = null) =>
        Ui.VFill(spacing, Lbl(label, labelSize, labelColor), field);

    /// <summary>macOS checkbox toggle (.toggleStyle(.checkbox)): a small square box followed by the label.</summary>
    private static Button Checkbox(bool isOn, Action<bool> set, UIElement label)
    {
        var box = Ui.Box(isOn ? Ui.Icon("checkmark", 9, Colors.White) : null, isOn ? Pal.SystemAccent : Pal.White(1, 0.10), 3,
            isOn ? null : Pal.White(1, 0.28), 1, null, 14, 14);
        box.VerticalAlignment = VerticalAlignment.Top;
        box.Margin = new Thickness(0, 2, 0, 0);
        if (label is FrameworkElement fe) fe.Flex();
        var row = Ui.H(6, box, label);
        var b = Ui.Btn(row, () => set(!isOn));
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        return b;
    }

    private static FlexStack TwoLines(string title, Color titleColor, string subtitle, bool monoSubtitle)
    {
        var v = Ui.VFill(1, Ui.TB(title, 13, titleColor), Ui.Wrap(subtitle, 12, Pal.White(0.74), mono: monoSubtitle));
        return v;
    }

    private static Border Panel(UIElement content, double pad = 6, double bg = 0.45, double radius = 6) =>
        Ui.Box(content, Pal.White(0, bg), radius, null, 1, Ui.Pad(pad));

    private static Button FullWidthBtn(UIElement content, Color fill, Action act, double vPad, double radius = 4, Color? stroke = null)
    {
        if (content is FrameworkElement fe) fe.HorizontalAlignment = HorizontalAlignment.Center;
        var b = Ui.Btn(Ui.Box(content, fill, radius, stroke, 1, Ui.Pad(0, vPad)), act);
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        return b;
    }

    private static ushort? ParseUShort(string s) => ushort.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;
    private static byte? ParseByte(string s) => byte.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;
    private static double? ParseDouble(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;

    // ----- MIDI Show Control (Swift showControlMSCContent) -------------------------------------

    public static FrameworkElement MSCContent(ModuleContext ctx)
    {
        var e = ctx.Engine;

        // Virtual Destination Status Box (Matching QLab Screenshot)
        var status = ctx.Reactive(() =>
        {
            var top = Ui.H(4,
                Ui.Icon("checkmark.seal.fill", 15, Pal.SystemGreen),
                Ui.TB("Patch 1 - BitchBoy (BLOCK SYSTEM)", 13, Colors.White),
                Ui.Spacer(),
                Ui.TB($"DEV: {(e.MscDeviceID == 127 ? "ALL" : e.MscDeviceID.ToString())}", 13, ctx.Accent));
            var auto = Checkbox(e.MscAutoTriggerOnInbound, v => e.MscAutoTriggerOnInbound = v,
                Ui.Wrap("Auto-Trigger Presets on Inbound MSC (GO / STOP / LOAD)", 13, Pal.White(0.85), FontWeights.Medium));
            auto.Margin = new Thickness(0, 2, 0, 0);
            return Ui.Box(Ui.VFill(3, top,
                    Ui.Wrap("MIDI destination online • Auto-discovered by QLab, EOS, and GrandMA", 12, Pal.White(0.74)),
                    auto),
                Pal.White(0.12, 0.85), 6, Pal.SystemAccent.WithOpacity(0.4), 1, Ui.Pad(6));
        }, nameof(BitchBoyEngine.MscDeviceID), nameof(BitchBoyEngine.MscAutoTriggerOnInbound));

        // MSC Transmitter Parameters
        var transmitter = ctx.Reactive(() =>
        {
            var devOptions = new List<(byte, string)> { (1, "1 (Default)") };
            for (var id = 0; id < 16; id++)
                if (id != 1) devOptions.Add(((byte)id, $"{id}"));
            devOptions.Add((127, "127 (All Broadcast)"));
            var dev = LabeledField("Device ID:", Ui.Picker(devOptions, e.MscDeviceID, v => e.MscDeviceID = v, 11).Align(HorizontalAlignment.Left));
            var fmt = LabeledField("Format:", Ui.Picker(Enum.GetValues<MSCCommandFormat>().Select(f => (f, f.Label())), e.MscCommandFormat,
                v => e.MscCommandFormat = v, 11).Align(HorizontalAlignment.Left));

            var cue = LabeledField("Cue #:", Field(e.MscCueNumber, v => e.MscCueNumber = v, "e.g. 1.0", 13));
            var list = LabeledField("Cue List (Optional):", Field(e.MscCueList, v => e.MscCueList = v, "e.g. Main", 13));

            void Send(MSCCommand c) => e.SendMSCBroadcast(c, e.MscCueNumber, e.MscCueList, e.MscDeviceID, e.MscCommandFormat);
            var grid = Ui.GridOf(3, 4, 4, new UIElement[]
            {
                MSCTransportButton("▶️ GO", Pal.SystemGreen, () => Send(MSCCommand.Go)),
                MSCTransportButton("Stop", Pal.SystemRed, () => Send(MSCCommand.Stop)),
                MSCTransportButton("Resume", Pal.SystemCyan, () => Send(MSCCommand.Resume)),
                MSCTransportButton("Reset", Pal.SystemYellow, () => Send(MSCCommand.Reset)),
                MSCTransportButton("Panic", Pal.SystemOrange, () => e.SendMSCBroadcast(MSCCommand.AllOff, "", "", e.MscDeviceID, e.MscCommandFormat)),
                MSCTransportButton("Fire", Pal.SystemPurple, () => Send(MSCCommand.Fire)),
            });
            grid.Margin = new Thickness(0, 2, 0, 0);

            return Panel(Ui.VFill(4,
                Ui.TB("Transmit MSC Broadcast:", 13, ctx.HeaderText),
                Ui.H(6, dev, fmt),
                Ui.H(6, cue.Flex(), list.Flex()).Stretch(),
                grid));
        }, nameof(BitchBoyEngine.MscDeviceID), nameof(BitchBoyEngine.MscCommandFormat), nameof(BitchBoyEngine.MscCueNumber), nameof(BitchBoyEngine.MscCueList));

        // Live Inbound/Outbound MSC Log Inspector
        var clear = Ui.Btn(Ui.T("Clear", 12, FontWeights.Medium, Pal.White(0.74)), e.ClearMSCLogHistory);
        var log = ctx.Reactive(() =>
        {
            var v = Ui.VFill(2);
            if (e.MscLogHistory.Count == 0)
            {
                v.Children.Add(Ui.Wrap("Ready. Listening on 'BitchBoy (BLOCK SYSTEM)' and transmitting on GO / STOP.", 12, Pal.White(0.66), mono: true)
                    .Margin(Ui.Pad(4)));
            }
            else
            {
                foreach (var msg in e.MscLogHistory)
                {
                    v.Children.Add(Ui.Box(Ui.H(4,
                            Ui.T(msg.TimeString, 12, null, Pal.White(0.66), mono: true),
                            Ui.T(msg.Summary, 13, FontWeights.Medium, msg.IsOutbound ? Pal.SystemCyan : Pal.SystemGreen)),
                        Pal.White(0, 0.3), 3, null, 1, Ui.Pad(3, 1.5)));
                }
            }
            var sv = Ui.Scroll(v);
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            sv.MaxHeight = 90;
            return sv;
        }, nameof(BitchBoyEngine.MscLogHistory));

        var monitor = Panel(Ui.VFill(3,
            Ui.H(8, Ui.TB("MSC Packet Monitor (TX / RX):", 13, Pal.White(0.7)), Ui.Spacer(), clear),
            log));

        return Ui.VFill(6, status, transmitter, monitor);
    }

    private static Button MSCTransportButton(string title, Color color, Action action) =>
        FullWidthBtn(Ui.TB(title, 13, Colors.White), color.WithOpacity(0.35), action, 5, 4, color.WithOpacity(0.8));

    // ----- Unified OSC (Swift showControlUnifiedOSCContent) ------------------------------------

    private static FrameworkElement UnifiedOSCContent(ModuleContext ctx)
    {
        var e = ctx.Engine;
        return ctx.Reactive(() =>
        {
            Button ModeButton(string mode, string icon, string title)
            {
                var active = e.OscStudioMode == mode;
                var row = Ui.H(5, Ui.Icon(icon, 13, Colors.White), Ui.T(title, 13, FontWeights.Medium, Colors.White));
                return Ui.Btn(Ui.Box(row, active ? ctx.Accent : Pal.White(1, 0.06), 6, active ? ctx.Accent : Pal.White(1, 0.12), 1, Ui.Pad(10, 5)), () =>
                {
                    e.OscStudioMode = mode;
                    e.Play(SoundEffect.KnobTick);
                });
            }

            // OSC Mode Selector: [KEY & FADER MAPPINGS] vs [MANUAL TRANSMITTER]
            var selector = Ui.H(4,
                ModeButton("MAPPINGS", "slider.horizontal.2.square.on.square", "Key & Fader Mappings (65)"),
                ModeButton("TRANSMITTER", "paperplane.fill", "Manual Packet Tester"),
                Ui.Spacer());
            selector.Margin = new Thickness(0, 0, 0, 2);

            return Ui.VFill(7, selector.Stretch(), e.OscStudioMode == "TRANSMITTER" ? OSCTransmitterContent(ctx) : MidiToOSCStudioContent(ctx));
        }, nameof(BitchBoyEngine.OscStudioMode));
    }

    // ----- Manual OSC transmitter (Swift showControlOSCContent) --------------------------------

    private static FrameworkElement OSCTransmitterContent(ModuleContext ctx)
    {
        var e = ctx.Engine;

        var fields = ctx.Reactive(() =>
        {
            var host = LabeledField("Host IP:", Field(e.CustomOSCHost, v => e.CustomOSCHost = v, "127.0.0.1", 12));
            var port = LabeledField("Port:", NumField(e.CustomOSCPort, ParseUShort, v => e.CustomOSCPort = v, "53000", 12));
            var address = LabeledField("OSC Address:", Field(e.CustomOSCAddress, v => e.CustomOSCAddress = v, "/cue/selected/start", 13));

            var argOptions = new (string, string)[]
            {
                ("NONE", "None (Bang)"), ("FLOAT", "Float (,f)"), ("INT", "Int (,i)"), ("STRING", "String (,s)"),
                ("BOOLEAN_TRUE", "True (,T)"), ("BOOLEAN_FALSE", "False (,F)"),
            };
            var argType = LabeledField("Arg Type:", Ui.Picker(argOptions, e.CustomOSCArgType, v => e.CustomOSCArgType = v, 11).Align(HorizontalAlignment.Left));
            var argRow = Ui.H(6, argType);
            if (e.CustomOSCArgType != "NONE" && !e.CustomOSCArgType.StartsWith("BOOLEAN", StringComparison.Ordinal))
                argRow.Children.Add(LabeledField("Arg Value:", Field(e.CustomOSCArgValue, v => e.CustomOSCArgValue = v, "Value", 13)).Flex());

            return Ui.VFill(6, Ui.H(6, host.Flex(), port.Flex()).Stretch(), address, argRow.Stretch());
        }, nameof(BitchBoyEngine.CustomOSCHost), nameof(BitchBoyEngine.CustomOSCPort), nameof(BitchBoyEngine.CustomOSCAddress),
           nameof(BitchBoyEngine.CustomOSCArgType), nameof(BitchBoyEngine.CustomOSCArgValue));

        var transmit = FullWidthBtn(Ui.H(8, Ui.Icon("paperplane.fill", 13, Colors.White), Ui.TB("Transmit OSC UDP", 13, Colors.White)), ctx.Accent, () =>
        {
            e.SendCustomOSC(e.CustomOSCHost, e.CustomOSCPort, e.CustomOSCAddress, e.CustomOSCArgType, e.CustomOSCArgValue);
            e.Play(SoundEffect.KeyTap);
        }, 6);
        transmit.Margin = new Thickness(0, 2, 0, 0);

        // Quick Presets
        Button Preset(string title, string address, ushort port) =>
            Ui.Btn(Ui.T(title, 13, FontWeights.Medium, ctx.Accent), () =>
            {
                e.CustomOSCAddress = address;
                e.CustomOSCPort = port;
                e.CustomOSCArgType = "NONE";
                e.SendCustomOSC(e.CustomOSCHost, port, address, "NONE", "");
            });
        var presets = Panel(Ui.VFill(3,
            Ui.T("Quick Application Presets:", 12, FontWeights.Medium, Pal.White(0.76)),
            Ui.H(3,
                Preset("QLab GO", "/cue/selected/start", 53000),
                Preset("QLab Panic", "/panic", 53000),
                Preset("EOS GO", "/eos/key/go_0", 8000))), 5, 0.35, 5);

        // Hardware Key & Fader Live OSC Broadcast
        var live = ctx.Reactive(() => Panel(Checkbox(e.MidiToOSCMappingActive, v => e.MidiToOSCMappingActive = v,
                TwoLines("Live BitchBoy OSC Engine (Active)", e.MidiToOSCMappingActive ? Pal.SystemGreen : Colors.White,
                    "Keys, Faders, & Encoders broadcast mapped OSC addresses via UDP", true)), 4, 0.35, 4),
            nameof(BitchBoyEngine.MidiToOSCMappingActive));

        return Panel(Ui.VFill(6,
            Ui.TB("Custom OSC (Open Sound Control) Transmitter:", 13, ctx.HeaderText),
            fields, transmit, presets, live));
    }

    // ----- MIDI → OSC mapping matrix (Swift midiToOSCStudioContent) ----------------------------

    private static FrameworkElement MidiToOSCStudioContent(ModuleContext ctx)
    {
        var e = ctx.Engine;

        // Master Header & Status
        var master = ctx.Reactive(() =>
        {
            var text = Ui.VFill(1,
                Ui.TB("MIDI OSC Mapping Matrix", 13, ctx.HeaderText),
                Ui.Wrap("Map any button or fader to send custom OSC messages", 12, Pal.White(0.74), mono: true));
            var row = Ui.H(6,
                Ui.Icon("slider.horizontal.2.square.on.square", 12, ctx.Accent),
                text.Flex(),
                Ui.Toggle(e.MidiToOSCMappingActive, v => e.MidiToOSCMappingActive = v, ctx.Accent).Size(30, 16));
            return Ui.Box(row, Pal.White(1, 0.04), 6, null, 1, Ui.Pad(6, 4));
        }, nameof(BitchBoyEngine.MidiToOSCMappingActive));

        // Quick Presets Bar
        Button Template(string title, Color fg, Color bg, Action act, string tip)
        {
            var b = FullWidthBtn(Ui.TB(title, 12, fg), bg, act, 3);
            b.Tip(tip);
            return b.Flex();
        }
        var templates = Ui.VFill(3,
            Ui.T("Quick 1-Click Templates:", 12, FontWeights.Medium, Pal.White(0.70)),
            Ui.VFill(3,
                Ui.H(3,
                    Template("Auto-Map", ctx.Accent, Pal.White(1, 0.1), e.ApplyOSCAutoMapTemplate, "Auto-map all 65 controls to /bitchboy/..."),
                    Template("QLab", Pal.SystemYellow, Pal.White(1, 0.1), e.ApplyOSCQLabTemplate, "Map cues 1..32, transport and volume faders for QLab"),
                    Template("Resolume", Pal.SystemCyan, Pal.White(1, 0.1), e.ApplyOSCResolumeTemplate, "Map layer clips and opacity faders for Resolume Arena")).Stretch(),
                Ui.H(3,
                    Template("ETC EOS", Pal.SystemOrange, Pal.White(1, 0.1), e.ApplyOSCEosTemplate, "Map submasters and keys for ETC EOS / nomad"),
                    Template("Clear All", Pal.SystemRed, Pal.SystemRed.WithOpacity(0.2), e.ClearAllOSCMappings, "Disable all mappings")).Stretch()));

        // Target Host & Port default strip
        var target = ctx.Reactive(() => Ui.H(6,
                LabeledField("Global Target IP:", Field(e.CustomOSCHost, v => e.CustomOSCHost = v, "127.0.0.1", 13, 2.5)).Flex(),
                LabeledField("Port:", NumField(e.CustomOSCPort, ParseUShort, v => e.CustomOSCPort = v, "53000", 13, 2.5)).Flex(),
                LabeledField("Search / Filter:", Field(e.MidiToOSCSearchText, v => e.MidiToOSCSearchText = v, "Search key/fader...", 13, 2.5)).Flex()).Stretch(),
            nameof(BitchBoyEngine.CustomOSCHost), nameof(BitchBoyEngine.CustomOSCPort));

        // Section Filter Tabs (2 clean rows - never wraps or clips!)
        var filterTabs = ctx.Reactive(() => Ui.VFill(2,
                Ui.H(2,
                    OSCFilterTabButton(ctx, "All", "ALL"),
                    OSCFilterTabButton(ctx, "Grid", "GRID"),
                    OSCFilterTabButton(ctx, "Strip", "STRIP"),
                    OSCFilterTabButton(ctx, "Pad", "PAD")).Stretch(),
                Ui.H(2,
                    OSCFilterTabButton(ctx, "V-Faders", "VFADERS"),
                    OSCFilterTabButton(ctx, "H-Faders", "HFADERS"),
                    OSCFilterTabButton(ctx, "Knobs", "MASTER_KNOBS")).Stretch()),
            nameof(BitchBoyEngine.MidiToOSCFilter));

        // Controls List
        var list = ctx.Reactive(() =>
        {
            var indices = e.FilteredControlIndices();
            if (indices.Count == 0)
            {
                var icon = Ui.Icon("magnifyingglass", 15, Pal.White(0.62));
                var t = Ui.T("No matching controls", 13, null, Pal.White(0.66));
                t.HorizontalAlignment = HorizontalAlignment.Center;
                var empty = Ui.V(4, icon, t);
                empty.HorizontalAlignment = HorizontalAlignment.Stretch;
                empty.Margin = new Thickness(0, 16, 0, 16);
                return empty;
            }
            var v = Ui.VFill(4);
            foreach (var idx in indices)
                v.Children.Add(new ShowControlCardRegion(e, idx, () => OSCControlMappingCard(ctx, idx)));
            return v;
        }, nameof(BitchBoyEngine.MidiToOSCSearchText), nameof(BitchBoyEngine.MidiToOSCFilter), nameof(BitchBoyEngine.Controls));

        return Panel(Ui.VFill(7, master, templates, target, filterTabs, list));
    }

    private static Button OSCFilterTabButton(ModuleContext ctx, string title, string filterKey)
    {
        var e = ctx.Engine;
        var isActive = e.MidiToOSCFilter == filterKey;
        var b = FullWidthBtn(Ui.TB(title, 13, isActive ? Colors.White : Pal.White(0.85)), isActive ? ctx.Accent : Pal.White(1, 0.08), () =>
        {
            e.MidiToOSCFilter = filterKey;
            e.Play(SoundEffect.KnobTick);
        }, 3);
        return b.Flex();
    }

    private static FrameworkElement OSCControlMappingCard(ModuleContext ctx, int index)
    {
        var e = ctx.Engine;
        var item = e.Controls[index];
        var isKey = item.Kind == ControlKind.Key;
        var isFader = item.Kind is ControlKind.VFader or ControlKind.HFader;
        var enabled = item.OscEnabled;

        // Header Row: Checkbox, Control Identifier & Number, Live Status, Test Trigger
        var check = Ui.Btn(Ui.Icon(enabled ? "checkmark.square.fill" : "square", 13, enabled ? ctx.Accent : Pal.White(0.5)), () =>
        {
            e.Controls[index].OscEnabled = !e.Controls[index].OscEnabled;
            e.NotifyControl(index);
            e.Play(SoundEffect.KnobTick);
        });
        var kind = Ui.Box(Ui.TB(isKey ? $"Key #{item.Number}" : (isFader ? $"Fader CC{item.Number}" : $"Knob CC{item.Number}"), 13,
                enabled ? ctx.Accent : Pal.White(0.75)),
            enabled ? ctx.Accent.WithOpacity(0.20) : Pal.White(1, 0.08), 4, null, 1, Ui.Pad(5, 2));
        UIElement? liveStatus = null;
        if (isKey)
        {
            if (item.IsPressed)
                liveStatus = Ui.Box(Ui.TB("Pressed", 13, Colors.Black), Pal.SystemGreen, 3, null, 1, Ui.Pad(4, 1.5));
        }
        else
        {
            liveStatus = Ui.TB($"{item.LiveValue}", 13, ctx.Accent);
        }
        var test = Ui.Btn(Ui.Box(Ui.H(3, Ui.Icon("paperplane.fill", 13, ctx.Accent), Ui.TB("Test", 13, ctx.Accent)),
            Pal.White(1, 0.14), 4, null, 1, Ui.Pad(6, 3)), () =>
        {
            e.SendOSCForControl(index, true);
            e.Play(SoundEffect.KeyTap);
        });
        var headerRow = Ui.H(6, check, kind, Ui.T(item.Label, 15, FontWeights.Medium, Colors.White), liveStatus, Ui.Spacer(), test);

        // Custom Name / Alias + OSC Address
        var alias = Ui.VFill(2,
            Lbl("Custom Alias:", 13, Pal.White(0.82)),
            Field(item.CustomName, v =>
            {
                e.Controls[index].CustomName = v;
                e.NotifyControl(index);
            }, item.Label, 15, 3, 5, 0.45, 4, mono: true));
        alias.Width = 95;
        var address = Ui.VFill(2,
            Lbl("OSC Address Path:", 13, Pal.White(0.82)),
            Field(item.OscAddress, v =>
            {
                e.Controls[index].OscAddress = v;
                e.NotifyControl(index);
            }, isKey ? $"/bitchboy/key/{index + 1}" : $"/bitchboy/fader/{Math.Max(1, index - 48)}", 15, 3, 5, 0.45));
        var nameRow = Ui.H(6, alias, address.Flex());

        // OSC Parameters (Arg Type, Values, Scaling, Release)
        var argOptions = new List<(string, string)> { ("FLOAT", "Float"), ("INT", "Int"), ("NONE", "Bang / None"), ("STRING", "String") };
        if (isKey) argOptions.Add(("BOOLEAN", "Bool"));
        var argPicker = Ui.Picker(argOptions, item.OscArgType, v =>
        {
            e.Controls[index].OscArgType = v;
            e.NotifyControl(index);
        }, 13);
        argPicker.Height = 20;
        var argType = Ui.VFill(2, Lbl("Arg Type:", 13, Pal.White(0.82)), argPicker);
        argType.Width = 95;

        var paramRow = Ui.H(6, argType);
        if (isKey)
        {
            // Send on Release Checkbox & Release Value
            var rel = item.OscSendRelease;
            var relRow = Ui.H(4, Ui.Btn(Ui.Icon(rel ? "checkmark.circle.fill" : "circle", 12, rel ? Pal.SystemGreen : Pal.White(0.5)), () =>
            {
                e.Controls[index].OscSendRelease = !e.Controls[index].OscSendRelease;
                e.NotifyControl(index);
            }));
            if (rel)
            {
                var relField = Field(item.OscReleaseVal, v =>
                {
                    e.Controls[index].OscReleaseVal = v;
                    e.NotifyControl(index);
                }, "0.0", 13, 2.5, 4, 0.45, 3.5, mono: true);
                relField.Width = 48;
                relRow.Children.Add(relField);
            }
            paramRow.Children.Add(Ui.VFill(2, Lbl("On Release:", 13, Pal.White(0.82)), relRow));
        }
        else
        {
            // Fader / Knob Min and Max Range
            TextBox RangeField(double value, Action<double> set, string placeholder)
            {
                var f = NumField(value, ParseDouble, v =>
                {
                    set(v);
                    e.NotifyControl(index);
                }, placeholder, 13, 2.5, 4, 0.45, 3.5, mono: true);
                f.Width = 56;
                return f;
            }
            paramRow.Children.Add(Ui.VFill(2, Lbl("Min Val:", 13, Pal.White(0.82)),
                RangeField(item.OscMinVal, v => e.Controls[index].OscMinVal = v, "0.0")));
            paramRow.Children.Add(Ui.VFill(2, Lbl("Max Val:", 13, Pal.White(0.82)),
                RangeField(item.OscMaxVal, v => e.Controls[index].OscMaxVal = v, "1.0")));
        }
        paramRow.Children.Add(Ui.Spacer());

        var col = Ui.VFill(5, headerRow.Stretch(), nameRow.Stretch(), paramRow.Stretch());
        return Ui.Box(col, enabled ? Pal.White(1, 0.04) : Pal.White(0, 0.2), 6,
            enabled ? ctx.Accent.WithOpacity(0.35) : Pal.White(1, 0.08), 1, Ui.Pad(6));
    }

    // ----- Art-Net (Swift showControlArtNetContent) --------------------------------------------

    public static FrameworkElement ArtNetContent(ModuleContext ctx)
    {
        var e = ctx.Engine;

        var fields = ctx.Reactive(() => Ui.H(6,
                LabeledField("Host / Broadcast IP:", Field(e.ArtNetHost, v => e.ArtNetHost = v, "255.255.255.255", 12)).Flex(),
                LabeledField("Universe (0-32767):", NumField(e.ArtNetUniverse, s => ParseUShort(s) is { } u && u <= 32767 ? u : null,
                    v => e.ArtNetUniverse = v, "0", 12)).Flex()).Stretch(),
            nameof(BitchBoyEngine.ArtNetHost), nameof(BitchBoyEngine.ArtNetUniverse));

        // Quick DMX Triggers
        var triggers = Ui.H(4,
            FullWidthBtn(Ui.TB("Full Rig 100%", 13, Colors.Black), Pal.SystemYellow, () =>
            {
                e.SendArtNetFullRig();
                e.Play(SoundEffect.PresetSwitch);
            }, 5).Flex(),
            FullWidthBtn(Ui.TB("Blackout", 13, Colors.White), Pal.SystemRed.WithOpacity(0.5), () =>
            {
                e.SendArtNetBlackout();
                e.Play(SoundEffect.PresetSwitch);
            }, 5).Flex(),
            FullWidthBtn(Ui.TB("RGB Chase", 13, Colors.Black), Pal.SystemAccent, () =>
            {
                e.SendArtNetRGBChase();
                e.Play(SoundEffect.PresetSwitch);
            }, 5).Flex());

        // Hardware Vertical Fader Mirroring Toggle
        var mirror = ctx.Reactive(() => Panel(Checkbox(e.ArtNetMirrorHardwareFaders, v => e.ArtNetMirrorHardwareFaders = v,
                TwoLines("Mirror Hardware Faders Vf1–vf8 to DMX CH 1–8", e.ArtNetMirrorHardwareFaders ? Pal.SystemGreen : Colors.White,
                    "Moving physical sliders immediately broadcasts UDP DMX packets", false)), 4, 0.35, 4),
            nameof(BitchBoyEngine.ArtNetMirrorHardwareFaders));

        // 8 Direct DMX Channel Sliders
        var sliders = ctx.Reactive(() =>
        {
            var row = Ui.H(4);
            for (var ch = 0; ch < 8; ch++)
            {
                var c = ch;
                var name = Ui.T($"Ch{ch + 1}", 12, FontWeights.Medium, Pal.White(0.74));
                name.HorizontalAlignment = HorizontalAlignment.Center;
                var val = Ui.TB($"{e.ArtNetChannels[ch]}", 12, ctx.Accent);
                val.HorizontalAlignment = HorizontalAlignment.Center;
                var slider = Ui.Slider(e.ArtNetChannels[ch], 0, 255, v =>
                {
                    e.ArtNetChannels[c] = (byte)v;
                    val.Text = $"{e.ArtNetChannels[c]}";
                    e.SendArtNetDMX(e.ArtNetHost, e.ArtNetUniverse, e.ArtNetChannels);
                }, null, 1);
                slider.MinWidth = 20;
                row.Children.Add(Ui.VFill(1, name, val, slider).Flex());
            }
            return Panel(Ui.VFill(2, Ui.T("DMX Channels 1–8 Live Faders:", 12, FontWeights.Medium, Pal.White(0.76)), row.Stretch()), 5, 0.35, 5);
        }, nameof(BitchBoyEngine.ArtNetChannels));

        return Panel(Ui.VFill(6,
            Ui.TB("Art-Net 4 DMX Transmitter (UDP 6454):", 13, ctx.HeaderText),
            fields, triggers.Stretch(), mirror, sliders));
    }

    // ----- sACN (Swift showControlsACNContent) -------------------------------------------------

    public static FrameworkElement SACNContent(ModuleContext ctx)
    {
        var e = ctx.Engine;

        var fields = ctx.Reactive(() => Ui.VFill(6,
                Ui.H(6,
                    LabeledField("Universe (1-63999):", NumField(e.SacnUniverse, s => ParseUShort(s) is { } u && u is >= 1 and <= 63999 ? u : null,
                        v => e.SacnUniverse = v, "1", 12)).Flex(),
                    LabeledField("Priority (1-200):", NumField(e.SacnPriority, s => ParseByte(s) is { } b && b is >= 1 and <= 200 ? b : null,
                        v => e.SacnPriority = v, "100", 12)).Flex()).Stretch(),
                LabeledField("Unicast IP (Leave Empty for Multicast):", Field(e.SacnHost, v => e.SacnHost = v, "Multicast 239.255.x.y", 13))),
            nameof(BitchBoyEngine.SacnUniverse), nameof(BitchBoyEngine.SacnPriority), nameof(BitchBoyEngine.SacnHost));

        var triggers = Ui.H(4,
            FullWidthBtn(Ui.TB("Full Rig 100%", 13, Colors.Black), Pal.SystemGreen, () =>
            {
                e.SendSACNFullRig();
                e.Play(SoundEffect.PresetSwitch);
            }, 5).Flex(),
            FullWidthBtn(Ui.TB("Blackout", 13, Colors.White), Pal.SystemRed.WithOpacity(0.5), () =>
            {
                e.SendSACNBlackout();
                e.Play(SoundEffect.PresetSwitch);
            }, 5).Flex());
        triggers.Margin = new Thickness(0, 2, 0, 0);

        return Panel(Ui.VFill(6,
            Ui.TB("ANSI E1.31 sACN Transmitter (UDP 5568):", 13, ctx.HeaderText),
            fields, triggers.Stretch()));
    }

    // ----- Hardware feedback (Swift showControlFeedbackContent) --------------------------------

    private static FrameworkElement FeedbackContent(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var host = ctx.Reactive(() =>
        {
            var local = Panel(Checkbox(e.HardwareFeedbackEnabled, v => e.HardwareFeedbackEnabled = v,
                TwoLines("Local Hardware LED Feedback", Colors.White,
                    "When ON, pressing keys immediately updates BitchBoy LEDs locally based on feedback mode.", true)), 4, 0.35, 4);
            var echo = Panel(Checkbox(e.InboundMIDIEchoEnabled, v => e.InboundMIDIEchoEnabled = v,
                TwoLines("DAW / Inbound Note Hardware Echo", Colors.White,
                    "When ON, incoming MIDI notes from QLab or DAWs light up the hardware key LEDs.", true)), 4, 0.35, 4);

            var sel = Math.Clamp(e.SelectedIndex, 0, Math.Max(0, e.Controls.Count - 1));
            var selected = Ui.T($"Selected Control: {e.Controls[sel].Label}", 13, FontWeights.Medium, ctx.Accent);
            selected.Margin = new Thickness(0, 2, 0, 0);

            var mode = Ui.Picker(Enum.GetValues<FeedbackMode>().Select(m => (m, m.RawValue())), e.Controls[sel].FeedbackMode, m =>
            {
                var targets = e.SelectedIndices.Count > 1 ? e.SelectedIndices.ToList() : new List<int> { e.SelectedIndex };
                foreach (var idx in targets) e.Controls[idx].FeedbackMode = m;
                e.NotifyControls();
                e.SaveCurrentSlot();
            }, 11);
            var modeRow = Ui.H(4, Lbl("Mode:"), mode);

            return Panel(Ui.VFill(6,
                Ui.TB("Customizable Hardware MIDI Feedback:", 13, ctx.HeaderText),
                local, echo, selected, modeRow));
        }, nameof(BitchBoyEngine.HardwareFeedbackEnabled), nameof(BitchBoyEngine.InboundMIDIEchoEnabled), nameof(BitchBoyEngine.SelectedIndex),
           nameof(BitchBoyEngine.SelectedIndices), nameof(BitchBoyEngine.Controls));
        // Only the selected control is shown: rebuild on its edits, not on every fader move (which would close the open picker).
        Action<int> onControl = i =>
        {
            if (i < 0 || i == e.SelectedIndex) host.Schedule();
        };
        host.Loaded += (_, _) =>
        {
            e.ControlChanged -= onControl;
            e.ControlChanged += onControl;
        };
        host.Unloaded += (_, _) => e.ControlChanged -= onControl;
        return host;
    }
}

/// <summary>
/// A region rebuilt when one control changes (engine.ControlChanged with its index, or -1 for all). Used for the
/// 65 OSC mapping cards so a fader move only rebuilds its own card. Rebuilds wait while a text box inside has focus.
/// </summary>
internal sealed class ShowControlCardRegion : ContentControl
{
    private readonly BitchBoyEngine _engine;
    private readonly int _index;
    private readonly Func<UIElement> _build;
    private bool _pending;
    private bool _dirtyWhileFocused;

    public ShowControlCardRegion(BitchBoyEngine engine, int index, Func<UIElement> build)
    {
        _engine = engine;
        _index = index;
        _build = build;
        Focusable = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = build();
        Loaded += (_, _) =>
        {
            _engine.ControlChanged -= OnChanged;
            _engine.ControlChanged += OnChanged;
            if (_dirtyWhileFocused) Schedule();
        };
        Unloaded += (_, _) => _engine.ControlChanged -= OnChanged;
        LostKeyboardFocus += (_, _) =>
        {
            if (_dirtyWhileFocused && !IsKeyboardFocusWithin) Schedule();
        };
    }

    private void OnChanged(int i)
    {
        if (i == _index || i < 0) Schedule();
    }

    private void Schedule()
    {
        if (_pending) return;
        _pending = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render, () =>
        {
            _pending = false;
            if (IsKeyboardFocusWithin && Keyboard.FocusedElement is TextBox)
            {
                _dirtyWhileFocused = true;
                return;
            }
            _dirtyWhileFocused = false;
            if (_index < _engine.Controls.Count) Content = _build();
        });
    }
}
