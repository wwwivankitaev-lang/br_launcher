using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BloodrusherLauncher.Editor;

namespace BloodrusherLauncher;

internal static class PanelLayoutRuntime
{
    private static readonly EditorConfigurationStore Store = new();
    private static readonly EditorConfiguration Configuration = Store.Load();

    internal static void MaterializeBackgroundImages(DependencyObject root)
    {
        foreach (var element in FindChildren<FrameworkElement>(root).ToList())
        {
            if (element is Grid grid && grid.Background is ImageBrush gridBrush && gridBrush.ImageSource != null)
            {
                grid.Background = Brushes.Transparent;
                var layer = CreateBackgroundArtworkLayer(gridBrush);
                Grid.SetRowSpan(layer, Math.Max(1, grid.RowDefinitions.Count));
                Grid.SetColumnSpan(layer, Math.Max(1, grid.ColumnDefinitions.Count));
                grid.Children.Insert(0, layer);
            }
            else if (element is Border border && border.Background is ImageBrush borderBrush && borderBrush.ImageSource != null)
            {
                border.Background = Brushes.Transparent;
                var content = border.Child;
                var host = content as Grid ?? new Grid();
                if (content is not Grid && content != null) host.Children.Add(content);
                border.Child = host;
                var layer = CreateBackgroundArtworkLayer(borderBrush);
                Grid.SetRowSpan(layer, Math.Max(1, host.RowDefinitions.Count));
                Grid.SetColumnSpan(layer, Math.Max(1, host.ColumnDefinitions.Count));
                host.Children.Insert(0, layer);
            }
        }
    }

