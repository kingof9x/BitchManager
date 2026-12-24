using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using BitchManager.Models;
using BitchManager.Platform;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>One key's currently displayed LED velocity (Swift LEDCell). Keys observe only their own cell.</summary>
public sealed class LEDCell : ObservableObject
{
    private byte _velocity;
    public byte Velocity { get => _velocity; set => SetProperty(ref _velocity, value); }
}

/// <summary>What the 49 LEDs show right now, including animation frames (Swift LEDDisplayStore).</summary>
public sealed class LEDDisplayStore
{
    public const int KeyCount = 49;
    public readonly LEDCell[] Cells = Enumerable.Range(0, KeyCount).Select(_ => new LEDCell()).ToArray();
    public LEDCell Cell(int i) => Cells[Math.Clamp(i, 0, KeyCount - 1)];
    public byte this[int i] => Cells[i].Velocity;

    public bool Set(int i, byte v)
    {
        if (i < 0 || i >= KeyCount || Cells[i].Velocity == v) return false;
        Cells[i].Velocity = v;
        return true;
    }
}

/// <summary>
/// The BitchManager engine: hardware MIDI, LED engine, show control, routing, presets and all app state.
/// A straight port of the Swift BitchBoyEngine, split into partial files by area. Everything runs on the UI thread.
/// </summary>
public sealed partial class BitchBoyEngine : ObservableObject
{
    public static BitchBoyEngine Shared { get; private set; } = null!;

    public readonly Dispatcher UI;
    public readonly LEDDisplayStore LedDisplay = new();
    private readonly MidiService _midi = new();

    // --- Controls -----------------------------------------------------------------------------
    private List<ControlItem> _controls = new();

    /// <summary>The 69 controls. Mutate items in place and then call NotifyControl / NotifyControls.</summary>
    public List<ControlItem> Controls
    {
        get => _controls;
        set
        {
            _controls = value;
            NotifyControls();
        }
    }

    /// <summary>Raised when one control changed (index) or all of them (-1).</summary>
    public event Action<int>? ControlChanged;

    public void NotifyControl(int index)
    {
        if (index >= 0 && index < 49 && index < _controls.Count && !IsLEDAnimationActive)
            LedDisplay.Set(index, _controls[index].CurrentLED);
        ControlsVersion++;
        ControlChanged?.Invoke(index);
        OnPropertyChanged(nameof(ControlsVersion));
    }

    public void NotifyControls()
    {
        SyncLEDDisplayFromControls();
        ControlsVersion++;
        ControlChanged?.Invoke(-1);
        OnPropertyChanged(nameof(Controls));
        OnPropertyChanged(nameof(ControlsVersion));
    }

    /// <summary>Changes whenever any control changes, for views that rebuild on control edits.</summary>
    public int ControlsVersion { get; private set; }

    private bool IsLEDAnimationActive => _fxTimer != null || _reactiveFXTimerRunning;

    public void SyncLEDDisplayFromControls(bool force = false)
    {
        if (!force && IsLEDAnimationActive) return;
        for (var k = 0; k < Math.Min(LEDDisplayStore.KeyCount, _controls.Count); k++)
            LedDisplay.Set(k, _controls[k].CurrentLED);
    }

    // --- Selection & presets ------------------------------------------------------------------
    [ObservableProperty] private int _selectedIndex;
    [ObservableProperty] private HashSet<int> _selectedIndices = new();
    [ObservableProperty] private List<PresetSlot> _slots = new();
    [ObservableProperty] private int _activeSlot;

    // --- Hardware status ----------------------------------------------------------------------
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private string _deviceName = "BitchBoy V1 (Hardware)";
    [ObservableProperty] private string _lastStreamMessage = "IDLE // READY";
    [ObservableProperty] private List<string> _midiLogs = new();

    // --- Customisation ------------------------------------------------------------------------
    [ObservableProperty] private ChassisTheme _currentTheme = ChassisTheme.PetrolTeal;
    [ObservableProperty] private LEDPaletteMode _ledPalette = LEDPaletteMode.MultiVelocity;
    [ObservableProperty] private SoundPack _soundPack = SoundPack.Arcade8Bit;
    [ObservableProperty] private LEDFXMode _currentFXMode = LEDFXMode.StaticFX;
    [ObservableProperty] private double _fxSpeed = 1.0;
    [ObservableProperty] private bool _vuMeterLEDsEnabled;
    [ObservableProperty] private bool _isRainbowRunning;

