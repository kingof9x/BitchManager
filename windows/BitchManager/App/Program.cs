using System.Windows;
using System.Windows.Threading;
using BitchManager.Engine;
using BitchManager.UI;

namespace BitchManager.App;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        AppTheme.Apply(app);
        var selfTest = SelfTest.IsRequested(args, out var reportPath);
        app.DispatcherUnhandledException += (_, e) =>
        {
            if (selfTest) SelfTest.Fail("unhandled UI exception", e.Exception);
            try
            {
                var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BitchManager");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "crash.log"), $"[{DateTime.Now:O}] {e.Exception}\n\n");
            }
            catch { }
            e.Handled = true;
        };
        if (selfTest) return SelfTest.Run(app, reportPath);

        BitchBoyEngine engine;
        MainWindow window;
        try
        {
            engine = new BitchBoyEngine(app.Dispatcher);
            window = new MainWindow(engine);
        }
        catch (Exception ex)
        {
            try
            {
                var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BitchManager");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "crash.log"), $"[{DateTime.Now:O}] STARTUP {ex}\n\n");
            }
            catch { }
            MessageBox.Show($"BitchManager could not start:\n\n{ex.Message}\n\nDetails were saved to %APPDATA%\\BitchManager\\crash.log", "BitchManager");
            return 1;
        }
        app.Exit += (_, _) => engine.Shutdown();
        app.Run(window);
        return 0;
    }
}
