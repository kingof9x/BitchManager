using System.Windows;

namespace BitchManager.UI;

public static class ShowControlModule
{
    public static FrameworkElement Build(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "ShowControlModule");
}
