using System.Text.Json.Serialization;

namespace BitchManager.Models;

public sealed class QwertyStep : IEquatable<QwertyStep>
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Key { get; set; } = "";
    public bool Cmd { get; set; }
    public bool Shift { get; set; }
    public bool Alt { get; set; }
    public bool Ctrl { get; set; }
    public int DelayMs { get; set; } = 10;

    public QwertyStep Clone() => (QwertyStep)MemberwiseClone();

    public bool Equals(QwertyStep? o) => o != null && Id == o.Id && Key == o.Key && Cmd == o.Cmd && Shift == o.Shift &&
                                         Alt == o.Alt && Ctrl == o.Ctrl && DelayMs == o.DelayMs;
    public override bool Equals(object? obj) => Equals(obj as QwertyStep);
    public override int GetHashCode() => Id.GetHashCode();
}

/// <summary>One of the 69 physical controls. Mirrors the Swift ControlItem struct (value semantics via Clone()).</summary>
public sealed class ControlItem
{
    [JsonIgnore] public string Id => $"{Kind.RawValue()}_{Number}";

    public string Label { get; set; } = "";
    public string CustomName { get; set; } = "";
    public ControlKind Kind { get; set; } = ControlKind.Key;
    public byte Number { get; set; }
    public string Zone { get; set; } = "";
    public byte IdleVelocity { get; set; }
    public byte ActiveVelocity { get; set; } = 3;
    public byte CurrentLED { get; set; }
    public byte LiveValue { get; set; }
    public bool IsPressed { get; set; }
    public bool ToggleLatched { get; set; }
    public FeedbackMode FeedbackMode { get; set; } = FeedbackMode.Momentary;
    public byte FeedbackCustomVelocity { get; set; } = 78;
    public bool FeedbackInvert { get; set; }
    public ActionType ActionType { get; set; } = ActionType.Passthrough;
    public List<QwertyStep> QwertySteps { get; set; } = new();
    public string OscHost { get; set; } = "127.0.0.1";
    public ushort OscPort { get; set; } = 8000;
    public string OscAddress { get; set; } = "/bitchboy/trigger";
    public string OscArgType { get; set; } = "NONE";
    public string OscArgValue { get; set; } = "1.0";
    public byte MscCommand { get; set; } = 1;
    public string MscCueNumber { get; set; } = "";
    public string AppleScript { get; set; } = "";
    public bool OscEnabled { get; set; }
    public double OscMinVal { get; set; }
    public double OscMaxVal { get; set; } = 1.0;
    public bool OscSendRelease { get; set; }
    public string OscReleaseVal { get; set; } = "0.0";

    [JsonIgnore]
    public MSCCommand TypedMSCCommand
    {
        get => MSCCommandExt.FromByte(MscCommand);
        set => MscCommand = (byte)value;
    }

    [JsonIgnore]
    public OSCArgumentType TypedOSCArgType
    {
        get => Raw.Parse(OscArgType, OSCArgumentType.None);
        set => OscArgType = value.RawValue();
    }

    [JsonIgnore] public bool HasLED => Kind == ControlKind.Key;

    /// <summary>The name shown on screen: the custom name if set, otherwise the factory label.</summary>
    [JsonIgnore] public string DisplayName => string.IsNullOrWhiteSpace(CustomName) ? Label : CustomName;

    public ControlItem Clone()
    {
        var c = (ControlItem)MemberwiseClone();
        c.QwertySteps = QwertySteps.Select(s => s.Clone()).ToList();
        return c;
    }
}

public sealed class ControlClipboardData
{
    public string CustomName { get; set; } = "";
    public byte IdleVelocity { get; set; }
    public byte ActiveVelocity { get; set; } = 3;
    public FeedbackMode FeedbackMode { get; set; } = FeedbackMode.Momentary;
    public byte FeedbackCustomVelocity { get; set; } = 78;
    public bool FeedbackInvert { get; set; }
    public ActionType ActionType { get; set; } = ActionType.Passthrough;
    public List<QwertyStep> QwertySteps { get; set; } = new();
    public string OscHost { get; set; } = "127.0.0.1";
    public ushort OscPort { get; set; } = 8000;
    public string OscAddress { get; set; } = "/bitchboy/trigger";
    public string OscArgType { get; set; } = "NONE";
    public string OscArgValue { get; set; } = "1.0";
    public byte MscCommand { get; set; } = 1;
    public string MscCueNumber { get; set; } = "";
    public string AppleScript { get; set; } = "";
    public bool OscEnabled { get; set; }
    public double OscMinVal { get; set; }
    public double OscMaxVal { get; set; } = 1.0;
    public bool OscSendRelease { get; set; }
    public string OscReleaseVal { get; set; } = "0.0";

