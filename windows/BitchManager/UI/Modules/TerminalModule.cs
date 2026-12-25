using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BitchManager.Engine;
using BitchManager.Models;
using BitchManager.Platform;

namespace BitchManager.UI;

/// <summary>
/// Protocol Terminal studio module (Swift protocolTerminalStudioPanel + console / network / settings tabs,
/// protocolEventRow, telemetry pills and sendTerminalQuickCommand).
/// </summary>
public static class TerminalModule
{
    private const string NetworkMidiName = "Windows MIDI";

    public static FrameworkElement Build(ModuleContext ctx)
    {
        var e = ctx.Engine;
        var scale = ctx.Scale;

        // Header (uniform across all modules) — hidden only in the spotlight.
        var header = ctx.IsSpotlight
            ? null
            : ctx.Reactive(() => ctx.StandardHeader("apple.terminal.fill", "Protocol Terminal",
                    e.IsProtocolPaused ? Pal.SystemOrange : Pal.SystemGreen, hideInStandalone: false, vPad: 2.5) ?? new Border(),
                nameof(BitchBoyEngine.IsProtocolPaused), nameof(BitchBoyEngine.CurrentTheme), nameof(BitchBoyEngine.SpotlightModule),
                nameof(BitchBoyEngine.DetachedModules));

        // Top primary navigation bar: [CONSOLE] [NETWORK] [SETTINGS]
        var tabBar = ctx.Reactive(() =>
        {
            var row = Ui.H(4);
            foreach (var tab in Enum.GetValues<TerminalTab>())
            {
                var active = e.TerminalTab == tab;
                var fg = active ? Colors.White : Pal.White(0.85);
                var t = tab;
                row.Children.Add(Ui.Btn(Ui.Box(Ui.H(4, Ui.Icon(tab.Icon(), 12 * scale, fg), Ui.TB(tab.RawValue(), 12 * scale, fg)),
                        active ? ctx.Accent : Pal.White(1, 0.06), 4, null, 1, Ui.Pad(9, 3.5)),
                    () =>
                    {
                        e.TerminalTab = t;
                        e.Play(SoundEffect.KeyTap);
                    }));
            }
            row.Children.Add(Ui.Spacer());
            return Ui.Box(row, Pal.White(0, 0.35), 5, null, 1, Ui.Pad(4, 2.5));
        }, nameof(BitchBoyEngine.TerminalTab), nameof(BitchBoyEngine.CurrentTheme));

        // Body switcher (flexes & internally scrolls)
        var body = ctx.Reactive(() => e.TerminalTab switch
        {
            TerminalTab.Network => NetworkContent(ctx, scale),
            TerminalTab.Settings => SettingsContent(ctx, scale),
            _ => ConsoleContent(ctx, scale),
        }, nameof(BitchBoyEngine.TerminalTab), nameof(BitchBoyEngine.CurrentTheme));
        body.VerticalAlignment = VerticalAlignment.Stretch;

        var root = Ui.VFill(6, header, tabBar, body.Flex());
        return ctx.Card(root, 9);
    }

    // =========================================================================================
    // CONSOLE TAB (live packet feed, filters & prompt)
    // =========================================================================================

    private static FrameworkElement ConsoleContent(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;

        var toolbar = ctx.Reactive(() => ConsoleToolbar(ctx, scale),
            nameof(BitchBoyEngine.ProtocolFilter), nameof(BitchBoyEngine.IsProtocolPaused), nameof(BitchBoyEngine.IsOSCListenerActive),
            nameof(BitchBoyEngine.OscIncomingPort), nameof(BitchBoyEngine.TerminalFontSize));

        var feed = new EventFeed(ctx, scale);
        var feedBox = Ui.Box(feed, Pal.White(0, 0.55), 6, Pal.White(1, 0.12), 1);
        feedBox.ClipToBounds = true;
        feedBox.VerticalAlignment = VerticalAlignment.Stretch;

        var prompt = ctx.Reactive(() => PromptBar(ctx, scale), nameof(BitchBoyEngine.TerminalFontSize), nameof(BitchBoyEngine.CurrentTheme));

        return Ui.VFill(5, toolbar, feedBox.Flex(), prompt);
    }

