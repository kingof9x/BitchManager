using BitchManager.Models;
using BitchManager.Platform;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>Modular workspace: module placement across wings/rack, resizing, spotlight, pop-out windows and console geometry.</summary>
public sealed partial class BitchBoyEngine
{
    [ObservableProperty] private bool _showCustomSoundStudio;
    [ObservableProperty] private int _customSoundUpdateToken;
    [ObservableProperty] private StudioModuleID? _spotlightModule;
    [ObservableProperty] private List<StudioModuleID> _moduleOrder = new();
    [ObservableProperty] private bool _isRearrangingModules;
    [ObservableProperty] private StudioModuleID? _draggingModule;
    [ObservableProperty] private HashSet<StudioModuleID> _detachedModules = new();
    [ObservableProperty] private HashSet<StudioModuleID> _pinnedModuleWindows = new();
    [ObservableProperty] private List<StudioModuleID> _leftWingModules = new() { StudioModuleID.ShowControl, StudioModuleID.MemorySlots };
    [ObservableProperty] private List<StudioModuleID> _rightWingModules = new() { StudioModuleID.MidiRouter, StudioModuleID.CustomFXStudio };
    [ObservableProperty] private List<StudioModuleID> _bottomRackModules = new() { StudioModuleID.ReactiveKeyFX };
    [ObservableProperty] private Dictionary<StudioModuleID, double> _moduleCustomHeights = new();
    [ObservableProperty] private Dictionary<StudioModuleID, double> _moduleCustomWidths = new();
    [ObservableProperty] private double _leftWingWidth = 380;
    [ObservableProperty] private double _rightWingWidth = 380;

    private const string ModuleOrderKey = "BitchBoy_ModuleOrder_v1";
    private const string SoundPackKey = "BitchBoy_SoundPack_v1";
    private const string LeftWingKey = "BitchBoy_LeftWingModules_v2";
    private const string RightWingKey = "BitchBoy_RightWingModules_v2";
    private const string BottomRackKey = "BitchBoy_BottomRackModules_v2";
    private const string ModuleHeightsKey = "BitchBoy_ModuleHeights_v2";
    private const string ModuleWidthsKey = "BitchBoy_ModuleWidths_v2";

    /// <summary>The UI layer opens / focuses / closes the real pop-out windows when these fire.</summary>
    public event Action<StudioModuleID>? ModuleWindowRequested;
    public event Action<StudioModuleID>? ModuleWindowCloseRequested;
    public event Action<StudioModuleID>? ModuleWindowTopMostChanged;

    /// <summary>Raised when any part of the module layout changes (zones, order, heights, widths, rearrange mode).</summary>
    public event Action? LayoutChanged;
    private void RaiseLayout() => LayoutChanged?.Invoke();

    // --- Console geometry (Swift consoleBaseWidth etc.) ------------------------------------------

    public const double ConsoleBaseWidth = 1566;
    public const double ConsoleBaseHeight = 840;
    public bool HasLeftWing => LeftWingModules.Any(m => !m.IsHardwareModule()) || IsRearrangingModules;
    public bool HasRightWing => RightWingModules.Any(m => !m.IsHardwareModule()) || IsRearrangingModules;
    public double TotalLeftWingWidth => HasLeftWing ? LeftWingWidth + 14 + 10 : 0;
    public double CenterConsoleWidth => 1032;
    public double TotalRightWingWidth => HasRightWing ? 10 + 14 + RightWingWidth : 0;
    public double ChassisContentWidth => TotalLeftWingWidth + CenterConsoleWidth + TotalRightWingWidth;
    public double ChassisTotalWidth => ChassisContentWidth + 44;
    public double EffectiveConsoleWidth => ChassisTotalWidth + 32;

    public double ModuleHeight(StudioModuleID m) => ModuleCustomHeights.TryGetValue(m, out var h) ? h : m.DefaultSlotHeight();

