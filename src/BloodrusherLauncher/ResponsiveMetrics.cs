namespace BloodrusherLauncher;

public static class ResponsiveMetrics
{
    public const double CardRestScale = 0.98;
    public const double CardHoverScale = 1.0;

    // Technical overscan prevents uncovered edges while the artwork moves.
    // User-facing image scale is applied independently on top of that safety margin.
    public const double ArtworkOverscanScale = 1.24;
    public const double ArtworkInitialScale = 1.03;
    public const double ArtworkHoverScale = 1.02;

    // Apply the selected 51% strength to the base parallax travel range.
    public const double ParallaxStrength = 0.51;
    public const double ParallaxTravelFraction = 0.07;

    public const double ColumnStackBreakpoint = 900.0;
    public const double CompactGridBreakpoint = 1060.0;
    public const double NarrowGridBreakpoint = 700.0;

    public static double GetParallaxOffset(double normalizedPointer, double extent)
    {
        if (!double.IsFinite(normalizedPointer) || !double.IsFinite(extent) || extent <= 0)
            return 0.0;

        return (0.5 - Math.Clamp(normalizedPointer, 0.0, 1.0)) *
            extent * ParallaxTravelFraction * ParallaxStrength;
    }

    public static bool ShouldStackColumns(double width) => width < ColumnStackBreakpoint;

    public static int GetGridColumns(double width, int wideColumns, int compactColumns, int narrowColumns)
    {
        if (wideColumns < 1) return 1;
        var requested = width < NarrowGridBreakpoint ? narrowColumns
            : width < CompactGridBreakpoint ? compactColumns : wideColumns;
        return Math.Clamp(requested, 1, wideColumns);
    }

    public static double GetTypographyScale(double width, double height, double baseWidth, double baseHeight,
        double minimum, double maximum)
    {
        if (baseWidth <= 0 || baseHeight <= 0 || maximum < minimum)
            return 1.0;
        if (width <= 0 || height <= 0)
            return 1.0;
        return Math.Clamp(Math.Min(width / baseWidth, height / baseHeight), minimum, maximum);
    }

    public static double GetCardScale(bool hovered, bool enabled = true)
        => !enabled ? 1.0 : hovered ? CardHoverScale : CardRestScale;
}
