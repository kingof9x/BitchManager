using System.Windows;
using System.Windows.Controls;

namespace BitchManager.UI;

/// <summary>
/// SwiftUI-style HStack / VStack: lays children out in a line with fixed spacing. Children marked with
/// <see cref="FlexProperty"/> (e.g. <see cref="Ui.Spacer"/>) share the leftover space, like Spacer() or maxWidth: .infinity.
/// Cross-axis alignment follows each child's Horizontal/VerticalAlignment (Stretch fills).
/// </summary>
public class FlexStack : Panel
{
    public static readonly DependencyProperty FlexProperty = DependencyProperty.RegisterAttached(
        "Flex", typeof(double), typeof(FlexStack), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static void SetFlex(UIElement e, double v) => e.SetValue(FlexProperty, v);
    public static double GetFlex(UIElement e) => (double)e.GetValue(FlexProperty);

    public Orientation Orientation { get; set; } = Orientation.Horizontal;
    public double Spacing { get; set; }

    private bool H => Orientation == Orientation.Horizontal;

    protected override Size MeasureOverride(Size available)
    {
        double main = 0, cross = 0;
        var visible = InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToList();
        var flexTotal = 0.0;
        var crossAvail = H ? available.Height : available.Width;
        foreach (var c in visible)
        {
            var f = GetFlex(c);
            if (f > 0)
            {
                flexTotal += f;
                continue;
            }
            c.Measure(H ? new Size(double.PositiveInfinity, crossAvail) : new Size(crossAvail, double.PositiveInfinity));
            main += H ? c.DesiredSize.Width : c.DesiredSize.Height;
            cross = Math.Max(cross, H ? c.DesiredSize.Height : c.DesiredSize.Width);
        }
        main += Spacing * Math.Max(0, visible.Count - 1);
        var mainAvail = H ? available.Width : available.Height;
        var leftover = double.IsInfinity(mainAvail) ? 0 : Math.Max(0, mainAvail - main);
        foreach (var c in visible.Where(c => GetFlex(c) > 0))
        {
            // Unconstrained (e.g. inside another stack's main axis or a Viewbox): flexible children take their natural
            // size like SwiftUI's ideal size, instead of being measured at 0 and collapsing.
            var share = double.IsInfinity(mainAvail) ? double.PositiveInfinity : flexTotal > 0 ? leftover * GetFlex(c) / flexTotal : 0;
            c.Measure(H ? new Size(share, crossAvail) : new Size(crossAvail, share));
            main += H ? c.DesiredSize.Width : c.DesiredSize.Height;
            cross = Math.Max(cross, H ? c.DesiredSize.Height : c.DesiredSize.Width);
        }
        return H ? new Size(main, cross) : new Size(cross, main);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var visible = InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToList();
        var mainFinal = H ? final.Width : final.Height;
        var crossFinal = H ? final.Height : final.Width;
        var fixedMain = visible.Where(c => GetFlex(c) <= 0).Sum(c => H ? c.DesiredSize.Width : c.DesiredSize.Height)
                        + Spacing * Math.Max(0, visible.Count - 1);
        var flexTotal = visible.Sum(GetFlex);
        var leftover = Math.Max(0, mainFinal - fixedMain);
        var flexMinSum = visible.Where(c => GetFlex(c) > 0).Sum(c => H ? c.DesiredSize.Width : c.DesiredSize.Height);
        var pos = 0.0;
        foreach (var c in visible)
        {
            var f = GetFlex(c);
            var size = f > 0 ? Math.Max(H ? c.DesiredSize.Width : c.DesiredSize.Height, flexTotal > 0 ? leftover * f / flexTotal : 0)
                             : (H ? c.DesiredSize.Width : c.DesiredSize.Height);
            if (f > 0 && flexMinSum > leftover) size = H ? c.DesiredSize.Width : c.DesiredSize.Height;
            var childCross = H ? c.DesiredSize.Height : c.DesiredSize.Width;
            double offset = 0;
            var fe = c as FrameworkElement;
            if (H)
            {
                var va = fe?.VerticalAlignment ?? VerticalAlignment.Center;
                if (va == VerticalAlignment.Stretch) childCross = crossFinal;
                else if (va == VerticalAlignment.Center) offset = (crossFinal - childCross) / 2;
                else if (va == VerticalAlignment.Bottom) offset = crossFinal - childCross;
                c.Arrange(new Rect(pos, offset, size, childCross));
            }
            else
            {
                var ha = fe?.HorizontalAlignment ?? HorizontalAlignment.Center;
                if (ha == HorizontalAlignment.Stretch) childCross = crossFinal;
                else if (ha == HorizontalAlignment.Center) offset = (crossFinal - childCross) / 2;
                else if (ha == HorizontalAlignment.Right) offset = crossFinal - childCross;
                c.Arrange(new Rect(offset, pos, childCross, size));
            }
            pos += size + Spacing;
        }
        return final;
    }
}
