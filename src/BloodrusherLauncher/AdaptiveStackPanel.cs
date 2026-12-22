using System;
using System.Windows;
using System.Windows.Controls;

namespace BloodrusherLauncher;

/// <summary>
/// A vertical stack that uses spare viewport height to enlarge flexible page sections
/// without scaling text or distorting the UI. Content still scrolls when it needs more space.
/// </summary>
public sealed class AdaptiveStackPanel : StackPanel
{
    protected override Size ArrangeOverride(Size arrangeSize)
    {
        if (Orientation != Orientation.Vertical || InternalChildren.Count == 0)
            return base.ArrangeOverride(arrangeSize);

        var flexibleWeight = 0.0;
        var desiredHeight = 0.0;

        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var child = InternalChildren[i];
            var height = child.DesiredSize.Height;
            desiredHeight += height;
            if (CanExpand(child, height))
                flexibleWeight += Math.Max(1.0, height);
        }

        var extraHeight = Math.Max(0.0, arrangeSize.Height - desiredHeight);
        // If a card contains only static text, center its content vertically instead
        // of leaving a large empty area beneath it on tall displays.
        var y = flexibleWeight <= 0 ? extraHeight / 2.0 : 0.0;

        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var child = InternalChildren[i];
            var height = child.DesiredSize.Height;

            if (extraHeight > 0 && flexibleWeight > 0 && CanExpand(child, height))
                height += extraHeight * Math.Max(1.0, height) / flexibleWeight;

            child.Arrange(new Rect(0, y, arrangeSize.Width, height));
            y += height;
        }

        return arrangeSize;
    }

    private static bool CanExpand(UIElement child, double desiredHeight)
    {
        if (child is not FrameworkElement element ||
            child is TextBlock ||
            element.VerticalAlignment != VerticalAlignment.Stretch ||
            !double.IsNaN(element.Height))
            return false;

        // This is the approved design-canvas arrangement. The outer Viewbox scales
        // this entire composition uniformly when the window is resized.
        return desiredHeight >= 44 || child is Button;
    }
}