    private double WingContentHeight(List<StudioModuleID> wing)
    {
        if (wing.Count == 0 && !IsRearrangingModules) return 0;
        var nonHw = wing.Where(m => !m.IsHardwareModule()).ToList();
        var extra = IsRearrangingModules ? nonHw.Count * 32 + 90 : 0;
        var mods = nonHw.Sum(m => ModuleHeight(m) + 12);
        if (nonHw.Count == 0 && IsRearrangingModules) return 140;
        return mods + extra + 20;
    }

    public double LeftWingContentHeight => WingContentHeight(LeftWingModules);
    public double RightWingContentHeight => WingContentHeight(RightWingModules);
    public double CenterDeckHeight => 604;

    public double BottomRackContentHeight
    {
        get
        {
            var nonHw = BottomRackModules.Where(m => !m.IsHardwareModule()).ToList();
            if (nonHw.Count == 0 && !IsRearrangingModules) return 0;
            var extra = IsRearrangingModules ? 34 : 0;
            var maxH = nonHw.Count > 0 ? nonHw.Max(ModuleHeight) : 260;
            return maxH + extra + 45;
        }
    }

    public double CenterTotalHeight => CenterDeckHeight + BottomRackContentHeight;
    public double ChassisContentHeight => Math.Max(604, Math.Max(CenterTotalHeight, Math.Max(LeftWingContentHeight, RightWingContentHeight)));
    public double EffectiveConsoleHeight => ChassisContentHeight + 40 + 50 + 12 + 28;

    // --- Persistence --------------------------------------------------------------------------

    private void LoadModuleOrderAndSoundSettings()
    {
        if (Prefs.String(SoundPackKey) is { } sp && Raw.Parse<SoundPack>(sp) is { } pack) SoundPack = pack;
        LeftWingModules = Prefs.Get<List<string>>(LeftWingKey)?.Select(StudioModuleIDExt.Parse).ToList() ?? new() { StudioModuleID.ShowControl, StudioModuleID.MemorySlots };
        RightWingModules = Prefs.Get<List<string>>(RightWingKey)?.Select(StudioModuleIDExt.Parse).ToList() ?? new() { StudioModuleID.MidiRouter, StudioModuleID.CustomFXStudio };
        BottomRackModules = Prefs.Get<List<string>>(BottomRackKey)?.Select(StudioModuleIDExt.Parse).ToList() ?? new() { StudioModuleID.ReactiveKeyFX };
        SanitizeAndDeduplicateModules();

        var heights = new Dictionary<StudioModuleID, double>();
        foreach (var (k, v) in Prefs.Get<Dictionary<string, double>>(ModuleHeightsKey) ?? new())
        {
            if (Raw.Parse<StudioModuleID>(k) is not { } mod) continue;
            heights[mod] = mod == StudioModuleID.CustomFXStudio && v < 380 ? 490 : v;
        }
        ModuleCustomHeights = heights;
        var widths = new Dictionary<StudioModuleID, double>();
        foreach (var (k, v) in Prefs.Get<Dictionary<string, double>>(ModuleWidthsKey) ?? new())
            if (Raw.Parse<StudioModuleID>(k) is { } mod) widths[mod] = Math.Max(380, v);
        ModuleCustomWidths = widths;

        var lw = Prefs.Double("BitchBoy_LeftWingWidth_v2");
        LeftWingWidth = lw > 0 ? Math.Max(380, lw) : 380;
        Prefs.Set("BitchBoy_LeftWingWidth_v2", LeftWingWidth);
        var rw = Prefs.Double("BitchBoy_RightWingWidth_v2");
        RightWingWidth = rw > 0 ? Math.Max(380, rw) : 380;
        Prefs.Set("BitchBoy_RightWingWidth_v2", RightWingWidth);
        UpdateModuleOrder();
    }

    private void UpdateModuleOrder()
    {
        ModuleOrder = LeftWingModules.Concat(RightWingModules).Concat(BottomRackModules).ToList();
        RaiseLayout();
    }

