using System.Diagnostics;
using System.Text.Json;
using System.Windows.Threading;
using BitchManager.Models;
using BitchManager.Platform;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>Memory slots, persistence, actions (QWERTY / script / MSC / DMX), undo-redo and copy-paste.</summary>
public sealed partial class BitchBoyEngine
{
    [ObservableProperty] private ControlClipboardData? _copiedControlConfig;
    [ObservableProperty] private byte? _copiedColorVelocity;
    [ObservableProperty] private byte[]? _copiedFXFrame;
    public bool HasCopiedConfig => CopiedControlConfig != null || (ClipboardHelper.GetText()?.Contains("feedbackMode") ?? false);
    public bool HasCopiedColor => CopiedColorVelocity != null;
    public bool HasCopiedFXFrame => CopiedFXFrame != null;

    private readonly List<UndoSnapshot> _undoStack = new();
    private readonly List<UndoSnapshot> _redoStack = new();
    [ObservableProperty] private int _undoStepsCount;
    [ObservableProperty] private int _redoStepsCount;
    [ObservableProperty] private int _maxUndoSteps = 100;
    [ObservableProperty] private string _lastUndoActionName = "";
    [ObservableProperty] private string _lastRedoActionName = "";
    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    private DispatcherTimer? _slotPersistTimer;

    private static List<ControlItem> CloneControls(IEnumerable<ControlItem> list) => list.Select(c => c.Clone()).ToList();

    // --- Slots --------------------------------------------------------------------------------

    private void LoadFromDisk()
    {
        var default8 = BuildDefault8MemorySlots();
        var decoded = Prefs.Get<List<PresetSlot>>(StorageKey);
        if (decoded is { Count: 4 or 8 } && decoded[0].Controls.Count == 69 && decoded[0].Controls[0].Number == 64 &&
            decoded[0].Controls[4].Number == 96 && decoded[0].Controls[32].Number == 48 && decoded[0].Controls[36].Number == 80 &&
            decoded[0].Controls[40].Number == 44)
        {
            if (decoded.Count == 4) decoded.AddRange(default8.Skip(4));
            Slots = decoded;
            _controls = CloneControls(Slots[ActiveSlot].Controls);
            NotifyControls();
            return;
        }
        Slots = default8;
        _controls = CloneControls(Slots[0].Controls);
        NotifyControls();
        SaveCurrentSlot();
    }

    public string GlobalRules
    {
        get => ActiveSlot >= 0 && ActiveSlot < Slots.Count ? Slots[ActiveSlot].GlobalRules : "";
        set
        {
            if (ActiveSlot >= 0 && ActiveSlot < Slots.Count)
            {
                Slots[ActiveSlot].GlobalRules = value;
                OnPropertyChanged();
            }
        }
    }

    public void SelectSlot(int idx)
    {
        if (idx < 0 || idx >= Slots.Count) return;
        SaveCurrentSlot();
        ActiveSlot = idx;
        Controls = CloneControls(Slots[idx].Controls);
        OnPropertyChanged(nameof(GlobalRules));
        Play(SoundEffect.PresetSwitch);
        Log($"Loaded {Slots[idx].Name}");
        RunRainbowWaveRefresh();
    }

    public void SaveCurrentSlot()
    {
        if (ActiveSlot < 0 || ActiveSlot >= Slots.Count) return;
        FlushPendingLiveValues();
        Slots[ActiveSlot].Controls = CloneControls(Controls);
        ScheduleSlotPersistence();
        OnPropertyChanged(nameof(Slots));
    }

    private void ScheduleSlotPersistence()
    {
        _slotPersistTimer?.Stop();
        _slotPersistTimer = new DispatcherTimer(DispatcherPriority.Background, UI) { Interval = TimeSpan.FromMilliseconds(400) };
        _slotPersistTimer.Tick += (_, _) => PersistSlotsNow();
        _slotPersistTimer.Start();
    }

    public void PersistSlotsNow()
    {
        _slotPersistTimer?.Stop();
        _slotPersistTimer = null;
        Prefs.Set(StorageKey, Slots);
    }

    public void RenameSlot(int idx, string name)
    {
        if (idx < 0 || idx >= Slots.Count) return;
        Slots[idx].Name = name;
        ScheduleSlotPersistence();
        OnPropertyChanged(nameof(Slots));
    }

