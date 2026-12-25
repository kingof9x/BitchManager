using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using BitchManager.Models;

namespace BitchManager.Platform;

/// <summary>
/// Key/value settings store that stands in for macOS UserDefaults. The keys are the Mac app's own keys,
/// saved as JSON in %APPDATA%\BitchManager\settings.json. Writes are debounced and flushed on exit.
/// </summary>
public static class Prefs
{
    public static readonly string AppDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BitchManager");
    private static readonly string FilePath = Path.Combine(AppDir, "settings.json");
    private static JsonObject _store = new();
    private static readonly object Lock = new();
    private static System.Threading.Timer? _flushTimer;

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new RawEnumConverterFactory() },
    };

    static Prefs()
    {
        try
        {
            Directory.CreateDirectory(AppDir);
            if (File.Exists(FilePath))
                _store = JsonNode.Parse(File.ReadAllText(FilePath)) as JsonObject ?? new JsonObject();
        }
        catch
        {
            _store = new JsonObject();
        }
    }

    public static bool Has(string key)
    {
        lock (Lock) return _store.ContainsKey(key);
    }

    public static T? Get<T>(string key)
    {
        lock (Lock)
        {
            if (!_store.TryGetPropertyValue(key, out var node) || node == null) return default;
            try { return node.Deserialize<T>(Json); }
            catch { return default; }
        }
    }

    public static T Get<T>(string key, T fallback)
    {
        lock (Lock)
        {
            if (!_store.TryGetPropertyValue(key, out var node) || node == null) return fallback;
            try { return node.Deserialize<T>(Json) ?? fallback; }
            catch { return fallback; }
        }
    }

    public static bool Bool(string key, bool fallback = false) => Get(key, fallback);
    public static int Int(string key, int fallback = 0) => Get(key, fallback);
    public static double Double(string key, double fallback = 0) => Get(key, fallback);
    public static string? String(string key) => Get<string>(key);

    public static void Set<T>(string key, T value)
    {
        lock (Lock)
        {
            _store[key] = JsonSerializer.SerializeToNode(value, Json);
        }
        ScheduleFlush();
    }

    public static void Remove(string key)
    {
        lock (Lock) _store.Remove(key);
        ScheduleFlush();
    }

    private static void ScheduleFlush()
    {
        lock (Lock)
        {
            _flushTimer ??= new System.Threading.Timer(_ => Flush(), null, Timeout.Infinite, Timeout.Infinite);
            _flushTimer.Change(400, Timeout.Infinite);
        }
    }

    public static void Flush()
    {
        // The debounce timer (thread pool) and Shutdown can flush at the same moment; serialise the writes so the
        // shared .tmp file isn't clobbered and an older snapshot can't land after a newer one.
        lock (FileLock)
        {
            string text;
            lock (Lock) text = _store.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            try
            {
                Directory.CreateDirectory(AppDir);
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, text);
                File.Move(tmp, FilePath, true);
            }
            catch { }
        }
    }

    private static readonly object FileLock = new();

    /// <summary>Removes every saved setting (used by "Reset all settings").</summary>
    public static void Clear()
    {
        lock (Lock) _store = new JsonObject();
        Flush();
    }
}