    public void SaveModuleLayout()
    {
        Prefs.Set(LeftWingKey, LeftWingModules.Select(m => m.RawValue()).ToList());
        Prefs.Set(RightWingKey, RightWingModules.Select(m => m.RawValue()).ToList());
        Prefs.Set(BottomRackKey, BottomRackModules.Select(m => m.RawValue()).ToList());
        Prefs.Set(ModuleOrderKey, ModuleOrder.Select(m => m.RawValue()).ToList());
    }

    public void SaveModuleSizes()
    {
        Prefs.Set(ModuleHeightsKey, ModuleCustomHeights.ToDictionary(p => p.Key.RawValue(), p => p.Value));
        Prefs.Set(ModuleWidthsKey, ModuleCustomWidths.ToDictionary(p => p.Key.RawValue(), p => p.Value));
    }

    // --- Sound pack & custom sounds -----------------------------------------------------------

    public void SetSoundPack(SoundPack pack)
    {
        SoundPack = pack;
        Prefs.Set(SoundPackKey, pack.RawValue());
        SoundEffect.PresetSwitch.Play(pack);
    }

    public void UploadCustomSoundFile(SoundEffect effect, string path)
    {
        CustomSoundBank.Shared.SetCustomSound(path, effect);
        SoundPack = SoundPack.CustomUser;
        Prefs.Set(SoundPackKey, SoundPack.RawValue());
        CustomSoundUpdateToken++;
        effect.Play(SoundPack.CustomUser);
        Log($"Uploaded Custom Sound '{System.IO.Path.GetFileName(path)}' for {effect.DisplayName()}");
    }

    public void ClearCustomSoundFile(SoundEffect effect)
    {
        CustomSoundBank.Shared.ClearCustomSound(effect);
        CustomSoundUpdateToken++;
        Play(SoundEffect.KnobTick);
        Log($"Cleared custom sound for {effect.DisplayName()}");
    }

    public void ClearAllCustomSoundFiles()
    {
        CustomSoundBank.Shared.ClearAll();
        CustomSoundUpdateToken++;
        Play(SoundEffect.KnobTick);
        Log("Reset all custom sounds to default");
    }

    // --- Placement ----------------------------------------------------------------------------

    public ModuleZone CurrentZone(StudioModuleID m)
    {
        if (DetachedModules.Contains(m) || m.IsHardwareModule()) return ModuleZone.Floating;
        if (LeftWingModules.Contains(m)) return ModuleZone.LeftWing;
        if (RightWingModules.Contains(m)) return ModuleZone.RightWing;
        if (BottomRackModules.Contains(m)) return ModuleZone.BottomRack;
        return ModuleZone.LeftWing;
    }

    public void SanitizeAndDeduplicateModules()
    {
        var placed = new HashSet<StudioModuleID>();
        List<StudioModuleID> Dedupe(IEnumerable<StudioModuleID> list)
        {
            var unique = new List<StudioModuleID>();
            foreach (var m in list)
            {
                if (m.IsHardwareModule()) continue;
                if (!placed.Contains(m) && !DetachedModules.Contains(m) && StudioModuleIDExt.ExpansionModules.Contains(m))
                {
                    placed.Add(m);
                    unique.Add(m);
                }
            }
            return unique;
        }
        var left = Dedupe(LeftWingModules);
        var right = Dedupe(RightWingModules);
        var bottom = Dedupe(BottomRackModules);
        foreach (var m in StudioModuleIDExt.ExpansionModules)
        {
            if (placed.Contains(m) || DetachedModules.Contains(m)) continue;
            if (left.Count < 2) left.Add(m);
            else if (right.Count < 2) right.Add(m);
            else bottom.Add(m);
            placed.Add(m);
        }
        LeftWingModules = left;
        RightWingModules = right;
        BottomRackModules = bottom;
        UpdateModuleOrder();
        SaveModuleLayout();
    }

    private void RemoveFromAllZones(StudioModuleID m)
    {
        LeftWingModules = LeftWingModules.Where(x => x != m).ToList();
        RightWingModules = RightWingModules.Where(x => x != m).ToList();
        BottomRackModules = BottomRackModules.Where(x => x != m).ToList();
    }

