using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace BloodrusherLauncher;

public sealed class GridLengthAnimation : AnimationTimeline
{
    public override Type TargetPropertyType => typeof(GridLength);
    public GridLength From { get; set; }
    public GridLength To { get; set; }
    public IEasingFunction? EasingFunction { get; set; }
    public override object GetCurrentValue(object defaultOriginValue, object defaultDestinationValue, AnimationClock animationClock)
    {
        var progress = Math.Clamp(animationClock.CurrentProgress ?? 0, 0, 1);
        if (EasingFunction != null)
            progress = EasingFunction.Ease(progress);

        var value = From.Value + (To.Value - From.Value) * progress;
        return new GridLength(Math.Max(0, value), GridUnitType.Pixel);
    }
    protected override Freezable CreateInstanceCore() => new GridLengthAnimation { From = From, To = To, Duration = Duration, EasingFunction = EasingFunction };
}
