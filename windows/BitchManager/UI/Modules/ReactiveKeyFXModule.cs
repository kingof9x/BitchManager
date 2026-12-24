using System.Windows;

namespace BitchManager.UI;

public static class ReactiveKeyFXModule
{
    public static FrameworkElement Build(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "ReactiveKeyFXModule");
}