    private static List<StudioModuleID> InsertAt(List<StudioModuleID> list, StudioModuleID m, int? at)
    {
        var l = new List<StudioModuleID>(list);
        l.Insert(Math.Min(at ?? l.Count, l.Count), m);
        return l;
    }

    public void MoveModuleToZone(StudioModuleID module, ModuleZone zone, int? atIndex = null)
    {
        if (SpotlightModule == module) SpotlightModule = null;
        if (module.IsHardwareModule())
        {
            if (zone == ModuleZone.Floating) PopOutModuleToWindow(module);
            else DockModuleBackFromWindow(module);
            return;
        }
        if (DetachedModules.Contains(module)) ModuleWindowCloseRequested?.Invoke(module);
        var d = new HashSet<StudioModuleID>(DetachedModules);
        d.Remove(module);
        DetachedModules = d;
        RemoveFromAllZones(module);
        switch (zone)
        {
            case ModuleZone.Floating:
                PopOutModuleToWindow(module);
                return;
            case ModuleZone.LeftWing: LeftWingModules = InsertAt(LeftWingModules, module, atIndex); break;
            case ModuleZone.RightWing: RightWingModules = InsertAt(RightWingModules, module, atIndex); break;
            case ModuleZone.BottomRack: BottomRackModules = InsertAt(BottomRackModules, module, atIndex); break;
        }
        SanitizeAndDeduplicateModules();
        Play(SoundEffect.KeyTap);
        Log($"Moved '{module.ShortName()}' to {zone.DisplayName()}");
    }

    public void MoveModuleWithinZone(StudioModuleID module, int direction)
    {
        List<StudioModuleID>? Swap(List<StudioModuleID> list)
        {
            var idx = list.IndexOf(module);
            var n = idx + direction;
            if (idx < 0 || n < 0 || n >= list.Count) return null;
            var l = new List<StudioModuleID>(list);
            (l[idx], l[n]) = (l[n], l[idx]);
            return l;
        }
        switch (CurrentZone(module))
        {
            case ModuleZone.LeftWing when Swap(LeftWingModules) is { } l: LeftWingModules = l; break;
            case ModuleZone.RightWing when Swap(RightWingModules) is { } r: RightWingModules = r; break;
            case ModuleZone.BottomRack when Swap(BottomRackModules) is { } b: BottomRackModules = b; break;
            default: return;
        }
        UpdateModuleOrder();
        SaveModuleLayout();
        Play(SoundEffect.KeyTap);
    }

    public void SetModuleHeight(StudioModuleID m, double height, bool save = true)
    {
        ModuleCustomHeights = new Dictionary<StudioModuleID, double>(ModuleCustomHeights) { [m] = Math.Clamp(height, 160, 650) };
        if (save) SaveModuleSizes();
        RaiseLayout();
    }

    public void ResetModuleHeight(StudioModuleID m)
    {
        var d = new Dictionary<StudioModuleID, double>(ModuleCustomHeights);
        d.Remove(m);
        ModuleCustomHeights = d;
        SaveModuleSizes();
        RaiseLayout();
        Play(SoundEffect.PresetSwitch);
    }

    private static readonly Dictionary<StudioModuleID, (double A, double B, double C, double D, double E, double F)> SizeCycle = new()
    {
        // (thresholdLow, nextIfBelowLow, thresholdMid, nextIfBelowMid, nextOtherwise, unused)
        [StudioModuleID.CustomFXStudio] = (380, 490, 560, 640, 320, 0),
        [StudioModuleID.ReactiveKeyFX] = (260, 320, 380, 440, 220, 0),
        [StudioModuleID.MidiRouter] = (340, 440, 500, 580, 280, 0),
        [StudioModuleID.MemorySlots] = (200, 240, 300, 340, 180, 0),
        [StudioModuleID.ShowControl] = (360, 480, 540, 620, 300, 0),
        [StudioModuleID.Terminal] = (250, 340, 400, 480, 220, 0),
        [StudioModuleID.KeyGrid8x4] = (230, 260, 300, 340, 210, 0),
        [StudioModuleID.KeyStrip1x8] = (130, 150, 180, 200, 120, 0),
        [StudioModuleID.Keypad3x3] = (300, 350, 400, 450, 270, 0),
        [StudioModuleID.VerticalFaders] = (220, 260, 300, 340, 200, 0),
        [StudioModuleID.HorizontalFaders] = (170, 200, 240, 280, 150, 0),
        [StudioModuleID.RotaryKnobs] = (280, 340, 380, 420, 250, 0),
        [StudioModuleID.ColorPickerHUD] = (320, 380, 440, 480, 290, 0),
        [StudioModuleID.HardwareMIDIFilter] = (340, 460, 540, 620, 300, 0),
    };

