using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using BitchManager.Engine;
using BitchManager.Models;
using BitchManager.Platform;

namespace BitchManager.UI;

// Swift TutorialAnchorKey / .tutorialAnchor(_:) / StudioModuleID.tutorialAnchorID live in UI/ModuleContext.cs (TutorialAnchors).

/// <summary>Snapshot of engine state taken when a step begins, so tasks only complete on a real change (Swift TutorialBaseline).</summary>
public sealed class TutorialBaseline
{
    public readonly int SelectedIndex;
    public readonly int ActiveSlot;
    public readonly string[] SlotNames;
    public readonly byte[] IdleVelocities;
    public readonly byte[] ActiveVelocities;
    public readonly string[] CustomNames;
    public readonly int QwertyCount;
    public readonly byte[] LiveValues;
    public readonly string StreamMessage;
    public readonly string? CopiedConfig;
    public readonly int RedoCount;
    public readonly int TxCount;
    public readonly List<byte[]> FxFrames;
    public readonly int DetachedCount;
    public readonly ChassisTheme Theme;
    public readonly double UiScale;
    public readonly bool AutoFit;
    public readonly bool AlwaysOnTop;

    public TutorialBaseline(BitchBoyEngine engine)
    {
        SelectedIndex = engine.SelectedIndex;
        ActiveSlot = engine.ActiveSlot;
        SlotNames = engine.Slots.Select(s => s.Name).ToArray();
        IdleVelocities = engine.Controls.Select(c => c.IdleVelocity).ToArray();
        ActiveVelocities = engine.Controls.Select(c => c.ActiveVelocity).ToArray();
        CustomNames = engine.Controls.Select(c => c.CustomName).ToArray();
        QwertyCount = engine.Controls.Count(c => c.ActionType == ActionType.Qwerty);
        LiveValues = engine.Controls.Select(c => c.LiveValue).ToArray();
        StreamMessage = engine.LastStreamMessage;
        CopiedConfig = Snapshot(engine.CopiedControlConfig);
        RedoCount = engine.RedoStepsCount;
        TxCount = engine.TxPacketCount;
        FxFrames = engine.EditingCustomFX.Frames.Select(f => (byte[])f.Clone()).ToList();
        DetachedCount = engine.DetachedModules.Count;
        Theme = engine.CurrentTheme;
        UiScale = engine.UiScale;
        AutoFit = engine.AutoFitWindow;
        AlwaysOnTop = engine.IsWindowAlwaysOnTop;
    }

    /// <summary>Value snapshot of the copied control config (Swift compares the Equatable struct by value).</summary>
    public static string? Snapshot(ControlClipboardData? d)
    {
        if (d == null) return null;
        try { return JsonSerializer.Serialize(d); } catch { return d.GetHashCode().ToString(); }
    }

    public static bool FramesEqual(List<byte[]> a, List<byte[]> b) =>
        a.Count == b.Count && a.Zip(b).All(p => p.First.AsSpan().SequenceEqual(p.Second));
}

/// <summary>Everything a task needs to check progress or perform its "Show Me" action (Swift TutorialContext).</summary>
public sealed class TutorialContext
{
    public required BitchBoyEngine Engine { get; init; }
    public required TutorialBaseline Baseline { get; init; }
    public required IReadOnlySet<string> Done { get; init; }
    public required bool CardMoved { get; init; }
    public required int InspectorTab { get; init; }
    public required bool MappingEditorOpen { get; init; }
    public required Action<int> SetInspectorTab { get; init; }
    public required Action OpenMappingEditor { get; init; }

    /// <summary>True if any control of the given kind moved since the step began.</summary>
    public bool ControlMoved(ControlKind kind)
    {
        var controls = Engine.Controls;
        for (var idx = 0; idx < controls.Count; idx++)
            if (controls[idx].Kind == kind && idx < Baseline.LiveValues.Length && controls[idx].LiveValue != Baseline.LiveValues[idx])
                return true;
        return false;
    }

    /// <summary>Swift selectionChanged(into: lower..&lt;upper).</summary>
    public bool SelectionChanged(int lower, int upper) =>
        Engine.SelectedIndex >= lower && Engine.SelectedIndex < upper && Engine.SelectedIndex != Baseline.SelectedIndex;
}

/// <summary>Swift TutorialTask.</summary>
public sealed class TutorialTask
{
    public string Id => Text;
    public required string Text { get; init; }
    public string? Target { get; init; }
    public bool Optional { get; init; }
    public required Func<TutorialContext, bool> Check { get; init; }
    public Action<TutorialContext>? ShowMe { get; init; }
}

/// <summary>Swift InteractiveTutorialStep.</summary>
public sealed class InteractiveTutorialStep
{
    public string Id => Title;
    public required string Title { get; init; }
    public required string Icon { get; init; }
    public required string Summary { get; init; }
    public string? Target { get; init; }
    public List<TutorialTask> Tasks { get; init; } = new();
    public List<string> Tips { get; init; } = new();
}

/// <summary>Swift TutorialScript: every step, task text and completion check of the interactive tour.</summary>
public static class TutorialScript
{
    /// <summary>Spotlights a module (if it isn't already) so its anchor is visible on screen.</summary>
    public static void Spotlight(StudioModuleID module, TutorialContext ctx)
    {
        if (ctx.Engine.SpotlightModule != module) ctx.Engine.ToggleSpotlightModule(module);
    }

    public static void CloseSpotlight(TutorialContext ctx)
    {
        if (ctx.Engine.SpotlightModule is { } mod) ctx.Engine.ToggleSpotlightModule(mod);
    }

    /// <summary>Standard "open the module, then close it" task pair for expansion modules.</summary>
    public static List<TutorialTask> ExploreTasks(StudioModuleID module, string openText) => new()
    {
        new TutorialTask
        {
            Text = openText,
            Target = module.AnchorID(),
            Check = c => c.Engine.SpotlightModule == module,
            ShowMe = c => Spotlight(module, c),
        },
        new TutorialTask
        {
            Text = "Close the spotlight when you're done exploring (✕ or ESC)",
            Check = c => c.Done.Contains(openText) && c.Engine.SpotlightModule == null,
            ShowMe = CloseSpotlight,
        },
    };

    // Task texts that later checks refer to (Mac ⌘ shortcuts are Ctrl+ on Windows).
    private const string MuteHwMidi = "Mute hardware MIDI (click HW MIDI: ON)";
    private const string SelectStripKey = "Select a key on the 1x8 strip";
    private const string OpenQwertyTab = "Open the QWERTY KEY tab in the HUD";
    private const string CopyControlText = "COPY the selected control (or Ctrl+C)";
    private const string SwitchSlotText = "Switch to another slot (SLOT menu or MEMORY SLOTS module)";
    private const string SpotlightFX = "Spotlight Custom FX Studio";
    private const string StartFX = "Start any effect from the FX menu";
    private const string OpenTerminal = "Open the TERMINAL";
    private const string EnterRearrange = "Click MODULES to enter rearrange mode";
    private const string PopOutText = "Pop out any module into a floating window";

    private static void Select(TutorialContext c, int index)
    {
        c.Engine.SelectedIndices = new HashSet<int>();
        c.Engine.SelectedIndex = index;
    }