    private static UIElement ConsoleToolbar(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var accent = ctx.Accent;

        // ROW 1: filter tabs (left) & action icons (right)
        var filters = Ui.H(2);
        foreach (var ft in new[] { ProtocolEventType.All, ProtocolEventType.MidiIn, ProtocolEventType.OscIn, ProtocolEventType.Dmx, ProtocolEventType.Sys })
        {
            var label = ft == ProtocolEventType.All ? "All" : ft == ProtocolEventType.MidiIn ? "MIDI" : ft == ProtocolEventType.OscIn ? "OSC" : ft.RawValue();
            var active = e.ProtocolFilter == ft;
            var f = ft;
            filters.Children.Add(Ui.Btn(Ui.Box(Ui.TB(label, 12 * scale, active ? Colors.White : Pal.White(0.85)),
                    active ? accent : Pal.White(1, 0.06), 3.5, null, 1, Ui.Pad(5, 2.5)),
                () =>
                {
                    e.ProtocolFilter = f;
                    e.Play(SoundEffect.KeyTap);
                }));
        }

        var paused = e.IsProtocolPaused;
        var actions = Ui.H(5,
            Ui.Btn(Ui.Icon(paused ? "play.circle.fill" : "pause.circle.fill", 13 * scale, paused ? Pal.SystemOrange : Pal.White(0.85)).Margin(Ui.Pad(2)),
                e.ToggleProtocolLoggingPaused, paused ? "Resume live packet stream" : "Pause live packet stream"),
            Ui.Btn(Ui.Icon("trash.fill", 12 * scale, Pal.White(0.75)).Margin(Ui.Pad(2)), e.ClearProtocolLogs, "Clear Terminal Logs"),
            Ui.Btn(Ui.Icon("doc.on.doc", 12 * scale, Pal.White(0.75)).Margin(Ui.Pad(2)), e.ExportProtocolLogsToClipboard, "Copy logs to Clipboard"),
            Ui.MenuButton(Ui.Icon("paperplane.fill", 12 * scale, accent).Margin(Ui.Pad(2)), () => new[]
            {
                MenuEntry.Item("Inject MIDI Note On (C4)", () => e.InjectTestProtocolPacket(ProtocolEventType.MidiIn)),
                MenuEntry.Item("Inject MIDI CC #1 (Mod)", () => e.InjectTestProtocolPacket(ProtocolEventType.MidiOut)),
                MenuEntry.Item("Inject OSC In (/qlab/cue/1/start)", () => e.InjectTestProtocolPacket(ProtocolEventType.OscIn)),
                MenuEntry.Item("Inject OSC Out (/live/volume)", () => e.InjectTestProtocolPacket(ProtocolEventType.OscOut)),
                MenuEntry.Item("Inject Art-Net DMX Universe 0", () => e.InjectTestProtocolPacket(ProtocolEventType.Dmx)),
                MenuEntry.Item("Inject MSC Go Command", () => e.InjectTestProtocolPacket(ProtocolEventType.Msc)),
            }, "Inject mock protocol packet for testing"));

        var row1 = Ui.H(4, filters, Ui.Spacer(4), actions);

        // ROW 2: status telemetry pill & terminal text size scaler
        var status = Ui.Box(Ui.H(3,
                Ui.Dot(e.IsOSCListenerActive ? Pal.SystemGreen : Pal.SystemYellow, 4.5),
                Ui.T($"UDP :{e.OscIncomingPort}", 12 * scale, FontWeights.Medium, Pal.White(0.8))),
            Pal.White(0, 0.4), 3.5, null, 1, Ui.Pad(5, 2));

        var fs = e.TerminalFontSize;
        var canDec = fs > 8.5;
        var canInc = fs < 22.0;
        var dec = Ui.Btn(Ui.Box(Ui.Icon("textformat.size.smaller", 11 * scale, canDec ? Pal.White(0.85) : Pal.White(0.35)),
                Pal.White(1, 0.06), 0, null, 1, null, 18 * scale, 17 * scale),
            () =>
            {
                e.DecreaseTerminalFontSize();
                e.Play(SoundEffect.KnobTick);
            }, "Decrease terminal font size (Ctrl+Alt+-)", canDec);
        AutomationProperties(dec, "Decrease terminal font size");

        var sizeMenu = Ui.MenuButton(Ui.Box(Ui.T(FormatF0(fs) + "pt", 11 * scale, FontWeights.Medium, ctx.Accent),
                Pal.White(1, 0.08), 0, null, 1, Ui.Pad(4, 0), null, 17 * scale),
            () => new[]
            {
                MenuEntry.Header("Terminal Text Size"),
                MenuEntry.Item("Tiny (8.5 pt)", () => e.SetTerminalFontSize(8.5)),
                MenuEntry.Item("Compact (10 pt)", () => e.SetTerminalFontSize(10.0)),
                MenuEntry.Item("Default (11.5 pt)", e.ResetTerminalFontSize),
                MenuEntry.Item("Medium (13 pt)", () => e.SetTerminalFontSize(13.0)),
                MenuEntry.Item("Large (15 pt)", () => e.SetTerminalFontSize(15.0)),
                MenuEntry.Item("Extra Large (18 pt)", () => e.SetTerminalFontSize(18.0)),
                MenuEntry.Item("Huge (22 pt)", () => e.SetTerminalFontSize(22.0)),
                MenuEntry.Separator(),
                MenuEntry.Item("Reset to Default (11.5 pt)", e.ResetTerminalFontSize),
            }, "Choose terminal text size");
        AutomationProperties(sizeMenu, $"Terminal text size menu, current {(int)Math.Round(fs, MidpointRounding.AwayFromZero)} points");

        var inc = Ui.Btn(Ui.Box(Ui.Icon("textformat.size.larger", 11 * scale, canInc ? Pal.White(0.85) : Pal.White(0.35)),
                Pal.White(1, 0.06), 0, null, 1, null, 18 * scale, 17 * scale),
            () =>
            {
                e.IncreaseTerminalFontSize();
                e.Play(SoundEffect.KnobTick);
            }, "Increase terminal font size (Ctrl+Alt++)", canInc);
        AutomationProperties(inc, "Increase terminal text size");

        var stepper = Ui.Box(Ui.H(1.5, dec, sizeMenu, inc), null, 3.5, Pal.White(1, 0.12), 0.8);
        stepper.ClipToBounds = true;

        var row2 = Ui.H(5, status, Ui.Spacer(4), stepper);

        return Ui.Box(Ui.VFill(3.5, row1, row2), Pal.White(0, 0.35), 5, null, 1, Ui.Pad(5, 3.5));
    }

    private static void AutomationProperties(FrameworkElement el, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(el, name);

    /// <summary>Swift String(format: "%.0f") — rounds half to even like printf.</summary>
    private static string FormatF0(double v) => Math.Round(v, MidpointRounding.ToEven).ToString("0", CultureInfo.InvariantCulture);

    private static UIElement PromptBar(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var fs = e.TerminalFontSize;

        var tb = new TextBox
        {
            Style = Ui.TextFieldStyle,
            Text = ctx.State.TerminalQuickCommand,
            Tag = "/address [arg]...",
            FontSize = fs * scale,
            FontFamily = Ui.Mono,
            Foreground = Brushes.White,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        tb.TextChanged += (_, _) => ctx.State.TerminalQuickCommand = tb.Text;
        tb.KeyDown += (_, ev) =>
        {
            if (ev.Key == Key.Enter)
            {
                SendTerminalQuickCommand(e);
                tb.Text = "";
                ev.Handled = true;
            }
            else if (ev.Key == Key.Escape)
            {
                Keyboard.ClearFocus();
                ev.Handled = true;
            }
        };

        var send = Ui.Btn(Ui.Box(Ui.TB("Send", Math.Max(10.5, fs - 0.5) * scale, Colors.White), ctx.Accent, 3.5, null, 1, Ui.Pad(6, 2.5)),
            () =>
            {
                SendTerminalQuickCommand(e);
                tb.Text = "";
            });

        var row = Ui.H(4, Ui.TB("❯", (fs + 1.0) * scale, ctx.Accent), tb.Flex(), send);
        return Ui.Box(row, Pal.White(0, 0.45), 5, ctx.Accent.WithOpacity(0.3), 0.8, Ui.Pad(6, 3));
    }

    /// <summary>
    /// Swift sendTerminalQuickCommand: "/address ..." sends OSC to the custom OSC target, "note [num] [vel]" sends a
    /// MIDI Note On, anything else is logged as a SYS "USER COMMAND" event.
    /// </summary>
    public static void SendTerminalQuickCommand(BitchBoyEngine e)
    {
        var trimmed = UiState.Shared.TerminalQuickCommand.Trim();
        if (trimmed.Length == 0) return;
        if (trimmed.StartsWith('/'))
        {
            e.SendOSC(e.CustomOSCHost, e.CustomOSCPort, trimmed);
        }
        else if (trimmed.ToLowerInvariant().StartsWith("note", StringComparison.Ordinal))
        {
            var parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var noteNum = parts.Length > 1 ? (ParseUInt8(parts[1]) ?? 60) : (byte)60;
            var vel = parts.Length > 2 ? (ParseUInt8(parts[2]) ?? 100) : (byte)100;
            e.SendNoteOn(noteNum, vel);
        }
        else
        {
            e.RecordProtocolEvent(ProtocolEventType.Sys, "USER COMMAND", trimmed, "", "Prompt");
        }
        UiState.Shared.TerminalQuickCommand = "";
        e.Play(SoundEffect.KeyTap);
    }

    /// <summary>Swift UInt8(String): decimal digits with an optional leading sign, nil when out of range.</summary>
    private static byte? ParseUInt8(string s) =>
        byte.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var b) ? b : null;

    private static List<ProtocolEvent> Filtered(BitchBoyEngine e)
    {
        var filter = e.ProtocolFilter;
        return e.ProtocolEvents.Where(ev => filter switch
        {
            ProtocolEventType.All => true,
            ProtocolEventType.MidiIn or ProtocolEventType.MidiOut => ev.Type is ProtocolEventType.MidiIn or ProtocolEventType.MidiOut,
            ProtocolEventType.OscIn or ProtocolEventType.OscOut => ev.Type is ProtocolEventType.OscIn or ProtocolEventType.OscOut,
            ProtocolEventType.Dmx => ev.Type == ProtocolEventType.Dmx,
            ProtocolEventType.Sys => ev.Type is ProtocolEventType.Sys or ProtocolEventType.Msc,
            ProtocolEventType.Msc => ev.Type == ProtocolEventType.Msc,
            _ => true,
        }).ToList();
    }

    /// <summary>
    /// The live packet feed. It updates in place (virtualised list, only visible rows are built) when ProtocolEvents
    /// changes (~20×/s under traffic), so the rest of the panel and the prompt text box are never rebuilt.
    /// Newest events are first, so the latest packet is always at the top, like the Mac list.
    /// </summary>
    private sealed class EventFeed : Grid
    {
        private readonly ModuleContext _ctx;
        private readonly double _scale;
        private readonly EventList _list;
        private readonly ContentControl _empty = new() { Focusable = false };
        private bool _pending;

        public EventFeed(ModuleContext ctx, double scale)
        {
            _ctx = ctx;
            _scale = scale;
            _list = new EventList { RowBuilder = ev => ProtocolEventRow(ctx.Engine, ev, scale) };
            Children.Add(_empty);
            Children.Add(_list);
            Refresh(true);
            Loaded += (_, _) =>
            {
                _ctx.Engine.PropertyChanged -= OnChanged;
                _ctx.Engine.PropertyChanged += OnChanged;
                Refresh(true);
            };
            Unloaded += (_, _) => _ctx.Engine.PropertyChanged -= OnChanged;
        }

        private bool _fontDirty;

        private void OnChanged(object? sender, PropertyChangedEventArgs args)
        {
            switch (args.PropertyName)
            {
                case nameof(BitchBoyEngine.TerminalFontSize):
                case nameof(BitchBoyEngine.OscIncomingPort):
                case nameof(BitchBoyEngine.CurrentTheme):
                    _fontDirty = true;
                    break;
                case nameof(BitchBoyEngine.ProtocolEvents):
                case nameof(BitchBoyEngine.ProtocolFilter):
                    break;
                default:
                    return;
            }
            if (_pending) return;
            _pending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
            {
                _pending = false;
                var full = _fontDirty;
                _fontDirty = false;
                Refresh(full);
            });
        }

        private void Refresh(bool rebuildChrome)
        {
            var e = _ctx.Engine;
            var events = Filtered(e);
            if (rebuildChrome || _empty.Content == null) _empty.Content = EmptyState(_ctx, _scale);
            var isEmpty = events.Count == 0;
            _empty.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
            _list.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
            _list.ItemsSource = events;
        }
    }