    private static readonly Dictionary<StudioModuleID, (double Compact, double Standard)> SizeLabels = new()
    {
        [StudioModuleID.CustomFXStudio] = (350, 540),
        [StudioModuleID.ReactiveKeyFX] = (250, 360),
        [StudioModuleID.MidiRouter] = (320, 480),
        [StudioModuleID.MemorySlots] = (200, 280),
        [StudioModuleID.ShowControl] = (340, 520),
        [StudioModuleID.Terminal] = (240, 380),
        [StudioModuleID.KeyGrid8x4] = (230, 300),
        [StudioModuleID.KeyStrip1x8] = (130, 170),
        [StudioModuleID.Keypad3x3] = (300, 380),
        [StudioModuleID.VerticalFaders] = (220, 290),
        [StudioModuleID.HorizontalFaders] = (170, 230),
        [StudioModuleID.RotaryKnobs] = (280, 360),
        [StudioModuleID.ColorPickerHUD] = (320, 420),
        [StudioModuleID.HardwareMIDIFilter] = (340, 520),
    };

    public void CycleModuleSizePreset(StudioModuleID m)
    {
        var h = ModuleHeight(m);
        var c = SizeCycle[m];
        var next = h < c.A ? c.B : h < c.C ? c.D : c.E;
        ModuleCustomHeights = new Dictionary<StudioModuleID, double>(ModuleCustomHeights) { [m] = next };
        SaveModuleSizes();
        RaiseLayout();
        Play(SoundEffect.KnobTick);
    }

    public string ModuleSizePresetLabel(StudioModuleID m)
    {
        var h = ModuleHeight(m);
        var (compact, standard) = SizeLabels[m];
        return h <= compact ? "COMPACT" : h <= standard ? "STANDARD" : "EXPANDED";
    }

    public bool IsModuleExpanded(StudioModuleID m, bool isSpotlight = false) => isSpotlight || ModuleHeight(m) > SizeLabels[m].Standard;

    public double ModuleTextScale(StudioModuleID m, bool isSpotlight = false) => isSpotlight ? 1.15 : 1.0;

    public void ToggleSpotlightModule(StudioModuleID m)
    {
        Play(SoundEffect.PresetSwitch);
        if (SpotlightModule == m) SpotlightModule = null;
        else
        {
            ShowCustomSoundStudio = false;
            SpotlightModule = m;
        }
    }

    public void ToggleRearrangeModulesMode()
    {
        Play(SoundEffect.KnobTick);
        IsRearrangingModules = !IsRearrangingModules;
        RaiseLayout();
        Log(IsRearrangingModules ? "Module Placement & Dynamic Resizing Mode: ACTIVE" : "Module Layout Locked");
    }

    public void SwapModules(StudioModuleID first, StudioModuleID second)
    {
        if (first == second || first.IsHardwareModule() || second.IsHardwareModule()) return;
        var z1 = CurrentZone(first);
        var z2 = CurrentZone(second);
        if (z1 == z2)
        {
            List<StudioModuleID> SwapIn(List<StudioModuleID> l)
            {
                var a = l.IndexOf(first);
                var b = l.IndexOf(second);
                if (a < 0 || b < 0) return l;
                var n = new List<StudioModuleID>(l);
                (n[a], n[b]) = (n[b], n[a]);
                return n;
            }
            switch (z1)
            {
                case ModuleZone.LeftWing: LeftWingModules = SwapIn(LeftWingModules); break;
                case ModuleZone.RightWing: RightWingModules = SwapIn(RightWingModules); break;
                case ModuleZone.BottomRack: BottomRackModules = SwapIn(BottomRackModules); break;
            }
        }
        else
        {
            MoveModuleToZone(first, z2);
        }
        UpdateModuleOrder();
        SaveModuleLayout();
        Play(SoundEffect.KeyTap);
    }