    public static readonly List<InteractiveTutorialStep> Steps = new()
    {
        new InteractiveTutorialStep
        {
            Title = "Welcome to BitchManager",
            Icon = "hand.wave.fill",
            Summary = "This is a hands-on tour. Each step highlights the real control on screen and gives you small tasks that tick off automatically as you do them. Stuck? Hit SHOW ME and it'll do the step for you.",
            Target = "toolbar.tutorial",
            Tasks =
            {
                new TutorialTask { Text = "Drag this card anywhere to move it out of the way", Check = c => c.CardMoved },
            },
            Tips =
            {
                "The glowing ring shows where to look.",
                "Minimize the card (—) anytime to use the app freely. Your progress is kept.",
                "The ⚙ menu adjusts text size, background dimming and auto-advance.",
            },
        },
        new InteractiveTutorialStep
        {
            Title = "Connection & HW MIDI",
            Icon = "cable.connector",
            Summary = "The status pill shows ONLINE when your BitchBoy is plugged in over USB. Next to it, HW MIDI mutes all hardware MIDI output, which is great when the controller is triggering things in other apps.",
            Target = "toolbar.status",
            Tasks =
            {
                new TutorialTask
                {
                    Text = MuteHwMidi,
                    Target = "toolbar.hwMIDI",
                    Check = c => !c.Engine.HardwareMIDISendEnabled,
                    ShowMe = c => c.Engine.HardwareMIDISendEnabled = false,
                },
                new TutorialTask
                {
                    Text = "Turn it back ON",
                    Target = "toolbar.hwMIDI",
                    Check = c => c.Done.Contains(MuteHwMidi) && c.Engine.HardwareMIDISendEnabled,
                    ShowMe = c => c.Engine.HardwareMIDISendEnabled = true,
                },
            },
            Tips = { "If an UPDATE pill appears, click it to see the newest release." },
        },
        new InteractiveTutorialStep
        {
            Title = "8x4 Key Grid",
            Icon = "square.grid.4x3.fill",
            Summary = "The main 32-pad grid. Each pad shows its name, its LED color, and the MIDI note it sends.",
            Target = StudioModuleID.KeyGrid8x4.AnchorID(),
            Tasks =
            {
                new TutorialTask
                {
                    Text = "Click a different pad to select it",
                    Check = c => c.SelectionChanged(0, 32),
                    ShowMe = c => Select(c, c.Engine.SelectedIndex == 9 ? 10 : 9),
                },
                new TutorialTask
                {
                    Text = "Shift-click another pad to multi-select",
                    Check = c => c.Engine.SelectedIndices.Count >= 2,
                },
                new TutorialTask
                {
                    Text = "Press a pad on your BitchBoy and watch the RX STREAM update",
                    Optional = true,
                    Check = c => c.Engine.LastStreamMessage != c.Baseline.StreamMessage,
                },
            },
            Tips = { "Batch mode: with several keys selected, every HUD edit applies to all of them." },
        },
        new InteractiveTutorialStep
        {
            Title = "1x8 Key Strip & 3x3 Keypad",
            Icon = "circle.grid.3x3.fill",
            Summary = "The 8-key strip (S1–S8) and the 9-key keypad (P1–P9) work just like the main grid.",
            Tasks =
            {
                new TutorialTask
                {
                    Text = SelectStripKey,
                    Target = StudioModuleID.KeyStrip1x8.AnchorID(),
                    Check = c => c.SelectionChanged(32, 40),
                    ShowMe = c => Select(c, 32),
                },
                new TutorialTask
                {
                    Text = "Select a key on the 3x3 keypad",
                    Target = StudioModuleID.Keypad3x3.AnchorID(),
                    Check = c => c.Done.Contains(SelectStripKey) && c.Engine.SelectedIndex >= 40 && c.Engine.SelectedIndex < 49,
                    ShowMe = c => Select(c, 44),
                },
            },
        },
        new InteractiveTutorialStep
        {
            Title = "Faders & Knobs",
            Icon = "slider.vertical.3",
            Summary = "The vertical faders (CC 0–7), horizontal faders (CC 8–11) and rotary knobs (CC 20–27) mirror the hardware and send MIDI CC.",
            Tasks =
            {
                new TutorialTask
                {
                    Text = "Drag any vertical fader",
                    Target = StudioModuleID.VerticalFaders.AnchorID(),
                    Check = c => c.ControlMoved(ControlKind.VFader),
                },
                new TutorialTask
                {
                    Text = "Drag a horizontal fader",
                    Target = StudioModuleID.HorizontalFaders.AnchorID(),
                    Check = c => c.ControlMoved(ControlKind.HFader),
                },
                new TutorialTask
                {
                    Text = "Turn a knob (double-click to center it at 64)",
                    Target = StudioModuleID.RotaryKnobs.AnchorID(),
                    Check = c => c.ControlMoved(ControlKind.Knob),
                },
            },
            Tips = { "Double-click a fader to jump between 0 and full." },
        },
        new InteractiveTutorialStep
        {
            Title = "Color Picker // LED HUD",
            Icon = "paintpalette.fill",
            Summary = "The center HUD edits the selected key. IDLE LED is the color at rest, and PRESSED LED is the color while the key is held.",
            Target = "hud",
            Tasks =
            {
                new TutorialTask
                {
                    Text = "Step to another control with the < > arrows",
                    Check = c => c.Engine.SelectedIndex != c.Baseline.SelectedIndex,
                    ShowMe = c => Select(c, Math.Min(c.Engine.SelectedIndex + 1, 48)),
                },
                new TutorialTask
                {
                    Text = "Change the IDLE LED color (slider, VEL box, or click the color name)",
                    Check = c => !c.Engine.Controls.Select(x => x.IdleVelocity).SequenceEqual(c.Baseline.IdleVelocities),
                },
                new TutorialTask
                {
                    Text = "Pick a PRESSED color from the QUICK COLOR PALETTE",
                    Check = c => !c.Engine.Controls.Select(x => x.ActiveVelocity).SequenceEqual(c.Baseline.ActiveVelocities),
                },
                new TutorialTask
                {
                    Text = "Rename the key by clicking NAME",
                    Optional = true,
                    Check = c => !c.Engine.Controls.Select(x => x.CustomName).SequenceEqual(c.Baseline.CustomNames),
                },
            },
            Tips = { "FILL 8x4 / 1x8 / 3x3 / ALL 49 paints a whole section with the idle color." },
        },
        new InteractiveTutorialStep
        {
            Title = "QWERTY Key Mapping",
            Icon = "keyboard",
            Summary = "Any key can type a key or shortcut on your PC, which makes it great for hotkeys in any app.",
            Target = "hud",
            Tasks =
            {
                new TutorialTask
                {
                    Text = OpenQwertyTab,
                    Check = c => c.InspectorTab == 1,
                    ShowMe = c => c.SetInspectorTab(1),
                },
                new TutorialTask
                {
                    Text = "Assign a keyboard key to the selected control",
                    Check = c => c.Engine.Controls.Count(x => x.ActionType == ActionType.Qwerty) != c.Baseline.QwertyCount,
                },
                new TutorialTask
                {
                    Text = "Switch back to LED COLORS",
                    Optional = true,
                    Check = c => c.Done.Contains(OpenQwertyTab) && c.InspectorTab == 0,
                    ShowMe = c => c.SetInspectorTab(0),
                },
            },
            Tips = { "Toggle Ctrl, Alt and Shift to build full shortcuts. A yellow dot marks keys in QWERTY mode." },
        },
        new InteractiveTutorialStep
        {
            Title = "Mapping Editor",
            Icon = "slider.horizontal.3",
            Summary = "Every control has a detailed editor covering its feedback mode (momentary/toggle), action type and OSC output.",
            Target = StudioModuleID.KeyGrid8x4.AnchorID(),
            Tasks =
            {
                new TutorialTask
                {
                    Text = "Right-click any pad → Edit Mapping & Assignment…",
                    Check = c => c.MappingEditorOpen,
                    ShowMe = c => c.OpenMappingEditor(),
                },
            },
            Tips = { "Changes save to the current preset slot automatically." },
        },
        new InteractiveTutorialStep
        {
            Title = "Copy, Paste & Undo",
            Icon = "doc.on.doc",
            Summary = "Copy a control's whole setup and paste it onto others. Deep undo history lets you roll back anything.",
            Target = "toolbar.copyPaste",
            Tasks =
            {
                new TutorialTask
                {
                    Text = CopyControlText,
                    Target = "toolbar.copyPaste",
                    Check = c => c.Engine.CopiedControlConfig != null && TutorialBaseline.Snapshot(c.Engine.CopiedControlConfig) != c.Baseline.CopiedConfig,
                    ShowMe = c => c.Engine.CopyControl(c.Engine.SelectedIndex),
                },
                new TutorialTask
                {
                    Text = "Select another key and PASTE (or Ctrl+V)",
                    Target = "toolbar.copyPaste",
                    Check = c => c.Done.Contains(CopyControlText) && c.Engine.LastUndoActionName.StartsWith("Paste Config", StringComparison.Ordinal),
                },
                new TutorialTask
                {
                    Text = "Undo that paste (or Ctrl+Z)",
                    Target = "toolbar.undo",
                    Check = c => c.Engine.RedoStepsCount > c.Baseline.RedoCount,
                    ShowMe = c => c.Engine.Undo(),
                },
            },
            Tips = { "COLOR (Ctrl+Alt+V) in the HUD pastes only the LED color." },
        },
        new InteractiveTutorialStep
        {
            Title = "Memory Slots & Presets",
            Icon = "memorychip.fill",
            Summary = "There are 8 preset slots (A–H). Each stores every key's colors, names and mappings.",
            Target = "toolbar.slot",
            Tasks =
            {
                new TutorialTask
                {
                    Text = SwitchSlotText,
                    Check = c => c.Engine.ActiveSlot != c.Baseline.ActiveSlot,
                    ShowMe = c =>
                    {
                        var count = Math.Max(c.Engine.Slots.Count, 1);
                        c.Engine.SelectSlot((c.Engine.ActiveSlot + 1) % count);
                    },
                },
                new TutorialTask
                {
                    Text = "Switch back to your original slot",
                    Check = c => c.Done.Contains(SwitchSlotText) && c.Engine.ActiveSlot == c.Baseline.ActiveSlot,
                    ShowMe = c => c.Engine.SelectSlot(c.Baseline.ActiveSlot),
                },
                new TutorialTask
                {
                    Text = "Rename a slot by clicking its name in MEMORY SLOTS",
                    Target = StudioModuleID.MemorySlots.AnchorID(),
                    Optional = true,
                    Check = c => !c.Engine.Slots.Select(s => s.Name).SequenceEqual(c.Baseline.SlotNames),
                },
            },
            Tips = { "The SLOT menu also has Clone, Export / Import JSON and Emergency Blackout." },
        },
        new InteractiveTutorialStep
        {
            Title = "MIDI Router",
            Icon = "point.3.connected.trianglepath.dotted",
            Summary = "Choose where BitchBoy's MIDI goes. Select 'BitchBoy Virtual Out' in Ableton, Logic, QLab, Resolume or any synth.",
            Target = StudioModuleID.MidiRouter.AnchorID(),
            Tasks = ExploreTasks(StudioModuleID.MidiRouter, "Spotlight the MIDI Router (click its title)").Concat(new[]
            {
                new TutorialTask
                {
                    Text = "Send a TEST CHORD and watch the TX OUT STREAM",
                    Optional = true,
                    Check = c => c.Engine.TxPacketCount > c.Baseline.TxCount,
                },
            }).ToList(),
            Tips = { "PANIC OFF stops stuck notes. TRANSPOSE and OUT CHANNEL reshape outgoing MIDI." },
        },
        new InteractiveTutorialStep
        {
            Title = "Hardware MIDI & Mute",
            Icon = "switch.2",
            Summary = "Decide what the controller may do: send MIDI, trigger hotkeys, both, or nothing.",
            Target = StudioModuleID.HardwareMIDIFilter.AnchorID(),
            Tasks = ExploreTasks(StudioModuleID.HardwareMIDIFilter, "Spotlight Hardware MIDI & Mute"),
            Tips =
            {
                "QUICK WORKFLOW PROFILES: HYBRID STUDIO, DAW MIDI ONLY, or HOTKEYS ONLY.",
                "PANIC MUTE ALL silences everything instantly.",
            },
        },
        new InteractiveTutorialStep
        {
            Title = "Show Control // OSC Studio",
            Icon = "dot.radiowaves.left.and.right",
            Summary = "Drive show software over the network with OSC, MIDI Show Control, Art-Net and sACN DMX.",
            Target = StudioModuleID.ShowControl.AnchorID(),
            Tasks = ExploreTasks(StudioModuleID.ShowControl, "Spotlight Show Control"),
            Tips =
            {
                "One-click presets auto-map for QLab, Resolume Arena and ETC EOS.",
                "Art-Net / sACN can mirror faders VF1–VF8 to DMX channels 1–8.",
            },
        },
        new InteractiveTutorialStep
        {
            Title = "Custom FX Studio",
            Icon = "wand.and.stars",
            Summary = "Create your own light shows, either frame by frame or with the procedural lighting synthesizer.",
            Target = StudioModuleID.CustomFXStudio.AnchorID(),
            Tasks =
            {
                new TutorialTask
                {
                    Text = SpotlightFX,
                    Target = StudioModuleID.CustomFXStudio.AnchorID(),
                    Check = c => c.Engine.SpotlightModule == StudioModuleID.CustomFXStudio,
                    ShowMe = c => Spotlight(StudioModuleID.CustomFXStudio, c),
                },
                new TutorialTask
                {
                    Text = "Paint a pad on the frame canvas",
                    Target = StudioModuleID.CustomFXStudio.AnchorID(),
                    Check = c => !TutorialBaseline.FramesEqual(c.Engine.EditingCustomFX.Frames, c.Baseline.FxFrames),
                },
                new TutorialTask
                {
                    Text = "Close the spotlight",
                    Check = c => c.Done.Contains(SpotlightFX) && c.Engine.SpotlightModule == null,
                    ShowMe = CloseSpotlight,
                },
            },
            Tips = { "Saved shows appear in the FX menu under ★ USER CUSTOM LIGHT SHOWS." },
        },
        new InteractiveTutorialStep
        {
            Title = "Reactive Key FX",
            Icon = "waveform.circle.fill",
            Summary = "Live effects that ripple across the grid every time you press a key.",
            Target = StudioModuleID.ReactiveKeyFX.AnchorID(),
            Tasks =
            {
                new TutorialTask
                {
                    Text = "Click TEST RIPPLE PULSE",
                    Check = c => c.Engine.ActiveReactivePulses.Count > 0,
                    ShowMe = c => c.Engine.TriggerRandomDemoReactiveFX(),
                },
            },
            Tips = { "Try MULTI-COLOR vs PRISM RAINBOW, then just play your pads." },
        },
        new InteractiveTutorialStep
        {
            Title = "Lighting FX & LED Cycle",
            Icon = "sparkles",
            Summary = "Built-in animated lighting modes for the whole controller.",
            Target = "toolbar.fx",
            Tasks =
            {
                new TutorialTask
                {
                    Text = StartFX,
                    Target = "toolbar.fx",
                    Check = c => c.Engine.CurrentFXMode != LEDFXMode.StaticFX || c.Engine.IsPlayingCustomFX,
                },
                new TutorialTask
                {
                    Text = "Stop it with the ■ button",
                    Target = "toolbar.fx",
                    Check = c => c.Done.Contains(StartFX) && c.Engine.CurrentFXMode == LEDFXMode.StaticFX && !c.Engine.IsPlayingCustomFX,
                },
                new TutorialTask
                {
                    Text = "Run an LED CYCLE calibration sweep",
                    Target = "toolbar.ledCycle",
                    Check = c => c.Engine.IsRainbowRunning,
                    ShowMe = c => c.Engine.RunRainbowWaveRefresh(),
                },
            },
        },
        new InteractiveTutorialStep
        {
            Title = "Protocol Terminal",
            Icon = "apple.terminal.fill",
            Summary = "A live monitor of every MIDI, OSC, DMX and system message going in and out.",
            Target = "toolbar.terminal",
            Tasks =
            {
                new TutorialTask
                {
                    Text = OpenTerminal,
                    Target = "toolbar.terminal",
                    Check = c => c.Engine.SpotlightModule == StudioModuleID.Terminal,
                    ShowMe = c => Spotlight(StudioModuleID.Terminal, c),
                },
                new TutorialTask
                {
                    Text = "Close it again",
                    Check = c => c.Done.Contains(OpenTerminal) && c.Engine.SpotlightModule != StudioModuleID.Terminal,
                    ShowMe = CloseSpotlight,
                },
            },
            Tips = { "Configure receiving ports for OSC / Art-Net / sACN, or inject a mock packet to test." },
        },
        new InteractiveTutorialStep
        {
            Title = "Arranging Modules",
            Icon = "square.grid.2x2.fill",
            Summary = "The workspace is fully customizable. Move, resize or spotlight any module.",
            Target = "toolbar.modules",
            Tasks =
            {
                new TutorialTask
                {
                    Text = EnterRearrange,
                    Target = "toolbar.modules",
                    Check = c => c.Engine.IsRearrangingModules,
                    ShowMe = c => { if (!c.Engine.IsRearrangingModules) c.Engine.ToggleRearrangeModulesMode(); },
                },
                new TutorialTask
                {
                    Text = "Drag a module somewhere new (optional), then click DONE (LOCK)",
                    Target = "toolbar.modules",
                    Check = c => c.Done.Contains(EnterRearrange) && !c.Engine.IsRearrangingModules,
                    ShowMe = c => { if (c.Engine.IsRearrangingModules) c.Engine.ToggleRearrangeModulesMode(); },
                },
            },
            Tips = { "Drag the dividers between wings to resize them. Double-click a divider to reset it." },
        },
        new InteractiveTutorialStep
        {
            Title = "Floating Windows",
            Icon = "macwindow.badge.plus",
            Summary = "Pop any module into its own window, which is perfect for a second monitor.",
            Target = "toolbar.popout",
            Tasks =
            {
                new TutorialTask
                {
                    Text = PopOutText,
                    Target = "toolbar.popout",
                    Check = c => c.Engine.DetachedModules.Count > c.Baseline.DetachedCount,
                    ShowMe = c => c.Engine.PopOutModuleToWindow(StudioModuleID.ReactiveKeyFX),
                },
                new TutorialTask
                {
                    Text = "Dock it back (close the window or choose Dock)",
                    Check = c => c.Done.Contains(PopOutText) && c.Engine.DetachedModules.Count <= c.Baseline.DetachedCount,
                    ShowMe = c => c.Engine.DockAllModules(),
                },
                new TutorialTask
                {
                    Text = "Toggle the pin to keep the main window on top",
                    Target = "toolbar.pin",
                    Optional = true,
                    Check = c => c.Engine.IsWindowAlwaysOnTop != c.Baseline.AlwaysOnTop,
                },
            },
        },
        new InteractiveTutorialStep
        {
            Title = "Themes, Sounds & Zoom",
            Icon = "paintbrush.pointed.fill",
            Summary = "Make the console your own.",
            Target = "toolbar.theme",
            Tasks =
            {
                new TutorialTask
                {
                    Text = "Pick a new chassis theme from the menu",
                    Target = "toolbar.theme",
                    Check = c => c.Engine.CurrentTheme != c.Baseline.Theme,
                },
                new TutorialTask
                {
                    Text = "Zoom the console in or out",
                    Target = "toolbar.zoom",
                    Optional = true,
                    Check = c => c.Engine.UiScale != c.Baseline.UiScale || c.Engine.AutoFitWindow != c.Baseline.AutoFit,
                    ShowMe = c => c.Engine.ZoomOutUI(),
                },
            },
            Tips = { "AUTO-FIT TO WINDOW in the zoom menu scales everything back to fit." },
        },
        new InteractiveTutorialStep
        {
            Title = "You're a BitchBoy Pro!",
            Icon = "checkmark.seal.fill",
            Summary = "You've toured every feature. Pick a preset slot, color some keys, and route MIDI to your favorite app.",
            Target = "toolbar.tutorial",
            Tips =
            {
                "Hover over any button to see a tooltip.",
                "Replay this tour anytime from the TUTORIAL button.",
            },
        },
    };
}

