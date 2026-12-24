using System.Windows;

namespace BitchManager.UI;

public static class MidiRouterModule
{
    public static FrameworkElement Build(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "MidiRouterModule");
}
