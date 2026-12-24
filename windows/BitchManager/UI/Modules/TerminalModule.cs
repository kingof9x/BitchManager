using System.Windows;

namespace BitchManager.UI;

public static class TerminalModule
{
    public static FrameworkElement Build(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "TerminalModule");
}
