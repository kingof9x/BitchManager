using System.Windows;

namespace BitchManager.UI;

public static class MemorySlotsModule
{
    public static FrameworkElement Build(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "MemorySlotsModule");
}