    /// <summary>Live drag reordering: slides <paramref name="dragged"/> into <paramref name="target"/>'s place.</summary>
    public void ReorderModuleLive(StudioModuleID dragged, StudioModuleID target)
    {
        if (dragged == target || dragged.IsHardwareModule() || target.IsHardwareModule() || DetachedModules.Contains(dragged)) return;
        var zone = CurrentZone(target);
        if (zone == ModuleZone.Floating) return;
        var insertAt = zone switch
        {
            ModuleZone.LeftWing => LeftWingModules.IndexOf(target),
            ModuleZone.RightWing => RightWingModules.IndexOf(target),
            _ => BottomRackModules.IndexOf(target),
        };
        if (insertAt < 0) return;
        RemoveFromAllZones(dragged);
        switch (zone)
        {
            case ModuleZone.LeftWing: LeftWingModules = InsertAt(LeftWingModules, dragged, insertAt); break;
            case ModuleZone.RightWing: RightWingModules = InsertAt(RightWingModules, dragged, insertAt); break;
            default: BottomRackModules = InsertAt(BottomRackModules, dragged, insertAt); break;
        }
        UpdateModuleOrder();
    }

    /// <summary>Drops a dragged module at the end of an (possibly empty) zone.</summary>
    public void DropModuleIntoZone(StudioModuleID dragged, ModuleZone zone)
    {
        if (dragged.IsHardwareModule() || zone == ModuleZone.Floating) return;
        if (CurrentZone(dragged) == zone) return;
        RemoveFromAllZones(dragged);
        switch (zone)
        {
            case ModuleZone.LeftWing: LeftWingModules = InsertAt(LeftWingModules, dragged, null); break;
            case ModuleZone.RightWing: RightWingModules = InsertAt(RightWingModules, dragged, null); break;
            default: BottomRackModules = InsertAt(BottomRackModules, dragged, null); break;
        }
        UpdateModuleOrder();
    }

    public void CommitModuleDrag()
    {
        if (DraggingModule == null) return;
        DraggingModule = null;
        SanitizeAndDeduplicateModules();
        SaveModuleLayout();
        Play(SoundEffect.KeyTap);
    }

    public void MoveModuleToSlot(StudioModuleID m, int slot)
    {
        if (slot < 2) MoveModuleToZone(m, ModuleZone.LeftWing, slot);
        else if (slot < 4) MoveModuleToZone(m, ModuleZone.RightWing, slot - 2);
        else MoveModuleToZone(m, ModuleZone.BottomRack, slot - 4);
    }

    public void SetModuleWidth(StudioModuleID m, double width, bool save = true)
    {
        ModuleCustomWidths = new Dictionary<StudioModuleID, double>(ModuleCustomWidths) { [m] = Math.Clamp(width, 260, 894) };
        if (save) SaveModuleSizes();
        RaiseLayout();
    }

    public void CycleModuleWidthPreset(StudioModuleID m)
    {
        var w = ModuleCustomWidths.TryGetValue(m, out var cw) ? cw : 435;
        var next = w < 410 ? 435 : w < 550 ? 640 : w < 800 ? 894 : 380;
        ModuleCustomWidths = new Dictionary<StudioModuleID, double>(ModuleCustomWidths) { [m] = next };
        SaveModuleSizes();
        RaiseLayout();
        Play(SoundEffect.KnobTick);
    }

    public string ModuleWidthPresetLabel(StudioModuleID m)
    {
        if (!ModuleCustomWidths.TryGetValue(m, out var w)) return "HALF";
        return w <= 390 ? "COMPACT" : w <= 500 ? "HALF" : w <= 750 ? "WIDE" : "FULL";
    }

