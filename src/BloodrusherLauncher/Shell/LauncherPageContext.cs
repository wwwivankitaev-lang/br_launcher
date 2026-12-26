using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
    /// <summary>Returns the shell-owned primary action style after the shell resources are initialized.</summary>
    public required Func<Style> PrimaryButtonStyle { get; init; }
    public required Func<string, double, Border> Placeholder { get; init; }
    public required Func<double, double, Grid> TwoColumns { get; init; }
    public required Func<string, Brush> ArtworkBrush { get; init; }
    public required Func<string, string, string, string, Action, Border> ArtworkCard { get; init; }
    public required Func<string[], Action<string>, Func<string, string>?, Grid> Tabs { get; init; }
    public required Func<int, int, int, UniformGrid> ResponsiveGrid { get; init; }
    public required Func<string, UIElement, double, (Grid Viewport, Border Shade)> ArtworkViewport { get; init; }
    public required Func<Brush> CardBrush { get; init; }
    public required Func<Brush> MutedBrush { get; init; }
    public required Func<Brush> AccentBrush { get; init; }
    public required Func<Brush> LineBrush { get; init; }
    public required Func<Color> InteractionColor { get; init; }
    public required Action<FrameworkElement> ApplySixteenByNine { get; init; }
    public required Action<Border> RegisterEditablePanel { get; init; }
    public required Action ScheduleResponsiveRefresh { get; init; }
    public required Func<double> MainViewportHeight { get; init; }
    public required Func<double> MainContentHeight { get; init; }
    public required Func<string, Brush> Brush { get; init; }
    public required Action<string, string, string?> OpenDetails { get; init; }
    public required Action<string> Notify { get; init; }
    public required Action<string, string> ShowModal { get; init; }
    public required Action RefreshPageLayout { get; init; }
    /// <summary>
    /// Returns the single Home selector owned by MainWindow. This is a persistent
    /// WPF element, not a control factory; the containing HomePageView must be
    /// retained by PageViewCache so the selector is never re-parented into a new tree.
    /// </summary>
    public required Func<FrameworkElement> GetHomeCharacterSelector { get; init; }
    public required Action EnsureLocalCharactersLoaded { get; init; }
    public required Action HandlePlayClick { get; init; }
    public required Func<string> LauncherVersionLabel { get; init; }
    public required Func<bool> IsCarouselEditingLocked { get; init; }
    public required Action UpdateHomeSlideEditor { get; init; }
    public required Action<Border, int> ApplyCarouselSlideSettings { get; init; }
    public required Func<bool> AmbientSuspended { get; init; }
}
