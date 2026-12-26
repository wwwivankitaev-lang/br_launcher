using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BloodrusherLauncher.Editor;

namespace BloodrusherLauncher;

internal static class PanelLayoutRuntime
{
    private static readonly EditorConfigurationStore Store = new();
    private static readonly EditorConfiguration Configuration = Store.Load();

    internal static void ApplyPage(DependencyObject root)
    {
        var index = 0;
        foreach (var border in FindChildren<Border>(root).Where(IsEditablePanelCandidate))
            Apply(border, index++);
    }

    internal static bool IsEditablePanelCandidate(Border border)
    {
        if (border.Child == null || border.Visibility == Visibility.Collapsed) return false;
        var hasBorder = border.BorderThickness.Left + border.BorderThickness.Top +
            border.BorderThickness.Right + border.BorderThickness.Bottom > 0;
        var rounded = border.CornerRadius.TopLeft >= 4;
        var padded = border.Padding.Left + border.Padding.Top + border.Padding.Right + border.Padding.Bottom >= 8;
        var substantial = border.MinHeight >= 60 || border.MinWidth >= 80 ||
            (!double.IsNaN(border.Height) && border.Height >= 60) ||
            (!double.IsNaN(border.Width) && border.Width >= 80);
        return (hasBorder && (rounded || padded || substantial)) || (substantial && rounded);
    }

    internal static void Apply(Border card, int index)
    {
        var texts = FindChildren<TextBlock>(card)
            .Where(x => x.Visibility != Visibility.Collapsed && !string.IsNullOrWhiteSpace(x.Text)).ToList();
        var images = FindChildren<Image>(card).ToList();
        var buttons = FindChildren<Button>(card)
            .Where(x => x.ToolTip?.ToString() != "Редактировать панель").ToList();
        var firstText = texts.FirstOrDefault()?.Text ?? card.Name ?? "panel";
        var id = EditorConfigurationStore.CreateId(firstText, card.Name ?? card.GetType().Name, index);
        if (!Configuration.Cards.TryGetValue(id, out var settings)) return;

        var transform = card.RenderTransform as TransformGroup;
        if (transform == null)
        {
            var scale = card.RenderTransform as ScaleTransform ?? new ScaleTransform(.98, .98);
            transform = new TransformGroup();
            transform.Children.Add(scale);
            transform.Children.Add(new TranslateTransform());
            card.RenderTransform = transform;
        }
        if (transform.Children.OfType<TranslateTransform>().FirstOrDefault() is TranslateTransform offset)
        {
            offset.X = settings.PanelX;
            offset.Y = settings.PanelY;
        }
        card.RenderTransformOrigin = new Point(.5, .5);
        InteractionEffects.SetCardHoverScales(card, settings.CardRestScale, settings.CardHoverScale);
        InteractionEffects.SetCardParallaxStrength(card, settings.ParallaxStrength / ResponsiveMetrics.ParallaxStrength);
        InteractionEffects.SetCardArtworkScales(card, settings.ImageScale, settings.ImageHoverScale);

        for (var i = 0; i < texts.Count && i < settings.Texts.Count; i++)
        {
            var item = settings.Texts[i];
            texts[i].Text = item.Text;
            texts[i].RenderTransform = new TranslateTransform(item.X, item.Y);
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
#if PLAYER_BUILD
            try { EditorConfigurationStore.LoadPackagedImage(savedImage, settings.ImagePath); }
            catch (Exception ex) when (ex is IOException or UriFormatException or InvalidOperationException) { }
#else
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
#endif
        }

        for (var i = 0; i < buttons.Count && i < settings.Buttons.Count; i++)
        {
            var button = buttons[i];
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

    private static IEnumerable<T> FindChildren<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match) yield return match;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in FindChildren<T>(VisualTreeHelper.GetChild(root, i)))
                yield return child;
    }
}