    private static Grid CreateBackgroundArtworkLayer(ImageBrush brush)
    {
        var layer = new Grid
        {
            Tag = "ParallaxVisual",
            ClipToBounds = false,
            RenderTransform = new TranslateTransform(),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        var image = new Image
        {
            Source = brush.ImageSource,
            Stretch = brush.Stretch,
            Opacity = brush.Opacity,
            Tag = "ResponsiveArtwork",
            RenderTransformOrigin = new Point(.5, .5),
            RenderTransform = new ScaleTransform(ResponsiveMetrics.ArtworkScale, ResponsiveMetrics.ArtworkScale),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            SnapsToDevicePixels = true
        };
        layer.Children.Add(image);
        return layer;
    }

    internal static void ApplyPage(DependencyObject root, string pageKey, int carouselSlideIndex = 0)
    {
        MaterializeBackgroundImages(root);
        var index = 0;
        foreach (var border in FindChildren<Border>(root).Where(IsEditablePanelCandidate))
        {
            var isCarousel = FindChildren<FrameworkElement>(border).Any(x => x.Tag as string == "HomeCarousel");
            var hasStableKey = !string.IsNullOrWhiteSpace(border.Uid);
            var panelKey = isCarousel
                ? "carousel-" + carouselSlideIndex
                : hasStableKey ? border.Uid : "panel";
            Apply(border, pageKey, panelKey, isCarousel || hasStableKey ? 0 : index);
            index++;
        }
    }

    internal static void ApplyCarouselSlide(Border? card, int slideIndex)
    {
        if (card == null) return;
        Apply(card, "Главная", "carousel-" + slideIndex, 0);
    }

    internal static void ApplyDetails(Border? card, string pageKey, string itemKey)
    {
        if (card == null) return;
        Apply(card, pageKey, "details:" + itemKey, 0, preserveRootTransform: true);
    }

    internal static bool IsEditablePanelCandidate(Border border)
    {
        if (border.Child == null || border.Visibility == Visibility.Collapsed) return false;
        if (border.Tag as string == "EditablePanel") return true;
        DependencyObject? parent = VisualTreeHelper.GetParent(border);
        while (parent != null)
        {
            if (parent is ButtonBase) return false;
            parent = VisualTreeHelper.GetParent(parent);
        }
        var hasBorder = border.BorderThickness.Left + border.BorderThickness.Top +
            border.BorderThickness.Right + border.BorderThickness.Bottom > 0;
        var rounded = border.CornerRadius.TopLeft >= 4;
        var padded = border.Padding.Left + border.Padding.Top + border.Padding.Right + border.Padding.Bottom >= 8;
        var substantial = border.MinHeight >= 60 || border.MinWidth >= 80 ||
            (!double.IsNaN(border.Height) && border.Height >= 60) ||
            (!double.IsNaN(border.Width) && border.Width >= 80);
        return (hasBorder && (rounded || padded || substantial)) || (substantial && rounded) || (padded && rounded);
    }

    internal static void Apply(
        Border card,
        string pageKey,
        string panelKey,
        int index,
        bool preserveRootTransform = false)
    {
        MaterializeBackgroundImages(card);
        var texts = FindChildren<TextBlock>(card)
            .Where(x => IsElementVisible(x, card) && !IsInsideButton(x, card) && !string.IsNullOrWhiteSpace(x.Text)).ToList();
        var images = FindChildren<Image>(card).Where(x => IsElementVisible(x, card) && !IsInsideButton(x, card)).ToList();
        var buttons = FindChildren<Button>(card)
            .Where(x => IsElementVisible(x, card) && x.ToolTip?.ToString() != "Редактировать панель").ToList();
        var id = EditorConfigurationStore.CreateId(pageKey, panelKey, index);
        if (!Configuration.Cards.TryGetValue(id, out var settings))
        {
            settings = new EditorCardSettings { Id = id };
            settings.Texts = texts.Select(x => new EditorTextSettings { Text = x.Text }).ToList();
            settings.Buttons = buttons.Select(x => new EditorButtonSettings { Text = x.Content?.ToString() ?? "" }).ToList();
        }

        var isNewsCategoryCard = card.Uid.StartsWith("news-card:", StringComparison.Ordinal);

        if (card.Tag as string == "CharacterDropdownHost")
        {
            var header = FindChildren<Border>(card).FirstOrDefault(x => x.Tag as string == "CharacterDropdownHeader");
            if (header != null)
            {
                var minimumWidth = string.Equals(border.Uid, "home-character-selector", StringComparison.Ordinal)
                    ? 220
                    : 180;
                header.MinWidth = minimumWidth;
                header.Width = settings.PanelWidth > 0
                    ? Math.Max(minimumWidth, settings.PanelWidth)
                    : double.NaN;
                header.Height = settings.PanelHeight > 0 ? settings.PanelHeight : double.NaN;
            }
        }
        else if (isNewsCategoryCard)
        {
            // News-category cards are cells in one shared 2x2 layout.
            // Per-card saved dimensions must not override the shared geometry.
            card.Width = double.NaN;
            card.Height = double.NaN;
        }
        else
        {
            card.Width = settings.PanelWidth > 0 ? settings.PanelWidth : double.NaN;
            card.Height = settings.PanelHeight > 0
                ? settings.PanelHeight
                : card.Name == "NewsHeroPanel" ? 312 : double.NaN;
        }

        if (!preserveRootTransform)
        {
            var transform = card.RenderTransform as TransformGroup;
            if (transform == null)
            {
                transform = new TransformGroup();
                if (card.RenderTransform is ScaleTransform existingScale)
                    transform.Children.Add(existingScale);
                transform.Children.Add(new TranslateTransform());
                card.RenderTransform = transform;
            }
            if (transform.Children.OfType<TranslateTransform>().FirstOrDefault() is TranslateTransform offset)
            {
                offset.X = isNewsCategoryCard ? 0 : settings.PanelX;
                offset.Y = isNewsCategoryCard ? 0 : settings.PanelY;
            }
            card.RenderTransformOrigin = new Point(.5, .5);
            InteractionEffects.SetCardHoverScales(
                card,
                isNewsCategoryCard ? .98 : settings.CardRestScale,
                isNewsCategoryCard ? 1.0 : settings.CardHoverScale);
            InteractionEffects.SetCardParallaxStrength(card, settings.ParallaxStrength / ResponsiveMetrics.ParallaxStrength);
            InteractionEffects.SetCardArtworkScales(card, settings.ImageScale, settings.ImageHoverScale);
        }

        for (var i = 0; i < texts.Count && i < settings.Texts.Count; i++)
        {
            var item = settings.Texts[i];
            texts[i].Text = item.Text;
            ApplyTextSettings(texts[i], item);
        }

        for (var i = 0; i < images.Count; i++)
        {
            var image = images[i];
            if (image.RenderTransform is ScaleTransform imageScale)
            {
                imageScale.ScaleX = settings.ImageScale;
                imageScale.ScaleY = settings.ImageScale;
            }
            image.Margin = new Thickness(settings.ImageX, settings.ImageY, -settings.ImageX, -settings.ImageY);
        }

        if (!string.IsNullOrWhiteSpace(settings.ImagePath) && images.FirstOrDefault() is Image savedImage)
        {
            var imagePath = Store.ResolveImagePath(settings.ImagePath);
            if (File.Exists(imagePath))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(imagePath);
                bitmap.EndInit();
                bitmap.Freeze();
                savedImage.Source = bitmap;
            }
#if PLAYER_BUILD
            else
            {
                try { EditorConfigurationStore.LoadPackagedImage(savedImage, settings.ImagePath); }
                catch (Exception ex) when (ex is IOException or UriFormatException or InvalidOperationException) { }
            }
#endif
        }

        for (var i = 0; i < buttons.Count && i < settings.Buttons.Count; i++)
        {
            var button = buttons[i];
            InteractionEffects.AttachScaleHover(button);
            var item = settings.Buttons[i];
            button.Content = item.Text;
            button.Width = item.Width > 0 ? item.Width : double.NaN;
            button.Height = item.Height > 0 ? item.Height : double.NaN;
            button.RenderTransformOrigin = new Point(.5, .5);
            if (button.RenderTransform is not TransformGroup group)
            {
                var scale = button.RenderTransform as ScaleTransform ?? new ScaleTransform(1, 1);
                group = new TransformGroup();
                group.Children.Add(scale);
                group.Children.Add(new TranslateTransform());
                button.RenderTransform = group;
            }
            if (group.Children.OfType<TranslateTransform>().FirstOrDefault() is TranslateTransform buttonOffset)
            {
                buttonOffset.X = item.X;
                buttonOffset.Y = item.Y;
            }
            InteractionEffects.SetButtonHoverScales(button, item.RestScale, item.HoverScale);
        }
    }

