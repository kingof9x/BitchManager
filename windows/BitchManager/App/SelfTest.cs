using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using BitchManager.Engine;
using BitchManager.Models;
using BitchManager.UI;

namespace BitchManager.App;

/// <summary>
/// `BitchManager.exe --self-test report.txt` starts the real app with no MIDI devices, drives it
/// through a scripted run (every module spotlit and popped out, studios, tutorial, mapping editor,
/// simulated BitchBoy keys/faders), then exits 0 if nothing threw and 1 otherwise. CI runs this on
/// a Windows runner so a launch crash is caught before a build is handed over.
/// </summary>
public static class SelfTest
{
    private static readonly List<string> Failures = new();
    private static readonly List<string> Log = new();
    private static string _report = "selftest-report.txt";

    public static bool IsRequested(string[] args, out string reportPath)
    {
        reportPath = "selftest-report.txt";
        var i = Array.FindIndex(args, a => a.Equals("--self-test", StringComparison.OrdinalIgnoreCase));
        if (i < 0) return false;
        if (i + 1 < args.Length) reportPath = args[i + 1];
        return true;
    }

    public static void Fail(string where, Exception ex) => Failures.Add($"{where}: {ex}");

    private static void Note(string s) => Log.Add($"[{DateTime.Now:HH:mm:ss.fff}] {s}");

    private static void Step(string name, Action act)
    {
        try { act(); Note("ok   " + name); }
        catch (Exception ex) { Fail(name, ex); Note("FAIL " + name); }
    }

    /// <summary>Runs every static constructor in the app, so field-order bugs show up here and not on a user's PC.</summary>
    public static void RunAllTypeInitializers()
    {
        foreach (var t in typeof(SelfTest).Assembly.GetTypes())
        {
            if (t.ContainsGenericParameters || t == typeof(SelfTest)) continue;
            if (t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Length == 0
                && t.TypeInitializer == null) continue;
            Step($"static init {t.FullName}", () => RuntimeHelpers.RunClassConstructor(t.TypeHandle));
        }
    }

    /// <summary>True while a self-test run is in progress.</summary>
    public static bool Active { get; private set; }

    public static int Run(Application app, string reportPath)
    {
        Active = true;
        _report = reportPath;
        Note("self-test start");
        RunAllTypeInitializers();
        Step("load embedded images", () =>
        {
            foreach (var name in new[] { "appicon.png", "squirrel.png", "app.ico" })
                if (AppImages.Load(name) == null) throw new InvalidOperationException($"could not load {name}");
        });

        BitchBoyEngine? engine = null;
        MainWindow? window = null;
        Step("create engine", () => engine = new BitchBoyEngine(app.Dispatcher));
        if (engine != null) Step("create main window", () => window = new MainWindow(engine));
        if (engine == null || window == null) return Finish(app, engine);

        var steps = new Queue<(string Name, Action Act)>();
        var e = engine;
        var w = window;

        foreach (var m in Enum.GetValues<StudioModuleID>())
        {
            steps.Enqueue(($"spotlight {m}", () => e.ToggleSpotlightModule(m)));
            steps.Enqueue(($"un-spotlight {m}", () => e.ToggleSpotlightModule(m)));
            steps.Enqueue(($"pop out {m}", () => e.PopOutModuleToWindow(m)));
            steps.Enqueue(($"dock {m}", () => e.DockModuleBackFromWindow(m)));
        }
        steps.Enqueue(("theme studio open", () => e.ShowCustomThemeStudio = true));
        steps.Enqueue(("theme studio close", () => e.ShowCustomThemeStudio = false));
        steps.Enqueue(("sound studio open", () => e.ShowCustomSoundStudio = true));
        steps.Enqueue(("sound studio close", () => e.ShowCustomSoundStudio = false));
        steps.Enqueue(("tutorial open", () => w.ToggleTutorial()));
        steps.Enqueue(("tutorial close", () => w.ToggleTutorial()));
        steps.Enqueue(("rearrange mode on", () => e.ToggleRearrangeModulesMode()));
        steps.Enqueue(("rearrange mode off", () => e.ToggleRearrangeModulesMode()));

        // Simulated BitchBoy input: every key down/up, every fader and knob.
        foreach (var row in BitchBoyKeyMap.GridNotes)
            foreach (var n in row) AddKey(steps, e, n);
        foreach (var n in BitchBoyKeyMap.StripNotes) AddKey(steps, e, n);
        foreach (var n in BitchBoyKeyMap.PadNotes) AddKey(steps, e, n);
        foreach (var cc in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 20, 21, 22, 23, 24, 25, 26, 27 })
        {
            var c = (byte)cc;
            steps.Enqueue(($"cc {c} = 127", () => e.HandleMIDIMessage(0xB0, c, 127)));
            steps.Enqueue(($"cc {c} = 0", () => e.HandleMIDIMessage(0xB0, c, 0)));
        }
        steps.Enqueue(("mapping editor (modal, auto-closed)", () =>
        {
            CloseExtraWindowsSoon(w, TimeSpan.FromSeconds(1.5));
            w.OpenMappingEditor(0);
        }));
        steps.Enqueue(("creator card (modal, auto-closed)", () =>
        {
            CloseExtraWindowsSoon(w, TimeSpan.FromSeconds(1.5));
            w.ShowCreatorCard();
        }));