/// <summary>
/// Brief celebratory burst of hardware-colored particles.
/// Celebration effect retired in the minimal design; kept as an empty view for existing call sites (Swift TutorialConfettiBurst).
/// </summary>
public static class TutorialConfettiBurst
{
    public static UIElement? Build() => null;
}

/// <summary>User-adjustable tutorial preferences (persisted; Swift TutorialPrefs).</summary>
public static class TutorialPrefs
{
    public const string TextScaleKey = "BitchBoy_TutorialTextScale_v1";
    public const string DimKey = "BitchBoy_TutorialDim_v1";
    public const string AutoAdvanceKey = "BitchBoy_TutorialAutoAdvance_v1";
    public const double TextScaleMin = 0.85;
    public const double TextScaleMax = 1.5;
}

/// <summary>Dim layer + pulsing ring around the current target. Purely visual; clicks pass through (Swift TutorialHighlightView).</summary>
internal sealed class TutorialHighlightView : Canvas
{
    private readonly System.Windows.Shapes.Path _dim = new() { Fill = Pal.White(0, 0.40).Brush() };
    private readonly Rectangle _ring = new() { RadiusX = 10, RadiusY = 10, StrokeThickness = 3 };
    private readonly Rectangle _pulseRing = new() { RadiusX = 12, RadiusY = 12, StrokeThickness = 2 };
    private readonly Border _label = new() { CornerRadius = new CornerRadius(999), Padding = new Thickness(9, 4, 9, 4) };
    private readonly TranslateTransform _bounce = new();
    private string _sig = "";
    private Vector _lastBounce = new(double.NaN, double.NaN);

