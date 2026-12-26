using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace BloodrusherLauncher;

public partial class MainWindow : Window
{
private Grid TwoColumns(double left = 1, double right = 1)
    {
        // The Viewbox scales the complete fixed-design canvas. Column structure never reflows.
        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(left, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(right, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        return grid;
    }

private UniformGrid ResponsiveGrid(int wideColumns, int compactColumns = 2, int narrowColumns = 1)
    {
        // Keep the approved full-screen composition; Viewbox scales it as one unit.
        return new UniformGrid { Columns = wideColumns, Rows = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

private Grid CreateStandardTabGrid(string[] labels, Action<string> onSelected, Func<string, string>? displayLabel = null)
    {
        const int columns = 4;
        const int columnUnits = columns * 2;
        var grid = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 0, 0, 2)
        };

        // Eight equal tracks let each tab occupy exactly one quarter of the
        // available width. Incomplete rows are centered without stretching
        // their buttons, so different tab counts keep the same proportions.
        for (var i = 0; i < columnUnits; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

        var rowCount = Math.Max(1, (int)Math.Ceiling(labels.Length / (double)columns));
        for (var row = 0; row < rowCount; row++)
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var i = 0; i < labels.Length; i++)
        {
            var label = labels[i];
            var row = i / columns;
            var indexInRow = i % columns;
            var itemsInRow = Math.Min(columns, labels.Length - row * columns);
            var firstColumn = (columnUnits - itemsInRow * 2) / 2;
            var button = B(displayLabel?.Invoke(label) ?? label,
                (_, _) => onSelected(label));

            button.Height = 38;
            button.MinHeight = 38;
            button.MaxHeight = 38;
            button.MaxWidth = double.PositiveInfinity;
            button.MinWidth = 0;
            button.Margin = new Thickness(5, 0, 5, 8);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.VerticalAlignment = VerticalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.VerticalContentAlignment = VerticalAlignment.Center;

            Grid.SetRow(button, row);
            Grid.SetColumn(button, firstColumn + indexInRow * 2);
            Grid.SetColumnSpan(button, 2);
            grid.Children.Add(button);
        }

        return grid;
    }

    private void MainScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e) => ScheduleResponsiveRefresh();

private void ScheduleResponsiveRefresh()
    {
        if (!IsLoaded || isClosing || responsiveRefreshOperation?.Status == DispatcherOperationStatus.Pending)
            return;

        responsiveRefreshOperation = Dispatcher.BeginInvoke(new Action(() =>
        {
            responsiveRefreshOperation = null;
            if (!IsLoaded || isClosing) return;
            UpdateResponsiveLayout();
        }), DispatcherPriority.Render);
    }


private void RefreshArtworkScaling()
    {
        if (Root == null || !IsLoaded || isClosing)
            return;

        foreach (var image in FindVisualChildren<System.Windows.Controls.Image>(Root)
                     .Where(image => image.Tag as string == "ResponsiveArtwork"))
        {
            var width = image.ActualWidth;
            var height = image.ActualHeight;
            if (width <= 0 || height <= 0 || image.Source == null)
                continue;

            var sourceWidth = image.Source.Width;
            var sourceHeight = image.Source.Height;
            if (sourceWidth <= 0 || sourceHeight <= 0)
                continue;

            var viewportAspect = width / height;
            var sourceAspect = sourceWidth / sourceHeight;
            if (viewportAspect <= 0 || sourceAspect <= 0 ||
                double.IsNaN(viewportAspect) || double.IsNaN(sourceAspect))
                continue;

            // Similar aspect ratios need only a subtle 6% zoom. More aggressive
            // crops receive up to 10% so the artwork still fills the viewport edges.
            var aspectDifference = Math.Abs(Math.Log(viewportAspect / sourceAspect));
            var scale = 1.06 + Math.Clamp(aspectDifference * 0.025, 0, 0.04);
            if (image.RenderTransform is not ScaleTransform transform)
            {
                transform = new ScaleTransform(scale, scale);
                image.RenderTransform = transform;
            }
            else
            {
                transform.ScaleX = scale;
                transform.ScaleY = scale;
            }
        }
    }

private void UpdateResponsiveLayout()
    {
        if (isUpdatingResponsiveLayout) return;
        isUpdatingResponsiveLayout = true;
        try
        {
            var availableHeight = MainScrollViewer.ViewportHeight;
            if (availableHeight <= 0 || double.IsInfinity(availableHeight))
                availableHeight = MainScrollViewer.ActualHeight;
            if (availableHeight <= 0 || double.IsInfinity(availableHeight)) return;

            // Re-evaluate image zoom whenever the reference canvas is resized or restored.
            // Image controls keep UniformToFill; this adds only a small, aspect-aware overscan.
            RefreshArtworkScaling();

            // Every page is laid out once on the reference canvas. Only explicitly
            // tagged top-level sections may share the remaining design-canvas height.
            PageContent.MinHeight = Math.Max(0, availableHeight - 8);

            // The shop is a fixed top section plus a catalogue that fills every
            // remaining viewport pixel. Keep only the inner product list scrollable.
            if (activePage == "Магазин" && shopLayoutGrid != null)
            {
                if (double.IsNaN(shopLayoutGrid.Height) ||
                    double.IsInfinity(shopLayoutGrid.Height) ||
                    Math.Abs(shopLayoutGrid.Height - availableHeight) > 1)
                    shopLayoutGrid.Height = availableHeight;
                return;
            }

            if (activePage == "Новости" && newsContent != null)
            {
                // Keep the two card rows equal and fixed across all four categories.
                // The height depends only on the viewport and fixed header sections,
                // never on whether the selected category contains two or four cards.
                var heroHeight = newsHeroPanel?.Height ?? 312;
                var heroMargin = newsHeroPanel?.Margin.Top + newsHeroPanel?.Margin.Bottom ?? 10;
                var tabsHeight = newsTabs?.Height ?? 46;
                var tabsMargin = newsTabs?.Margin.Top + newsTabs?.Margin.Bottom ?? 2;
                var reservedHeight = 8 + heroHeight + heroMargin + tabsHeight + tabsMargin;
                var cardGridHeight = Math.Max(0, availableHeight - reservedHeight);

                newsContent.Height = cardGridHeight;
                newsContent.MinHeight = cardGridHeight;
                newsContent.MaxHeight = cardGridHeight;
                return;
            }

            if (activePage != "Главная" || homeDashboard == null) return;

            // Leave the dashboard four pixels below the viewport while reserving enough height
            // for the carousel, news cards and mode cards. Artwork fills the allocated cells.
            var targetHeight = Math.Max(590, availableHeight - 4);
            if (double.IsNaN(homeDashboard.Height) || Math.Abs(homeDashboard.Height - targetHeight) > 1)
                homeDashboard.Height = targetHeight;

            // Scale visual media and card minimums, never the text or controls.
            var previewHeight = Math.Clamp(availableHeight * .105, 68, 142);
            foreach (var border in homeNewsGrid?.Children.OfType<Border>() ?? Enumerable.Empty<Border>())
            {
                border.MinHeight = Math.Clamp(availableHeight * .17, 132, 190);
                if (border.Child is StackPanel stack &&
                    stack.Children.OfType<Border>().FirstOrDefault() is Border preview)
                    preview.Height = previewHeight;
            }

            if (carouselPanel != null)
                carouselPanel.Height = Math.Clamp(availableHeight * .28, 205, 310);

            if (homeStatusGrid != null)
            {
                // All three dashboard panels share one measured height.
                var statusHeight = Math.Clamp(availableHeight * .09, 68, 92);
                homeStatusGrid.Height = statusHeight;
                homeStatusGrid.MinHeight = statusHeight;
                foreach (var child in homeStatusGrid.Children.OfType<FrameworkElement>())
                {
                    child.Height = statusHeight;
                    child.MinHeight = statusHeight;
                }

                // Keep the dropdown's fixed layout slot and its visible header
                // synchronized with the shared status-row height.
                characterSelectorHeight = statusHeight;
                if (characterDropdownOverlay != null)
                    characterDropdownOverlay.Height = statusHeight;
                if (characterDropdownButton != null)
                    characterDropdownButton.Height = statusHeight;
            }

            foreach (var card in homeModesGrid?.Children.OfType<Border>() ?? Enumerable.Empty<Border>())
                card.MinHeight = Math.Clamp(availableHeight * .12, 88, 146);
        }
        finally
        {
            isUpdatingResponsiveLayout = false;
        }
    }
}