    public ControlClipboardData() { }

    public ControlClipboardData(ControlItem item)
    {
        CustomName = item.CustomName;
        IdleVelocity = item.IdleVelocity;
        ActiveVelocity = item.ActiveVelocity;
        FeedbackMode = item.FeedbackMode;
        FeedbackCustomVelocity = item.FeedbackCustomVelocity;
        FeedbackInvert = item.FeedbackInvert;
        ActionType = item.ActionType;
        QwertySteps = item.QwertySteps.Select(s => s.Clone()).ToList();
        OscHost = item.OscHost;
        OscPort = item.OscPort;
        OscAddress = item.OscAddress;
        OscArgType = item.OscArgType;
        OscArgValue = item.OscArgValue;
        MscCommand = item.MscCommand;
        MscCueNumber = item.MscCueNumber;
        AppleScript = item.AppleScript;
        OscEnabled = item.OscEnabled;
        OscMinVal = item.OscMinVal;
        OscMaxVal = item.OscMaxVal;
        OscSendRelease = item.OscSendRelease;
        OscReleaseVal = item.OscReleaseVal;
    }

    public void Apply(ControlItem item, bool copyName = false)
    {
        if (copyName && CustomName.Length > 0) item.CustomName = CustomName;
        item.IdleVelocity = IdleVelocity;
        item.ActiveVelocity = ActiveVelocity;
        item.FeedbackMode = FeedbackMode;
        item.FeedbackCustomVelocity = FeedbackCustomVelocity;
        item.FeedbackInvert = FeedbackInvert;
        item.ActionType = ActionType;
        item.QwertySteps = QwertySteps.Select(s => s.Clone()).ToList();
        item.OscHost = OscHost;
        item.OscPort = OscPort;
        item.OscAddress = OscAddress;
        item.OscArgType = OscArgType;
        item.OscArgValue = OscArgValue;
        item.MscCommand = MscCommand;
        item.MscCueNumber = MscCueNumber;
        item.AppleScript = AppleScript;
        item.OscEnabled = OscEnabled;
        item.OscMinVal = OscMinVal;
        item.OscMaxVal = OscMaxVal;
        item.OscSendRelease = OscSendRelease;
        item.OscReleaseVal = OscReleaseVal;
        if (item.HasLED) item.CurrentLED = IdleVelocity;
    }
}

public sealed class PresetSlot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public List<ControlItem> Controls { get; set; } = new();
    public string GlobalRules { get; set; } = "";
    public string IconName { get; set; } = "dial.medium.fill";
    public byte AccentVelocity { get; set; } = 78;

    public PresetSlot Clone()
    {
        var p = (PresetSlot)MemberwiseClone();
        p.Controls = Controls.Select(c => c.Clone()).ToList();
        return p;
    }
}

public sealed record UndoSnapshot(
    string Description,
    List<ControlItem> Controls,
    int ActiveSlot,
    DateTime Timestamp,
    List<CustomLightEffect>? CustomEffects,
    CustomLightEffect? EditingCustomFX,
    int? EditingFrameIndex);

public sealed record ToastNotificationItem(string Message, string Icon)
{
    public Guid Id { get; } = Guid.NewGuid();
}

public sealed record NetworkInterfaceInfo(string Name, string Ip, bool IsLoopback);

public enum ProtocolEventType
{
    [Raw("ALL")] All,
    [Raw("MIDI IN")] MidiIn,
    [Raw("MIDI OUT")] MidiOut,
    [Raw("OSC IN")] OscIn,
    [Raw("OSC OUT")] OscOut,
    [Raw("DMX")] Dmx,
    [Raw("MSC")] Msc,
    [Raw("SYS")] Sys,
}