    public void ResetModuleLayout()
    {
        Play(SoundEffect.PresetSwitch);
        LeftWingModules = new() { StudioModuleID.ShowControl, StudioModuleID.MemorySlots };
        RightWingModules = new() { StudioModuleID.MidiRouter, StudioModuleID.CustomFXStudio };
        BottomRackModules = new() { StudioModuleID.Terminal, StudioModuleID.ReactiveKeyFX };
        ModuleCustomHeights = new();
        ModuleCustomWidths = new();
        LeftWingWidth = 380;
        RightWingWidth = 380;
        SanitizeAndDeduplicateModules();
        SaveModuleSizes();
        Log("Reset Module Layout to Default Positions");
    }

    // --- Pop-out windows ----------------------------------------------------------------------

    public bool IsModuleWindowTopMost(StudioModuleID m) => PinnedModuleWindows.Contains(m) || IsWindowAlwaysOnTop;

    public void ToggleModuleWindowTopMost(StudioModuleID m)
    {
        var s = new HashSet<StudioModuleID>(PinnedModuleWindows);
        if (!s.Remove(m)) s.Add(m);
        PinnedModuleWindows = s;
        ModuleWindowTopMostChanged?.Invoke(m);
        Play(SoundEffect.KnobTick);
    }

    public void PopOutModuleToWindow(StudioModuleID m)
    {
        if (SpotlightModule == m) SpotlightModule = null;
        var already = DetachedModules.Contains(m);
        DetachedModules = new HashSet<StudioModuleID>(DetachedModules) { m };
        ModuleWindowRequested?.Invoke(m);
        RaiseLayout();
        if (already) return;
        Play(SoundEffect.PresetSwitch);
        Log($"⧉ Popped out '{m.RawValue()}' into standalone window");
    }

    public void DockModuleBackFromWindow(StudioModuleID m, bool fromWindowClose = false)
    {
        if (!fromWindowClose) ModuleWindowCloseRequested?.Invoke(m);
        var d = new HashSet<StudioModuleID>(DetachedModules);
        d.Remove(m);
        DetachedModules = d;
        if (!m.IsHardwareModule())
        {
            RemoveFromAllZones(m);
            switch (m)
            {
                case StudioModuleID.ShowControl:
                case StudioModuleID.MemorySlots:
                    LeftWingModules = InsertAt(LeftWingModules, m, null);
                    break;
                case StudioModuleID.MidiRouter:
                case StudioModuleID.CustomFXStudio:
                    RightWingModules = InsertAt(RightWingModules, m, null);
                    break;
                default:
                    BottomRackModules = InsertAt(BottomRackModules, m, null);
                    break;
            }
            SanitizeAndDeduplicateModules();
        }
        RaiseLayout();
        Play(SoundEffect.KnobTick);
        Log($"Re-docked '{m.RawValue()}' back into console");
    }

    public void DockAllModules()
    {
        foreach (var m in Enum.GetValues<StudioModuleID>())
            if (DetachedModules.Contains(m)) DockModuleBackFromWindow(m);
        Log("All modules docked back into main console");
    }

    // --- Zoom ---------------------------------------------------------------------------------

    public void SetManualZoom(double newScale)
    {
        var clamped = Math.Clamp(Math.Round(newScale * 20.0, MidpointRounding.AwayFromZero) / 20.0, MinZoom, MaxZoom);
        UiScale = clamped;
        AutoFitWindow = false;
        Prefs.Set(UiScaleStorageKey, clamped);
        Prefs.Set(UiAutoFitStorageKey, false);
        Log($"Console zoom set to {(int)Math.Round(clamped * 100, MidpointRounding.AwayFromZero)}%");
    }

    public void ZoomInUI() => SetManualZoom(LastComputedFitScale + 0.10);
    public void ZoomOutUI() => SetManualZoom(LastComputedFitScale - 0.10);

    public void EnableAutoFitWindow()
    {
        AutoFitWindow = true;
        Prefs.Set(UiAutoFitStorageKey, true);
        Log("Console zoom set to Auto-Fit Window");
    }
}
