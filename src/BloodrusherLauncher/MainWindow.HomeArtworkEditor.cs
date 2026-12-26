using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using SixLabors.ImageSharp.PixelFormats;

namespace BloodrusherLauncher;

internal sealed class CardInteractionSettings
{
    public CardInteractionSettings() { }
    public double ImageScale { get; set; } = 1.24;
    public double ImageHoverScale { get; set; } = 1.0;
    public double RestScale { get; set; } = 0.98;
    public double HoverScale { get; set; } = 1.0;
    public double ParallaxTravelFraction { get; set; } = 0.07;
    public string? ImagePath { get; set; }
}

public partial class MainWindow
{
    private sealed class HomeArtworkCardVisual
    {
        public required string Id { get; init; }
        public required string Title { get; init; }
        public required Border Border { get; init; }
        public required Image Image { get; init; }
        public required CardInteractionSettings Settings { get; init; }
    }

    private readonly Dictionary<string, CardInteractionSettings> homeArtworkSettings = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HomeArtworkCardVisual> homeArtworkCards = new(StringComparer.Ordinal);
    private Border? homeArtworkEditorPanel;
    private TextBlock? homeArtworkEditorTitle;
    private TextBlock? homeArtworkImagePath;
    private Slider? homeArtworkImageScale;
    private Slider? homeArtworkImageHoverScale;
    private Slider? homeArtworkRestScale;
    private Slider? homeArtworkHoverScale;
    private Slider? homeArtworkParallax;
    private string? activeHomeArtworkId;

    private string HomeArtworkSettingsFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BloodrusherLauncher", "home-artwork-settings.json");

    private void LoadHomeArtworkSettings()
    {
        try
        {
            if (!File.Exists(HomeArtworkSettingsFile)) return;
            var loaded = JsonSerializer.Deserialize<Dictionary<string, CardInteractionSettings>>(
                File.ReadAllText(HomeArtworkSettingsFile));
            if (loaded == null) return;
            foreach (var pair in loaded)
                homeArtworkSettings[pair.Key] = NormalizeArtworkSettings(pair.Value);
        }
        catch
        {
            homeArtworkSettings.Clear();
        }
    }

    private static CardInteractionSettings NormalizeArtworkSettings(CardInteractionSettings settings)
    {
        settings.ImageScale = Math.Clamp(settings.ImageScale, 1.0, 1.8);
        settings.ImageHoverScale = Math.Clamp(settings.ImageHoverScale, 1.0, 1.25);
        settings.RestScale = Math.Clamp(settings.RestScale, 0.90, 1.0);
        settings.HoverScale = Math.Clamp(settings.HoverScale, 0.90, 1.10);
        settings.ParallaxTravelFraction = Math.Clamp(settings.ParallaxTravelFraction, 0.0, 0.15);
        return settings;
    }

    private CardInteractionSettings GetHomeArtworkSettings(string id)
    {
        if (!homeArtworkSettings.TryGetValue(id, out var settings))
        {
            settings = new CardInteractionSettings();
            homeArtworkSettings[id] = settings;
        }
        return NormalizeArtworkSettings(settings);
    }

    private void RegisterHomeArtworkCard(string id, string title, Border border, Image image, CardInteractionSettings settings)
    {
        homeArtworkCards[id] = new HomeArtworkCardVisual
        {
            Id = id, Title = title, Border = border, Image = image, Settings = settings
        };

        if (!string.IsNullOrWhiteSpace(settings.ImagePath) && File.Exists(settings.ImagePath))
        {
            try { image.Source = LoadArtworkImage(settings.ImagePath); }
            catch { settings.ImagePath = null; }
        }

        var editButton = new Button
        {
            Content = "✎",
            ToolTip = "Настроить карточку",
            Width = 27,
            Height = 27,
            Padding = new Thickness(0),
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.FromArgb(220, 28, 17, 23)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(210, 227, 61, 72)),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 9, 9, 0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        editButton.Click += (_, _) => OpenHomeArtworkEditor(id);
        if (border.Child is Grid viewport)
        {
            viewport.Children.Add(editButton);
            Panel.SetZIndex(editButton, 50);
        }
    }

    private void OpenHomeArtworkEditor(string id)
    {
        if (!homeArtworkCards.TryGetValue(id, out var visual) || homeDashboard == null) return;
        activeHomeArtworkId = id;
        EnsureHomeArtworkEditorPanel();
        homeArtworkEditorTitle!.Text = "НАСТРОЙКА КАРТОЧКИ  •  " + visual.Title;
        homeArtworkImagePath!.Text = string.IsNullOrWhiteSpace(visual.Settings.ImagePath)
            ? "Используется стандартное изображение"
            : Path.GetFileName(visual.Settings.ImagePath);
        homeArtworkImageScale!.Value = visual.Settings.ImageScale;
        homeArtworkImageHoverScale!.Value = visual.Settings.ImageHoverScale;
        homeArtworkRestScale!.Value = visual.Settings.RestScale;
        homeArtworkHoverScale!.Value = visual.Settings.HoverScale;
        homeArtworkParallax!.Value = visual.Settings.ParallaxTravelFraction;
        homeArtworkEditorPanel!.Visibility = Visibility.Visible;
        Panel.SetZIndex(homeArtworkEditorPanel, 500);
        ApplyHomeArtworkSettings(id);
    }

