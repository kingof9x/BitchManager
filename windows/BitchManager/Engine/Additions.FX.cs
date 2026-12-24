namespace BitchManager.Engine;

/// <summary>Engine helpers used by the Custom FX Studio, Reactive Key FX and Memory Slots module views.</summary>
public sealed partial class BitchBoyEngine
{
    /// <summary>
    /// Call after the UI edits a field of <see cref="EditingCustomFX"/> in place (name, FPS, loop mode, wave settings):
    /// SwiftUI re-renders on any struct change, WPF views need this notification.
    /// </summary>
    public void NotifyEditingCustomFX() => TouchEditingFX();
}