    private static UIElement EmptyState(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var fs = e.TerminalFontSize;
        var col = Ui.V(5,
            Ui.Icon("dot.radiowaves.left.and.right", Math.Max(14, fs * 1.3) * scale, ctx.Accent.WithOpacity(0.5)),
            Ui.TB("Listening for Protocol Packets...", fs * scale, Pal.White(0.74)),
            Ui.T($"Send OSC to UDP :{e.OscIncomingPort} or trigger {NetworkMidiName}", Math.Max(10, fs - 1.0) * scale, null, Pal.White(0.62), mono: true));
        col.HorizontalAlignment = HorizontalAlignment.Center;
        col.VerticalAlignment = VerticalAlignment.Center;
        return col;
    }

    /// <summary>Virtualised ItemsControl that builds each visible row in code.</summary>
    private sealed class EventList : ItemsControl
    {
        public required Func<ProtocolEvent, UIElement> RowBuilder { get; init; }

        public EventList()
        {
            Focusable = false;
            var sv = new FrameworkElementFactory(typeof(ScrollViewer));
            sv.SetValue(ScrollViewer.CanContentScrollProperty, true);
            sv.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
            sv.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            sv.SetValue(UIElement.FocusableProperty, false);
            var ip = new FrameworkElementFactory(typeof(ItemsPresenter));
            ip.SetValue(FrameworkElement.MarginProperty, new Thickness(4));
            sv.AppendChild(ip);
            Template = new ControlTemplate(typeof(ItemsControl)) { VisualTree = sv };
            ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
            VirtualizingPanel.SetIsVirtualizing(this, true);
            VirtualizingPanel.SetVirtualizationMode(this, VirtualizationMode.Recycling);
            VirtualizingPanel.SetScrollUnit(this, ScrollUnit.Item);
            ScrollViewer.SetCanContentScroll(this, true);
        }

        protected override bool IsItemItsOwnContainerOverride(object item) => false;

        protected override DependencyObject GetContainerForItemOverride() =>
            new ContentControl { Focusable = false, Margin = new Thickness(0, 0, 0, 2), HorizontalContentAlignment = HorizontalAlignment.Stretch };

        protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
        {
            base.PrepareContainerForItemOverride(element, item);
            if (element is ContentControl cc && item is ProtocolEvent ev) cc.Content = RowBuilder(ev);
        }

        protected override void ClearContainerForItemOverride(DependencyObject element, object item)
        {
            base.ClearContainerForItemOverride(element, item);
            if (element is ContentControl cc) cc.Content = null;
        }
    }

    /// <summary>Swift protocolEventRow(for:scale:).</summary>
    private static UIElement ProtocolEventRow(BitchBoyEngine e, ProtocolEvent ev, double scale)
    {
        var timeStr = ev.Timestamp.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        var baseFontSize = e.TerminalFontSize * scale;
        var timestampWidth = Math.Max(58 * scale, baseFontSize * 6.5);
        var badgeWidth = Math.Max(48 * scale, baseFontSize * 5.0);
        var tag = ev.Type.TagColor();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(timestampWidth + 4) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(badgeWidth + 4) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Timestamp
        var ts = Ui.T(timeStr, Math.Max(9.5, baseFontSize - 0.5), FontWeights.Normal, Pal.White(0.64), mono: true);
        ts.Margin = new Thickness(0, 0, 4, 0);
        Grid.SetColumn(ts, 0);
        grid.Children.Add(ts);

        // Protocol type badge
        var badge = Ui.Box(Ui.TB(ev.Type.RawValue(), Math.Max(9.5, baseFontSize - 0.5), Colors.Black), tag, 2.5, null, 1, Ui.Pad(3.5, 1));
        badge.HorizontalAlignment = HorizontalAlignment.Left;
        badge.VerticalAlignment = VerticalAlignment.Center;
        badge.Margin = new Thickness(0, 0, 4, 0);
        Grid.SetColumn(badge, 1);
        grid.Children.Add(badge);

        // Command / address
        var cmd = Ui.T(ev.Command, baseFontSize, FontWeights.Medium, tag);
        Grid.SetColumn(cmd, 2);
        grid.Children.Add(cmd);

        // Details / args
        if (ev.Details.Length > 0)
        {
            var det = Ui.T(ev.Details, Math.Max(9.5, baseFontSize - 0.5), FontWeights.Normal, Pal.White(0.72), mono: true);
            det.Margin = new Thickness(4, 0, 2, 0);
            Grid.SetColumn(det, 3);
            grid.Children.Add(det);
        }

        // Raw hex preview
        if (ev.RawHex.Length > 0)
        {
            var hex = Ui.T(ev.RawHex, Math.Max(9, baseFontSize - 1.0), FontWeights.Medium, Pal.White(0.62), mono: true);
            hex.Margin = new Thickness(4, 0, 0, 0);
            Grid.SetColumn(hex, 4);
            grid.Children.Add(hex);
        }

        var b = Ui.Box(grid, Pal.White(1, 0.02), 3, null, 1, Ui.Pad(3, Math.Max(1.5, (baseFontSize - 10) * 0.25)));
        b.ClipToBounds = true;
        return b;
    }