    public void SetSlotIcon(int idx, string icon, byte accent)
    {
        if (idx < 0 || idx >= Slots.Count) return;
        Slots[idx].IconName = icon;
        Slots[idx].AccentVelocity = accent;
        ScheduleSlotPersistence();
        OnPropertyChanged(nameof(Slots));
    }

    public void SetZoneLEDs(int start, int end, byte velocity)
    {
        for (var i = start; i < end; i++)
        {
            if (!Controls[i].HasLED) continue;
            Controls[i].IdleVelocity = velocity;
            Controls[i].CurrentLED = velocity;
        }
        NotifyControls();
        for (var i = start; i < end; i++)
            if (Controls[i].HasLED) SendNoteOn(Controls[i].Number, velocity);
        SaveCurrentSlot();
        Play(SoundEffect.KeyTap);
        Log($"Applied Velocity {velocity} to Range [{start}..{end - 1}]");
    }

    public void CloneCurrentSlot() => CloneCurrentSlotTo((ActiveSlot + 1) % Math.Max(1, Slots.Count));

    public void CloneCurrentSlotTo(int target)
    {
        if (ActiveSlot < 0 || ActiveSlot >= Slots.Count || target < 0 || target >= Slots.Count) return;
        SaveCurrentSlot();
        var current = Slots[ActiveSlot];
        var letter = "ABCDEFGH"[target % 8];
        Slots[target].Controls = CloneControls(current.Controls);
        Slots[target].GlobalRules = current.GlobalRules;
        Slots[target].IconName = current.IconName;
        Slots[target].AccentVelocity = current.AccentVelocity;
        Slots[target].Name = $"SLOT {letter} // CLONE";
        SaveCurrentSlot();
        Play(SoundEffect.PresetSwitch);
        Log($"Cloned {current.Name} into Slot {letter}");
    }

    public void ResetCurrentSlotToDefault()
    {
        if (ActiveSlot < 0 || ActiveSlot >= Slots.Count) return;
        var fallback = BuildDefault8MemorySlots()[ActiveSlot % 8];
        var s = Slots[ActiveSlot];
        s.Controls = BuildDefault69Map();
        s.GlobalRules = "";
        s.Name = fallback.Name;
        s.IconName = fallback.IconName;
        s.AccentVelocity = fallback.AccentVelocity;
        FlushPendingLiveValues();
        Controls = CloneControls(s.Controls);
        SaveCurrentSlot();
        RestorePresetLEDs();
        Play(SoundEffect.PresetSwitch);
        Log($"Reset {s.Name} to factory defaults");
    }

    public string ExportPresetToJSON()
    {
        SaveCurrentSlot();
        var str = JsonSerializer.Serialize(Slots[ActiveSlot], Prefs.Json);
        ClipboardHelper.SetText(str);
        Log($"⤓ Exported {Slots[ActiveSlot].Name} to Clipboard JSON");
        return str;
    }

    public void ImportPresetFromClipboard()
    {
        PresetSlot? decoded = null;
        try
        {
            var s = ClipboardHelper.GetText();
            if (s != null) decoded = JsonSerializer.Deserialize<PresetSlot>(s, Prefs.Json);
        }
        catch { }
        if (decoded == null || decoded.Controls == null)
        {
            Log("Invalid Preset JSON in Clipboard");
            return;
        }
        if (decoded.Controls.Count != 69)
        {
            Log($"Incompatible Preset: Expected 69 controls, received {decoded.Controls.Count}");
            return;
        }
        FlushPendingLiveValues();
        Slots[ActiveSlot] = decoded;
        Controls = CloneControls(decoded.Controls);
        SaveCurrentSlot();
        RestorePresetLEDs();
        Log($"⤒ Imported Preset into Slot {ActiveSlot}");
    }

    // --- Actions ------------------------------------------------------------------------------

    public void ExecuteAction(ControlItem item)
    {
        var idx = Controls.FindIndex(c => c.Id == item.Id);
        if (idx >= 0 && !IsSectionEnabled(idx)) return;
        switch (item.ActionType)
        {
            case ActionType.Qwerty:
                if (!QwertyKeybindsEnabled) return;
                RunQwertySteps(item.QwertySteps.Select(s => s.Clone()).ToList());
                break;
            case ActionType.AppleScript:
                RunScript(item.AppleScript);
                break;
            case ActionType.Msc:
                SendMSCBroadcast(item.TypedMSCCommand, item.MscCueNumber, "", MscDeviceID, MscCommandFormat);
                break;
            case ActionType.ArtNet:
                SendArtNetFullRig();
                break;
            case ActionType.Sacn:
                SendSACNFullRig();
                break;
        }
    }

