using BloodrusherLauncher;

static void Equal<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

Equal(0.98, ResponsiveMetrics.GetCardScale(false), "idle card scale");
Equal(1.0, ResponsiveMetrics.GetCardScale(true), "hover card scale");
Equal(1.0, ResponsiveMetrics.GetCardScale(true, false), "disabled card scale");
Equal(true, ResponsiveMetrics.ShouldStackColumns(899), "compact columns");
Equal(false, ResponsiveMetrics.ShouldStackColumns(900), "wide columns");
Equal(1, ResponsiveMetrics.GetGridColumns(600, 4, 2, 1), "narrow grid");
Equal(2, ResponsiveMetrics.GetGridColumns(800, 4, 2, 1), "compact grid");
Equal(4, ResponsiveMetrics.GetGridColumns(1200, 4, 2, 1), "wide grid");
Equal(1.0, ResponsiveMetrics.GetTypographyScale(0, 0, 1600, 900, .9, 1.16), "unmeasured scale");
Equal(.9, ResponsiveMetrics.GetTypographyScale(800, 450, 1600, 900, .9, 1.16), "minimum scale");
Equal(1.16, ResponsiveMetrics.GetTypographyScale(2400, 1400, 1600, 900, .9, 1.16), "maximum scale");

Console.WriteLine("All responsive and interaction metric checks passed.");
