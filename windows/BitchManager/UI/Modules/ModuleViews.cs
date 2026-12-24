using System.Windows;
using BitchManager.Models;

namespace BitchManager.UI;

/// <summary>Swift moduleContentView(for:isSpotlight:) — builds the view for any studio module.</summary>
public static class ModuleViews
{
    public static FrameworkElement Build(ModuleContext ctx) => ctx.Module switch
    {
        StudioModuleID.MidiRouter => MidiRouterModule.Build(ctx),
        StudioModuleID.MemorySlots => MemorySlotsModule.Build(ctx),
        StudioModuleID.CustomFXStudio => CustomFXModule.Build(ctx),
        StudioModuleID.ReactiveKeyFX => ReactiveKeyFXModule.Build(ctx),
        StudioModuleID.ShowControl => ShowControlModule.Build(ctx),
        StudioModuleID.Terminal => TerminalModule.Build(ctx),
        StudioModuleID.KeyGrid8x4 => HardwareModules.KeyGrid(ctx),
        StudioModuleID.KeyStrip1x8 => HardwareModules.KeyStrip(ctx),
        StudioModuleID.VerticalFaders => HardwareModules.VerticalFaders(ctx),
        StudioModuleID.HorizontalFaders => HardwareModules.HorizontalFaders(ctx),
        StudioModuleID.RotaryKnobs => HardwareModules.RotaryKnobs(ctx),
        StudioModuleID.Keypad3x3 => HardwareModules.Keypad(ctx),
        StudioModuleID.ColorPickerHUD => HardwareModules.ColorPicker(ctx),
        StudioModuleID.HardwareMIDIFilter => MidiFilterModule.Build(ctx),
        _ => Ui.T(ctx.Module.ToString()),
    };

    /// <summary>Placeholder used until a module is ported.</summary>
    public static FrameworkElement Placeholder(ModuleContext ctx, string title) =>
        ctx.Card(Ui.VFill(8, ctx.StandardHeader(ctx.Module.Icon(), title), Ui.T("Not ported yet", 12, null, Pal.White(0.6))));
}