    private async void RunQwertySteps(List<QwertyStep> steps)
    {
        foreach (var s in steps)
        {
            if (s.DelayMs > 0) await Task.Delay(s.DelayMs);
            TriggerSingleQwerty(s.Key, s.Cmd, s.Shift, s.Alt, s.Ctrl);
        }
    }

    public void TriggerSingleQwerty(string key, bool cmd, bool shift, bool alt, bool ctrl)
    {
        var clean = key.Trim().ToLowerInvariant();
        if (clean.Length == 0) return;
        var named = KeyboardMacro.Send(key, cmd, shift, alt, ctrl);
        Log(named ? $"Native QWERTY Fired: {clean.ToUpperInvariant()}" : $"Native QWERTY Unicode Fired: {clean}");
    }

    /// <summary>
    /// The Mac app runs AppleScript with osascript. On Windows the same field runs a PowerShell script
    /// (hidden window). A script that starts with "cmd:" runs through cmd.exe instead.
    /// </summary>
    public void RunScript(string script)
    {
        if (string.IsNullOrWhiteSpace(script)) return;
        try
        {
            ProcessStartInfo psi;
            if (script.TrimStart().StartsWith("cmd:", StringComparison.OrdinalIgnoreCase))
            {
                psi = new ProcessStartInfo("cmd.exe", "/c " + script.TrimStart()[4..]);
            }
            else
            {
                var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
                psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand {encoded}");
            }
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            Process.Start(psi);
            Log("Script action executed");
        }
        catch (Exception ex)
        {
            Log($"Script action failed: {ex.Message}");
        }
    }

    public void SendOSC(string host, ushort port, string address) => SendCustomOSC(host, port, address, OSCArgumentType.None);

    // --- Undo / redo --------------------------------------------------------------------------

    private UndoSnapshot Snapshot(string description) => new(description, CloneControls(Controls), ActiveSlot, DateTime.Now,
        CustomEffects.Select(e => e.Clone()).ToList(), EditingCustomFX.Clone(), EditingFrameIndex);

    private void UpdateUndoCounts()
    {
        UndoStepsCount = _undoStack.Count;
        RedoStepsCount = _redoStack.Count;
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
    }

    public void RecordUndoSnapshot(string actionName, double debounceSeconds = 0.0)
    {
        var now = DateTime.Now;
        if (debounceSeconds > 0 && _undoStack.Count > 0 && _undoStack[^1].Description == actionName &&
            (now - _undoStack[^1].Timestamp).TotalSeconds < debounceSeconds)
            return;
        FlushPendingLiveValues();
        _undoStack.Add(Snapshot(actionName));
        if (_undoStack.Count > MaxUndoSteps) _undoStack.RemoveRange(0, _undoStack.Count - MaxUndoSteps);
        _redoStack.Clear();
        LastUndoActionName = actionName;
        LastRedoActionName = "";
        UpdateUndoCounts();
    }

    private void RestoreSnapshot(UndoSnapshot s)
    {
        var old = Controls;
        Controls = CloneControls(s.Controls);
        ActiveSlot = s.ActiveSlot;
        if (s.CustomEffects != null) CustomEffects = s.CustomEffects.Select(e => e.Clone()).ToList();
        if (s.EditingCustomFX != null) EditingCustomFX = s.EditingCustomFX.Clone();
        if (s.EditingFrameIndex is { } fi) EditingFrameIndex = fi;
        var notes = new List<(byte, byte)>();
        for (var i = 0; i < Math.Min(old.Count, Controls.Count); i++)
            if (Controls[i].HasLED && old[i].CurrentLED != Controls[i].CurrentLED) notes.Add((Controls[i].Number, Controls[i].CurrentLED));
        if (notes.Count > 0 && HardwareReady) SendBatchNoteOn(notes);
        SaveCurrentSlot();
    }