public static class ProtocolEventTypeExt
{
    public static System.Windows.Media.Color TagColor(this ProtocolEventType t) => t switch
    {
        ProtocolEventType.All => System.Windows.Media.Colors.White,
        ProtocolEventType.MidiIn => Pal.Rgb(0.2, 0.95, 0.5),
        ProtocolEventType.MidiOut => Pal.Rgb(0.25, 0.85, 0.95),
        ProtocolEventType.OscIn => Pal.Rgb(1.0, 0.65, 0.2),
        ProtocolEventType.OscOut => Pal.Rgb(0.85, 0.45, 1.0),
        ProtocolEventType.Dmx => Pal.Rgb(0.95, 0.85, 0.25),
        ProtocolEventType.Msc => Pal.Rgb(0.45, 0.75, 1.0),
        _ => Pal.White(0.7),
    };
}

public sealed record ProtocolEvent(DateTime Timestamp, ProtocolEventType Type, string ChannelOrTarget, string Command, string Details, string RawHex)
{
    public Guid Id { get; } = Guid.NewGuid();
}

public sealed record MSCMessage(bool IsOutbound, byte DeviceID, MSCCommandFormat CommandFormat, MSCCommand Command, string CueNumber, string CueList, byte[] RawBytes)
{
    public Guid Id { get; } = Guid.NewGuid();
    public DateTime Timestamp { get; } = DateTime.Now;

    public string Summary
    {
        get
        {
            var dir = IsOutbound ? "TX →" : "RX ←";
            var cue = CueNumber.Length == 0 ? "" : $" Cue: {CueNumber}";
            var list = CueList.Length == 0 ? "" : $" [List: {CueList}]";
            var dev = DeviceID == 127 ? "ALL" : DeviceID.ToString();
            return $"{dir} {Command.Title()}{cue}{list} (Dev: {dev}, {CommandFormat.Label()})";
        }
    }

    public string TimeString => Timestamp.ToString("HH:mm:ss.ff");
}

public sealed class GitHubReleaseAsset
{
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("browser_download_url")] public string BrowserDownloadURL { get; set; } = "";
    [JsonPropertyName("size")] public long Size { get; set; }
    [JsonPropertyName("content_type")] public string? ContentType { get; set; }

    [JsonIgnore]
    public string FormattedSize
    {
        get
        {
            var mb = Size / (1024.0 * 1024.0);
            return mb >= 1.0 ? $"{mb:0.0} MB" : $"{Size / 1024.0:0} KB";
        }
    }
}

public sealed class GitHubReleaseInfo
{
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("tag_name")] public string TagName { get; set; } = "";
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("body")] public string? Body { get; set; }
    [JsonPropertyName("html_url")] public string HtmlURL { get; set; } = "";
    [JsonPropertyName("published_at")] public string? PublishedAt { get; set; }
    [JsonPropertyName("prerelease")] public bool Prerelease { get; set; }
    [JsonPropertyName("draft")] public bool Draft { get; set; }
    [JsonPropertyName("assets")] public List<GitHubReleaseAsset> Assets { get; set; } = new();

    [JsonIgnore] public string CleanVersion => TagName.Trim('v', 'V', ' ', '\t', '\r', '\n');

    /// <summary>Windows build of a release: a portable exe first, then a Windows zip, then any zip.</summary>
    [JsonIgnore]
    public GitHubReleaseAsset? BestAsset =>
        Assets.FirstOrDefault(a => a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        ?? Assets.FirstOrDefault(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && a.Name.Contains("win", StringComparison.OrdinalIgnoreCase))
        ?? Assets.FirstOrDefault(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        ?? Assets.FirstOrDefault();

    [JsonIgnore]
    public string FormattedPublishDate
    {
        get
        {
            if (PublishedAt == null) return "Recent";
            return DateTime.TryParse(PublishedAt, out var d) ? d.ToString("d MMM yyyy") : PublishedAt[..Math.Min(10, PublishedAt.Length)];
        }
    }
}
