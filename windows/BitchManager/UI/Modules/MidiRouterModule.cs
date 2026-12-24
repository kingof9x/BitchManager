using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BitchManager.Engine;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>
/// MIDI Router studio (Swift leftWingStudioPanel + leftWingMIDIRouterContent / leftWingTelemetryScopeContent /
/// leftWingMacrosContent): Router, Scope and Macros tabs.
/// </summary>
public static class MidiRouterModule
{
    public static FrameworkElement Build(ModuleContext ctx)
    {
        var e = ctx.Engine;

        UIElement? header = ctx.IsSpotlight ? null : ctx.Reactive(() =>
                ctx.StandardHeader("point.3.filled.connected.trianglepath.dotted", "MIDI Router",
                    e.MidiThruEnabled ? Pal.SystemGreen : Pal.SystemOrange) ?? new Border(),
            nameof(BitchBoyEngine.MidiThruEnabled));

        // Left Wing Tabs: ROUTER, SCOPE, MACROS
        var tabs = ctx.Reactive(() => Ui.H(3,
            ctx.TabButton("Router", e.LeftWingTab is "ROUTER" or "SHOWCONTROL", () => e.LeftWingTab = "ROUTER"),
            ctx.TabButton("Scope", e.LeftWingTab == "TELEMETRY", () => e.LeftWingTab = "TELEMETRY"),
            ctx.TabButton("Macros", e.LeftWingTab == "MACROS", () => e.LeftWingTab = "MACROS")).Stretch(),
            nameof(BitchBoyEngine.LeftWingTab));

        var body = ctx.Reactive(() => e.LeftWingTab switch
        {
            "TELEMETRY" => TelemetryScopeContent(ctx),
            "MACROS" => MacrosContent(ctx),
            _ => RouterContent(ctx),
        }, nameof(BitchBoyEngine.LeftWingTab));
        body.VerticalContentAlignment = VerticalAlignment.Top;
        var scroll = Ui.Scroll(body);
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        scroll.VerticalAlignment = VerticalAlignment.Stretch;

        var col = Ui.VFill(8, header, tabs, scroll.Flex());
        col.VerticalAlignment = VerticalAlignment.Stretch;
        var card = ctx.Card(col);
        card.VerticalAlignment = VerticalAlignment.Stretch;
        return card;
    }

    // ----- Router ------------------------------------------------------------------------------