    private void EnsureHomeArtworkEditorPanel()
    {
        if (homeArtworkEditorPanel != null || homeDashboard == null) return;

        var root = new StackPanel { Margin = new Thickness(14), };
        var header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        homeArtworkEditorTitle = new TextBlock
        {
            Text = "НАСТРОЙКА КАРТОЧКИ", Foreground = Brushes.White,
            FontSize = 12, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center
        };
        var close = new Button { Content = "✕", Width = 28, Height = 26, HorizontalAlignment = HorizontalAlignment.Right,
            Background = Brushes.Transparent, Foreground = Brushes.White, BorderBrush = line, BorderThickness = new Thickness(1) };
        close.Click += (_, _) => homeArtworkEditorPanel!.Visibility = Visibility.Collapsed;
        header.Children.Add(homeArtworkEditorTitle);
        header.Children.Add(close);
        root.Children.Add(header);

        var controls = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var imageColumn = new StackPanel { Width = 210, Margin = new Thickness(0, 0, 16, 8) };
        var chooseImage = new Button { Content = "Загрузить изображение…", Height = 30, Background = Brush("#FF4B202B"),
            Foreground = Brushes.White, BorderBrush = accent, BorderThickness = new Thickness(1) };
        chooseImage.Click += (_, _) => ChooseHomeArtworkImage();
        homeArtworkImagePath = new TextBlock { Text = "Стандартное изображение", Foreground = muted, FontSize = 10,
            TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 5, 0, 0) };
        imageColumn.Children.Add(chooseImage);
        imageColumn.Children.Add(homeArtworkImagePath);
        controls.Children.Add(imageColumn);

