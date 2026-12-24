using System.Windows;

namespace BitchManager.UI;

public static class HardwareModules
{
    public static FrameworkElement KeyGrid(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "Key Grid");
    public static FrameworkElement KeyStrip(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "Key Strip");
    public static FrameworkElement VerticalFaders(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "Vertical Faders");
    public static FrameworkElement HorizontalFaders(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "Horizontal Faders");
    public static FrameworkElement RotaryKnobs(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "Rotary Knobs");
    public static FrameworkElement Keypad(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "Keypad");
    public static FrameworkElement ColorPicker(ModuleContext ctx) => ModuleViews.Placeholder(ctx, "Color Picker");
}
