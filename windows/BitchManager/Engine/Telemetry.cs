using System.Windows.Threading;
using BitchManager.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>Protocol terminal event log and coalesced (20 Hz) telemetry publishing.</summary>
public sealed partial class BitchBoyEngine
{
    private const int MaxProtocolEvents = 300;
    private const int MaxLogLines = 40;

    [ObservableProperty] private List<ProtocolEvent> _protocolEvents = new();
    [ObservableProperty] private bool _isProtocolPaused;
    [ObservableProperty] private ProtocolEventType _protocolFilter = ProtocolEventType.All;
    [ObservableProperty] private TerminalTab _terminalTab = TerminalTab.Console;
    [ObservableProperty] private double _terminalFontSize = 11.5;

    [ObservableProperty] private int _totalPacketsReceived;
    [ObservableProperty] private int _midiPacketsCount;
    [ObservableProperty] private int _oscPacketsCount;
    [ObservableProperty] private int _dmxPacketsCount;
    [ObservableProperty] private int _mscPacketsCount;
    [ObservableProperty] private DateTime? _lastPacketTime;

    private readonly List<ProtocolEvent> _pendingProtocolEvents = new();
    private readonly List<string> _pendingLogLines = new();
    private (int Total, int Midi, int Osc, int Dmx, int Msc) _pendingTelemetry;
    private DispatcherTimer? _telemetryFlushTimer;

    public void RecordProtocolEvent(ProtocolEventType type, string command, string details, string rawHex = "", string channel = "")
    {
        if (IsProtocolPaused) return;
        _pendingTelemetry.Total++;
        switch (type)
        {
            case ProtocolEventType.MidiIn:
            case ProtocolEventType.MidiOut: _pendingTelemetry.Midi++; break;
            case ProtocolEventType.OscIn:
            case ProtocolEventType.OscOut: _pendingTelemetry.Osc++; break;
            case ProtocolEventType.Dmx: _pendingTelemetry.Dmx++; break;
            case ProtocolEventType.Msc: _pendingTelemetry.Msc++; break;
        }
        _pendingProtocolEvents.Add(new ProtocolEvent(DateTime.Now, type, channel, command, details, rawHex));
        if (_pendingProtocolEvents.Count > MaxProtocolEvents)
            _pendingProtocolEvents.RemoveRange(0, _pendingProtocolEvents.Count - MaxProtocolEvents);
        ScheduleTelemetryFlush();
    }

    private void ScheduleTelemetryFlush()
    {
        if (_telemetryFlushTimer != null) return;
        _telemetryFlushTimer = new DispatcherTimer(DispatcherPriority.Background, UI) { Interval = TimeSpan.FromMilliseconds(50) };
        _telemetryFlushTimer.Tick += (_, _) => FlushTelemetry();
        _telemetryFlushTimer.Start();
    }

    public void FlushTelemetry()
    {
        _telemetryFlushTimer?.Stop();
        _telemetryFlushTimer = null;

        if (_pendingTelemetry.Total > 0)
        {
            TotalPacketsReceived += _pendingTelemetry.Total;
            if (_pendingTelemetry.Midi > 0) MidiPacketsCount += _pendingTelemetry.Midi;
            if (_pendingTelemetry.Osc > 0) OscPacketsCount += _pendingTelemetry.Osc;
            if (_pendingTelemetry.Dmx > 0) DmxPacketsCount += _pendingTelemetry.Dmx;
            if (_pendingTelemetry.Msc > 0) MscPacketsCount += _pendingTelemetry.Msc;
            LastPacketTime = _pendingProtocolEvents.Count > 0 ? _pendingProtocolEvents[^1].Timestamp : DateTime.Now;
            _pendingTelemetry = default;
        }

        if (_pendingProtocolEvents.Count > 0)
        {
            var merged = Enumerable.Reverse(_pendingProtocolEvents).ToList();
            merged.AddRange(ProtocolEvents.Take(Math.Max(0, MaxProtocolEvents - merged.Count)));
            _pendingProtocolEvents.Clear();
            ProtocolEvents = merged;
        }

        if (_pendingLogLines.Count > 0)
        {
            var merged = Enumerable.Reverse(_pendingLogLines).ToList();
            merged.AddRange(MidiLogs.Take(Math.Max(0, MaxLogLines - merged.Count)));
            _pendingLogLines.Clear();
            MidiLogs = merged.Take(MaxLogLines).ToList();
        }
    }

    public void ClearProtocolLogs()
    {
        _pendingProtocolEvents.Clear();
        ProtocolEvents = new();
        Play(SoundEffect.KeyTap);
        Log("Protocol logs cleared");
    }

    public void ToggleProtocolLoggingPaused()
    {
        IsProtocolPaused = !IsProtocolPaused;
        Play(SoundEffect.KnobTick);
    }
}