    private static FrameworkElement RouterContent(ModuleContext ctx)
    {
        var e = ctx.Engine;

        // 1. Virtual MIDI Output Port Card (appears in Ableton, Bitwig, QLab, Resolume, etc.)
        var virtualCard = ctx.Reactive(() =>
        {
            var desc = Ui.Wrap("Select 'BitchBoy Virtual Out' in Ableton, Logic, QLab, Resolume, or any synth!", 13, Pal.White(0.74));
            var v = Ui.VFill(4,
                Ui.H(8,
                    Ui.Icon("dot.radiowaves.left.and.right", 13, e.VirtualOutEnabled ? Pal.SystemAccent : Pal.SystemGray),
                    Ui.TB("Virtual Port (All DAWs)", 13, Colors.White),
                    Ui.Spacer(),
                    Ui.Toggle(e.VirtualOutEnabled, on => e.VirtualOutEnabled = on).Size(30, 16)),
                Ui.T("Port Name: 'BitchBoy Virtual Out'", 13, FontWeights.Medium, ctx.Accent),
                desc);
            return Ui.Box(v, Pal.White(0.13, 0.85), 8, ctx.Accent.WithOpacity(0.45), 1, Ui.Pad(7));
        }, nameof(BitchBoyEngine.VirtualOutEnabled));

        // 2. Direct MIDI Output Destinations List
        var allApps = Ui.Btn(Ui.Box(Ui.T("All Apps", 12, FontWeights.Medium, Colors.White), Pal.White(1, 0.12), 4, null, 1, Ui.Pad(5, 2)),
            e.SelectAllExternalOutputs);
        var rescan = Ui.Btn(Ui.Box(Ui.T("↻", 13, FontWeights.Medium, ctx.Accent), Pal.White(1, 0.12), 4, null, 1, Ui.Pad(5, 2)),
            e.ScanForBitchBoy);
        var targetsHeader = Ui.H(8, Ui.TB("Send to Programs / Ports:", 13, ctx.HeaderText), Ui.Spacer(), allApps, rescan);

        var targetList = ctx.Reactive(() =>
        {
            var list = Ui.VFill(3);
            if (e.AvailableOutputTargets.Count == 0)
            {
                list.Children.Add(Ui.Wrap("No external MIDI ports detected. Use 'BitchBoy Virtual Out' or create a loopMIDI port.", 13, Pal.White(0.70), mono: true)
                    .Margin(Ui.Pad(4)));
            }
            else
            {
                foreach (var target in e.AvailableOutputTargets)
                {
                    var isSelected = e.SelectedOutputNames.Contains(target.Name);
                    var name = target.Name;
                    var text = Ui.V(0,
                        Ui.T(target.Name, 13, FontWeights.Medium, Colors.White),
                        Ui.T(target.IsHardwareBitchBoy ? "Hardware Controller Port" : "External App / Synth / Bus", 12, null,
                            target.IsHardwareBitchBoy ? Pal.SystemOrange : Pal.White(0.55), mono: true));
                    foreach (FrameworkElement c in text.Children) c.HorizontalAlignment = HorizontalAlignment.Left;
                    var row = Ui.H(6,
                        Ui.Icon(isSelected ? "checkmark.square.fill" : "square", 15, isSelected ? ctx.Accent : Pal.White(0.5)),
                        text, Ui.Spacer());
                    list.Children.Add(Ui.Btn(Ui.Box(row, isSelected ? ctx.Accent.WithOpacity(0.16) : Pal.White(0, 0.35), 5, null, 1, Ui.Pad(6, 4)),
                        () => e.ToggleOutputTarget(name)));
                }
            }
            var sv = Ui.Scroll(list);
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            sv.Height = 62;
            return Ui.Box(sv, Pal.White(0, 0.45), 6, null, 1, Ui.Pad(4));
        }, nameof(BitchBoyEngine.AvailableOutputTargets), nameof(BitchBoyEngine.SelectedOutputNames));

        // Audio MIDI Setup → loopMIDI on Windows
        var midiSetupRow = Ui.H(4, Ui.Icon("slider.horizontal.below.rectangle", 12, Pal.White(0.85)), Ui.T("loopMIDI", 12, FontWeights.Medium, Pal.White(0.85)));
        midiSetupRow.HorizontalAlignment = HorizontalAlignment.Center;
        var midiSetupBtn = Ui.Btn(Ui.Box(midiSetupRow, Pal.White(1, 0.08), 5, null, 1, Ui.Pad(0, 4)), e.OpenMIDISetupApp,
            "Open loopMIDI (create the 'BitchBoy Virtual Out' / 'BitchBoy Virtual In' ports)").Flex();

        var iconLabelRow = Ui.H(3, Ui.Icon("photo.badge.checkmark", 13, ctx.Accent), Ui.TB("MIDI Studio Icon", 12, ctx.Accent));
        iconLabelRow.HorizontalAlignment = HorizontalAlignment.Center;
        var iconMenu = Ui.MenuButton(Ui.Box(iconLabelRow, ctx.Accent.WithOpacity(0.22), 5, null, 1, Ui.Pad(0, 4)), () => new[]
        {
            MenuEntry.Header("Set Custom Image for 'BitchBoy' MIDI Icon"),
            MenuEntry.Item("Apply BitchBoy Mascot Icon to MIDI Studio", () => e.ApplyBitchBoyMIDIStudioIcon("MASCOT", null, false), "person.crop.square.fill"),
            MenuEntry.Item("Apply BitchBoy Badge Icon to MIDI Studio", () => e.ApplyBitchBoyMIDIStudioIcon("BADGE", null, false), "app.badge.fill"),
            MenuEntry.Item("Apply BitchBoy Word Logo to MIDI Studio", () => e.ApplyBitchBoyMIDIStudioIcon("LOGO", null, false), "textformat"),
            MenuEntry.Separator(),
            MenuEntry.Item("Choose Any Custom Image File (.png / .jpg / .ico)...", e.ChooseCustomMIDIStudioIconFromDisk, "folder.badge.plus"),
        }).Flex();

        var destinations = Ui.VFill(4, targetsHeader, targetList, Ui.H(4, midiSetupBtn, iconMenu).Stretch());

        // 3. Channel Remapper, Transpose & Velocity Curve
        var transformer = ctx.Reactive(() =>
        {
            var chOptions = new List<(int, string)> { (0, "Orig (CH 1)") };
            for (var ch = 1; ch <= 16; ch++) chOptions.Add((ch, $"Force CH {ch}"));
            var outCh = Ui.H(8,
                Ui.T("Out Channel:", 13, FontWeights.Medium, Pal.White(0.7)),
                Ui.Spacer(),
                Ui.Picker(chOptions, e.RemapChannel, v => e.RemapChannel = v, 13, 118));

            Button Step(string t, double hPad, Action act) =>
                Ui.Btn(Ui.Box(Ui.T(t, 13, FontWeights.Medium, Colors.White), Pal.White(1, 0.1), 3, null, 1, Ui.Pad(hPad, 2)), act);
            var tVal = e.TransposeSemitones >= 0 ? $"+{e.TransposeSemitones}" : $"{e.TransposeSemitones}";
            var tLabel = Ui.TB(tVal, 13, ctx.Accent);
            tLabel.Width = 28;
            tLabel.TextAlignment = TextAlignment.Center;
            var transpose = Ui.H(4,
                Ui.T("Transpose:", 13, FontWeights.Medium, Pal.White(0.7)),
                Ui.Spacer(),
                Step("-12", 4, () => e.TransposeSemitones = Math.Max(-24, e.TransposeSemitones - 12)),
                Step("-", 5, () => e.TransposeSemitones = Math.Max(-24, e.TransposeSemitones - 1)),
                tLabel,
                Step("+", 5, () => e.TransposeSemitones = Math.Min(24, e.TransposeSemitones + 1)),
                Step("+12", 4, () => e.TransposeSemitones = Math.Min(24, e.TransposeSemitones + 12)));

            var curve = Ui.H(3, Ui.T("Curve:", 13, FontWeights.Medium, Pal.White(0.7)), Ui.Spacer());
            foreach (var c in Enum.GetValues<MIDIVelocityCurve>())
            {
                var cc = c;
                curve.Children.Add(Ui.Btn(Ui.Box(Ui.T(c.RawValue(), 12, FontWeights.Medium, Colors.White),
                    e.VelocityCurve == c ? ctx.Accent : Pal.White(1, 0.08), 4, null, 1, Ui.Pad(5, 3)), () => e.VelocityCurve = cc));
            }

            var filters = Ui.H(6,
                ctx.FilterTogglePill("Keys", e.ForwardNotes, v => e.ForwardNotes = v),
                ctx.FilterTogglePill("Faders/cc", e.ForwardCCs, v => e.ForwardCCs = v),
                ctx.FilterTogglePill("UI Sim", e.ForwardUIInteractions, v => e.ForwardUIInteractions = v));

            var v = Ui.VFill(5, Ui.TB("MIDI Transformer & Filters", 13, ctx.HeaderText), outCh, transpose, curve, filters);
            return Ui.Box(v, Pal.White(0, 0.4), 8, null, 1, Ui.Pad(7));
        }, nameof(BitchBoyEngine.RemapChannel), nameof(BitchBoyEngine.TransposeSemitones), nameof(BitchBoyEngine.VelocityCurve),
           nameof(BitchBoyEngine.ForwardNotes), nameof(BitchBoyEngine.ForwardCCs), nameof(BitchBoyEngine.ForwardUIInteractions));

        // 4. Test Note & Panic Bar
        var testRow = Ui.H(3, Ui.Icon("music.note.list", 13, Colors.White), Ui.TB("Test Chord", 13, Colors.White));
        testRow.HorizontalAlignment = HorizontalAlignment.Center;
        var panicRow = Ui.H(3, Ui.Icon("exclamationmark.triangle.fill", 13, Pal.White(0.92)), Ui.TB("Panic Off", 13, Pal.White(0.92)));
        panicRow.HorizontalAlignment = HorizontalAlignment.Center;
        var actions = Ui.H(6,
            Ui.Btn(Ui.Box(testRow, Pal.SystemAccent, 6, null, 1, Ui.Pad(0, 6)), e.SendTestNoteToOutputs).Flex(),
            Ui.Btn(Ui.Box(panicRow, Pal.SystemRed, 6, null, 1, Ui.Pad(0, 6)), e.SendPanicAllNotesOffToOutputs).Flex());

        // Live TX Packet Strip
        var tx = ctx.Reactive(() => Ui.Box(Ui.VFill(2,
                Ui.H(8, Ui.T("TX Out Stream", 13, FontWeights.Medium, Pal.White(0.66)), Ui.Spacer(),
                    Ui.T($"Pkts: {e.TxPacketCount}", 13, FontWeights.Medium, ctx.Accent)),
                Ui.T(e.LastRoutedMessage, 13, FontWeights.Medium, Pal.SystemAccent)),
            Pal.White(0, 0.55), 6, null, 1, Ui.Pad(6)),
            nameof(BitchBoyEngine.TxPacketCount), nameof(BitchBoyEngine.LastRoutedMessage));

        return Ui.VFill(7, virtualCard, destinations, transformer, actions.Stretch(), tx);
    }