    // =========================================================================================
    // NETWORK TAB (interfaces, active receivers & telemetry)
    // =========================================================================================

    private static ScrollViewer HiddenScroll(UIElement content)
    {
        var sv = Ui.Scroll(content);
        sv.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        return sv;
    }

    private static Border TabSurface(UIElement content)
    {
        var b = Ui.Box(content, Pal.White(0, 0.55), 6, Pal.White(1, 0.12), 1);
        b.ClipToBounds = true;
        b.VerticalAlignment = VerticalAlignment.Stretch;
        return b;
    }

    private static FrameworkElement NetworkContent(ModuleContext ctx, double scale)
    {
        var receivers = ctx.Reactive(() => ActiveReceiversCard(ctx, scale),
            nameof(BitchBoyEngine.IsOSCListenerActive), nameof(BitchBoyEngine.OscIncomingHost), nameof(BitchBoyEngine.OscIncomingPort),
            nameof(BitchBoyEngine.OscPacketsCount), nameof(BitchBoyEngine.IsConnected), nameof(BitchBoyEngine.SelectedMIDIInputDevice),
            nameof(BitchBoyEngine.SelectedMIDIInputChannel), nameof(BitchBoyEngine.MidiPacketsCount), nameof(BitchBoyEngine.IsArtNetListenerActive),
            nameof(BitchBoyEngine.ArtNetIncomingHost), nameof(BitchBoyEngine.ArtNetIncomingPort), nameof(BitchBoyEngine.ArtNetIncomingUniverse),
            nameof(BitchBoyEngine.DmxPacketsCount), nameof(BitchBoyEngine.IsSACNListenerActive), nameof(BitchBoyEngine.SacnIncomingPort),
            nameof(BitchBoyEngine.SacnIncomingUniverse), nameof(BitchBoyEngine.MscDeviceID), nameof(BitchBoyEngine.MscCommandFormat),
            nameof(BitchBoyEngine.MscPacketsCount));
        var counters = ctx.Reactive(() => TelemetryCountersRow(ctx, scale),
            nameof(BitchBoyEngine.TotalPacketsReceived), nameof(BitchBoyEngine.MidiPacketsCount), nameof(BitchBoyEngine.OscPacketsCount),
            nameof(BitchBoyEngine.DmxPacketsCount), nameof(BitchBoyEngine.MscPacketsCount));

        var col = Ui.VFill(6, NetworkInterfacesCard(ctx, scale), receivers, counters, NetworkActionButtonsRow(ctx, scale));
        col.Margin = Ui.Pad(4);
        return TabSurface(HiddenScroll(col));
    }

    private static UIElement NetworkInterfacesCard(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var interfaces = BitchBoyEngine.GetLocalNetworkInterfaces();
        var col = Ui.VFill(4, Ui.H(8,
            Ui.Icon("network", 13 * scale, ctx.Accent),
            Ui.TB("Host Network Interfaces", 13 * scale, Colors.White),
            Ui.Spacer(),
            Ui.T("Target IP Addresses", 12 * scale, FontWeights.Medium, Pal.White(0.66))));

        foreach (var iface in interfaces)
        {
            var ip = iface.Ip;
            var row = Ui.H(8,
                Ui.Dot(iface.IsLoopback ? Pal.SystemBlue : Pal.SystemGreen, 5 * scale),
                Ui.T(iface.Name, 13 * scale, FontWeights.Medium, Pal.White(0.8), mono: true),
                Ui.Spacer(),
                Ui.TB(ip, 13 * scale, ctx.Accent),
                Ui.Btn(Ui.Icon("doc.on.doc", 12 * scale, Pal.White(0.7)), () =>
                {
                    ClipboardHelper.SetText(ip);
                    e.Play(SoundEffect.KeyTap);
                    e.Log($"Copied {ip} to clipboard");
                }, "Copy IP to clipboard"));
            col.Children.Add(Ui.Box(row, Pal.White(1, 0.03), 3.5, null, 1, Ui.Pad(5, 2.5)).Stretch());
        }

        return Ui.Box(col, Pal.White(0, 0.4), 6, ctx.Accent.WithOpacity(0.25), 0.8, Ui.Pad(6));
    }

    private static UIElement ActiveReceiversCard(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var col = Ui.VFill(4,
            Ui.H(8, Ui.Icon("antenna.radiowaves.left.and.right", 13 * scale, Pal.SystemYellow),
                Ui.TB("Active Protocol Receivers", 13 * scale, Colors.White), Ui.Spacer()),
            StatusRow("OSC UDP Receiver", e.IsOSCListenerActive ? "Online" : "Ready", e.IsOSCListenerActive ? Pal.SystemGreen : Pal.SystemYellow,
                $"IP: {e.OscIncomingHost} | Port: {e.OscIncomingPort}", $"{e.OscPacketsCount} pkts", scale),
            StatusRow($"{NetworkMidiName} Receiver", e.IsConnected ? "Hardware Online" : "Listening", e.IsConnected ? Pal.SystemGreen : Pal.SystemCyan,
                $"Dev: {e.SelectedMIDIInputDevice} | {(e.SelectedMIDIInputChannel == 0 ? "Omni (All Ch)" : $"Ch {e.SelectedMIDIInputChannel}")}",
                $"{e.MidiPacketsCount} msgs", scale),
            StatusRow("Art-Net 4 DMX", e.IsArtNetListenerActive ? "Online" : "Ready", e.IsArtNetListenerActive ? Pal.SystemGreen : Pal.SystemYellow,
                $"IP: {e.ArtNetIncomingHost} | Port: {e.ArtNetIncomingPort} | Univ: {e.ArtNetIncomingUniverse}", $"{e.DmxPacketsCount} frames", scale),
            StatusRow("sACN ANSI E1.31", e.IsSACNListenerActive ? "Online" : "Ready", e.IsSACNListenerActive ? Pal.SystemGreen : Pal.SystemYellow,
                $"Port: {e.SacnIncomingPort} | Univ: {e.SacnIncomingUniverse}", $"{e.DmxPacketsCount} frames", scale),
            StatusRow("MIDI Show Control (MSC)", "ACTIVE", Pal.SystemPurple,
                $"Dev ID: {e.MscDeviceID} | Format: {(byte)e.MscCommandFormat}", $"{e.MscPacketsCount} cues", scale));
        return Ui.Box(col, Pal.White(0, 0.4), 6, Pal.White(1, 0.12), 0.8, Ui.Pad(6));
    }

    /// <summary>Swift networkProtocolStatusRow.</summary>
    private static UIElement StatusRow(string title, string badge, Color badgeColor, string details, string packets, double scale)
    {
        var col = Ui.VFill(2,
            Ui.H(8, Ui.TB(title, 13 * scale, Colors.White), Ui.Spacer(),
                Ui.Box(Ui.TB(badge, 12 * scale, Colors.Black), badgeColor, 2.5, null, 1, Ui.Pad(3.5, 1))),
            Ui.H(8, Ui.T(details, 12 * scale, null, Pal.White(0.7)), Ui.Spacer(),
                Ui.T(packets, 12 * scale, FontWeights.Medium, badgeColor)));
        return Ui.Box(col, Pal.White(1, 0.03), 4, null, 1, Ui.Pad(4.5)).Stretch();
    }