    public TutorialHighlightView()
    {
        IsHitTestVisible = false;
        Children.Add(_dim);
        Children.Add(_ring);
        Children.Add(_pulseRing);
        Children.Add(_label);
        _label.RenderTransform = _bounce;
        // Static glow + opacity pulse.
        _pulseRing.BeginAnimation(OpacityProperty, new DoubleAnimation(0.8, 0.0, TimeSpan.FromSeconds(0.9))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        });
    }

    private struct LabelPlacement
    {
        public Point Center;
        public Vector Bounce;
        public bool PointsDown;
    }

    /// <summary>Tries above, below, right, then left of the target and returns the first spot that stays on screen and doesn't touch the ring or the card.</summary>
    private static LabelPlacement? Place(Rect ring, Size size, Size label, Rect? avoid)
    {
        double w = label.Width, h = label.Height;
        const double gap = 10, bounce = 4, margin = 6;
        var bounds = new Rect(margin, margin, Math.Max(0, size.Width - 2 * margin), Math.Max(0, size.Height - 2 * margin));
        var keepOut = Rect.Inflate(ring, gap - 2, gap - 2);

        double ClampX(double x) => Math.Min(Math.Max(x, bounds.Left + w / 2), Math.Max(bounds.Left + w / 2, bounds.Right - w / 2));
        double ClampY(double y) => Math.Min(Math.Max(y, bounds.Top + h / 2), Math.Max(bounds.Top + h / 2, bounds.Bottom - h / 2));
        var midX = ring.Left + ring.Width / 2;
        var midY = ring.Top + ring.Height / 2;

        var candidates = new[]
        {
            new LabelPlacement { Center = new Point(ClampX(midX), ring.Top - gap - bounce - h / 2), Bounce = new Vector(0, -bounce), PointsDown = true },
            new LabelPlacement { Center = new Point(ClampX(midX), ring.Bottom + gap + bounce + h / 2), Bounce = new Vector(0, bounce) },
            new LabelPlacement { Center = new Point(ring.Right + gap + bounce + w / 2, ClampY(midY)), Bounce = new Vector(bounce, 0) },
            new LabelPlacement { Center = new Point(ring.Left - gap - bounce - w / 2, ClampY(midY)), Bounce = new Vector(-bounce, 0) },
        };
        foreach (var c in candidates)
        {
            var frame = new Rect(c.Center.X - w / 2, c.Center.Y - h / 2, w, h);
            frame.Union(new Rect(c.Center.X - w / 2 + c.Bounce.X, c.Center.Y - h / 2 + c.Bounce.Y, w, h));
            if (!bounds.Contains(frame) || frame.IntersectsWith(keepOut)) continue;
            if (avoid is { } a && frame.IntersectsWith(Rect.Inflate(a, 4, 4))) continue;
            return c;
        }
        return null;
    }

    public void Update(Rect rect, Size size, Color accent, string label, bool dimBackground, double textScale, Rect? avoidRect, bool hideLabel)
    {
        var sig = $"{rect}|{size}|{accent}|{label}|{dimBackground}|{textScale}|{avoidRect}|{hideLabel}";
        if (sig == _sig) return;
        _sig = sig;

        var padded = Rect.Inflate(rect, 6, 6);
        _dim.Visibility = dimBackground ? Visibility.Visible : Visibility.Collapsed;
        if (dimBackground)
        {
            var geo = new CombinedGeometry(GeometryCombineMode.Exclude,
                new RectangleGeometry(new Rect(0, 0, size.Width, size.Height)),
                new RectangleGeometry(padded, 10, 10));
            geo.Freeze();
            _dim.Data = geo;
        }

        var brush = accent.Brush();
        _ring.Stroke = brush;
        _ring.Width = padded.Width;
        _ring.Height = padded.Height;
        SetLeft(_ring, padded.Left);
        SetTop(_ring, padded.Top);
        _pulseRing.Stroke = brush;
        _pulseRing.Width = padded.Width + 8;
        _pulseRing.Height = padded.Height + 8;
        SetLeft(_pulseRing, padded.Left - 4);
        SetTop(_pulseRing, padded.Top - 4);

        if (hideLabel)
        {
            _label.Visibility = Visibility.Collapsed;
            return;
        }
        // Build with the "down" icon first to measure, then pick the final icon from the placement.
        LabelPlacement? placement = null;
        for (var pass = 0; pass < 2; pass++)
        {
            var down = placement?.PointsDown ?? true;
            var fs = 12 * textScale;
            _label.Background = brush;
            _label.Child = Ui.H(4, Ui.Icon(down ? "hand.point.down.fill" : "hand.point.up.left.fill", fs, Colors.Black), Ui.TB(label, fs, Colors.Black));
            _label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            placement = Place(Rect.Inflate(padded, 4, 4), size, _label.DesiredSize, avoidRect);
            if (placement == null || placement.Value.PointsDown == down) break;
        }
        if (placement is not { } p)
        {
            _label.Visibility = Visibility.Collapsed;
            return;
        }
        _label.Visibility = Visibility.Visible;
        var ls = _label.DesiredSize;
        SetLeft(_label, p.Center.X - ls.Width / 2);
        SetTop(_label, p.Center.Y - ls.Height / 2);
        if (p.Bounce != _lastBounce)
        {
            _lastBounce = p.Bounce;
            DoubleAnimation Anim(double to) => new(0, to, TimeSpan.FromSeconds(0.9))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            };
            _bounce.BeginAnimation(TranslateTransform.XProperty, Anim(p.Bounce.X));
            _bounce.BeginAnimation(TranslateTransform.YProperty, Anim(p.Bounce.Y));
        }
    }
}

