namespace BloodrusherLauncher;

/// <summary>
/// Immutable presentation state transferred when the WPF 3D control is recreated.
/// Transient cursor tracking and idle gestures intentionally restart from neutral.
/// </summary>
public readonly record struct MinecraftSkinViewerState(double ZoomFactor, double YawAngle, double PitchAngle)
{
    public const double DefaultZoomFactor = 1.0;
    public const double DefaultYawAngle = -18.0;
    public const double DefaultPitchAngle = 0.0;
    public const double MaximumZoomFactor = 88.0 / 75.0;
    public const double MinimumPitchAngle = -75.0;
    public const double MaximumPitchAngle = 75.0;

    public static MinecraftSkinViewerState Default =>
        new(DefaultZoomFactor, DefaultYawAngle, DefaultPitchAngle);

    public MinecraftSkinViewerState Normalize()
    {
        var zoom = double.IsFinite(ZoomFactor)
            ? Math.Clamp(ZoomFactor, DefaultZoomFactor, MaximumZoomFactor)
            : DefaultZoomFactor;
        var rawYaw = double.IsFinite(YawAngle) ? YawAngle : DefaultYawAngle;
        var yaw = ((rawYaw + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;
        var pitch = double.IsFinite(PitchAngle)
            ? Math.Clamp(PitchAngle, MinimumPitchAngle, MaximumPitchAngle)
            : DefaultPitchAngle;
        return new MinecraftSkinViewerState(zoom, yaw, pitch);
    }
}