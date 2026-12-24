using System.Windows;
using BitchManager.Engine;

namespace BitchManager.App;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var engine = new BitchBoyEngine(app.Dispatcher);
        var window = new Window { Title = "BitchManager", Width = 1400, Height = 900 };
        app.Exit += (_, _) => engine.Shutdown();
        app.Run(window);
    }
}
