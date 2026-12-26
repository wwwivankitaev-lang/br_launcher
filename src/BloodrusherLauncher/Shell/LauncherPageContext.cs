using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BloodrusherLauncher;

/// <summary>
/// Explicit shell-to-feature presentation boundary. Feature views receive
/// shared visual services as delegates instead of reaching into MainWindow.
/// </summary>
public sealed class LauncherPageContext
{
    public required Func<string, double, bool, string, bool, double, TextBlock> Text { get; init; }
    public required Func<UIElement[], StackPanel> Stack { get; init; }
    public StackPanel CreateStack(params UIElement[] children) => Stack(children);
    public required Func<UIElement, Thickness?, bool, Brush?, Brush?, bool, Border> Card { get; init; }
    public required Func<string, RoutedEventHandler?, bool, Button> Button { get; init; }
    public required Func<string, double, Border> Placeholder { get; init; }
    public required Func<double, double, Grid> TwoColumns { get; init; }
    public required Func<string, Brush> ArtworkBrush { get; init; }
    public required Func<string, string, string, string, Action, Border> ArtworkCard { get; init; }
    public required Func<string[], Action<string>, Grid> Tabs { get; init; }
    public required Func<string, Brush> Brush { get; init; }
    public required Action<string, string, string?> OpenDetails { get; init; }
    public required Action<string> Notify { get; init; }
    public required Action RefreshPageLayout { get; init; }
}