        homeArtworkImageScale = AddArtworkSlider(controls, "Начальный размер изображения", 1.0, 1.8, 1.24, "0.00×");
        homeArtworkImageHoverScale = AddArtworkSlider(controls, "Увеличение изображения при наведении", 1.0, 1.25, 1.0, "0.00×");
        homeArtworkRestScale = AddArtworkSlider(controls, "Размер без наведения", 0.90, 1.0, 0.98, "0%");
        homeArtworkHoverScale = AddArtworkSlider(controls, "Размер при наведении", 0.90, 1.10, 1.0, "0%");
        homeArtworkParallax = AddArtworkSlider(controls, "Сила параллакса", 0.0, 0.15, 0.07, "0.0%");
        root.Children.Add(controls);
        root.Children.Add(new TextBlock
        {
            Text = "Предпросмотр применяется сразу. Нажмите «Сохранить настройки», чтобы оставить значения после перезапуска.",
            Foreground = muted, FontSize = 9, Margin = new Thickness(0, 2, 0, 0)
        });

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0) };
        var reset = new Button { Content = "Сбросить", Height = 30, Margin = new Thickness(0, 0, 8, 0),
            Background = Brushes.Transparent, Foreground = muted, BorderBrush = line, BorderThickness = new Thickness(1) };
        reset.Click += (_, _) => ResetHomeArtworkSettings();
        var save = new Button { Content = "Сохранить настройки", Height = 30, Padding = new Thickness(14, 0, 14, 0),
            Background = Brush("#FF8F1F31"), Foreground = Brushes.White, BorderBrush = accent, BorderThickness = new Thickness(1) };
        save.Click += (_, _) => SaveHomeArtworkSettings();
        footer.Children.Add(reset);
        footer.Children.Add(save);
        root.Children.Add(footer);

        homeArtworkEditorPanel = new Border
        {
            Visibility = Visibility.Collapsed,
            Background = new SolidColorBrush(Color.FromArgb(248, 20, 15, 20)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(230, 227, 61, 72)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(8),
            Child = root
        };
        homeDashboard!.Children.Add(homeArtworkEditorPanel);
        Grid.SetRowSpan(homeArtworkEditorPanel, 4);
        Panel.SetZIndex(homeArtworkEditorPanel, 500);
    }

    private Slider AddArtworkSlider(Panel parent, string label, double min, double max, double initial, string format)
    {
        var column = new StackPanel { Width = 174, Margin = new Thickness(0, 0, 12, 8) };
        var valueText = new TextBlock { Foreground = Brushes.White, FontSize = 10, Text = label };
        var slider = new Slider { Minimum = min, Maximum = max, Value = initial, Width = 164, TickFrequency = (max - min) / 20,
            IsSnapToTickEnabled = false, Margin = new Thickness(0, 4, 0, 0) };
        var number = new TextBlock { Foreground = muted, FontSize = 9 };
        void UpdateLabel() => number.Text = format == "0%" ? $"{slider.Value * 100:0.0}%" :
            format == "0.0%" ? $"{slider.Value * 100:0.1}%" : $"{slider.Value:0.00}×";
        slider.ValueChanged += (_, _) =>
        {
            UpdateLabel();
            if (activeHomeArtworkId != null) ApplyHomeArtworkSettings(activeHomeArtworkId);
        };
        UpdateLabel();
        column.Children.Add(valueText);
        column.Children.Add(slider);
        column.Children.Add(number);
        parent.Children.Add(column);
        return slider;
    }

    private void ApplyHomeArtworkSettings(string id)
    {
        if (!homeArtworkCards.TryGetValue(id, out var visual) ||
            homeArtworkImageScale == null || homeArtworkImageHoverScale == null || homeArtworkRestScale == null ||
            homeArtworkHoverScale == null || homeArtworkParallax == null) return;

        visual.Settings.ImageScale = homeArtworkImageScale.Value;
        visual.Settings.ImageHoverScale = homeArtworkImageHoverScale.Value;
        visual.Settings.RestScale = homeArtworkRestScale.Value;
        if (homeArtworkHoverScale.Value < homeArtworkRestScale.Value)
            homeArtworkHoverScale.Value = homeArtworkRestScale.Value;
        visual.Settings.HoverScale = homeArtworkHoverScale.Value;
        visual.Settings.ParallaxTravelFraction = homeArtworkParallax.Value;
        if (visual.Image.RenderTransform is ScaleTransform imageScale)
        {
            var imageTargetScale = visual.Settings.ImageScale * (visual.Border.IsMouseOver ? visual.Settings.ImageHoverScale : 1.0);
            imageScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            imageScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            imageScale.ScaleX = imageTargetScale;
            imageScale.ScaleY = imageTargetScale;
        }
        if (visual.Border.RenderTransform is ScaleTransform cardScale)
        {
            var target = visual.Border.IsMouseOver ? visual.Settings.HoverScale : visual.Settings.RestScale;
            cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            cardScale.ScaleX = target;
            cardScale.ScaleY = target;
        }
    }

    private void ChooseHomeArtworkImage()
    {
        if (activeHomeArtworkId == null || !homeArtworkCards.TryGetValue(activeHomeArtworkId, out var visual)) return;
        var dialog = new OpenFileDialog
        {
            Title = "Выберите изображение для карточки",
            Filter = "Изображения|*.png;*.jpg;*.jpeg;*.webp;*.bmp",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BloodrusherLauncher", "HomeArtwork");
            Directory.CreateDirectory(directory);
            var extension = Path.GetExtension(dialog.FileName).ToLowerInvariant();
            var destination = Path.Combine(directory, activeHomeArtworkId + extension);
            File.Copy(dialog.FileName, destination, true);
            visual.Settings.ImagePath = destination;
            visual.Image.Source = LoadArtworkImage(destination);
            homeArtworkImagePath!.Text = Path.GetFileName(destination);
        }
        catch (Exception ex)
        {
            ToastMsg("Не удалось загрузить изображение: " + ex.Message);
        }
    }

    private static BitmapSource LoadArtworkImage(string path)
    {
        using var source = SixLabors.ImageSharp.Image.Load<Rgba32>(path);
        var pixels = new byte[source.Width * source.Height * 4];
        source.CopyPixelDataTo(pixels);
        for (var i = 0; i < pixels.Length; i += 4)
            (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
        var bitmap = BitmapSource.Create(source.Width, source.Height, 96, 96,
            PixelFormats.Bgra32, null, pixels, source.Width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private void ResetHomeArtworkSettings()
    {
        if (activeHomeArtworkId == null || !homeArtworkCards.TryGetValue(activeHomeArtworkId, out var visual)) return;
        visual.Settings.ImagePath = null;
        visual.Image.Source = (ArtworkBrush(visual.Id switch
        {
            "news-battle" or "mode-anarchy" or "mode-battle-royale" => "battle",
            "news-genetics" or "mode-mini-games" => "genetics",
            "news-winter" => "winter",
            _ => "laboratory"
        }) as ImageBrush)?.ImageSource;
        visual.Settings.ImageScale = 1.24;
        visual.Settings.ImageHoverScale = 1.0;
        visual.Settings.RestScale = 0.98;
        visual.Settings.HoverScale = 1.0;
        visual.Settings.ParallaxTravelFraction = 0.07;
        OpenHomeArtworkEditor(activeHomeArtworkId);
    }

    private void SaveHomeArtworkSettings()
    {
        if (activeHomeArtworkId == null) return;
        ApplyHomeArtworkSettings(activeHomeArtworkId);
        try
        {
            var directory = Path.GetDirectoryName(HomeArtworkSettingsFile)!;
            Directory.CreateDirectory(directory);
            File.WriteAllText(HomeArtworkSettingsFile, JsonSerializer.Serialize(homeArtworkSettings,
                new JsonSerializerOptions { WriteIndented = true }));
            ToastMsg("Настройки карточки сохранены.");
        }
        catch (Exception ex)
        {
            ToastMsg("Не удалось сохранить настройки: " + ex.Message);
        }
    }
}