    public void Undo()
    {
        if (_undoStack.Count == 0) return;
        var prev = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        FlushPendingLiveValues();
        _redoStack.Add(Snapshot(prev.Description));
        if (_redoStack.Count > MaxUndoSteps) _redoStack.RemoveAt(0);
        LastUndoActionName = _undoStack.Count > 0 ? _undoStack[^1].Description : "";
        LastRedoActionName = prev.Description;
        UpdateUndoCounts();
        RestoreSnapshot(prev);
        ShowToast($"UNDO: {prev.Description}", "arrow.uturn.backward.circle.fill");
        Log($"Undid: {prev.Description} ({_undoStack.Count} steps in memory)");
        Play(SoundEffect.PresetSwitch);
    }

    public void Redo()
    {
        if (_redoStack.Count == 0) return;
        var next = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        FlushPendingLiveValues();
        _undoStack.Add(Snapshot(next.Description));
        if (_undoStack.Count > MaxUndoSteps) _undoStack.RemoveAt(0);
        LastUndoActionName = next.Description;
        LastRedoActionName = _redoStack.Count > 0 ? _redoStack[^1].Description : "";
        UpdateUndoCounts();
        RestoreSnapshot(next);
        ShowToast($"REDO: {next.Description}", "arrow.uturn.forward.circle.fill");
        Log($"Redid: {next.Description}");
        Play(SoundEffect.PresetSwitch);
    }

    public void ClearUndoHistory()
    {
        _undoStack.Clear();
        _redoStack.Clear();
        LastUndoActionName = "";
        LastRedoActionName = "";
        UpdateUndoCounts();
        ShowToast("CLEARED UNDO MEMORY", "trash.circle.fill");
        Log("Undo / Redo history cleared from memory.");
        Play(SoundEffect.KnobTick);
    }

    public void SetMaxUndoSteps(int steps)
    {
        MaxUndoSteps = Math.Clamp(steps, 10, 200);
        Prefs.Set("BitchBoy_MaxUndoSteps_v1", MaxUndoSteps);
        if (_undoStack.Count > MaxUndoSteps) _undoStack.RemoveRange(0, _undoStack.Count - MaxUndoSteps);
        UpdateUndoCounts();
    }

    // --- Copy / paste -------------------------------------------------------------------------

    private List<int> SelectionTargets() => SelectedIndices.Count == 0 ? new List<int> { SelectedIndex } : SelectedIndices.OrderBy(i => i).ToList();

    public void CopyControl(int? index = null)
    {
        var idx = index ?? SelectedIndex;
        if (idx < 0 || idx >= Controls.Count) return;
        var clip = new ControlClipboardData(Controls[idx]);
        CopiedControlConfig = clip;
        ClipboardHelper.SetText(JsonSerializer.Serialize(clip, Prefs.Json));
        ShowToast($"COPIED CONFIG: {Controls[idx].Label}", "doc.on.doc.fill");
        Log($"Copied control settings for {Controls[idx].Label}");
        Play(SoundEffect.KnobTick);
    }

    private ControlClipboardData? ResolveClipboardData()
    {
        if (CopiedControlConfig != null) return CopiedControlConfig;
        try
        {
            var s = ClipboardHelper.GetText();
            if (s != null && JsonSerializer.Deserialize<ControlClipboardData>(s, Prefs.Json) is { } d && s.Contains("feedbackMode"))
            {
                CopiedControlConfig = d;
                return d;
            }
        }
        catch { }
        return null;
    }

    public void PasteControl(int target)
    {
        if (target < 0 || target >= Controls.Count) return;
        var clip = ResolveClipboardData();
        if (clip == null)
        {
            ShowToast("CLIPBOARD EMPTY", "exclamationmark.triangle.fill");
            return;
        }
        RecordUndoSnapshot($"Paste Config to {Controls[target].Label}");
        clip.Apply(Controls[target]);
        NotifyControl(target);
        if (Controls[target].HasLED) SendNoteOn(Controls[target].Number, Controls[target].CurrentLED);
        SaveCurrentSlot();
        ShowToast($"PASTED CONFIG TO {Controls[target].Label}", "doc.badge.arrow.up.fill");
        Log($"Pasted configuration onto {Controls[target].Label}");
        Play(SoundEffect.KeyTap);
    }