    // --- Mascot -------------------------------------------------------------------------------
    [ObservableProperty] private double _mascotScale = 1.0;
    [ObservableProperty] private string _mascotSpeech = "ALL 69 HARDWARE CONTROLS LIVE!";
    [ObservableProperty] private bool _mascotSpeechVisible;

    // --- In-chassis drawer --------------------------------------------------------------------
    [ObservableProperty] private string _inChassisTab = "NOTES";
    [ObservableProperty] private string _userNotesText = "Show notes: Slot A configured for live Ableton clip triggers.";

    // --- Toasts -------------------------------------------------------------------------------
    [ObservableProperty] private ToastNotificationItem? _toastNotification;
    private DispatcherTimer? _toastTimer;

    // --- Frame-rate telemetry -----------------------------------------------------------------
    [ObservableProperty] private int _targetFPS = 120;
    [ObservableProperty] private double _measuredFPS = 120.0;
    [ObservableProperty] private double _frameLatencyMs = 8.3;

    // --- Window -------------------------------------------------------------------------------
    [ObservableProperty] private bool _isWindowAlwaysOnTop;
    [ObservableProperty] private double _uiScale = 1.15;
    [ObservableProperty] private bool _autoFitWindow = true;
    [ObservableProperty] private double _lastComputedFitScale = 1.0;

    private const string AlwaysOnTopStorageKey = "BitchBoy_AlwaysOnTop_v1";
    private const string UiScaleStorageKey = "BitchBoy_UIScale_v1";
    private const string UiAutoFitStorageKey = "BitchBoy_UIAutoFit_v1";
    private const string StorageKey = "BitchBoy_SavedSlots_v5";

    public string CurrentAppVersion => "3.0.0";

    public BitchBoyEngine(Dispatcher dispatcher)
    {
        Shared = this;
        UI = dispatcher;
        _controls = BuildDefault69Map();
        Slots = BuildDefault8MemorySlots();
        var savedFPS = Prefs.Int("BitchBoy_TargetFPS_v1");
        TargetFPS = savedFPS == 60 ? 60 : 120;
        var savedMaxUndo = Prefs.Int("BitchBoy_MaxUndoSteps_v1");
        MaxUndoSteps = savedMaxUndo is >= 10 and <= 200 ? savedMaxUndo : 100;
        _suppressPersist = true;
        LoadHardwareMuteSettings();
        LoadFromDisk();
        LoadCustomEffectsFromDisk();
        LoadModuleOrderAndSoundSettings();
        LoadUISettings();
        LoadProtocolSettings();
        _suppressPersist = false;
        SetupMidi();
        StartHardwareWatchdog();
        StartOSCListener(OscIncomingPort, OscIncomingHost);
        StartArtNetListener(ArtNetIncomingPort);
        StartSACNListener(SacnIncomingPort);
        RecordProtocolEvent(ProtocolEventType.Sys, "PROTOCOL TERMINAL READY", $"WinMM MIDI + UDP :{OscIncomingPort} Active", "7F 00 00 01", "SYSTEM");

        After(3000, () => CheckForUpdates(silent: true));
        var periodic = new DispatcherTimer(DispatcherPriority.Background, UI) { Interval = TimeSpan.FromHours(4) };
        periodic.Tick += (_, _) => CheckForUpdates(silent: true);
        periodic.Start();
    }

    /// <summary>Called when the app exits: persist pending writes and close MIDI/UDP.</summary>
    public void Shutdown()
    {
        PersistSlotsNow();
        Prefs.Flush();
        StopAllListeners();
        try { _midi.Dispose(); } catch { }
    }

    private bool _suppressPersist;

    /// <summary>Runs an action on the UI thread after a delay (Swift DispatchQueue.main.asyncAfter).</summary>
    public void After(int ms, Action action)
    {
        var t = new DispatcherTimer(DispatcherPriority.Normal, UI) { Interval = TimeSpan.FromMilliseconds(Math.Max(1, ms)) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            action();
        };
        t.Start();
    }

    public void Play(SoundEffect e) => e.Play(SoundPack);

