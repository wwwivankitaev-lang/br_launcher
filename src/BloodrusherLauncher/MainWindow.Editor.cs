#if DEVELOPER_BUILD
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using BloodrusherLauncher.Editor;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private readonly EditorConfigurationStore editorStore = new();
    private EditorConfiguration editorConfiguration = new();
    private readonly System.Collections.Generic.List<Border> editorCards = new();
    private Border? editorPanel;
    private TextBox? categoryInput, titleInput, descriptionInput;
    private Slider? imageScaleInput;
    private Border? editingCard;
    private TextBlock? editingCategory, editingTitle, editingDescription;
    private Image? editingImage;
    private string editingId = "";
    private string? pendingImagePath;
    private bool editorMode;

    private void InitializeVisualEditor()
    {
        editorConfiguration = editorStore.Load();
        if (SidebarAccountCard.Parent is DockPanel dock)
        {
            var toggle = new Button
            {
                Content = "✎  Режим редактирования",
                Height = 36,
                Margin = new Thickness(0, 0, 0, 8),
                Style = (Style)FindResource("SecondaryButtonStyle"),
                ToolTip = "Включить редактирование карточек интерфейса"
            };
            toggle.Click += (_, _) => SetEditorMode(!editorMode);
            dock.Children.Insert(Math.Max(0, dock.Children.IndexOf(SidebarAccountCard)), toggle);
            DockPanel.SetDock(toggle, Dock.Bottom);
        }

        editorPanel = BuildEditorPanel();
        editorPanel.Visibility = Visibility.Collapsed;
        editorPanel.HorizontalAlignment = HorizontalAlignment.Stretch;
        editorPanel.VerticalAlignment = VerticalAlignment.Bottom;
        editorPanel.Margin = new Thickness(250, 0, 18, 18);
        Panel.SetZIndex(editorPanel, 900);
        Root.Children.Add(editorPanel);
    }

    private Border BuildEditorPanel()
    {
        categoryInput = NewEditorInput();
        titleInput = NewEditorInput();
        descriptionInput = NewEditorInput();
        imageScaleInput = new Slider { Minimum = 0.85, Maximum = 2.0, Value = 1.03, Width = 180 };
        var fields = new UniformGrid { Columns = 3, Margin = new Thickness(0, 8, 0, 8) };
        fields.Children.Add(EditorField("Категория / подпись", categoryInput));
        fields.Children.Add(EditorField("Заголовок", titleInput));
        fields.Children.Add(EditorField("Описание", descriptionInput));

        var imageButton = new Button { Content = "Заменить изображение", Margin = new Thickness(0, 0, 8, 0) };
        imageButton.Click += (_, _) => ChooseEditorImage();
        var save = new Button { Content = "Сохранить", Margin = new Thickness(8, 0, 8, 0), MinWidth = 100 };
        save.Click += (_, _) => SaveEditorCard();
        var cancel = new Button { Content = "Отмена", MinWidth = 90 };
        cancel.Click += (_, _) => CloseEditorPanel(false);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        actions.Children.Add(imageButton);
        actions.Children.Add(new TextBlock { Text = "Масштаб изображения", Foreground = Brushes.Gainsboro, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 6, 0) });
        actions.Children.Add(imageScaleInput);
        actions.Children.Add(save);
        actions.Children.Add(cancel);

        var body = new StackPanel { Margin = new Thickness(16) };
        body.Children.Add(new TextBlock { Text = "РЕДАКТОР КАРТОЧКИ", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 11 });
        body.Children.Add(fields);
        body.Children.Add(actions);
        var panel = new Border
        {
            Background = (Brush)FindResource("ThemeDetailsBackground"),
            BorderBrush = (Brush)FindResource("ThemeDetailsBorder"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Child = body,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 20, ShadowDepth = 3, Opacity = .5 }
        };
        panel.SetResourceReference(Border.BackgroundProperty, "ThemeDetailsBackground");
        panel.SetResourceReference(Border.BorderBrushProperty, "ThemeDetailsBorder");
        return panel;
    }

    private static TextBox NewEditorInput()
    {
        var input = new TextBox
    {
        MinWidth = 150, Height = 32, Margin = new Thickness(0, 0, 10, 0),
        Padding = new Thickness(8, 5, 8, 5),
        Background = Brushes.Transparent,
        Foreground = Brushes.White,
        BorderBrush = Brushes.Gray,
        VerticalContentAlignment = VerticalAlignment.Center
    };
        input.SetResourceReference(Control.BackgroundProperty, "ThemeButtonBackground");
        input.SetResourceReference(Control.ForegroundProperty, "ThemePrimaryText");
        input.SetResourceReference(Control.BorderBrushProperty, "ThemeDetailsBorder");
        return input;
    }

    private static FrameworkElement EditorField(string label, TextBox input)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = label, Foreground = Brushes.Silver, FontSize = 9, Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(input);
        return panel;
    }

    private void SetEditorMode(bool enabled)
    {
        editorMode = enabled;
        foreach (var card in editorCards.ToArray())
            UpdateEditorCardButton(card);
        if (!enabled) CloseEditorPanel(false);
        ToastMsg(enabled ? "Режим редактирования включён." : "Режим редактирования выключен.");
    }

    private void RegisterArtworkCard(Border card, TextBlock? category, TextBlock title, TextBlock description, Image? image)
    {
        if (image == null) return;
        editorCards.Add(card);
        var edit = new Button
        {
            Content = "✎",
            Width = 30, Height = 30, Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(8),
            ToolTip = "Редактировать карточку",
            Visibility = editorMode ? Visibility.Visible : Visibility.Collapsed
        };
        Panel.SetZIndex(edit, 50);
        edit.Click += (_, e) => { e.Handled = true; OpenEditorForCard(card, category, title, description, image); };
        if (card.Child is Grid grid) grid.Children.Add(edit);
    }

    private void UpdateEditorCardButton(Border card)
    {
        if (card.Child is not Grid grid) return;
        foreach (var button in grid.Children.OfType<Button>().Where(x => x.ToolTip?.ToString() == "Редактировать карточку"))
            button.Visibility = editorMode ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OpenEditorForCard(Border card, TextBlock? category, TextBlock title, TextBlock description, Image image)
    {
        editingCard = card; editingCategory = category; editingTitle = title; editingDescription = description; editingImage = image;
        editingId = EditorConfigurationStore.CreateId(category?.Text ?? "", title.Text);
        pendingImagePath = null;
        var settings = editorConfiguration.Cards.TryGetValue(editingId, out var saved)
            ? saved
            : new EditorCardSettings { Id = editingId, Category = category?.Text ?? "", Title = title.Text, Description = description.Text };
        categoryInput!.Text = settings.Category;
        titleInput!.Text = settings.Title;
        descriptionInput!.Text = settings.Description;
        imageScaleInput!.Value = Math.Clamp(settings.ImageScale, imageScaleInput.Minimum, imageScaleInput.Maximum);
        editorPanel!.Visibility = Visibility.Visible;
    }

    private void ChooseEditorImage()
    {
        var dialog = new OpenFileDialog { Title = "Выберите изображение", Filter = "Изображения|*.png;*.jpg;*.jpeg;*.webp;*.bmp" };
        if (dialog.ShowDialog(this) != true) return;
        pendingImagePath = dialog.FileName;
        SetEditorImage(editingImage!, pendingImagePath);
    }

    private static void SetEditorImage(Image image, string path)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.UriSource = new Uri(path); bitmap.EndInit(); bitmap.Freeze();
        image.Source = bitmap;
    }

    private void SaveEditorCard()
    {
        if (editingCard == null || editingImage == null) return;
        if (editingCategory != null) editingCategory.Text = categoryInput!.Text;
        editingTitle!.Text = titleInput!.Text;
        editingDescription!.Text = descriptionInput!.Text;
        var settings = new EditorCardSettings
        {
            Id = editingId, Category = categoryInput!.Text, Title = titleInput!.Text,
            Description = descriptionInput!.Text, ImageScale = imageScaleInput!.Value
        };
        editingImage.RenderTransform = new ScaleTransform(settings.ImageScale, settings.ImageScale);
        if (pendingImagePath != null)
        {
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BloodrusherLauncher", "Artwork");
            Directory.CreateDirectory(directory);
            var destination = Path.Combine(directory, editingId + Path.GetExtension(pendingImagePath));
            File.Copy(pendingImagePath, destination, true);
            settings.ImagePath = destination;
            SetEditorImage(editingImage, destination);
        }
        else if (editorConfiguration.Cards.TryGetValue(editingId, out var previous))
            settings.ImagePath = previous.ImagePath;

        editorConfiguration.Cards[editingId] = settings;
        editorStore.Save(editorConfiguration);
        CloseEditorPanel(true);
        ToastMsg("Изменения карточки сохранены.");
    }

    private void CloseEditorPanel(bool keepChanges)
    {
        if (editorPanel != null) editorPanel.Visibility = Visibility.Collapsed;
        if (!keepChanges && editingCard != null && editorConfiguration.Cards.TryGetValue(editingId, out var saved))
        {
            if (editingCategory != null) editingCategory.Text = saved.Category;
            editingTitle!.Text = saved.Title; editingDescription!.Text = saved.Description;
            editingImage!.RenderTransform = new ScaleTransform(saved.ImageScale, saved.ImageScale);
            if (!string.IsNullOrWhiteSpace(saved.ImagePath) && File.Exists(saved.ImagePath))
                SetEditorImage(editingImage, saved.ImagePath);
        }
        editingCard = null; editingCategory = null; editingTitle = null; editingDescription = null; editingImage = null; editingId = ""; pendingImagePath = null;
    }

    private static Image? FindEditorImage(DependencyObject root)
    {
        if (root is Image image) return image;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var result = FindEditorImage(VisualTreeHelper.GetChild(root, i));
            if (result != null) return result;
        }
        return null;
    }
}
#endif
