using System.Windows;
using System.Windows.Threading;
using BitchManager.Engine;
using BitchManager.UI;

namespace BitchManager.App;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        AppTheme.Apply(app);
        app.DispatcherUnhandledException += (_, e) =>
        {
            try
            {
                var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BitchManager");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "crash.log"), $"[{DateTime.Now:O}] {e.Exception}\n\n");
            }
            catch { }
            e.Handled = true;
        };
        var engine = new BitchBoyEngine(app.Dispatcher);
        var window = new MainWindow(engine);
        app.Exit += (_, _) => engine.Shutdown();
        app.Run(window);
    }
}