    // ----- Scope -------------------------------------------------------------------------------

    private static FrameworkElement TelemetryScopeContent(ModuleContext ctx)
    {
        var e = ctx.Engine;

        var vfaders = ctx.Reactive(() =>
        {
            var row = Ui.H(6);
            row.HorizontalAlignment = HorizontalAlignment.Center;
            for (var i = 0; i < 8; i++)
            {
                var val = e.Controls[49 + i].LiveValue;
                var bar = Ui.ZStack(
                    Ui.Box(null, Pal.White(1, 0.08), 3, null, 1, null, 20, 42),
                    Ui.Box(null, ctx.Accent, 3, null, 1, null, 20, Math.Max(3, val / 127.0 * 42.0)).Align(HorizontalAlignment.Center, VerticalAlignment.Bottom));
                bar.Width = 20;
                bar.Height = 42;
                var valText = Ui.T($"{val}", 12, FontWeights.Medium, ctx.Accent);
                valText.HorizontalAlignment = HorizontalAlignment.Center;
                var name = Ui.T($"VF{i + 1}", 12, FontWeights.Medium, Pal.White(0.76));
                name.HorizontalAlignment = HorizontalAlignment.Center;
                var col = Ui.V(2, valText, bar, name);
                col.VerticalAlignment = VerticalAlignment.Bottom;
                row.Children.Add(col);
            }
            return Ui.Box(row, Pal.White(0, 0.4), 8, null, 1, Ui.Pad(6));
        }, nameof(BitchBoyEngine.ControlsVersion), nameof(BitchBoyEngine.Controls));

        var hfaders = ctx.Reactive(() =>
        {
            var v = Ui.VFill(3);
            for (var idx = 57; idx < 69; idx++)
            {
                var item = e.Controls[idx];
                var label = Ui.T(item.Label, 13, FontWeights.Medium, Colors.White);
                label.Width = 26;
                var track = new Grid { Height = 6, VerticalAlignment = VerticalAlignment.Center };
                track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, item.LiveValue), GridUnitType.Star) });
                track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 127 - item.LiveValue), GridUnitType.Star) });
                var trackBg = new Border { Background = Pal.White(1, 0.1).Brush(), CornerRadius = new CornerRadius(2) };
                Grid.SetColumnSpan(trackBg, 2);
                track.Children.Add(trackBg);
                track.Children.Add(new Border { Background = Pal.SystemOrange.Brush(), CornerRadius = new CornerRadius(2), MinWidth = 3 });
                var valText = Ui.T(item.LiveValue.ToString("000"), 13, FontWeights.Medium, Pal.SystemOrange);
                valText.Width = 24;
                valText.TextAlignment = TextAlignment.Right;
                v.Children.Add(Ui.H(5, label, track.Flex(), valText).Stretch());
            }
            return Ui.Box(v, Pal.White(0, 0.4), 8, null, 1, Ui.Pad(6));
        }, nameof(BitchBoyEngine.ControlsVersion), nameof(BitchBoyEngine.Controls));

        var monitor = ctx.Reactive(() =>
        {
            var list = Ui.VFill(2);
            if (e.RouterPacketHistory.Count == 0)
                list.Children.Add(Ui.T("Waiting for MIDI packets...", 13, null, Pal.White(0.66)));
            else
                foreach (var pkt in e.RouterPacketHistory)
                    list.Children.Add(Ui.T(pkt, 13, null, Pal.SystemAccent, mono: true));
            var sv = Ui.Scroll(list);
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            sv.Height = 54;
            return Ui.Box(sv, Pal.White(0, 0.55), 6, null, 1, Ui.Pad(6));
        }, nameof(BitchBoyEngine.RouterPacketHistory));

        return Ui.VFill(8,
            Ui.TB("8 Vertical Faders (CC 0–7)", 13, ctx.HeaderText),
            vfaders,
            Ui.TB("4 Horiz Faders & 8 Knobs (CC 8–11, 20–27)", 13, ctx.HeaderText),
            hfaders,
            Ui.TB("Live MIDI HEX Packet Monitor", 13, ctx.HeaderText),
            monitor);
    }

    // ----- Macros ------------------------------------------------------------------------------

    private static readonly byte[] PartyPalette = { 72, 61, 96, 74, 87, 33, 78, 41, 67, 57, 3 };

    private static FrameworkElement MacrosContent(ModuleContext ctx)
    {
        var e = ctx.Engine;

        // Tap Tempo BPM Clock
        var clock = ctx.Reactive(() =>
        {
            var text = Ui.VFill(2,
                Ui.TB("Master Clock · Tap Tempo", 13, ctx.HeaderText),
                Ui.TB($"{(int)e.TapTempoBPM} BPM (FX: {e.FxSpeed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}x)", 12, ctx.Accent));
            var tap = Ui.Btn(Ui.Box(Ui.TB("Tap BPM", 13, Colors.White), ctx.Accent, 8, null, 1, Ui.Pad(10, 8)), e.RegisterTapTempo);
            tap.VerticalAlignment = VerticalAlignment.Center;
            return Ui.Box(Ui.H(8, text, Ui.Spacer(), tap), Pal.White(0, 0.45), 8, null, 1, Ui.Pad(8));
        }, nameof(BitchBoyEngine.TapTempoBPM), nameof(BitchBoyEngine.FxSpeed));

        var scenes = Ui.GridOf(2, 6, 6, new UIElement[]
        {
            ctx.MacroTriggerPad("Zero All Faders", "arrow.down.to.line", () =>
            {
                for (var i = 49; i < 61; i++) e.SetControlLiveValue(i, 0);
            }),
            ctx.MacroTriggerPad("Max All Faders", "arrow.up.to.line", () =>
            {
                for (var i = 49; i < 61; i++) e.SetControlLiveValue(i, 127);
            }),
            ctx.MacroTriggerPad("Center 8 Knobs", "dial.medium.fill", () =>
            {
                for (var i = 61; i < 69; i++) e.SetControlLiveValue(i, 64);
            }),
            ctx.MacroTriggerPad("Party Spark LEDs", "sparkles", () =>
            {
                for (var i = 0; i < 49; i++)
                {
                    var v = PartyPalette[Random.Shared.Next(PartyPalette.Length)];
                    e.Controls[i].IdleVelocity = v;
                    e.Controls[i].CurrentLED = v;
                }
                e.NotifyControls();
                for (var i = 0; i < 49; i++) e.SendNoteOn(e.Controls[i].Number, e.Controls[i].CurrentLED);
                e.SaveCurrentSlot();
            }),
            ctx.MacroTriggerPad("All 49 LEDs White", "sun.max.fill", () => e.SetZoneLEDs(0, 49, 3)),
            ctx.MacroTriggerPad("Blackout All 49", "moon.fill", e.BlackoutPanic),
            ctx.MacroTriggerPad("Send C-Maj9 Chord", "pianokeys", e.SendTestNoteToOutputs),
            ctx.MacroTriggerPad("All Notes Off", "xmark.octagon.fill", e.SendPanicAllNotesOffToOutputs),
        });

        void SetQwerty(int idx, string key)
        {
            if (idx >= e.Controls.Count) return;
            e.Controls[idx].ActionType = ActionType.Qwerty;
            e.Controls[idx].QwertySteps = new List<QwertyStep> { new() { Key = key } };
        }

        void Finish()
        {
            e.NotifyControls();
            e.SaveCurrentSlot();
            e.Play(SoundEffect.KnobTick);
        }

        var profiles = Ui.GridOf(2, 6, 6, new UIElement[]
        {
            ctx.MacroTriggerPad("DAW Transport", "play.circle.fill", () =>
            {
                SetQwerty(0, "space");
                SetQwerty(1, "r");
                SetQwerty(2, "return");
                Finish();
            }),
            ctx.MacroTriggerPad("OBS Stream Deck", "video.fill", () =>
            {
                var fkeys = new[] { "f13", "f14", "f15", "f16", "f17", "f18", "f19", "f20", "f21" };
                for (var i = 0; i < fkeys.Length; i++) SetQwerty(40 + i, fkeys[i]);
                Finish();
            }),
            ctx.MacroTriggerPad("Video Edit J/k/l", "film.fill", () =>
            {
                var keys = new[] { "j", "k", "l", "c", "v", "b", "z" };
                for (var i = 0; i < keys.Length; i++) SetQwerty(i, keys[i]);
                Finish();
            }),
            ctx.MacroTriggerPad("Clear All to MIDI", "arrow.counterclockwise", () =>
            {
                for (var i = 0; i < 49; i++)
                {
                    e.Controls[i].ActionType = ActionType.Passthrough;
                    e.Controls[i].QwertySteps.Clear();
                }
                Finish();
            }),
        });

        return Ui.VFill(8,
            clock,
            Ui.TB("8 Instant Hardware Scene Macros", 13, ctx.HeaderText),
            scenes,
            Ui.TB("Quick QWERTY Keyboard Profiles", 13, Pal.SystemYellow),
            profiles);
    }
}
