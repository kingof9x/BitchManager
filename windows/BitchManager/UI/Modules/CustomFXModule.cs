using System.Windows;

namespace BitchManager.UI;

public static class CustomFXModule
{
    public static FrameworkElement Build(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "CustomFXModule");
}