    public static List<PresetSlot> BuildDefault8MemorySlots() => new()
    {
        new() { Name = "SLOT A // PERFORMANCE", Controls = BuildDefault69Map(), IconName = "music.mic", AccentVelocity = 78 },
        new() { Name = "SLOT B // DAW PRODUCTION", Controls = BuildDefault69Map(), IconName = "slider.horizontal.3", AccentVelocity = 87 },
        new() { Name = "SLOT C // VISUALS & DMX", Controls = BuildDefault69Map(), IconName = "sparkles", AccentVelocity = 57 },
        new() { Name = "SLOT D // STREAM DECK", Controls = BuildDefault69Map(), IconName = "square.grid.3x3.fill", AccentVelocity = 74 },
        new() { Name = "SLOT E // SYNTH LEAD", Controls = BuildDefault69Map(), IconName = "pianokeys", AccentVelocity = 41 },
        new() { Name = "SLOT F // DRUM RACK", Controls = BuildDefault69Map(), IconName = "waveform.path.ecg", AccentVelocity = 72 },
        new() { Name = "SLOT G // VJ MATRIX", Controls = BuildDefault69Map(), IconName = "tv.fill", AccentVelocity = 67 },
        new() { Name = "SLOT H // MASTER CUSTOM", Controls = BuildDefault69Map(), IconName = "cpu.fill", AccentVelocity = 96 },
    };

    public static List<ControlItem> BuildDefault69Map()
    {
        var items = new List<ControlItem>();
        for (var r = 0; r < 4; r++)
        for (var c = 0; c < 8; c++)
        {
            var lbl = $"R{r + 1}C{c + 1}";
            items.Add(new ControlItem
            {
                Label = lbl, CustomName = lbl, Kind = ControlKind.Key, Number = BitchBoyKeyMap.GridNotes[r][c],
                Zone = $"8X4 GRID - ROW {r + 1}, COL {c + 1}", IdleVelocity = 0, ActiveVelocity = 3,
            });
        }
        for (var i = 0; i < 8; i++)
        {
            var lbl = $"S{i + 1}";
            items.Add(new ControlItem
            {
                Label = lbl, CustomName = lbl, Kind = ControlKind.Key, Number = BitchBoyKeyMap.StripNotes[i],
                Zone = $"1X8 KEY STRIP - KEY {i + 1}", ActiveVelocity = 3,
            });
        }
        for (var i = 0; i < 9; i++)
        {
            var lbl = $"P{i + 1}";
            items.Add(new ControlItem
            {
                Label = lbl, CustomName = lbl, Kind = ControlKind.Key, Number = BitchBoyKeyMap.PadNotes[i],
                Zone = $"3X3 KEYPAD - KEY {i + 1}", ActiveVelocity = 3,
            });
        }
        for (var i = 0; i < 8; i++)
        {
            var lbl = $"VF{i + 1}";
            items.Add(new ControlItem
            {
                Label = lbl, CustomName = lbl, Kind = ControlKind.VFader, Number = (byte)i,
                Zone = $"VERTICAL FADER {i + 1} (ANALOG CC)", ActiveVelocity = 0, LiveValue = (byte)(i * 16),
            });
        }
        for (var i = 0; i < 4; i++)
        {
            var lbl = $"HF{i + 1}";
            items.Add(new ControlItem
            {
                Label = lbl, CustomName = lbl, Kind = ControlKind.HFader, Number = (byte)(8 + i),
                Zone = $"HORIZONTAL FADER {i + 1} (ANALOG CC)", ActiveVelocity = 0, LiveValue = (byte)(32 + i * 24),
            });
        }
        for (var i = 0; i < 8; i++)
        {
            var lbl = $"K{i + 1}";
            items.Add(new ControlItem
            {
                Label = lbl, CustomName = lbl, Kind = ControlKind.Knob, Number = (byte)(20 + i),
                Zone = $"ROTARY KNOB {i + 1} (ANALOG CC)", ActiveVelocity = 0, LiveValue = (byte)(40 + i * 10),
            });
        }
        return items;
    }

    // --- Logging & toasts ---------------------------------------------------------------------

    public void Log(string message)
    {
        _pendingLogLines.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
        if (_pendingLogLines.Count > MaxLogLines) _pendingLogLines.RemoveRange(0, _pendingLogLines.Count - MaxLogLines);
        ScheduleTelemetryFlush();
    }

    public void ShowToast(string message, string icon = "checkmark.circle.fill", double seconds = 1.8)
    {
        ToastNotification = new ToastNotificationItem(message, icon);
        _toastTimer?.Stop();
        _toastTimer = new DispatcherTimer(DispatcherPriority.Normal, UI) { Interval = TimeSpan.FromSeconds(seconds) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer!.Stop();
            ToastNotification = null;
        };
        _toastTimer.Start();
    }

    public void DismissToast()
    {
        _toastTimer?.Stop();
        ToastNotification = null;
    }
}