/// <summary>
/// Swift InteractiveTutorialOverlay: non-modal overlay that highlights live UI and walks through tasks step by step.
/// Placed over the whole console window below the menu bar; only its own card takes clicks.
/// </summary>
public sealed class TutorialOverlay : Grid
{
    private const string StepKey = "BitchBoy_TutorialStep_v1";

    private readonly BitchBoyEngine _engine;
    private readonly IConsoleHost _host;
    private readonly Action _onClose;

    private readonly TutorialHighlightView _highlight = new();
    private readonly Canvas _cardLayer = new() { ClipToBounds = false };
    private readonly Border _cardFrame = new();
    private readonly DispatcherTimer _timer;

    private TutorialBaseline _baseline;
    private HashSet<string> _done = new();
    private Point? _userCenter;
    private Rect? _cardFrameRect;
    private bool _isDraggingCard;
    private bool _cardMoved;
    private bool _isMinimized;
    private bool _showTips = true;
    private bool _celebrate;
    private bool _lastStepComplete;
    private int _lastSafeIndex;
    private bool _lastTargetMissing;
    private string _cardSig = "";

    // Drag state
    private Point _dragStart;
    private bool _mouseDown;
    private Vector _dragTranslation;

    public TutorialOverlay(BitchBoyEngine engine, IConsoleHost host, Action onClose)
    {
        _engine = engine;
        _host = host;
        _onClose = onClose;
        Background = null; // clicks pass through to the console except on the card
        ClipToBounds = true;

        Children.Add(_highlight);
        Children.Add(_cardLayer);
        _cardLayer.Children.Add(_cardFrame);

        _cardFrame.PreviewMouseLeftButtonDown += OnCardMouseDown;
        _cardFrame.PreviewMouseMove += OnCardMouseMove;
        _cardFrame.PreviewMouseLeftButtonUp += OnCardMouseUp;
        _cardFrame.LostMouseCapture += (_, _) =>
        {
            if (_isDraggingCard) EndDrag();
        };
        _cardFrame.SizeChanged += (_, _) => Tick();
        SizeChanged += (_, _) => Tick();

        _lastSafeIndex = SafeIndex;
        _baseline = new TutorialBaseline(engine);

        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += (_, _) => Tick();
        Loaded += (_, _) =>
        {
            _engine.PropertyChanged += OnEngineChanged;
            UiState.Shared.PropertyChanged += OnEngineChanged;
            _timer.Start();
            RebuildCard(force: true);
            Tick();
        };
        Unloaded += (_, _) =>
        {
            _engine.PropertyChanged -= OnEngineChanged;
            UiState.Shared.PropertyChanged -= OnEngineChanged;
            _timer.Stop();
        };
        RebuildCard(force: true);
    }