    private static UIElement TelemetryCountersRow(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        return Ui.H(4,
            TelemetryCounterPill("Total RX", $"{e.TotalPacketsReceived}", ctx.Accent, scale).Flex(),
            TelemetryCounterPill("MIDI RX", $"{e.MidiPacketsCount}", Pal.SystemGreen, scale).Flex(),
            TelemetryCounterPill("OSC RX", $"{e.OscPacketsCount}", Pal.SystemOrange, scale).Flex(),
            TelemetryCounterPill("DMX RX", $"{e.DmxPacketsCount}", Pal.SystemYellow, scale).Flex(),
            TelemetryCounterPill("MSC RX", $"{e.MscPacketsCount}", Pal.SystemBlue, scale).Flex());
    }

    /// <summary>Swift telemetryCounterPill.</summary>
    private static Border TelemetryCounterPill(string title, string value, Color color, double scale)
    {
        var valueText = new Viewbox
        {
            Child = Ui.TB(value, 13 * scale, color),
            StretchDirection = StretchDirection.DownOnly,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var col = Ui.V(1.5, Ui.T(title, 12 * scale, FontWeights.Medium, Pal.White(0.70)), valueText);
        col.HorizontalAlignment = HorizontalAlignment.Center;
        return Ui.Box(col, Pal.White(0, 0.45), 4, color.WithOpacity(0.35), 0.8, Ui.Pad(0, 3));
    }

    private static UIElement NetworkActionButtonsRow(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var cfgRow = Ui.H(3, Ui.Icon("slider.horizontal.3", 13 * scale, Colors.White), Ui.TB("Configure Receiving Ports & Devices", 13 * scale, Colors.White));
        cfgRow.HorizontalAlignment = HorizontalAlignment.Center;
        var configure = Ui.Btn(Ui.Box(cfgRow, ctx.Accent, 4, null, 1, Ui.Pad(0, 4)), () =>
        {
            e.TerminalTab = TerminalTab.Settings;
            e.Play(SoundEffect.KeyTap);
        });
        var rescan = Ui.Btn(Ui.Box(Ui.H(3, Ui.Icon("arrow.triangle.2.circlepath", 13 * scale, Colors.White), Ui.TB("Re-Scan", 13 * scale, Colors.White)),
            Pal.White(1, 0.12), 4, null, 1, Ui.Pad(8, 4)), () =>
        {
            e.ScanForBitchBoy();
            e.Play(SoundEffect.KeyTap);
        });
        return Ui.H(4, configure.Flex(), rescan);
    }

    // =========================================================================================
    // SETTINGS TAB
    // =========================================================================================

    private static FrameworkElement SettingsContent(ModuleContext ctx, double scale)
    {
        var col = Ui.VFill(8,
            SettingsTopHeader(ctx, scale),
            PerformanceCard(ctx, scale),
            UndoMemoryCard(ctx, scale),
            TerminalDisplayCard(ctx, scale),
            ctx.Reactive(() => OscSettingsCard(ctx, scale), nameof(BitchBoyEngine.OscIncomingPort), nameof(BitchBoyEngine.OscIncomingHost),
                nameof(BitchBoyEngine.IsOSCListenerActive)),
            ctx.Reactive(() => MidiSettingsCard(ctx, scale), nameof(BitchBoyEngine.SelectedMIDIInputDevice), nameof(BitchBoyEngine.SelectedMIDIInputChannel),
                nameof(BitchBoyEngine.AvailableInputSources), nameof(BitchBoyEngine.IsConnected)),
            ctx.Reactive(() => ArtNetSettingsCard(ctx, scale), nameof(BitchBoyEngine.IsArtNetListenerActive), nameof(BitchBoyEngine.ArtNetIncomingPort),
                nameof(BitchBoyEngine.ArtNetIncomingHost), nameof(BitchBoyEngine.ArtNetIncomingUniverse)),
            ctx.Reactive(() => SacnSettingsCard(ctx, scale), nameof(BitchBoyEngine.IsSACNListenerActive), nameof(BitchBoyEngine.SacnIncomingPort),
                nameof(BitchBoyEngine.SacnIncomingHost), nameof(BitchBoyEngine.SacnIncomingUniverse)),
            ctx.Reactive(() => MscSettingsCard(ctx, scale), nameof(BitchBoyEngine.MscDeviceID), nameof(BitchBoyEngine.MscCommandFormat),
                nameof(BitchBoyEngine.MscAutoTriggerOnInbound)),
            SettingsBottomSaveButton(ctx, scale));
        col.Margin = Ui.Pad(4);
        return TabSurface(HiddenScroll(col));
    }

    /// <summary>Calls <paramref name="onChange"/> on the UI thread when one of the engine properties changes while the owner is loaded.</summary>
    private static void Watch(ModuleContext ctx, FrameworkElement owner, Action onChange, params string[] props)
    {
        var set = props.ToHashSet();
        PropertyChangedEventHandler h = (_, a) =>
        {
            if (a.PropertyName != null && !set.Contains(a.PropertyName)) return;
            owner.Dispatcher.BeginInvoke(onChange);
        };
        owner.Loaded += (_, _) =>
        {
            ctx.Engine.PropertyChanged -= h;
            ctx.Engine.PropertyChanged += h;
            onChange();
        };
        owner.Unloaded += (_, _) => ctx.Engine.PropertyChanged -= h;
    }

    private static TextBlock Medium(string text, double size, Color color) => Ui.T(text, size, FontWeights.Medium, color);

    private static Border SettingsCard(UIElement content, Color stroke, double pad = 6, Color? fill = null, double strokeWidth = 0.8) =>
        Ui.Box(content, fill ?? Pal.White(1, 0.03), 6, stroke, strokeWidth, Ui.Pad(pad));

    private static Border CapsulePill(string text, double size, Color fg)
    {
        var t = Ui.TB(text, size, fg);
        var b = Ui.Box(t, Pal.White(0, 0.6), 0, null, 1, Ui.Pad(6, 2));
        b.SizeChanged += (_, _) => b.CornerRadius = new CornerRadius(b.ActualHeight / 2);
        return b;
    }

    private static Button ApplyButton(string text, Color fill, double scale, Action onClick, double vPad = 3, string icon = "arrow.clockwise") =>
        Ui.Btn(Ui.Box(Ui.H(3, Ui.Icon(icon, 12 * scale, Colors.Black), Ui.TB(text, 12 * scale, Colors.Black)), fill, 3.5, null, 1, Ui.Pad(6, vPad)), onClick)
            .Align(HorizontalAlignment.Left);

    private static FlexStack Labeled(string label, UIElement field, double scale) =>
        Ui.VFill(2, Medium(label, 12 * scale, Pal.White(0.74)), field);

    private static TextBox PortField(int value, Action<int> set, double scale, double width, string placeholder)
    {
        var tb = Ui.NumberField(value, set, 0, 65535, 13 * scale, width);
        tb.Tag = placeholder;
        tb.HorizontalAlignment = HorizontalAlignment.Left;
        return tb;
    }

    private static UIElement SettingsTopHeader(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        return Ui.H(8,
            Ui.Icon("slider.horizontal.3", 13 * scale, Pal.SystemYellow),
            Ui.TB("Protocol Receiving Configuration", 13 * scale, Colors.White),
            Ui.Spacer(),
            Ui.Btn(Ui.Box(Ui.TB("Done", 12 * scale, Colors.White), ctx.Accent, 3, null, 1, Ui.Pad(6, 2)), () =>
            {
                e.TerminalTab = TerminalTab.Console;
                e.Play(SoundEffect.KeyTap);
            })).Margin(Ui.Pad(4, 0));
    }

    private static UIElement PerformanceCard(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var top = ctx.Reactive(() =>
        {
            var is120 = e.TargetFPS == 120;
            var is60 = e.TargetFPS == 60;
            var header = Ui.H(5,
                Ui.Icon("bolt.fill", 12 * scale, ctx.Accent),
                Ui.TB("Promotion 120 FPS & Graphics Performance", 12 * scale, ctx.HeaderText),
                Ui.Spacer(),
                CapsulePill($"{e.TargetFPS} FPS", 12 * scale, is120 ? Pal.SystemGreen : Pal.SystemAccent));

            Button FpsButton(int fps, string label, bool active, Color activeBg, Color activeFg)
            {
                var fg = active ? activeFg : Colors.White;
                var row = Ui.H(4, Ui.Icon(active ? "checkmark.circle.fill" : "circle", 12 * scale, fg), Medium(label, 12 * scale, fg));
                row.HorizontalAlignment = HorizontalAlignment.Center;
                return Ui.Btn(Ui.Box(row, active ? activeBg : Pal.White(1, 0.08), 4, null, 1, Ui.Pad(0, 5)), () => e.SetTargetFPS(fps)).Flex();
            }

            var buttons = Ui.H(8,
                FpsButton(120, "120 FPS // ProMotion Ultra", is120, Pal.SystemGreen, Pal.SystemGreen),
                FpsButton(60, "60 FPS // Standard (Power Saver)", is60, Pal.SystemAccent.WithOpacity(0.25), Pal.SystemAccent));

            return Ui.VFill(6, header,
                Ui.Wrap("Ultra-smooth high refresh rate ProMotion rendering for reactive key shockwaves and procedural lighting, with intelligent USB MIDI rate-limiting to preserve hardware throughput.",
                    11 * scale, Pal.White(0.70)),
                buttons);
        }, nameof(BitchBoyEngine.TargetFPS), nameof(BitchBoyEngine.CurrentTheme));

        var live = ctx.Reactive(() => Ui.H(12,
                Ui.H(4, Ui.Dot(Pal.SystemGreen, 5), Medium($"Live FPS: {e.MeasuredFPS.ToString("F1", CultureInfo.InvariantCulture)}", 11 * scale, Pal.SystemGreen)),
                Medium($"Frame Latency: {e.FrameLatencyMs.ToString("F2", CultureInfo.InvariantCulture)} ms", 11 * scale, Pal.White(0.76)),
                Medium("Hardware Bus: 60 Hz Throttled", 11 * scale, Pal.White(0.76))),
            nameof(BitchBoyEngine.MeasuredFPS), nameof(BitchBoyEngine.FrameLatencyMs));
        live.Margin = new Thickness(0, 2, 0, 0);
        live.HorizontalContentAlignment = HorizontalAlignment.Left;

        return SettingsCard(Ui.VFill(6, top, live), Pal.White(1, 0.10), 8, Pal.White(1, 0.04), 1);
    }

    private static UIElement UndoMemoryCard(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var header = ctx.Reactive(() => Ui.H(5,
                Ui.Icon("arrow.uturn.backward.circle.fill", 12 * scale, ctx.Accent),
                Ui.TB("Undo Steps Memory & Recovery", 12 * scale, ctx.HeaderText),
                Ui.Spacer(),
                CapsulePill($"{e.UndoStepsCount} / {e.MaxUndoSteps} Steps", 12 * scale, ctx.Accent)),
            nameof(BitchBoyEngine.UndoStepsCount), nameof(BitchBoyEngine.MaxUndoSteps), nameof(BitchBoyEngine.CurrentTheme));

        // Slider row is built once so a drag is never interrupted by a rebuild; it follows outside changes via Watch.
        var valueLabel = Ui.TB($"{e.MaxUndoSteps}", 12 * scale, ctx.Accent);
        valueLabel.Width = 35;
        valueLabel.TextAlignment = TextAlignment.Right;
        var slider = Ui.Slider(e.MaxUndoSteps, 10, 200, v =>
        {
            e.SetMaxUndoSteps((int)v);
            valueLabel.Text = $"{e.MaxUndoSteps}";
        }, ctx.Accent, 10);
        var sliderRow = Ui.H(8, Medium("Buffer Limit:", 12 * scale, Pal.White(0.75)), slider.Flex(), valueLabel);
        Watch(ctx, sliderRow, () =>
        {
            if (!slider.IsMouseCaptured) slider.Value = e.MaxUndoSteps;
            valueLabel.Text = $"{e.MaxUndoSteps}";
        }, nameof(BitchBoyEngine.MaxUndoSteps));

        var buttons = ctx.Reactive(() =>
        {
            Button UndoBtn(string icon, string label, bool enabled, Action act)
            {
                var fg = enabled ? Colors.White : Pal.White(1, 0.25);
                return Ui.Btn(Ui.Box(Ui.H(4, Ui.Icon(icon, 12 * scale, fg), Medium(label, 12 * scale, fg)),
                    Pal.White(1, enabled ? 0.12 : 0.04), 4, null, 1, Ui.Pad(8, 4)), act, null, enabled);
            }
            return Ui.H(8,
                UndoBtn("arrow.uturn.backward", "Undo (Ctrl+Z)", e.CanUndo, e.Undo),
                UndoBtn("arrow.uturn.forward", "Redo (Ctrl+Shift+Z)", e.CanRedo, e.Redo),
                Ui.Spacer(),
                Ui.Btn(Ui.Box(Ui.H(4, Ui.Icon("trash.fill", 11 * scale, Pal.White(0.92)), Medium("Clear History", 11 * scale, Pal.White(0.92))),
                    Pal.SystemRed.WithOpacity(0.20), 4, null, 1, Ui.Pad(7, 4)), e.ClearUndoHistory, null, e.CanUndo || e.CanRedo));
        }, nameof(BitchBoyEngine.CanUndo), nameof(BitchBoyEngine.CanRedo), nameof(BitchBoyEngine.UndoStepsCount));

        return SettingsCard(Ui.VFill(6, header,
            Ui.Wrap("Deep snapshot buffer allows rolling back any control customization, LED velocity, macro, or FX frame changes.", 11 * scale, Pal.White(0.70)),
            sliderRow, buttons), Pal.White(1, 0.10), 8, Pal.White(1, 0.04), 1);
    }

    private static UIElement TerminalDisplayCard(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var header = ctx.Reactive(() => Ui.H(8,
                Ui.Icon("textformat.size", 13, Pal.SystemYellow),
                Ui.TB("Terminal Text & Display Settings", 13 * scale, Colors.White),
                Ui.Spacer(),
                Ui.Box(Ui.TB(e.TerminalFontSize.ToString("F1", CultureInfo.InvariantCulture) + " pt", 12 * scale, ctx.Accent),
                    Pal.White(0, 0.45), 3.5, null, 1, Ui.Pad(6, 2))),
            nameof(BitchBoyEngine.TerminalFontSize), nameof(BitchBoyEngine.CurrentTheme));

        var slider = Ui.Slider(e.TerminalFontSize, 8.5, 22.0, v => e.SetTerminalFontSize(v), ctx.Accent, 0.5);
        var sliderRow = Ui.H(8,
            Ui.TB("A", 11 * scale, Pal.White(0.74)),
            slider.Flex(),
            Ui.TB("A", 15 * scale, Colors.White),
            Ui.Btn(Ui.Box(Ui.TB("Default", 12 * scale, Colors.White), ctx.Accent, 3.5, null, 1, Ui.Pad(6, 3)), () =>
            {
                e.ResetTerminalFontSize();
                e.Play(SoundEffect.KnobTick);
            }));
        Watch(ctx, sliderRow, () =>
        {
            if (!slider.IsMouseCaptured) slider.Value = e.TerminalFontSize;
        }, nameof(BitchBoyEngine.TerminalFontSize));

        var presets = ctx.Reactive(() =>
        {
            var row = Ui.H(3, Medium("Presets:", 12 * scale, Pal.White(0.66)));
            foreach (var (sizeVal, label) in new[] { (8.5, "Tiny 8.5pt"), (10.0, "Compact 10pt"), (11.5, "Default 11.5pt"), (13.5, "Medium 13.5pt"), (16.0, "Large 16pt"), (18.0, "X-Large 18pt") })
            {
                var active = Math.Abs(e.TerminalFontSize - sizeVal) < 0.25;
                var sv = sizeVal;
                row.Children.Add(Ui.Btn(Ui.Box(Medium(label, 11 * scale, active ? ctx.Accent : Pal.White(0.75)),
                        active ? ctx.Accent.WithOpacity(0.3) : Pal.White(1, 0.06), 3, null, 1, Ui.Pad(4, 2)),
                    () =>
                    {
                        e.SetTerminalFontSize(sv);
                        e.Play(SoundEffect.KeyTap);
                    }));
            }
            return row;
        }, nameof(BitchBoyEngine.TerminalFontSize), nameof(BitchBoyEngine.CurrentTheme));
        presets.HorizontalContentAlignment = HorizontalAlignment.Left;

        var preview = ctx.Reactive(() =>
        {
            var fs = e.TerminalFontSize;
            var line1 = Ui.H(4,
                Ui.T("13:40:12.000", Math.Max(9.5, fs - 0.5) * scale, null, Pal.White(0.64), mono: true).Size(Math.Max(58 * scale, fs * scale * 6.5)),
                new Border
                {
                    Width = Math.Max(48 * scale, fs * scale * 5.0),
                    Child = Ui.Box(Ui.TB("MIDI Out", Math.Max(9.5, fs - 0.5) * scale, Colors.Black), Pal.SystemTeal, 2.5, null, 1, Ui.Pad(3.5, 1))
                        .Align(HorizontalAlignment.Left),
                },
                Ui.T("CC #5 Value: 127", fs * scale, FontWeights.Medium, Pal.SystemTeal),
                Ui.Spacer(),
                Ui.T("B0 05 7F", Math.Max(9, fs - 1.0) * scale, null, Pal.White(0.62), mono: true));
            var line2 = Ui.H(4,
                Ui.TB("❯", (fs + 1.0) * scale, ctx.Accent),
                Ui.T("/qlab/cue/1/start", fs * scale, null, Colors.White, mono: true));
            return Ui.VFill(3,
                Medium("Live Terminal Preview:", 11 * scale, Pal.White(0.66)),
                Ui.Box(Ui.VFill(2, line1, line2), Pal.White(0, 0.6), 4, Pal.White(1, 0.1), 0.8, Ui.Pad(5)));
        }, nameof(BitchBoyEngine.TerminalFontSize), nameof(BitchBoyEngine.CurrentTheme));

        return SettingsCard(Ui.VFill(6, header,
            Ui.Wrap("Adjust font size of incoming protocol packets (MIDI, OSC, DMX, SYS) and outgoing prompt commands:", 12 * scale, Pal.White(0.76)),
            sliderRow, presets, preview), Pal.SystemYellow.WithOpacity(0.3));
    }

    private static UIElement OscSettingsCard(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var header = Ui.H(8, Ui.Icon("wave.3.forward.circle.fill", 13, Pal.SystemOrange),
            Ui.TB("OSC (Open Sound Control) Receiver", 13 * scale, Colors.White), Ui.Spacer(),
            Ui.Dot(e.IsOSCListenerActive ? Pal.SystemGreen : Pal.SystemYellow, 5));

        var fields = Ui.H(6,
            Labeled("Receiving Port:", PortField(e.OscIncomingPort, v => e.OscIncomingPort = (ushort)v, scale, 75 * scale, "8000"), scale),
            Labeled("Receiving IP / Bind Host:", Ui.TextField(e.OscIncomingHost, s => e.OscIncomingHost = s, "0.0.0.0 (All Interfaces)", 13 * scale, true), scale).Flex());

        var presets = Ui.H(3, Medium("Presets:", 12 * scale, Pal.White(0.66)));
        foreach (var (portVal, label) in new[] { (8000, "8000 (Default)"), (53000, "53000 (QLab)"), (9000, "9000 (Resolume)"), (7000, "7000 (TouchOSC)") })
        {
            var active = e.OscIncomingPort == portVal;
            var p = (ushort)portVal;
            presets.Children.Add(Ui.Btn(Ui.Box(Medium(label, 12 * scale, active ? Pal.SystemOrange : Pal.White(0.75)),
                    active ? Pal.SystemOrange.WithOpacity(0.3) : Pal.White(1, 0.06), 3, null, 1, Ui.Pad(4, 2)),
                () =>
                {
                    e.OscIncomingPort = p;
                    e.StartOSCListener(p, e.OscIncomingHost);
                    e.Play(SoundEffect.KeyTap);
                }));
        }

        var apply = ApplyButton("Apply & Restart OSC Listener", Pal.SystemOrange, scale, () => e.UpdateOSCReceiver(e.OscIncomingPort, e.OscIncomingHost));
        return SettingsCard(Ui.VFill(5, header, fields, presets, apply), Pal.SystemOrange.WithOpacity(0.3));
    }

    private static UIElement MidiSettingsCard(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var header = Ui.H(8, Ui.Icon("pianokeys.fill", 13, Pal.SystemGreen),
            Ui.TB($"{NetworkMidiName} Receiving Device & Channel", 13 * scale, Colors.White), Ui.Spacer(),
            Ui.Dot(e.IsConnected ? Pal.SystemGreen : Pal.SystemYellow, 5));

        var devOptions = new List<(string, string)> { ("ALL", "Omni · All Connected MIDI Devices"), ("AUTO", "Auto-Detect (BitchBoy Hardware Only)") };
        devOptions.AddRange(e.AvailableInputSources.Select(s => (s, s)));
        var devPicker = Ui.Picker(devOptions, e.SelectedMIDIInputDevice, v =>
        {
            if (v == e.SelectedMIDIInputDevice) return;
            e.SelectedMIDIInputDevice = v;
            e.UpdateMIDIReceiver(v, e.SelectedMIDIInputChannel);
        }, 12 * scale).Stretch();

        var chOptions = new List<(int, string)> { (0, "Omni (All Channels)") };
        chOptions.AddRange(Enumerable.Range(1, 16).Select(ch => (ch, $"Channel {ch}")));
        var chPicker = Ui.Picker(chOptions, e.SelectedMIDIInputChannel, v =>
        {
            if (v == e.SelectedMIDIInputChannel) return;
            e.SelectedMIDIInputChannel = v;
            e.UpdateMIDIReceiver(e.SelectedMIDIInputDevice, v);
        }, 12 * scale, 140 * scale);

        var rescan = Ui.Btn(Ui.Box(Ui.H(3, Ui.Icon("arrow.triangle.2.circlepath", 12 * scale, Colors.Black), Ui.TB("Re-Scan MIDI", 12 * scale, Colors.Black)),
            Pal.SystemGreen, 3.5, null, 1, Ui.Pad(6, 4)), () =>
        {
            e.ScanForBitchBoy();
            e.Play(SoundEffect.KeyTap);
            e.Log($"Scanned {NetworkMidiName}: {e.AvailableInputSources.Count} input sources available");
        });

        return SettingsCard(Ui.VFill(5, header,
            Labeled("Receiving MIDI Input Device:", devPicker, scale),
            Ui.H(8, Labeled("Receiving Channel:", chPicker, scale), Ui.Spacer(), rescan)), Pal.SystemGreen.WithOpacity(0.3));
    }

    private static FrameworkElement SmallSwitch(bool isOn, Action<bool> onChange, double scaleEffect)
    {
        var t = Ui.Toggle(isOn, onChange);
        t.RenderTransformOrigin = new Point(0.5, 0.5);
        t.RenderTransform = new ScaleTransform(scaleEffect, scaleEffect);
        return t;
    }

    private static UIElement ArtNetSettingsCard(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var header = Ui.H(8, Ui.Icon("lightbulb.fill", 13, Pal.SystemYellow),
            Ui.TB("Art-Net 4 DMX Receiver", 13 * scale, Colors.White), Ui.Spacer(),
            SmallSwitch(e.IsArtNetListenerActive, active =>
            {
                if (active == e.IsArtNetListenerActive) return;
                e.IsArtNetListenerActive = active;
                if (active) e.StartArtNetListener(e.ArtNetIncomingPort);
                else e.StopArtNetListener();
            }, 0.65));

        var fields = Ui.H(6,
            Labeled("Receiving UDP Port:", PortField(e.ArtNetIncomingPort, v => e.ArtNetIncomingPort = (ushort)v, scale, 75 * scale, "6454"), scale),
            Labeled("Receiving IP / Bind:", Ui.TextField(e.ArtNetIncomingHost, s => e.ArtNetIncomingHost = s, "0.0.0.0", 13 * scale, true), scale).Flex(),
            Labeled("Universe:", PortField(e.ArtNetIncomingUniverse, v => e.ArtNetIncomingUniverse = (ushort)v, scale, 50 * scale, "0"), scale));

        var apply = ApplyButton("Apply & Restart Art-Net Listener", Pal.SystemYellow, scale,
            () => e.UpdateArtNetReceiver(e.ArtNetIncomingPort, e.ArtNetIncomingHost, e.ArtNetIncomingUniverse));
        return SettingsCard(Ui.VFill(5, header, fields, apply), Pal.SystemYellow.WithOpacity(0.3));
    }

    private static UIElement SacnSettingsCard(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var header = Ui.H(8, Ui.Icon("sparkles", 13, Pal.SystemAccent),
            Ui.TB("sACN (ANSI E1.31) Receiver", 13 * scale, Colors.White), Ui.Spacer(),
            SmallSwitch(e.IsSACNListenerActive, active =>
            {
                if (active == e.IsSACNListenerActive) return;
                e.IsSACNListenerActive = active;
                if (active) e.StartSACNListener(e.SacnIncomingPort);
                else e.StopSACNListener();
            }, 0.65));

        var fields = Ui.H(6,
            Labeled("Receiving UDP Port:", PortField(e.SacnIncomingPort, v => e.SacnIncomingPort = (ushort)v, scale, 75 * scale, "5568"), scale),
            Labeled("Multicast / Unicast IP:", Ui.TextField(e.SacnIncomingHost, s => e.SacnIncomingHost = s, "0.0.0.0 (All Multicast)", 13 * scale, true), scale).Flex(),
            Labeled("Universe:", PortField(e.SacnIncomingUniverse, v => e.SacnIncomingUniverse = (ushort)v, scale, 50 * scale, "1"), scale));

        var apply = ApplyButton("Apply & Restart sACN Listener", Pal.SystemAccent, scale,
            () => e.UpdateSACNReceiver(e.SacnIncomingPort, e.SacnIncomingHost, e.SacnIncomingUniverse));
        return SettingsCard(Ui.VFill(5, header, fields, apply), Pal.SystemAccent.WithOpacity(0.3));
    }

    /// <summary>macOS Toggle(isOn:) with a label and no style: a checkbox.</summary>
    private static Button CheckboxRow(string label, bool isOn, Action<bool> onChange, double size, Color textColor)
    {
        var box = Ui.Box(isOn ? Ui.Icon("checkmark", 10, Colors.White) : null,
            isOn ? Pal.SystemAccent : Pal.White(1, 0.08), 3.5, isOn ? null : Pal.White(1, 0.25), 1, null, 14, 14);
        return Ui.Btn(Ui.H(6, box, Ui.T(label, size, null, textColor)), () => onChange(!isOn)).Align(HorizontalAlignment.Left);
    }

    private static UIElement MscSettingsCard(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var header = Ui.H(8, Ui.Icon("theatermasks.fill", 13, Pal.SystemPurple),
            Ui.TB("MSC (MIDI Show Control) Receiver", 13 * scale, Colors.White), Ui.Spacer());

        var idOptions = new List<(byte, string)> { (1, "1 (Default)") };
        for (var id = 0; id < 16; id++)
            if (id != 1) idOptions.Add(((byte)id, $"{id}"));
        idOptions.Add((127, "127 (All)"));
        var idPicker = Ui.Picker(idOptions, e.MscDeviceID, v => e.MscDeviceID = v, 12 * scale, 90 * scale);

        var fmtPicker = Ui.Picker(Enum.GetValues<MSCCommandFormat>().Select(f => (f, f.Label())), e.MscCommandFormat, v => e.MscCommandFormat = v, 12 * scale);

        var pickers = Ui.H(8,
            Labeled("Receiving Device ID (0..127):", idPicker, scale),
            Labeled("Command Format:", fmtPicker, scale));

        var auto = CheckboxRow("Auto-Trigger Cues on Incoming MSC Commands", e.MscAutoTriggerOnInbound, v => e.MscAutoTriggerOnInbound = v, 12 * scale, Pal.White(0.8));

        return SettingsCard(Ui.VFill(5, header, pickers, auto), Pal.SystemPurple.WithOpacity(0.3));
    }

    private static UIElement SettingsBottomSaveButton(ModuleContext ctx, double scale)
    {
        var e = ctx.Engine;
        var row = Ui.H(4, Ui.Icon("checkmark.circle.fill", 13 * scale, Colors.White), Ui.TB("Save & Apply All Protocol Settings", 13 * scale, Colors.White));
        row.HorizontalAlignment = HorizontalAlignment.Center;
        return Ui.Btn(Ui.Box(row, ctx.Accent, 4.5, null, 1, Ui.Pad(0, 5)), () =>
        {
            e.SaveProtocolSettings();
            e.TerminalTab = TerminalTab.Console;
            e.Play(SoundEffect.PresetSwitch);
            e.Log("All Protocol Receiving Settings Saved & Applied");
        }).Stretch();
    }
}