    public void PasteControlToSelected()
    {
        var targets = SelectionTargets();
        var clip = ResolveClipboardData();
        if (clip == null)
        {
            ShowToast("CLIPBOARD EMPTY", "exclamationmark.triangle.fill");
            return;
        }
        RecordUndoSnapshot(targets.Count > 1 ? $"Paste Config to {targets.Count} Controls" : "Paste Config");
        var notes = new List<(byte, byte)>();
        foreach (var i in targets.Where(i => i < Controls.Count))
        {
            clip.Apply(Controls[i]);
            if (Controls[i].HasLED) notes.Add((Controls[i].Number, Controls[i].CurrentLED));
        }
        NotifyControls();
        if (notes.Count > 0 && HardwareReady) SendBatchNoteOn(notes);
        SaveCurrentSlot();
        ShowToast(targets.Count > 1 ? $"PASTED TO {targets.Count} CONTROLS" : $"PASTED TO {Controls[targets[0]].Label}", "doc.badge.arrow.up.fill");
        Log($"Pasted configuration to {targets.Count} control(s)");
        Play(SoundEffect.KeyTap);
    }

    public void DuplicateControl(int? index = null)
    {
        var idx = index ?? SelectedIndex;
        if (idx < 0 || idx >= Controls.Count) return;
        var clip = new ControlClipboardData(Controls[idx]);
        CopiedControlConfig = clip;
        var target = Math.Min(Controls.Count - 1, idx + 1);
        if (target == idx) return;
        RecordUndoSnapshot($"Duplicate {Controls[idx].Label}");
        clip.Apply(Controls[target]);
        NotifyControl(target);
        if (Controls[target].HasLED) SendNoteOn(Controls[target].Number, Controls[target].CurrentLED);
        SelectedIndex = target;
        SaveCurrentSlot();
        ShowToast($"DUPLICATED TO {Controls[target].Label}", "plus.square.on.square.fill");
        Play(SoundEffect.KeyTap);
    }

    public void CopyColor(int? index = null)
    {
        var idx = index ?? SelectedIndex;
        if (idx < 0 || idx >= Controls.Count) return;
        var vel = Controls[idx].ActiveVelocity > 0 ? Controls[idx].ActiveVelocity : Controls[idx].IdleVelocity;
        CopiedColorVelocity = vel;
        ShowToast($"COPIED COLOR: {BitchBoyHardwareColor.FormattedLabel(vel)}", "paintpalette.fill");
        Log($"Copied LED color: {BitchBoyHardwareColor.FormattedLabel(vel)} (Vel #{vel})");
        Play(SoundEffect.KnobTick);
    }

    public void PasteColor(int target)
    {
        if (target < 0 || target >= Controls.Count || !Controls[target].HasLED) return;
        if (CopiedColorVelocity is not { } vel)
        {
            ShowToast("NO COLOR COPIED", "exclamationmark.triangle.fill");
            return;
        }
        RecordUndoSnapshot($"Paste Color to {Controls[target].Label}");
        var c = Controls[target];
        c.ActiveVelocity = vel;
        c.IdleVelocity = vel;
        c.CurrentLED = vel;
        NotifyControl(target);
        SendNoteOn(c.Number, vel);
        SaveCurrentSlot();
        ShowToast($"PASTED COLOR: {BitchBoyHardwareColor.FormattedLabel(vel)}", "paintbrush.fill");
        Play(SoundEffect.KnobTick);
    }

    public void PasteColorToSelected()
    {
        if (CopiedColorVelocity is not { } vel)
        {
            ShowToast("NO COLOR COPIED", "exclamationmark.triangle.fill");
            return;
        }
        var targets = SelectionTargets().Where(i => i < Controls.Count && Controls[i].HasLED).ToList();
        if (targets.Count == 0) return;
        RecordUndoSnapshot(targets.Count > 1 ? $"Paste Color to {targets.Count} Keys" : "Paste Color");
        var notes = new List<(byte, byte)>();
        foreach (var i in targets)
        {
            Controls[i].ActiveVelocity = vel;
            Controls[i].IdleVelocity = vel;
            Controls[i].CurrentLED = vel;
            notes.Add((Controls[i].Number, vel));
        }
        NotifyControls();
        if (HardwareReady) SendBatchNoteOn(notes);
        SaveCurrentSlot();
        ShowToast(targets.Count > 1 ? $"PASTED COLOR TO {targets.Count} KEYS" : "PASTED COLOR", "paintbrush.fill");
        Play(SoundEffect.KnobTick);
    }