    // ----- Preferences & step index ---------------------------------------------------------

    private static bool AutoAdvance
    {
        get => Prefs.Bool(TutorialPrefs.AutoAdvanceKey, false);
        set => Prefs.Set(TutorialPrefs.AutoAdvanceKey, value);
    }

    private static double TextScale
    {
        get => Prefs.Double(TutorialPrefs.TextScaleKey, 1.0);
        set => Prefs.Set(TutorialPrefs.TextScaleKey, value);
    }

    private static bool DimBackground
    {
        get => Prefs.Bool(TutorialPrefs.DimKey, true);
        set => Prefs.Set(TutorialPrefs.DimKey, value);
    }

    private int StepIndex
    {
        get => Prefs.Int(StepKey, 0);
        set
        {
            Prefs.Set(StepKey, value);
            OnStepIndexChanged();
        }
    }

    private static List<InteractiveTutorialStep> Steps => TutorialScript.Steps;
    private int SafeIndex => Math.Min(Math.Max(StepIndex, 0), Steps.Count - 1);
    private InteractiveTutorialStep Step => Steps[SafeIndex];
    private Color Accent => _engine.CurrentTheme.AccentPrimary();

    private void OnStepIndexChanged()
    {
        var safe = SafeIndex;
        if (safe != _lastSafeIndex)
        {
            _lastSafeIndex = safe;
            _baseline = new TutorialBaseline(_engine);
            _done = new HashSet<string>();
            _celebrate = false;
            _lastStepComplete = false;
        }
        RebuildCard(force: true);
        Tick();
    }

    private TutorialContext Context(TutorialBaseline b) => new()
    {
        Engine = _engine,
        Baseline = b,
        Done = _done,
        CardMoved = _cardMoved,
        InspectorTab = UiState.Shared.InspectorTab,
        MappingEditorOpen = MappingEditorSheet.IsOpen,
        SetInspectorTab = v => UiState.Shared.InspectorTab = v,
        OpenMappingEditor = () => _host.OpenMappingEditor(_engine.SelectedIndex),
    };

    private List<TutorialTask> RequiredTasks => Step.Tasks.Where(t => !t.Optional).ToList();
    private bool StepComplete => RequiredTasks.Count > 0 && RequiredTasks.All(t => _done.Contains(t.Id));

    /// <summary>The task currently being worked on decides where the highlight ring goes.</summary>
    private TutorialTask? ActiveTask =>
        Step.Tasks.FirstOrDefault(t => !_done.Contains(t.Id) && !t.Optional) ?? Step.Tasks.FirstOrDefault(t => !_done.Contains(t.Id));

    private string? ActiveTargetID => ActiveTask?.Target ?? Step.Target;