        // Let the engine idle for a few seconds (MIDI scans, FX timers) before and after the script.
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(60) };
        var started = DateTime.Now;
        var finishedAt = (DateTime?)null;
        timer.Tick += (_, _) =>
        {
            if ((DateTime.Now - started).TotalSeconds < 4) return;
            if (steps.Count > 0)
            {
                var (name, act) = steps.Dequeue();
                Step(name, act);
                return;
            }
            finishedAt ??= DateTime.Now;
            if ((DateTime.Now - finishedAt.Value).TotalSeconds < 4) return;
            timer.Stop();
            Finish(app, e);
        };
        w.Loaded += (_, _) => { Note("main window loaded"); timer.Start(); };
        // Hard stop so a hang fails CI instead of running forever.
        var watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(180) };
        watchdog.Tick += (_, _) => { Failures.Add("watchdog: self-test did not finish within 180 s"); Finish(app, e); };
        watchdog.Start();

        app.Exit += (_, _) => e.Shutdown();
        app.Run(w);
        return Failures.Count == 0 ? 0 : 1;
    }

    private static void AddKey(Queue<(string, Action)> steps, BitchBoyEngine e, byte note)
    {
        steps.Enqueue(($"note on {note}", () => e.HandleMIDIMessage(0x90, note, 100)));
        steps.Enqueue(($"note off {note}", () => e.HandleMIDIMessage(0x80, note, 0)));
    }

    private static void CloseExtraWindowsSoon(Window main, TimeSpan after)
    {
        var t = new DispatcherTimer { Interval = after };
        t.Tick += (_, _) =>
        {
            t.Stop();
            foreach (Window x in Application.Current.Windows)
                if (x != main) { try { x.Close(); } catch (Exception ex) { Fail("closing " + x.GetType().Name, ex); } }
        };
        t.Start();
    }

    private static bool _finished;

    private static int Finish(Application app, BitchBoyEngine? engine)
    {
        if (_finished) return Failures.Count == 0 ? 0 : 1;
        _finished = true;
        Note($"self-test end: {Failures.Count} failure(s)");
        try
        {
            var text = string.Join("\n", Log) + "\n\n" +
                       (Failures.Count == 0 ? "PASS\n" : "FAILURES\n" + string.Join("\n\n", Failures) + "\n");
            File.WriteAllText(_report, text);
        }
        catch { }
        var code = Failures.Count == 0 ? 0 : 1;
        try { app.Shutdown(code); } catch { }
        return code;
    }
}
