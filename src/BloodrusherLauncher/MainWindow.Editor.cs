#if DEVELOPER_BUILD
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using Microsoft.Win32;
using BloodrusherLauncher.Editor;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private sealed class EditablePanel
    {
        public required Border Card { get; init; }
        public required string Id { get; set; }
        public required int Index { get; init; }
        public bool IsCarousel { get; init; }
        public bool IsDetails { get; init; }
        public bool IsButtonHost { get; init; }
        public bool IsSelectorHost { get; init; }
        public bool IsNewsCategoryCard { get; init; }
        public required List<TextBlock> Texts { get; set; }
        public required List<Image> Images { get; set; }
        public required List<Button> Buttons { get; set; }
        public bool HasCardHover { get; init; }
        public bool HasParallax { get; set; }
        public Button? EditButton { get; set; }
    }

    private readonly EditorConfigurationStore editorStore = new();
    private EditorConfiguration editorConfiguration = new();
    private readonly List<EditablePanel> editablePanels = new();
    private Border? editorPanel;
    private StackPanel? editorPanelBody;
    private Window? editorWindow;
    private bool editorWindowClosing;
    private EditablePanel? detailsEditablePanel;
    private EditablePanel? editing;
    private EditorCardSettings? originalSettings;
    private EditorCardSettings? workingSettings;
    private string? pendingImagePath;
    private List<ImageSource?> originalImageSources = new();
    private readonly Stack<EditorCardSettings> undoHistory = new();
    private readonly Stack<EditorCardSettings> redoHistory = new();
    private EditorCardSettings? lastAppliedSettings;
    private bool suppressHistory;
    private bool editorMode;
    private bool applyingEditorValues;
    private int nextPanelIndex;

    private void InitializeVisualEditor()
    {
        editorConfiguration = editorStore.Load();
        PreviewKeyDown += EditorKeyboard_PreviewKeyDown;

        if (SidebarAccountCard.Parent is DockPanel dock)
        {
            var toggle = new Button
            {
                Content = "✎  Режим редактирования",
                Height = 36,
                Margin = new Thickness(0, 0, 0, 8),
                Style = (Style)FindResource("SecondaryButtonStyle"),
                ToolTip = "Включить или выключить режим редактирования"
            };
            toggle.Click += (_, _) => SetEditorMode(!editorMode);
            dock.Children.Insert(Math.Max(0, dock.Children.IndexOf(SidebarAccountCard)), toggle);
            DockPanel.SetDock(toggle, Dock.Bottom);
        }

        editorPanel = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Padding = new Thickness(14),
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black, BlurRadius = 22, ShadowDepth = 3, Opacity = .55
            }
        };
        editorPanel.SetResourceReference(Border.BackgroundProperty, "ThemeDetailsBackground");
        editorPanel.SetResourceReference(Border.BorderBrushProperty, "ThemeDetailsBorder");
        editorPanelBody = new StackPanel();
        editorPanel.Child = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = editorPanelBody
        };
        // Do not create an owned WPF window until MainWindow has been shown.
        // WPF can reject Owner assignment during the startup constructor.
    }

    private void CreateEditorWindow()
    {
        if (editorWindow != null || editorPanel == null) return;

        var window = new Window
        {
            Title = "Bloodrusher — Редактор панелей",
            Width = 430,
            Height = 820,
            MinWidth = 380,
            MinHeight = 520,
            ResizeMode = ResizeMode.CanResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ShowInTaskbar = false
        };
        window.Resources.MergedDictionaries.Add(Resources);
        window.SetResourceReference(Control.BackgroundProperty, "ThemeDetailsBackground");
        window.Content = editorPanel;
        window.PreviewKeyDown += EditorKeyboard_PreviewKeyDown;
        window.Closing += (_, _) =>
        {
            if (!editorWindowClosing)
                CloseEditor(false, closeWindow: false);
        };
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(editorWindow, window))
                editorWindow = null;
            window.Content = null;
            if (editing != null)
                CloseEditor(false, closeWindow: false);
        };
        editorWindow = window;
    }

    private void RegisterEditablePanel(Border card, string? idOverride = null, bool isDetails = false)
    {
        if (editablePanels.Any(x => ReferenceEquals(x.Card, card))) return;
        PanelLayoutRuntime.MaterializeBackgroundImages(card);

        var index = nextPanelIndex++;
        var textBlocks = FindEditorChildren<TextBlock>(card)
            .Where(x => IsEditorElementVisible(x, card) && !IsInsideButton(x, card) && !string.IsNullOrWhiteSpace(x.Text)).ToList();
        var images = FindEditorChildren<Image>(card).Where(x => IsEditorElementVisible(x, card) && !IsInsideButton(x, card)).ToList();
        var buttons = FindEditorChildren<Button>(card)
            .Where(x => IsEditorElementVisible(x, card) && x.ToolTip?.ToString() != "Редактировать панель").ToList();
        var isCarousel = FindEditorChildren<FrameworkElement>(card).Any(x => x.Tag as string == "HomeCarousel");
        var stableKey = !string.IsNullOrWhiteSpace(idOverride)
            ? idOverride
            : !string.IsNullOrWhiteSpace(card.Uid) ? card.Uid : "panel";
        var hasStableKey = !string.IsNullOrWhiteSpace(idOverride) || !string.IsNullOrWhiteSpace(card.Uid);
        var id = isCarousel
            ? EditorConfigurationStore.CreateId(activePage, "carousel-" + homeSlideIndex, 0)
            : EditorConfigurationStore.CreateId(activePage, stableKey, isDetails || hasStableKey ? 0 : index);
        var registration = new EditablePanel
        {
            Card = card, Id = id, Index = index, IsCarousel = isCarousel, IsDetails = isDetails,
            IsButtonHost = card.Tag as string == "PlayButtonHost",
            IsSelectorHost = card.Tag as string == "CharacterDropdownHost",
            IsNewsCategoryCard = card.Uid.StartsWith("news-card:", StringComparison.Ordinal),
            Texts = textBlocks, Images = images, Buttons = buttons,
            HasCardHover = card.RenderTransform is ScaleTransform ||
                (card.RenderTransform is TransformGroup transformGroup && transformGroup.Children.OfType<ScaleTransform>().Any()),
            HasParallax = FindEditorChildren<FrameworkElement>(card).Any(x => IsEditorElementVisible(x, card) && x.Tag as string == "ParallaxVisual")
        };
        foreach (var button in buttons)
            InteractionEffects.AttachScaleHover(button);

        if (card.Child is not Grid grid)
        {
            var content = card.Child;
            grid = new Grid();
            card.Child = grid;
            if (content != null) grid.Children.Add(content);
        }

        var edit = new Button
        {
            Content = "✎",
            Width = 30,
            Height = 30,
            MinWidth = 30,
            Padding = new Thickness(0),
            Margin = isDetails ? new Thickness(7, 40, 7, 0) : new Thickness(7),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Style = (Style)FindResource("SecondaryButtonStyle"),
            ToolTip = "Редактировать панель",
            Visibility = editorMode ? Visibility.Visible : Visibility.Collapsed
        };
        Panel.SetZIndex(edit, 100);
        edit.Click += (_, e) =>
        {
            e.Handled = true;
            OpenEditor(registration);
        };
        grid.Children.Add(edit);
        registration.EditButton = edit;
        editablePanels.Add(registration);

        if (editorConfiguration.Cards.TryGetValue(id, out var saved))
        {
            ApplySettings(registration, saved);
            var savedImagePath = editorStore.ResolveImagePath(saved.ImagePath);
            if (!string.IsNullOrWhiteSpace(savedImagePath) && File.Exists(savedImagePath) && registration.Images.FirstOrDefault() is Image savedImage)
                SetEditorImage(savedImage, savedImagePath);
        }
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

    private static bool IsEditorElementVisible(DependencyObject element, DependencyObject root)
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

    private static IEnumerable<T> FindEditorChildren<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match) yield return match;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
            foreach (var child in FindEditorChildren<T>(VisualTreeHelper.GetChild(root, i)))
                yield return child;
    }

    private void RegisterPagePanels()
    {
        PanelLayoutRuntime.MaterializeBackgroundImages(PageContent);
        foreach (var border in FindEditorChildren<Border>(PageContent)
            .Where(PanelLayoutRuntime.IsEditablePanelCandidate).ToList())
            RegisterEditablePanel(border);
    }

    private void SetEditorMode(bool enabled)
    {
        editorMode = enabled;
        foreach (var item in editablePanels)
            if (item.EditButton != null)
                item.EditButton.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;

        if (!enabled) CloseEditor(false);
        else if (detailsOpen) RegisterDetailsPanel();
        ToastMsg(enabled ? "Режим редактирования включён." : "Режим редактирования выключен.");
    }

    private void RegisterDetailsPanel()
    {
        if (!detailsOpen) return;

        var id = EditorConfigurationStore.CreateId(activePage, "details:" + detailsItemKey, 0);
        if (detailsEditablePanel == null || !editablePanels.Contains(detailsEditablePanel))
        {
            RegisterEditablePanel(DetailsPane, "details:" + detailsItemKey, isDetails: true);
            detailsEditablePanel = editablePanels.LastOrDefault(x => ReferenceEquals(x.Card, DetailsPane));
            return;
        }

        if (editing?.IsDetails == true && editing.Id != id)
            CloseEditor(false);

        var panel = detailsEditablePanel;
        panel.Id = id;
        RefreshPanelTargets(panel);
        panel.EditButton!.Visibility = editorMode ? Visibility.Visible : Visibility.Collapsed;

        var settings = editorConfiguration.Cards.TryGetValue(id, out var saved)
            ? CloneSettings(saved)
            : CreateDefaultSettings(panel);
        ApplySettings(panel, settings);
    }

    private EditorCardSettings CreateDefaultSettings(EditablePanel panel)
    {
        var settings = new EditorCardSettings { Id = panel.Id };
        settings.Texts = panel.Texts.Select(x => new EditorTextSettings { Text = x.Text }).ToList();
        settings.Buttons = panel.Buttons.Select(x => new EditorButtonSettings
        {
            Text = x.Content?.ToString() ?? "",
            Width = double.IsNaN(x.Width) ? 0 : x.Width,
            Height = double.IsNaN(x.Height) ? 0 : x.Height
        }).ToList();
        if (panel.Images.FirstOrDefault()?.RenderTransform is ScaleTransform scale)
            settings.ImageScale = scale.ScaleX;
        return settings;
    }

    private static EditorCardSettings CloneSettings(EditorCardSettings source)
        => System.Text.Json.JsonSerializer.Deserialize<EditorCardSettings>(
            System.Text.Json.JsonSerializer.Serialize(source)) ?? new EditorCardSettings { Id = source.Id };

    private void OpenEditor(EditablePanel panel)
    {
        if (editing != null) CloseEditor(false);
        RefreshPanelTargets(panel);
        if (panel.IsCarousel)
            panel.Id = EditorConfigurationStore.CreateId(activePage, "carousel-" + homeSlideIndex, 0);
        editing = panel;
        originalSettings = editorConfiguration.Cards.TryGetValue(panel.Id, out var saved)
            ? CloneSettings(saved)
            : CreateDefaultSettings(panel);
        workingSettings = CloneSettings(originalSettings);
        lastAppliedSettings = CloneSettings(workingSettings);
        undoHistory.Clear();
        redoHistory.Clear();
        pendingImagePath = null;
        originalImageSources = panel.Images.Select(x => (ImageSource?)x.Source).ToList();
        BuildEditorControls(panel);
        ApplySettings(panel, workingSettings);
        if (panel.IsCarousel)
        {
            carouselEditingLocked = true;
            ActiveHomePageView()?.StopAutoplay();
        }
        CreateEditorWindow();
        editorWindow!.Title = $"Bloodrusher — Редактор: {activePage}";
        if (!editorWindow.IsVisible) editorWindow.Show();
        editorWindow.Activate();
    }

    private void RefreshPanelTargets(EditablePanel panel)
    {
        panel.Texts = FindEditorChildren<TextBlock>(panel.Card)
            .Where(x => IsEditorElementVisible(x, panel.Card) && !IsInsideButton(x, panel.Card) && !string.IsNullOrWhiteSpace(x.Text)).ToList();
        panel.Images = FindEditorChildren<Image>(panel.Card).Where(x => IsEditorElementVisible(x, panel.Card) && !IsInsideButton(x, panel.Card)).ToList();
        panel.Buttons = FindEditorChildren<Button>(panel.Card)
            .Where(x => IsEditorElementVisible(x, panel.Card) && x.ToolTip?.ToString() != "Редактировать панель").ToList();
        panel.HasParallax = FindEditorChildren<FrameworkElement>(panel.Card)
            .Any(x => IsEditorElementVisible(x, panel.Card) && x.Tag as string == "ParallaxVisual");
    }

    private void ApplySavedCarouselSlideSettings()
    {
        var panel = editablePanels.FirstOrDefault(x => x.IsCarousel);
        if (panel == null) return;
        RefreshPanelTargets(panel);
        panel.Id = EditorConfigurationStore.CreateId("Главная", "carousel-" + homeSlideIndex, 0);
        if (editorConfiguration.Cards.TryGetValue(panel.Id, out var saved))
        {
            ApplySettings(panel, saved);
            var imagePath = editorStore.ResolveImagePath(saved.ImagePath);
            if (!string.IsNullOrWhiteSpace(imagePath) && File.Exists(imagePath) && panel.Images.FirstOrDefault() is Image image)
                SetEditorImage(image, imagePath);
        }
        else
            ApplySettings(panel, CreateCarouselDefaultSettings(panel));
    }

    private EditorCardSettings CreateCarouselDefaultSettings(EditablePanel panel)
    {
        var settings = new EditorCardSettings
        {
            Id = panel.Id,
            ImageScale = ResponsiveMetrics.ArtworkScale,
            ImageHoverScale = ResponsiveMetrics.ArtworkHoverScale
        };
        settings.Texts = panel.Texts.Select(x => new EditorTextSettings { Text = x.Text }).ToList();
        settings.Buttons = panel.Buttons.Select(x => new EditorButtonSettings
        {
            Text = x.Content?.ToString() ?? "",
            RestScale = .98,
            HoverScale = 1.0
        }).ToList();
        return settings;
    }

    private void BuildEditorControls(EditablePanel panel)
    {
        var body = editorPanelBody!;
        var settings = workingSettings ?? throw new InvalidOperationException("Настройки редактора не инициализированы.");
        body.Children.Clear();
        body.Children.Add(EditorHeading(panel.IsButtonHost ? "РЕДАКТОР КНОПКИ «ИГРАТЬ»" : "РЕДАКТОР ПАНЕЛИ"));

        if (!panel.IsButtonHost)
        {
            if (!panel.IsDetails && !panel.IsSelectorHost && !panel.IsNewsCategoryCard)
            {
                AddSlider(body, "Положение панели · влево / вправо", -300, 300, settings.PanelX,
                    v => { settings.PanelX = v; ApplySettings(panel, settings); });
                AddSlider(body, "Положение панели · вверх / вниз", -300, 300, settings.PanelY,
                    v => { settings.PanelY = v; ApplySettings(panel, settings); });
            }
            if (!panel.IsNewsCategoryCard)
            {
                var widthLabel = panel.IsSelectorHost ? "Ширина закрытого списка" : "Ширина панели (0 — авто)";
                var heightLabel = panel.IsSelectorHost ? "Высота закрытого списка" : "Высота панели (0 — авто)";
                var minimumWidth = panel.IsSelectorHost
                    ? string.Equals(panel.Card.Uid, "home-character-selector", StringComparison.Ordinal) ? 220 : 180
                    : 0;
                AddSlider(body, widthLabel, minimumWidth, Math.Max(1600, panel.Card.ActualWidth * 2),
                    settings.PanelWidth > 0 ? Math.Max(minimumWidth, settings.PanelWidth)
                        : Math.Max(minimumWidth, panel.Card.ActualWidth),
                    v => { settings.PanelWidth = v; ApplySettings(panel, settings); });
                AddSlider(body, heightLabel, 0, Math.Max(1000, panel.Card.ActualHeight * 2),
                    settings.PanelHeight > 0 ? settings.PanelHeight : panel.Card.ActualHeight,
                    v => { settings.PanelHeight = v; ApplySettings(panel, settings); });
            }
        }

        if (!panel.IsButtonHost && !panel.IsSelectorHost && !panel.IsNewsCategoryCard && panel.HasCardHover)
        {
            AddSlider(body, "Размер панели без наведения", .80, 1.10, settings.CardRestScale,
                v => { settings.CardRestScale = v; ApplySettings(panel, settings); });
            AddSlider(body, "Размер панели при наведении", .85, 1.20, settings.CardHoverScale,
                v => { settings.CardHoverScale = v; ApplySettings(panel, settings); });
        }
        if (panel.Images.Count > 0)
        {
            body.Children.Add(EditorHeading("ИЗОБРАЖЕНИЕ"));
            if (panel.HasParallax)
                AddSlider(body, "Сила параллакса", 0, 1, settings.ParallaxStrength,
                    v => { settings.ParallaxStrength = v; ApplySettings(panel, settings); });
            var imageButton = EditorButton("Заменить изображение", ChooseEditorImage);
            body.Children.Add(imageButton);
            AddSlider(body, "Начальный масштаб изображения", .80, 2.0, settings.ImageScale,
                v => { settings.ImageScale = v; ApplySettings(panel, settings); });
            if (panel.HasParallax)
                AddSlider(body, "Увеличение изображения при наведении", 1.0, 1.30, settings.ImageHoverScale,
                    v => { settings.ImageHoverScale = v; ApplySettings(panel, settings); });
            AddSlider(body, "Сдвиг изображения · влево / вправо", -250, 250, settings.ImageX,
                v => { settings.ImageX = v; ApplySettings(panel, settings); });
            AddSlider(body, "Сдвиг изображения · вверх / вниз", -250, 250, settings.ImageY,
                v => { settings.ImageY = v; ApplySettings(panel, settings); });
        }

        for (var i = 0; i < panel.Texts.Count; i++)
        {
            var index = i;
            var text = panel.Texts[i];
            body.Children.Add(EditorHeading(panel.IsCarousel
                ? (index == 0 ? "СОБЫТИЕ" : index == 1 ? "ЗАГОЛОВОК" : index == 2 ? "ПОДЗАГОЛОВОК" : index == 3 ? "ТЕКСТОВОЕ ОПИСАНИЕ" : "СЧЁТЧИК")
                : activePage == "Новости" && panel.Images.Count > 0
                    ? (index == 0 ? "СОБЫТИЕ" : index == 1 ? "ЗАГОЛОВОК" : index == 2 ? "ТЕКСТОВОЕ ОПИСАНИЕ" : $"ТЕКСТ {index + 1}")
                    : $"ТЕКСТ {index + 1}"));
            var input = new TextBox
            {
                Text = settings.Texts.ElementAtOrDefault(index)?.Text ?? text.Text,
                MinHeight = 30,
                Margin = new Thickness(0, 3, 0, 5),
                Padding = new Thickness(8, 5, 8, 5)
            };
            input.SetResourceReference(Control.BackgroundProperty, "ThemeButtonBackground");
            input.SetResourceReference(Control.ForegroundProperty, "ThemePrimaryText");
            input.SetResourceReference(Control.BorderBrushProperty, "ThemeDetailsBorder");
            input.TextChanged += (_, _) =>
            {
                if (applyingEditorValues || settings == null) return;
                EnsureTextSettings(settings, panel);
                settings.Texts[index].Text = input.Text;
                ApplySettings(panel, settings);
            };
            body.Children.Add(input);
            var item = settings.Texts.ElementAtOrDefault(index) ?? new EditorTextSettings { Text = text.Text };
            AddSlider(body, "Смещение текста · влево / вправо", -250, 250, item.X,
                v => { EnsureTextSettings(settings, panel); settings.Texts[index].X = v; ApplySettings(panel, settings); });
            AddSlider(body, "Смещение текста · вверх / вниз", -250, 250, item.Y,
                v => { EnsureTextSettings(settings, panel); settings.Texts[index].Y = v; ApplySettings(panel, settings); });
            AddSlider(body, "Масштаб текста", .50, 2.00, item.Scale,
                v => { EnsureTextSettings(settings, panel); settings.Texts[index].Scale = v; ApplySettings(panel, settings); });
        }

        for (var i = 0; i < panel.Buttons.Count; i++)
        {
            var index = i;
            var button = panel.Buttons[i];
            var setting = settings.Buttons.ElementAtOrDefault(index) ?? new EditorButtonSettings { Text = button.Content?.ToString() ?? "" };
            body.Children.Add(EditorHeading($"КНОПКА {index + 1}"));
            var input = new TextBox { Text = setting.Text, MinHeight = 30, Margin = new Thickness(0, 3, 0, 5), Padding = new Thickness(8, 5, 8, 5) };
            input.SetResourceReference(Control.BackgroundProperty, "ThemeButtonBackground");
            input.SetResourceReference(Control.ForegroundProperty, "ThemePrimaryText");
            input.SetResourceReference(Control.BorderBrushProperty, "ThemeDetailsBorder");
            input.TextChanged += (_, _) =>
            {
                if (applyingEditorValues || settings == null) return;
                EnsureButtonSettings(settings, panel);
                settings.Buttons[index].Text = input.Text;
                ApplySettings(panel, settings);
            };
            body.Children.Add(input);
            AddSlider(body, "Ширина кнопки", 0, 600, setting.Width,
                v => { EnsureButtonSettings(settings, panel); settings.Buttons[index].Width = v; ApplySettings(panel, settings); });
            AddSlider(body, "Высота кнопки", 0, 160, setting.Height,
                v => { EnsureButtonSettings(settings, panel); settings.Buttons[index].Height = v; ApplySettings(panel, settings); });
            AddSlider(body, "Положение кнопки · влево / вправо", -250, 250, setting.X,
                v => { EnsureButtonSettings(settings, panel); settings.Buttons[index].X = v; ApplySettings(panel, settings); });
            AddSlider(body, "Положение кнопки · вверх / вниз", -250, 250, setting.Y,
                v => { EnsureButtonSettings(settings, panel); settings.Buttons[index].Y = v; ApplySettings(panel, settings); });
            AddSlider(body, "Размер кнопки без наведения", .80, 1.20, setting.RestScale,
                v => { EnsureButtonSettings(settings, panel); settings.Buttons[index].RestScale = v; ApplySettings(panel, settings); });
            AddSlider(body, "Увеличение кнопки при наведении", 1, 1.30, setting.HoverScale,
                v => { EnsureButtonSettings(settings, panel); settings.Buttons[index].HoverScale = v; ApplySettings(panel, settings); });
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        actions.Children.Add(EditorButton("Сохранить", SaveEditor));
        actions.Children.Add(EditorButton("Отмена", () => CloseEditor(false)));
        body.Children.Add(actions);
    }

    private static void EnsureTextSettings(EditorCardSettings settings, EditablePanel panel)
    {
        while (settings.Texts.Count < panel.Texts.Count)
            settings.Texts.Add(new EditorTextSettings { Text = panel.Texts[settings.Texts.Count].Text });
    }

    private static void EnsureButtonSettings(EditorCardSettings settings, EditablePanel panel)
    {
        while (settings.Buttons.Count < panel.Buttons.Count)
            settings.Buttons.Add(new EditorButtonSettings { Text = panel.Buttons[settings.Buttons.Count].Content?.ToString() ?? "" });
    }

    private TextBlock EditorHeading(string text)
    {
        var heading = new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 9, 0, 4) };
        heading.SetResourceReference(TextBlock.ForegroundProperty, "ThemePrimaryText");
        return heading;
    }

    private Button EditorButton(string text, Action action)
    {
        var button = new Button
        {
            Content = text, MinWidth = 100, MinHeight = 30,
            Margin = new Thickness(0, 0, 8, 0),
            Style = (Style)FindResource("SecondaryButtonStyle")
        };
        button.Click += (_, _) => action();
        return button;
    }

    private void AddSlider(Panel parent, string label, double min, double max, double value, Action<double> changed)
    {
        var section = new StackPanel { Margin = new Thickness(0, 3, 0, 2) };
        var header = new DockPanel();
        var caption = new TextBlock { Text = label, FontSize = 9 };
        caption.SetResourceReference(TextBlock.ForegroundProperty, "ThemeSecondaryText");
        var amount = new TextBlock { Text = value.ToString("0.##"), FontSize = 9, HorizontalAlignment = HorizontalAlignment.Right };
        amount.SetResourceReference(TextBlock.ForegroundProperty, "ThemePrimaryText");
        DockPanel.SetDock(amount, Dock.Right);
        header.Children.Add(amount); header.Children.Add(caption);
        var slider = new Slider { Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max), TickFrequency = (max - min) / 100, IsSnapToTickEnabled = false, MinWidth = 240 };
        slider.SetResourceReference(Control.ForegroundProperty, "ThemePrimaryText");
        slider.ValueChanged += (_, e) =>
        {
            amount.Text = e.NewValue.ToString("0.##");
            if (!applyingEditorValues) changed(e.NewValue);
        };
        section.Children.Add(header); section.Children.Add(slider);
        parent.Children.Add(section);
    }

    private void ChooseEditorImage()
    {
        if (editing?.Images.FirstOrDefault() is not Image image) return;
        var dialog = new OpenFileDialog { Title = "Выберите изображение", Filter = "Изображения|*.png;*.jpg;*.jpeg;*.webp;*.bmp" };
        if (dialog.ShowDialog(this) != true) return;
        pendingImagePath = dialog.FileName;
        SetEditorImage(image, pendingImagePath);
    }

    private static void SetEditorImage(Image image, string path)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(path);
        bitmap.EndInit();
        bitmap.Freeze();
        image.Source = bitmap;
    }

    private void ApplySettings(EditablePanel panel, EditorCardSettings settings)
    {
        if (!suppressHistory && editing != null && ReferenceEquals(editing, panel) && workingSettings != null && lastAppliedSettings != null)
        {
            var next = System.Text.Json.JsonSerializer.Serialize(workingSettings);
            var previous = System.Text.Json.JsonSerializer.Serialize(lastAppliedSettings);
            if (!string.Equals(next, previous, StringComparison.Ordinal))
            {
                undoHistory.Push(CloneSettings(lastAppliedSettings));
                while (undoHistory.Count > 10)
                {
                    var retained = undoHistory.Reverse().TakeLast(10).ToArray();
                    undoHistory.Clear();
                    foreach (var item in retained) undoHistory.Push(item);
                }
                redoHistory.Clear();
                lastAppliedSettings = CloneSettings(workingSettings);
            }
        }
        applyingEditorValues = true;
        try
        {
            if (panel.IsSelectorHost)
            {
                var selector = activePage == "Главная"
                    ? homeCharacterSelector
                    : profileWorkspace.Selector;
                selector.SetHeaderSize(settings.PanelWidth, settings.PanelHeight);
            }
            else if (!panel.IsButtonHost && !panel.IsSelectorHost)
            {
                panel.Card.Width = panel.IsNewsCategoryCard || settings.PanelWidth <= 0
                    ? double.NaN : settings.PanelWidth;
                panel.Card.Height = panel.IsNewsCategoryCard
                    ? double.NaN
                    : settings.PanelHeight > 0
                        ? settings.PanelHeight
                        : panel.Card.Name == "NewsHeroPanel" ? 312 : double.NaN;
            }
            if (panel.IsDetails)
            {
                detailsColumnExpandedWidth = settings.PanelWidth > 0
                    ? settings.PanelWidth + DetailsPane.Margin.Left
                    : DefaultDetailsColumnExpandedWidth;
                if (detailsOpen && !detailsOpening)
                    DetailsColumn.Width = new GridLength(detailsColumnExpandedWidth, GridUnitType.Pixel);
            }
            else if (!panel.IsButtonHost)
            {
                var cardTransform = panel.Card.RenderTransform as TransformGroup;
                if (cardTransform == null)
                {
                    cardTransform = new TransformGroup();
                    if (panel.Card.RenderTransform is ScaleTransform existingScale)
                        cardTransform.Children.Add(existingScale);
                    cardTransform.Children.Add(new TranslateTransform());
                    panel.Card.RenderTransform = cardTransform;
                }
                if (cardTransform.Children.OfType<TranslateTransform>().FirstOrDefault() is TranslateTransform panelOffset)
                {
                    panelOffset.X = panel.IsNewsCategoryCard ? 0 : settings.PanelX;
                    panelOffset.Y = panel.IsNewsCategoryCard ? 0 : settings.PanelY;
                }
                panel.Card.RenderTransformOrigin = new Point(.5, .5);
                InteractionEffects.SetCardHoverScales(
                    panel.Card,
                    panel.IsNewsCategoryCard ? .98 : settings.CardRestScale,
                    panel.IsNewsCategoryCard ? 1.0 : settings.CardHoverScale);
                InteractionEffects.SetCardParallaxStrength(panel.Card, settings.ParallaxStrength / ResponsiveMetrics.ParallaxStrength);
                InteractionEffects.SetCardArtworkScales(panel.Card, settings.ImageScale, settings.ImageHoverScale);
            }

            for (var i = 0; i < panel.Texts.Count; i++)
            {
                var item = settings.Texts.ElementAtOrDefault(i);
                if (item == null) continue;
                panel.Texts[i].Text = item.Text;
                PanelLayoutRuntime.ApplyTextSettings(panel.Texts[i], item);
            }

            for (var i = 0; i < panel.Images.Count; i++)
            {
                var image = panel.Images[i];
                if (image.RenderTransform is ScaleTransform scale)
                {
                    scale.ScaleX = settings.ImageScale;
                    scale.ScaleY = settings.ImageScale;
                }
                image.Margin = new Thickness(settings.ImageX, settings.ImageY, -settings.ImageX, -settings.ImageY);
            }

            for (var i = 0; i < panel.Buttons.Count; i++)
            {
                var button = panel.Buttons[i];
                var item = settings.Buttons.ElementAtOrDefault(i);
                if (item == null) continue;
                button.Content = item.Text;
                button.Width = item.Width > 0 ? item.Width : double.NaN;
                button.Height = item.Height > 0 ? item.Height : double.NaN;
                button.RenderTransformOrigin = new Point(.5, .5);
                if (button.RenderTransform is not TransformGroup group)
                {
                    var oldScale = button.RenderTransform as ScaleTransform ?? new ScaleTransform(1, 1);
                    group = new TransformGroup();
                    group.Children.Add(oldScale);
                    group.Children.Add(new TranslateTransform());
                    button.RenderTransform = group;
                }
                var translate = group.Children.OfType<TranslateTransform>().FirstOrDefault();
                if (translate != null) { translate.X = item.X; translate.Y = item.Y; }
                InteractionEffects.SetButtonHoverScales(button, item.RestScale, item.HoverScale);
            }
        }
        finally { applyingEditorValues = false; }
    }

    private void EditorKeyboard_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (editing == null || workingSettings == null) return;
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
        if (e.Key == Key.Z)
        {
            UndoEditorChange();
            e.Handled = true;
        }
        else if (e.Key == Key.Y)
        {
            RedoEditorChange();
            e.Handled = true;
        }
    }

    private void UndoEditorChange()
    {
        if (editing == null || workingSettings == null || undoHistory.Count == 0) return;
        redoHistory.Push(CloneSettings(workingSettings));
        workingSettings = undoHistory.Pop();
        ApplyHistorySnapshot();
    }

    private void RedoEditorChange()
    {
        if (editing == null || workingSettings == null || redoHistory.Count == 0) return;
        undoHistory.Push(CloneSettings(workingSettings));
        while (undoHistory.Count > 10)
        {
            var retained = undoHistory.Reverse().TakeLast(10).ToArray();
            undoHistory.Clear();
            foreach (var item in retained) undoHistory.Push(item);
        }
        workingSettings = redoHistory.Pop();
        ApplyHistorySnapshot();
    }

    private void ApplyHistorySnapshot()
    {
        if (editing == null || workingSettings == null) return;
        suppressHistory = true;
        try
        {
            BuildEditorControls(editing);
            ApplySettings(editing, workingSettings);
            lastAppliedSettings = CloneSettings(workingSettings);
        }
        finally { suppressHistory = false; }
    }

    private void SaveEditor()
    {
        if (editing == null || workingSettings == null) return;
        if (pendingImagePath != null && editing.Images.FirstOrDefault() is Image image)
        {
            var directory = Path.Combine(editorStore.AssetDirectory, "Artwork");
            Directory.CreateDirectory(directory);
            var extension = Path.GetExtension(pendingImagePath);
            string destination;
            if (string.Equals(extension, ".webp", StringComparison.OrdinalIgnoreCase))
            {
                destination = Path.Combine(directory, editing.Id + ".png");
                using var decoded = SkiaSharp.SKBitmap.Decode(pendingImagePath)
                    ?? throw new InvalidDataException("Не удалось прочитать выбранное изображение WebP.");
                using var encoded = SkiaSharp.SKImage.FromBitmap(decoded)
                    .Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
                using var output = File.Create(destination);
                encoded.SaveTo(output);
            }
            else
            {
                destination = Path.Combine(directory, editing.Id + extension);
                File.Copy(pendingImagePath, destination, true);
            }
            workingSettings.ImagePath = "Artwork/" + Path.GetFileName(destination);
            SetEditorImage(image, destination);
        }
        else if (editorConfiguration.Cards.TryGetValue(editing.Id, out var previous))
            workingSettings.ImagePath = previous.ImagePath;

        editorConfiguration.Cards[editing.Id] = CloneSettings(workingSettings);
        editorStore.Save(editorConfiguration);
        CloseEditor(true);
        ToastMsg("Настройки панели сохранены.");
    }

    private void CloseEditor(bool keepChanges) => CloseEditor(keepChanges, closeWindow: true);

    private void CloseEditor(bool keepChanges, bool closeWindow)
    {
        if (editing != null && !keepChanges && originalSettings != null)
            ApplySettings(editing, originalSettings);
        if (editing != null && !keepChanges)
        {
            var path = editorStore.ResolveImagePath(originalSettings?.ImagePath);
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path) && editing.Images.FirstOrDefault() is Image savedImage)
                SetEditorImage(savedImage, path);
            else
                for (var i = 0; i < editing.Images.Count && i < originalImageSources.Count; i++)
                    editing.Images[i].Source = originalImageSources[i];
        }

        editing = null;
        originalSettings = null;
        workingSettings = null;
        lastAppliedSettings = null;
        undoHistory.Clear();
        redoHistory.Clear();
        pendingImagePath = null;
        originalImageSources.Clear();

        if (carouselEditingLocked)
        {
            carouselEditingLocked = false;
            if (!isClosing && activePage == "Главная")
            {
                ActiveHomePageView()?.StopAutoplay();
                ActiveHomePageView()?.StartAutoplay();
            }
        }

        if (closeWindow && editorWindow != null)
        {
            var window = editorWindow;
            editorWindow = null;
            editorWindowClosing = true;
            if (window.IsVisible) window.Close();
            window.Content = null;
            editorWindowClosing = false;
        }
    }
}
#endif