    private void OnEngineChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BitchBoyEngine.ProtocolEvents)) return;
        if (e.PropertyName is nameof(BitchBoyEngine.CurrentTheme) or nameof(BitchBoyEngine.ActiveCustomTheme))
            RebuildCard(force: true);
        // Coalesce: engine properties can change hundreds of times a second under MIDI traffic.
        if (_tickQueued) return;
        _tickQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            _tickQueued = false;
            Tick();
        });
    }

    private bool _tickQueued;

    // ----- Monitoring (Swift TutorialTaskMonitor + onChange handlers) -----------------------------

    private void Tick()
    {
        if (!IsLoaded) return;

        // Latch completed tasks so undoing an action later doesn't un-tick it.
        var ctx = Context(_baseline);
        var updated = new HashSet<string>(_done);
        foreach (var task in Step.Tasks)
        {
            bool ok;
            try { ok = task.Check(ctx); } catch { ok = false; }
            if (ok) updated.Add(task.Id);
        }
        if (!updated.SetEquals(_done)) _done = updated;

        var complete = StepComplete;
        if (complete && !_lastStepComplete)
        {
            _celebrate = true;
            _engine.Play(SoundEffect.PresetSwitch);
            if (AutoAdvance)
            {
                var current = SafeIndex;
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.3) };
                t.Tick += (_, _) =>
                {
                    t.Stop();
                    if (StepIndex == current && current < Steps.Count - 1) StepIndex = current + 1;
                };
                t.Start();
            }
        }
        _lastStepComplete = complete;

        // Target rect relative to the overlay.
        var size = new Size(ActualWidth, ActualHeight);
        Rect? targetRect = null;
        if (ActiveTargetID is { } id && TutorialAnchors.Find(id) is { } el)
        {
            try
            {
                if (el.ActualWidth > 0 && el.ActualHeight > 0 && el != this && !IsAncestorOf(el))
                    targetRect = el.TransformToVisual(this).TransformBounds(new Rect(0, 0, el.ActualWidth, el.ActualHeight));
            }
            catch (InvalidOperationException)
            {
                targetRect = null; // in another window (popped out) or not in this visual tree
            }
        }
        _lastTargetMissing = ActiveTargetID != null && targetRect == null;

        RebuildCard();

        if (!_isMinimized && targetRect is { } rect)
        {
            _highlight.Visibility = Visibility.Visible;
            _highlight.Update(rect, size, Accent, ActiveTask == null ? "Look Here" : "Do This Here", DimBackground, TextScale, _cardFrameRect, _isDraggingCard);
        }
        else
        {
            _highlight.Visibility = Visibility.Collapsed;
        }

        PositionCard(targetRect, size);
    }

    // ----- Card placement & dragging (Swift TutorialDraggableCard) -----------------------------

    private Size CardSize => new(_cardFrame.ActualWidth > 0 ? _cardFrame.ActualWidth : 460, _cardFrame.ActualHeight > 0 ? _cardFrame.ActualHeight : 320);

    private Point Clamped(Point p, Size container)
    {
        const double m = 8;
        var cs = CardSize;
        double halfW = cs.Width / 2, halfH = cs.Height / 2;
        var x = Math.Min(Math.Max(p.X, halfW + m), Math.Max(halfW + m, container.Width - halfW - m));
        var y = Math.Min(Math.Max(p.Y, halfH + m), Math.Max(halfH + m, container.Height - halfH - m));
        return new Point(x, y);
    }

    private Point _base;

    private void PositionCard(Rect? targetRect, Size container)
    {
        var cs = CardSize;
        if (_isMinimized)
        {
            Canvas.SetLeft(_cardFrame, container.Width - 130 - cs.Width / 2);
            Canvas.SetTop(_cardFrame, container.Height - 34 - cs.Height / 2);
            _cardFrameRect = null;
            return;
        }
        var preferTop = (targetRect is { } r ? r.Top + r.Height / 2 : 0) > container.Height * 0.55;
        var auto = new Point(container.Width / 2, preferTop ? cs.Height / 2 + 70 : container.Height - cs.Height / 2 - 24);
        _base = Clamped(_userCenter ?? auto, container);
        var left = _base.X - cs.Width / 2;
        var top = _base.Y - cs.Height / 2;
        _cardFrameRect = new Rect(left, top, cs.Width, cs.Height);
        Canvas.SetLeft(_cardFrame, left + _dragTranslation.X);
        Canvas.SetTop(_cardFrame, top + _dragTranslation.Y);
    }

    private void OnCardMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_isMinimized) return;
        _mouseDown = true;
        _dragStart = e.GetPosition(this);
    }

    private void OnCardMouseMove(object sender, MouseEventArgs e)
    {
        if (!_mouseDown || e.LeftButton != MouseButtonState.Pressed)
        {
            _mouseDown = false;
            return;
        }
        var t = e.GetPosition(this) - _dragStart;
        if (!_isDraggingCard)
        {
            if (t.Length < 2) return;
            _isDraggingCard = true;
            _cardFrame.CaptureMouse();
            _dragTranslation = t;
            Tick(); // hides the highlight label while the card is being dragged
        }
        _dragTranslation = t;
        Canvas.SetLeft(_cardFrame, _base.X - CardSize.Width / 2 + t.X);
        Canvas.SetTop(_cardFrame, _base.Y - CardSize.Height / 2 + t.Y);
        e.Handled = true;
    }

    private void OnCardMouseUp(object sender, MouseButtonEventArgs e)
    {
        _mouseDown = false;
        if (!_isDraggingCard) return;
        e.Handled = true;
        EndDrag();
    }

    private void EndDrag()
    {
        var t = _dragTranslation;
        _isDraggingCard = false;
        _dragTranslation = default;
        _mouseDown = false;
        if (_cardFrame.IsMouseCaptured) _cardFrame.ReleaseMouseCapture();
        _userCenter = Clamped(new Point(_base.X + t.X, _base.Y + t.Y), new Size(ActualWidth, ActualHeight));
        if (Math.Sqrt(t.X * t.X + t.Y * t.Y) > 20) _cardMoved = true;
        Tick();
    }

    // ----- Card ------------------------------------------------------------------------------

    private void RebuildCard(bool force = false)
    {
        var sig = $"{SafeIndex}|{string.Join(",", _done.OrderBy(s => s))}|{_isMinimized}|{_lastTargetMissing}|{_showTips}|{TextScale}|{Accent}";
        if (!force && sig == _cardSig) return;
        _cardSig = sig;
        if (_isMinimized)
        {
            _cardFrame.Width = double.NaN;
            _cardFrame.Child = MinimizedPill();
        }
        else
        {
            _cardFrame.Width = 460 * Math.Min(TextScale, 1.25);
            _cardFrame.Child = Card(_lastTargetMissing);
        }
    }

    private TextBlock Mono(string text, double size, Color color, FontWeight? weight = null) =>
        Ui.T(text, size * TextScale, weight ?? FontWeights.Heavy, color, mono: true);

    private TextBlock TextFont(string text, double size, Color color, FontWeight? weight = null) =>
        Ui.T(text, size * TextScale, weight ?? FontWeights.Normal, color);

    private static TextBlock Wrapped(TextBlock t)
    {
        t.TextWrapping = TextWrapping.Wrap;
        t.TextTrimming = TextTrimming.None;
        t.HorizontalAlignment = HorizontalAlignment.Left;
        return t;
    }

    private UIElement Card(bool targetMissing)
    {
        var accent = Accent;
        var ts = TextScale;
        var col = Ui.VFill(12);
        col.Children.Add(Header());

        // Segmented progress (completed steps are filled). Click a segment to jump.
        var progress = new Grid();
        for (var i = 0; i < Steps.Count; i++)
        {
            var idx = i;
            progress.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var seg = new Border
            {
                Height = 5,
                CornerRadius = new CornerRadius(2.5),
                Background = (idx < SafeIndex ? accent : idx == SafeIndex ? accent.WithOpacity(0.6) : Pal.White(1, 0.14)).Brush(),
            };
            var hit = new Border
            {
                Child = seg,
                Background = Brushes.Transparent,
                Padding = new Thickness(0, 4, 0, 4),
                Margin = new Thickness(idx > 0 ? 1 : 0, -4, idx < Steps.Count - 1 ? 1 : 0, -4),
                Cursor = Cursors.Hand,
                ToolTip = Steps[idx].Title,
            };
            hit.MouseLeftButtonUp += (_, e) =>
            {
                if (_isDraggingCard) return;
                StepIndex = idx;
                e.Handled = true;
            };
            Grid.SetColumn(hit, idx);
            progress.Children.Add(hit);
        }
        col.Children.Add(progress);

        var iconBox = Ui.Box(Ui.Icon(Step.Icon, 22 * ts, accent), accent.WithOpacity(0.15), 9, null, 1, null, 42 * ts, 42 * ts);
        var title = Wrapped(Mono(Step.Title.ToUpperInvariant(), 16, Colors.White));
        title.Flex();
        col.Children.Add(Ui.H(10, iconBox, title));

        var summary = Wrapped(TextFont(Step.Summary, 13.5, Pal.White(0.90)));
        summary.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        summary.LineHeight = 13.5 * ts * 1.33 + 2;
        col.Children.Add(summary);

        if (targetMissing)
        {
            var warn = Wrapped(TextFont("That control isn't visible right now. It may be popped out or hidden. Try Show Me.", 12, Pal.SystemOrange, FontWeights.SemiBold));
            warn.Flex();
            var icon = Ui.Icon("eye.slash", 12 * ts, Pal.SystemOrange);
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(0, 2, 0, 0);
            var row = Ui.H(6, icon, warn);
            row.HorizontalAlignment = HorizontalAlignment.Stretch;
            col.Children.Add(row);
        }

        if (Step.Tasks.Count > 0) col.Children.Add(TaskList());

        if (Step.Tips.Count > 0)
        {
            var disclosure = Ui.Btn(Ui.H(5,
                Ui.Icon(_showTips ? "chevron.down" : "chevron.right", 9 * ts, Pal.White(0.76)),
                Mono("Pro Tips", 10.5, Pal.White(0.76))), () =>
            {
                _showTips = !_showTips;
                RebuildCard(force: true);
            });
            disclosure.HorizontalAlignment = HorizontalAlignment.Left;
            var tipsBlock = Ui.VFill(0, disclosure);
            if (_showTips)
            {
                var tips = Ui.VFill(5);
                foreach (var tip in Step.Tips)
                {
                    var bullet = TextFont("•", 12.5, accent);
                    bullet.VerticalAlignment = VerticalAlignment.Top;
                    var text = Wrapped(TextFont(tip, 12.5, Pal.White(0.85)));
                    text.Flex();
                    var r = Ui.H(6, bullet, text);
                    r.HorizontalAlignment = HorizontalAlignment.Stretch;
                    tips.Children.Add(r);
                }
                tips.Margin = new Thickness(0, 4, 0, 0);
                tipsBlock.Children.Add(tips);
            }
            col.Children.Add(tipsBlock);
        }

        col.Children.Add(Footer());

        var card = Ui.Box(col, Pal.White(0.07), 12, StepComplete ? Pal.SystemGreen : accent.WithOpacity(0.7), 1.5, Ui.Pad(16));
        card.Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = 0.6, Color = Colors.Black };
        if (_celebrate && TutorialConfettiBurst.Build() is { } burst) return Ui.ZStack(card, burst);
        return card;
    }

    private UIElement Header()
    {
        var ts = TextScale;
        var accent = Accent;

        var grip = Ui.Icon("line.3.horizontal", 12 * ts, Pal.White(0.70));
        grip.FontWeight = FontWeights.Bold;
        grip.Tip("Drag to move");

        var listMenu = Ui.MenuButton(Ui.Icon("list.bullet", 13, Pal.White(0.92)),
            () => Steps.Select((s, idx) => MenuEntry.Item($"{idx + 1}. {s.Title}", () => StepIndex = idx)), "Jump to a step");
        listMenu.VerticalAlignment = VerticalAlignment.Center;

        var gearMenu = Ui.MenuButton(Ui.Icon("gearshape.fill", 13, Pal.White(0.92)), () => new List<MenuEntry>
        {
            MenuEntry.Header("Text Size"),
            MenuEntry.Item("Larger Text", () => SetTextScale(Math.Min(TextScale + 0.1, TutorialPrefs.TextScaleMax))),
            MenuEntry.Item("Smaller Text", () => SetTextScale(Math.Max(TextScale - 0.1, TutorialPrefs.TextScaleMin))),
            MenuEntry.Item("Default Size", () => SetTextScale(1.0)),
            MenuEntry.Separator(),
            MenuEntry.Header("Display"),
            MenuEntry.Item("Dim Background", () =>
            {
                DimBackground = !DimBackground;
                Tick();
            }, null, DimBackground),
            MenuEntry.Item("Auto-Advance Steps", () => AutoAdvance = !AutoAdvance, null, AutoAdvance),
            MenuEntry.Item("Reset Card Position", () =>
            {
                _userCenter = null;
                Tick();
            }),
            MenuEntry.Separator(),
            MenuEntry.Item("Restart Tutorial", () => StepIndex = 0),
        }, "Tutorial settings");
        gearMenu.VerticalAlignment = VerticalAlignment.Center;

        return Ui.H(6,
            grip,
            Mono($"Tutorial · {SafeIndex + 1} of {Steps.Count}", 11, accent),
            Ui.Spacer(),
            listMenu,
            gearMenu,
            HeaderButton("minus", "Minimize tutorial", () =>
            {
                _isMinimized = true;
                RebuildCard(force: true);
                Tick();
            }),
            HeaderButton("xmark", "Exit tutorial", _onClose));
    }

    private void SetTextScale(double v)
    {
        TextScale = v;
        RebuildCard(force: true);
        Tick();
    }

    private UIElement TaskList()
    {
        var ts = TextScale;
        var accent = Accent;
        var complete = StepComplete;
        var active = ActiveTask;
        var list = Ui.VFill(6);

        var top = Ui.H(0, Mono("Your Mission", 10.5, Pal.White(0.76)), Ui.Spacer());
        if (complete) top.Children.Add(Mono("✓ Step Complete", 10.5, Pal.SystemGreen));
        list.Children.Add(top);

        foreach (var task in Step.Tasks)
        {
            var isDone = _done.Contains(task.Id);
            var isActive = active?.Id == task.Id;
            var icon = Ui.Icon(isDone ? "checkmark.circle.fill" : isActive ? "circle.dotted" : "circle", 15 * ts,
                isDone ? Pal.SystemGreen : isActive ? accent : Pal.White(0.5));
            icon.FontWeight = FontWeights.SemiBold;
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(0, 1, 0, 0);

            var text = Wrapped(TextFont(task.Text, 13, isDone ? Pal.White(0.6) : Colors.White, isActive ? FontWeights.SemiBold : FontWeights.Normal));
            if (isDone)
            {
                var pen = new Pen(Pal.White(0.45).Brush(), 1);
                text.TextDecorations = new TextDecorationCollection { new TextDecoration(TextDecorationLocation.Strikethrough, pen, 0, TextDecorationUnit.FontRecommended, TextDecorationUnit.FontRecommended) };
            }
            var texts = Ui.VFill(2, text, task.Optional ? Mono("Optional", 9.5, Pal.White(0.70)).Left() : null);
            texts.VerticalAlignment = VerticalAlignment.Top;
            texts.Flex();
            texts.Margin = new Thickness(0, 0, 4, 0);

            Button? showMeBtn = null;
            if (!isDone && task.ShowMe is { } showMe)
            {
                var t = task;
                showMeBtn = Ui.Btn(Ui.Box(Mono("Show Me", 10, accent), accent.WithOpacity(0.22), 999, null, 1, Ui.Pad(8, 4)), () =>
                {
                    showMe(Context(_baseline));
                    _engine.Play(SoundEffect.KnobTick);
                    Tick();
                }, "Do this step for me");
                showMeBtn.VerticalAlignment = VerticalAlignment.Top;
            }

            var row = Ui.H(8, icon, texts, showMeBtn);
            row.HorizontalAlignment = HorizontalAlignment.Stretch;
            list.Children.Add(Ui.Box(row, isActive ? accent.WithOpacity(0.10) : Colors.Transparent, 6, null, 1, Ui.Pad(7)));
        }

        return Ui.Box(list, Pal.White(1, 0.05), 8, null, 1, Ui.Pad(8));
    }

    private UIElement Footer()
    {
        var accent = Accent;
        var isFirst = SafeIndex == 0;
        var isLast = SafeIndex == Steps.Count - 1;
        var ready = StepComplete || Step.Tasks.Count == 0 || isLast;
        var ts = TextScale;

        var backFg = isFirst ? Pal.White(1, 0.3) : Colors.White;
        var back = Ui.Btn(Ui.Box(Ui.H(4, Ui.Icon("chevron.left", 12 * ts, backFg), Mono("Back", 12, backFg)),
            Pal.White(1, isFirst ? 0.04 : 0.12), 6, null, 1, Ui.Pad(11, 6)), () => StepIndex = SafeIndex - 1);
        back.IsEnabled = !isFirst;

        var nextFg = ready ? Colors.Black : Colors.White;
        var next = Ui.Btn(Ui.Box(Ui.H(4,
                Mono(isLast ? "Finish" : ready ? "Next" : "Skip", 12, nextFg),
                Ui.Icon(isLast ? "flag.checkered" : "chevron.right", 12 * ts, nextFg)),
            ready ? accent : Pal.White(1, 0.12), 6, null, 1, Ui.Pad(13, 6)), () =>
        {
            if (isLast)
            {
                StepIndex = 0;
                _onClose();
            }
            else
            {
                StepIndex = SafeIndex + 1;
            }
        });

        return Ui.H(8, back, Ui.Spacer(), next);
    }

    private UIElement MinimizedPill()
    {
        var ts = TextScale;
        var row = Ui.H(6,
            Ui.Icon("graduationcap.fill", 12 * ts, Colors.Black),
            Mono($"Tutorial {SafeIndex + 1}/{Steps.Count}", 12, Colors.Black),
            Mono($"{_done.Count}/{Step.Tasks.Count} ✓", 12, Pal.White(0, 0.6)),
            Ui.Icon("chevron.up", 12 * ts, Colors.Black));
        return Ui.Btn(Ui.Box(row, Accent, 999, null, 1, Ui.Pad(12, 7)), () =>
        {
            _isMinimized = false;
            RebuildCard(force: true);
            Tick();
        }, "Resume tutorial");
    }

    private Button HeaderButton(string icon, string help, Action action)
    {
        var ts = TextScale;
        var circle = new Border
        {
            Width = 22 * ts,
            Height = 22 * ts,
            CornerRadius = new CornerRadius(11 * ts),
            Background = Pal.White(1, 0.12).Brush(),
            Child = Ui.Icon(icon, 12 * ts, Pal.White(0.92)),
        };
        var b = Ui.Btn(circle, action, help);
        b.VerticalAlignment = VerticalAlignment.Center;
        return b;
    }
}