    public void ResetControl(int? index = null)
    {
        var idx = index ?? SelectedIndex;
        var defaults = BuildDefault69Map();
        if (idx < 0 || idx >= Controls.Count || idx >= defaults.Count) return;
        RecordUndoSnapshot($"Reset {Controls[idx].Label}");
        Controls[idx] = defaults[idx];
        NotifyControl(idx);
        if (Controls[idx].HasLED) SendNoteOn(Controls[idx].Number, Controls[idx].CurrentLED);
        SaveCurrentSlot();
        ShowToast($"RESET {Controls[idx].Label} TO DEFAULT", "arrow.counterclockwise.circle.fill");
        Log($"Reset {Controls[idx].Label} to default factory mapping");
        Play(SoundEffect.KeyTap);
    }

    public void ResetSelectedControls()
    {
        var targets = SelectionTargets();
        var defaults = BuildDefault69Map();
        RecordUndoSnapshot(targets.Count > 1 ? $"Reset {targets.Count} Controls" : "Reset Control");
        var notes = new List<(byte, byte)>();
        foreach (var i in targets.Where(i => i < Controls.Count && i < defaults.Count))
        {
            Controls[i] = defaults[i];
            if (Controls[i].HasLED) notes.Add((Controls[i].Number, Controls[i].CurrentLED));
        }
        NotifyControls();
        if (notes.Count > 0 && HardwareReady) SendBatchNoteOn(notes);
        SaveCurrentSlot();
        ShowToast(targets.Count > 1 ? $"RESET {targets.Count} CONTROLS" : "RESET CONTROL", "arrow.counterclockwise.circle.fill");
        Log($"Reset {targets.Count} control(s) to factory defaults");
        Play(SoundEffect.KeyTap);
    }

    public void SelectAllOfKind(ControlKind kind)
    {
        var matches = Enumerable.Range(0, Controls.Count).Where(i => Controls[i].Kind == kind).ToHashSet();
        SelectedIndices = matches;
        ShowToast($"SELECTED ALL {matches.Count} {kind.RawValue()}s", "square.grid.2x2.fill");
        Play(SoundEffect.KnobTick);
    }

    public void CopyCurrentFXFrame()
    {
        if (EditingFrameIndex < 0 || EditingFrameIndex >= EditingCustomFX.Frames.Count) return;
        CopiedFXFrame = (byte[])EditingCustomFX.Frames[EditingFrameIndex].Clone();
        ShowToast($"COPIED FX FRAME #{EditingFrameIndex + 1}", "doc.on.doc.fill");
        Log($"Copied Custom FX Frame #{EditingFrameIndex + 1}");
        Play(SoundEffect.KnobTick);
    }

    public void PasteFXFrame()
    {
        if (CopiedFXFrame is not { } frame)
        {
            ShowToast("NO FRAME COPIED", "exclamationmark.triangle.fill");
            return;
        }
        RecordUndoSnapshot("Paste FX Frame");
        if (EditingFrameIndex >= 0 && EditingFrameIndex < EditingCustomFX.Frames.Count)
            EditingCustomFX.Frames[EditingFrameIndex] = (byte[])frame.Clone();
        else
        {
            EditingCustomFX.Frames.Add((byte[])frame.Clone());
            EditingFrameIndex = EditingCustomFX.Frames.Count - 1;
        }
        TouchEditingFX();
        SaveCustomEffectsToDisk();
        PreviewCurrentCustomFrameOnHardware();
        ShowToast($"PASTED FX FRAME #{EditingFrameIndex + 1}", "doc.badge.arrow.up.fill");
        Log($"Pasted Custom FX Frame onto #{EditingFrameIndex + 1}");
        Play(SoundEffect.KeyTap);
    }

    public void SetTargetFPS(int fps)
    {
        TargetFPS = fps == 60 ? 60 : 120;
        Prefs.Set("BitchBoy_TargetFPS_v1", TargetFPS);
        if (_reactiveFXTimerRunning)
        {
            StopReactiveTimer();
            StartReactiveTimerIfNeeded();
        }
        if (IsPlayingCustomFX) PlayCustomEffect(EditingCustomFX);
        ShowToast($"ENGINE SET TO {TargetFPS} FPS PROMOTION", "bolt.fill");
        Log($"Graphics & Lighting Engine Frame Rate set to {TargetFPS} FPS");
        Play(SoundEffect.KnobTick);
    }
}