    internal static void ApplyTextSettings(TextBlock text, EditorTextSettings settings)
    {
        var group = text.RenderTransform as TransformGroup;
        if (group == null)
        {
            group = new TransformGroup();
            if (text.RenderTransform is not TranslateTransform &&
                text.RenderTransform != Transform.Identity)
                group.Children.Add(text.RenderTransform);
            text.RenderTransform = group;
        }

        var scale = group.Children.OfType<ScaleTransform>().FirstOrDefault();
        if (scale == null)
        {
            scale = new ScaleTransform();
            group.Children.Add(scale);
        }

        var offset = group.Children.OfType<TranslateTransform>().FirstOrDefault();
        if (offset == null)
        {
            offset = new TranslateTransform();
            group.Children.Add(offset);
        }

        scale.ScaleX = settings.Scale;
        scale.ScaleY = settings.Scale;
        offset.X = settings.X;
        offset.Y = settings.Y;
        text.RenderTransformOrigin = new Point(.5, .5);
    }

    private static bool IsInsideButton(DependencyObject element, DependencyObject root)
    {
        var current = VisualTreeHelper.GetParent(element);
        while (current != null && !ReferenceEquals(current, root))
        {
            if (current is ButtonBase) return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private static bool IsElementVisible(DependencyObject element, DependencyObject root)
    {
        DependencyObject? current = element;
        while (current != null)
        {
            if (current is UIElement ui && ui.Visibility != Visibility.Visible) return false;
            if (ReferenceEquals(current, root)) return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private static IEnumerable<T> FindChildren<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match) yield return match;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in FindChildren<T>(VisualTreeHelper.GetChild(root, i)))
                yield return child;
    }
}
