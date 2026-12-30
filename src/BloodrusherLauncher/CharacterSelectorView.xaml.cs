using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Bloodrusher.Application.Characters;
using Bloodrusher.Core.Characters;

namespace BloodrusherLauncher;

/// <summary>
/// Reusable WPF presentation component for selecting and managing local
/// Minecraft characters. The control owns its visuals and transient interaction
/// state; character data remains in the shared application service.
/// </summary>
public partial class CharacterSelectorView : UserControl
{
    private readonly ICharacterService characterService;
    private readonly CharacterSelectorViewModel viewModel;
    private readonly string defaultSkinBase64;
    private readonly Dictionary<string, BitmapSource> headCache = new(StringComparer.Ordinal);

    private Brush cardBrush = CreateBrush("#FF211019");
    private Brush mutedBrush = CreateBrush("#FFD29AA5");
    private Brush accentBrush = CreateBrush("#FFFF2948");
    private Brush lineBrush = CreateBrush("#FF762039");

    private Style? secondaryButtonStyle;
    private bool includeSkinUpload;
    private bool homePlacement;
    private bool isWindowHooked;
    private Button? skinUploadButton;
    private Border? selectorPanel;
    private Border? selectorHeader;
    private Canvas? selectorOverlay;
    private StackPanel? expandedContentHost;
    private TextBox? nameInput;
    private Window? hookedWindow;
    private double selectorHeight = 44;
    private bool isDisposed;

    public CharacterSelectorView(
        ICharacterService characterService,
        CharacterSelectorViewModel viewModel,
        string defaultSkinBase64)
    {
        this.characterService = characterService ?? throw new ArgumentNullException(nameof(characterService));
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        this.defaultSkinBase64 = defaultSkinBase64 ?? throw new ArgumentNullException(nameof(defaultSkinBase64));

        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        this.characterService.StateChanged += OnCharacterServiceStateChanged;
    }

    public event EventHandler? SkinUploadRequested;

    public event Action<string>? NotificationRequested;

    public double SelectorHeight
    {
        get => selectorHeight;
        set
        {
            selectorHeight = Math.Clamp(value, 40, 120);
            if (selectorOverlay is not null)
                selectorOverlay.Height = selectorHeight;
            if (selectorHeader is not null)
            {
                selectorHeader.Height = selectorHeight;
                selectorHeader.Padding = selectorHeight >= 60
                    ? new Thickness(12, 8, 12, 8)
                    : new Thickness(10, 5, 10, 5);
            }

            if (selectorPanel is not null)
                selectorPanel.Width = selectorOverlay?.ActualWidth ?? selectorPanel.Width;

            RefreshCharacterControls();
        }
    }

    public void Configure(
        bool showSkinUpload,
        bool isHomePlacement,
        double initialHeight,
        Style? buttonStyle)
    {
        includeSkinUpload = showSkinUpload;
        homePlacement = isHomePlacement;
        secondaryButtonStyle = buttonStyle;
        selectorHeight = Math.Clamp(initialHeight, 40, 120);

        Margin = homePlacement ? new Thickness(0) : new Thickness(0, 12, 0, 0);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;

        LayoutRoot.Children.Clear();
        selectorPanel = null;
        selectorHeader = null;
        selectorOverlay = null;
        expandedContentHost = null;
        skinUploadButton = null;
        nameInput = null;

        var actions = new Grid
        {
            ClipToBounds = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        actions.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        actions.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(1, GridUnitType.Star)
        });

        if (includeSkinUpload)
        {
            actions.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1.12, GridUnitType.Star)
            });

            skinUploadButton = CreateButton("↑   Загрузить скин", (_, _) =>
                SkinUploadRequested?.Invoke(this, EventArgs.Empty));
            skinUploadButton.Height = 44;
            skinUploadButton.MinHeight = 44;
            skinUploadButton.Margin = new Thickness(0, 0, 6, 0);
            skinUploadButton.FontSize = 11;
            skinUploadButton.VerticalAlignment = VerticalAlignment.Top;
            actions.Children.Add(skinUploadButton);
        }

        CreateSelectorSurface(actions);
        LayoutRoot.Children.Add(actions);
        RefreshCharacterControls();
    }

    public void ApplyTheme(Brush card, Brush muted, Brush accent, Brush line)
    {
        cardBrush = card ?? throw new ArgumentNullException(nameof(card));
        mutedBrush = muted ?? throw new ArgumentNullException(nameof(muted));
        accentBrush = accent ?? throw new ArgumentNullException(nameof(accent));
        lineBrush = line ?? throw new ArgumentNullException(nameof(line));
        RefreshCharacterControls();
    }

    public void SetSelectorHeight(double height)
        => SelectorHeight = height;

    /// <summary>
    /// Applies persisted editor dimensions to the closed selector header
    /// without exposing the internal Border to the host window.
    /// </summary>
    public void SetHeaderSize(double width, double height)
    {
        if (selectorHeader is null)
            return;

        selectorHeader.MinWidth = homePlacement ? 220 : 180;
        selectorHeader.Width = width > 0
            ? Math.Max(selectorHeader.MinWidth, width)
            : double.NaN;
        selectorHeader.Height = height > 0 ? height : SelectorHeight;
    }

    public void ResetForNavigation()
    {
        viewModel.ResetForNavigation();
        nameInput = null;
        RefreshCharacterControls();
    }

    private void CreateSelectorSurface(Grid actions)
    {
        selectorPanel = new Border
        {
            Tag = "CharacterDropdownHost",
            Uid = homePlacement ? "home-character-selector" : "profile-character-selector",
            Background = cardBrush,
            BorderBrush = lineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Margin = homePlacement ? new Thickness(0) : new Thickness(6, 0, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            ClipToBounds = true
        };

        var content = new StackPanel();
        selectorHeader = new Border
        {
            Tag = "CharacterDropdownHeader",
            MinWidth = homePlacement ? 220 : 180,
            Height = selectorHeight,
            Padding = selectorHeight >= 60
                ? new Thickness(12, 8, 12, 8)
                : new Thickness(10, 5, 10, 5),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = BuildHeaderContent()
        };
        selectorHeader.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            viewModel.IsDropdownOpen = !viewModel.IsDropdownOpen;
            if (!viewModel.IsDropdownOpen)
                ClearTransientRowState();
            RebuildDropdown();
        };
        content.Children.Add(selectorHeader);

        expandedContentHost = new StackPanel
        {
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(10, 0, 10, 8)
        };
        content.Children.Add(expandedContentHost);
        selectorPanel.Child = content;
        selectorPanel.MouseLeave += OnSelectorMouseLeave;

        var overlay = new Canvas
        {
            Height = selectorHeight,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            ClipToBounds = false
        };
        selectorOverlay = overlay;
        var panelForThisLayout = selectorPanel;
        overlay.SizeChanged += (_, _) =>
        {
            // A queued layout event from an old visual tree must never resize a
            // panel belonging to another page or a newer selector composition.
            if (ReferenceEquals(selectorOverlay, overlay) && overlay.ActualWidth > 0)
                panelForThisLayout.Width = overlay.ActualWidth;
        };
        selectorPanel.Width = overlay.ActualWidth;
        overlay.Children.Add(selectorPanel);

        Panel.SetZIndex(overlay, 100);
        Grid.SetColumn(overlay, includeSkinUpload ? 1 : 0);
        actions.Children.Add(overlay);
    }

    private void RebuildDropdown()
    {
        if (selectorPanel is null ||
            selectorHeader is null ||
            expandedContentHost is null)
            return;

        selectorPanel.MinHeight = viewModel.ShowCreateCharacterPanel
            ? Math.Max(200, selectorPanel.ActualHeight)
            : 0;

        selectorHeader.Child = BuildHeaderContent();
        expandedContentHost.Visibility = viewModel.IsDropdownOpen
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (!viewModel.IsDropdownOpen)
        {
            expandedContentHost.Children.Clear();
            expandedContentHost.ToolTip = null;
            return;
        }

        var root = new Grid { Background = Brushes.Transparent };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var heading = new Grid { Margin = new Thickness(2, 0, 2, 4) };
        heading.ColumnDefinitions.Add(new ColumnDefinition());
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var title = CreateText(
            viewModel.ShowCreateCharacterPanel ? "НОВЫЙ ПЕРСОНАЖ" : "МОИ ПЕРСОНАЖИ",
            9,
            true);
        title.Foreground = mutedBrush;
        title.VerticalAlignment = VerticalAlignment.Center;
        heading.Children.Add(title);

        if (viewModel.ShowCreateCharacterPanel)
        {
            var back = CreateButton("←  Назад", (_, _) =>
            {
                viewModel.ShowCreateCharacterPanel = false;
                viewModel.CharacterFormError = null;
                viewModel.NewCharacterNameDraft = string.Empty;
                nameInput = null;
                RebuildDropdown();
            }, compact: true);
            back.Margin = new Thickness(0);
            back.Padding = new Thickness(8, 4, 8, 4);
            back.MinHeight = 26;
            Grid.SetColumn(back, 1);
            heading.Children.Add(back);

            root.Children.Add(heading);
            var createPanel = BuildCreatePanel();
            Grid.SetRow(createPanel, 1);
            root.Children.Add(createPanel);
        }
        else
        {
            var count = CreateText(
                $"{viewModel.Characters.Count} / {ICharacterService.MaximumCharacters} слотов занято",
                9);
            count.Foreground = mutedBrush;
            count.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(count, 1);
            heading.Children.Add(count);
            root.Children.Add(heading);

            var slots = new StackPanel();
            foreach (var character in viewModel.Characters.ToArray())
                slots.Children.Add(BuildCharacterRow(character));

            for (var slotIndex = viewModel.Characters.Count;
                 slotIndex < ICharacterService.MaximumCharacters;
                 slotIndex++)
                slots.Children.Add(BuildEmptySlot(slotIndex + 1));

            Grid.SetRow(slots, 1);
            root.Children.Add(slots);
        }

        expandedContentHost.Children.Clear();
        expandedContentHost.Children.Add(root);
        root.MouseLeftButtonUp += (_, e) =>
        {
            if (!e.Handled && viewModel.OpenCharacterMenuId is not null)
            {
                ClearTransientRowState();
                RebuildDropdown();
            }
        };
    }

    private UIElement BuildHeaderContent()
    {
        var avatarSize = selectorHeight >= 60 ? 34d : 26d;
        var grid = new Grid { VerticalAlignment = VerticalAlignment.Center };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(avatarSize + 4) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var active = viewModel.ActiveCharacter;
        var head = active is null ? CreateEmptyHead() : GetCharacterHead(active);
        var avatar = new Border
        {
            Width = avatarSize,
            Height = avatarSize,
            CornerRadius = new CornerRadius(5),
            Background = cardBrush,
            ClipToBounds = true,
            Child = CreateHeadImage(head)
        };
        grid.Children.Add(avatar);

        var name = CreateText(
            active?.Name ?? "Персонаж отсутствует",
            selectorHeight >= 60 ? 12 : 10,
            true);
        name.VerticalAlignment = VerticalAlignment.Center;
        name.Margin = new Thickness(7, 0, 3, 0);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(name, 1);
        grid.Children.Add(name);

        var chevron = CreateText(viewModel.IsDropdownOpen ? "⌃" : "⌄", 15, true, "#FFB8ADB5");
        chevron.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(chevron, 2);
        grid.Children.Add(chevron);
        return grid;
    }

    private FrameworkElement BuildCharacterRow(CharacterProfile character)
    {
        var isContextOpen = viewModel.OpenCharacterMenuId == character.Id;
        var isConfirming = viewModel.ConfirmingDeleteCharacterId == character.Id;
        var rowGrid = new Grid { MinHeight = 36, Background = Brushes.Transparent };

        if (isConfirming)
        {
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition());
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });

            var prompt = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 2, 4, 2)
            };
            prompt.Children.Add(CreateText("Подтвердите действие", 10, true));
            var hint = CreateText("Вы точно хотите удалить персонажа?", 8);
            hint.Foreground = mutedBrush;
            hint.Margin = new Thickness(0, 2, 0, 0);
            prompt.Children.Add(hint);
            rowGrid.Children.Add(prompt);

            var check = CreateText(viewModel.DeleteCharacterConfirmed ? "✓" : "□", 17, true);
            check.Foreground = viewModel.DeleteCharacterConfirmed ? accentBrush : mutedBrush;
            check.Width = 30;
            check.Height = 34;
            check.TextAlignment = TextAlignment.Center;
            check.VerticalAlignment = VerticalAlignment.Center;
            check.HorizontalAlignment = HorizontalAlignment.Center;
            check.Cursor = Cursors.Hand;
            check.ToolTip = "Подтвердить удаление";
            check.MouseEnter += (_, _) =>
            {
                check.FontSize = 19;
                check.Foreground = accentBrush;
            };
            check.MouseLeave += (_, _) =>
            {
                check.FontSize = 17;
                check.Foreground = viewModel.DeleteCharacterConfirmed ? accentBrush : mutedBrush;
            };
            check.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                viewModel.DeleteCharacterConfirmed = !viewModel.DeleteCharacterConfirmed;
                RebuildDropdown();
            };
            Grid.SetColumn(check, 1);
            rowGrid.Children.Add(check);

            var trash = CreateTrashTarget(
                () => DeleteCharacter(character.Id),
                "Сначала подтвердите удаление",
                viewModel.DeleteCharacterConfirmed);
            Grid.SetColumn(trash, 2);
            rowGrid.Children.Add(trash);
        }
        else
        {
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition());
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });

            var avatar = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(5),
                Background = cardBrush,
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center,
                Child = CreateHeadImage(GetCharacterHead(character))
            };
            rowGrid.Children.Add(avatar);

            var labels = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 3, 0)
            };
            labels.Children.Add(CreateText(character.Name, 10, true));
            var isActive = character.Id == characterService.ActiveCharacterId;
            var state = CreateText(isActive ? "СЕЙЧАС ВЫБРАН" : "Локальный персонаж", 8);
            state.Foreground = isActive ? accentBrush : mutedBrush;
            labels.Children.Add(state);
            Grid.SetColumn(labels, 1);
            rowGrid.Children.Add(labels);

            if (isContextOpen)
            {
                var trash = CreateTrashTarget(
                    () =>
                    {
                        viewModel.ConfirmingDeleteCharacterId = character.Id;
                        viewModel.DeleteCharacterConfirmed = false;
                        RebuildDropdown();
                    },
                    "Удалить персонажа",
                    true);
                Grid.SetColumn(trash, 2);
                rowGrid.Children.Add(trash);
            }
            else
            {
                var dots = CreateText("⋯", 16, true);
                dots.Foreground = mutedBrush;
                dots.Width = 30;
                dots.TextAlignment = TextAlignment.Center;
                dots.VerticalAlignment = VerticalAlignment.Center;
                dots.HorizontalAlignment = HorizontalAlignment.Center;
                dots.Cursor = Cursors.Hand;
                dots.ToolTip = "Действия персонажа";
                dots.Opacity = .72;
                dots.MouseEnter += (_, _) =>
                {
                    dots.FontSize = 19;
                    dots.Foreground = accentBrush;
                    dots.Opacity = 1;
                };
                dots.MouseLeave += (_, _) =>
                {
                    dots.FontSize = 16;
                    dots.Foreground = mutedBrush;
                    dots.Opacity = .72;
                };
                dots.MouseLeftButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    viewModel.OpenCharacterMenuId = character.Id;
                    viewModel.ConfirmingDeleteCharacterId = null;
                    viewModel.DeleteCharacterConfirmed = false;
                    RebuildDropdown();
                };
                Grid.SetColumn(dots, 2);
                rowGrid.Children.Add(dots);
            }
        }

        var rowCard = new Border
        {
            Background = cardBrush,
            BorderBrush = isConfirming || character.Id == characterService.ActiveCharacterId
                ? accentBrush
                : lineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(5, 2, 5, 2),
            Margin = new Thickness(0, 2, 0, 2),
            MinHeight = 44,
            Child = rowGrid,
            Cursor = Cursors.Hand
        };
        rowCard.MouseLeftButtonUp += (_, e) =>
        {
            if (isConfirming || isContextOpen)
            {
                ClearTransientRowState();
                RebuildDropdown();
                e.Handled = true;
                return;
            }

            e.Handled = true;
            SelectCharacter(character.Id);
        };
        return rowCard;
    }

    private Border BuildEmptySlot(int slotNumber)
    {
        var label = CreateText("Пусто", 9, true);
        label.Foreground = mutedBrush;
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;

        var createLabel = CreateText("Создать", 9, true);
        createLabel.Foreground = accentBrush;
        createLabel.HorizontalAlignment = HorizontalAlignment.Center;
        createLabel.VerticalAlignment = VerticalAlignment.Center;
        createLabel.Opacity = 0;
        createLabel.Visibility = Visibility.Collapsed;

        var slotContent = new Grid();
        slotContent.Children.Add(label);
        slotContent.Children.Add(createLabel);

        var slot = new Border
        {
            Background = cardBrush,
            BorderBrush = lineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(5, 2, 5, 2),
            Margin = new Thickness(0, 2, 0, 2),
            MinHeight = 44,
            Child = slotContent,
            Cursor = Cursors.Hand,
            ToolTip = $"Слот {slotNumber}: создать персонажа"
        };
        slot.MouseEnter += (_, _) =>
        {
            createLabel.Visibility = Visibility.Visible;
            label.BeginAnimation(UIElement.OpacityProperty,
                new System.Windows.Media.Animation.DoubleAnimation(1, 0,
                    TimeSpan.FromMilliseconds(150)));
            createLabel.BeginAnimation(UIElement.OpacityProperty,
                new System.Windows.Media.Animation.DoubleAnimation(0, 1,
                    TimeSpan.FromMilliseconds(190)));
            slot.BorderBrush = accentBrush;
        };
        slot.MouseLeave += (_, _) =>
        {
            label.BeginAnimation(UIElement.OpacityProperty,
                new System.Windows.Media.Animation.DoubleAnimation(0, 1,
                    TimeSpan.FromMilliseconds(170)));
            var fadeOut = new System.Windows.Media.Animation.DoubleAnimation(1, 0,
                TimeSpan.FromMilliseconds(130));
            fadeOut.Completed += (_, _) => createLabel.Visibility = Visibility.Collapsed;
            createLabel.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            slot.BorderBrush = lineBrush;
        };
        slot.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (viewModel.Characters.Count >= ICharacterService.MaximumCharacters)
                return;

            viewModel.ShowCreateCharacterPanel = true;
            viewModel.CharacterFormError = null;
            viewModel.NewCharacterNameDraft = string.Empty;
            nameInput = null;
            viewModel.OpenCharacterMenuId = null;
            viewModel.ConfirmingDeleteCharacterId = null;
            viewModel.DeleteCharacterConfirmed = false;
            RebuildDropdown();
        };
        return slot;
    }

    private FrameworkElement BuildCreatePanel()
    {
        var panel = new StackPanel { Margin = new Thickness(2, 8, 2, 0) };
        panel.Children.Add(CreateText("Игровой никнейм", 11, true));
        var hint = CreateText(
            "От 3 до 16 символов: латинские буквы, цифры и подчёркивание.",
            9,
            color: "#FFB8ADB5");
        hint.Margin = new Thickness(0, 3, 0, 10);
        panel.Children.Add(hint);

        nameInput = new TextBox
        {
            Height = 40,
            Text = viewModel.NewCharacterNameDraft,
            Padding = new Thickness(11, 7, 11, 7),
            Background = cardBrush,
            Foreground = Brushes.White,
            BorderBrush = lineBrush,
            BorderThickness = new Thickness(1),
            FontSize = 12,
            CaretBrush = Brushes.White,
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = "От 3 до 16 символов: латинские буквы, цифры и подчёркивание"
        };
        nameInput.TextChanged += (_, _) => viewModel.NewCharacterNameDraft = nameInput.Text;
        panel.Children.Add(nameInput);

        if (!string.IsNullOrWhiteSpace(viewModel.CharacterFormError))
        {
            var error = CreateText(viewModel.CharacterFormError, 9, color: "#FFFF7B83");
            error.Margin = new Thickness(0, 7, 0, 0);
            panel.Children.Add(error);
        }

        var actions = new Grid { Margin = new Thickness(0, 16, 0, 0) };
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition());

        var cancel = CreateButton("Отмена", (_, _) =>
        {
            viewModel.ShowCreateCharacterPanel = false;
            viewModel.CharacterFormError = null;
            viewModel.NewCharacterNameDraft = string.Empty;
            nameInput = null;
            RebuildDropdown();
        }, compact: true);
        cancel.Height = 38;
        cancel.MinHeight = 38;
        cancel.Margin = new Thickness(0, 0, 5, 0);
        actions.Children.Add(cancel);

        var submit = CreateButton("Создать", (_, _) =>
            CreateCharacter(nameInput?.Text ?? string.Empty), compact: true);
        submit.Height = 38;
        submit.MinHeight = 38;
        submit.Margin = new Thickness(5, 0, 0, 0);
        Grid.SetColumn(submit, 1);
        actions.Children.Add(submit);
        panel.Children.Add(actions);
        return panel;
    }

    private Grid CreateTrashTarget(Action action, string tooltip, bool enabled)
    {
        var icon = (System.Windows.Shapes.Path)CreateTrashIcon();
        icon.Opacity = enabled ? 1 : .35;
        var target = new Grid
        {
            Width = 34,
            Height = 42,
            Background = Brushes.Transparent,
            Cursor = enabled ? Cursors.Hand : Cursors.Arrow,
            ToolTip = enabled ? "Удалить персонажа" : tooltip,
            IsEnabled = true,
            Opacity = enabled ? 1 : .42
        };
        target.Children.Add(icon);
        target.MouseEnter += (_, _) =>
        {
            if (enabled)
                icon.StrokeThickness = 2.3;
        };
        target.MouseLeave += (_, _) => icon.StrokeThickness = 1.7;
        target.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (enabled)
                action();
        };
        return target;
    }

    private UIElement CreateTrashIcon()
    {
        return new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 3,6 L 21,6 M 8,6 L 8,4 L 16,4 L 16,6 M 6,6 L 7,21 L 17,21 L 18,6 M 10,10 L 10,17 M 14,10 L 14,17"),
            Stroke = accentBrush,
            StrokeThickness = 1.7,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Stretch = Stretch.Uniform,
            Width = 15,
            Height = 16,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand
        };
    }

    private void OnSelectorMouseLeave(object sender, MouseEventArgs e)
    {
        if (!ReferenceEquals(sender, selectorPanel) || !viewModel.IsDropdownOpen)
            return;

        if (viewModel.ShowCreateCharacterPanel &&
            !string.IsNullOrWhiteSpace(viewModel.NewCharacterNameDraft))
            return;

        viewModel.IsDropdownOpen = false;
        viewModel.ShowCreateCharacterPanel = false;
        viewModel.NewCharacterNameDraft = string.Empty;
        viewModel.CharacterFormError = null;
        nameInput = null;
        ClearTransientRowState();
        RebuildDropdown();
    }

    public void Dispose()
    {
        if (isDisposed)
            return;

        isDisposed = true;
        UnhookWindowEvents();
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
        characterService.StateChanged -= OnCharacterServiceStateChanged;
        SkinUploadRequested = null;
        NotificationRequested = null;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        HookWindowEvents();
        RefreshCharacterControls();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
        => UnhookWindowEvents();

    private void HookWindowEvents()
    {
        var window = Window.GetWindow(this);
        if (window is null || isWindowHooked)
            return;

        hookedWindow = window;
        hookedWindow.PreviewMouseDown += OnWindowPreviewMouseDown;
        isWindowHooked = true;
    }

    private void UnhookWindowEvents()
    {
        if (!isWindowHooked || hookedWindow is null)
            return;

        hookedWindow.PreviewMouseDown -= OnWindowPreviewMouseDown;
        hookedWindow = null;
        isWindowHooked = false;
    }

    private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!viewModel.IsDropdownOpen || selectorPanel?.IsMouseOver == true)
            return;

        viewModel.OpenCharacterMenuId = null;
        viewModel.ConfirmingDeleteCharacterId = null;
        viewModel.DeleteCharacterConfirmed = false;
        RebuildDropdown();
    }

    private void OnCharacterServiceStateChanged(object? sender, EventArgs e)
    {
        if (isDisposed || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
            return;

        void Refresh()
        {
            if (isDisposed)
                return;

            headCache.Clear();
            RefreshCharacterControls();
        }

        if (Dispatcher.CheckAccess())
        {
            Refresh();
            return;
        }

        _ = Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(Refresh));
    }

    private void RefreshCharacterControls()
    {
        if (selectorHeader is not null)
            selectorHeader.Child = BuildHeaderContent();

        if (skinUploadButton is not null)
        {
            skinUploadButton.IsEnabled = viewModel.ActiveCharacter is not null;
            skinUploadButton.ToolTip = viewModel.ActiveCharacter is null
                ? "Сначала создайте персонажа"
                : "Загрузить PNG-скин для " + viewModel.ActiveCharacter.Name;
        }

        RebuildDropdown();
    }

    private void SelectCharacter(string id)
    {
        var result = viewModel.SelectCharacter(id);
        if (!result.Succeeded)
        {
            viewModel.CharacterFormError = result.Message ?? "Не удалось выбрать персонажа.";
            NotificationRequested?.Invoke(viewModel.CharacterFormError);
            RebuildDropdown();
            return;
        }

        viewModel.OpenCharacterMenuId = null;
        viewModel.ConfirmingDeleteCharacterId = null;
        viewModel.ShowCreateCharacterPanel = false;
        viewModel.NewCharacterNameDraft = string.Empty;
        RebuildDropdown();
    }

    private void CreateCharacter(string name)
    {
        var result = viewModel.CreateCharacter(name);
        if (!result.Succeeded)
        {
            viewModel.CharacterFormError = result.Message ?? "Не удалось создать персонажа.";
            RebuildDropdown();
            return;
        }

        viewModel.ShowCreateCharacterPanel = false;
        viewModel.CharacterFormError = null;
        viewModel.NewCharacterNameDraft = string.Empty;
        viewModel.IsDropdownOpen = true;
        RebuildDropdown();
        NotificationRequested?.Invoke("Персонаж создан и сохранён на этом компьютере.");
    }

    private void DeleteCharacter(string id)
    {
        if (!viewModel.DeleteCharacterConfirmed)
            return;

        var result = viewModel.DeleteCharacter(id);
        if (!result.Succeeded)
        {
            viewModel.CharacterFormError = result.Message ?? "Не удалось удалить персонажа.";
            RebuildDropdown();
            return;
        }

        ClearTransientRowState();
        RebuildDropdown();

        if (!string.IsNullOrWhiteSpace(result.WarningMessage))
            NotificationRequested?.Invoke(result.WarningMessage);
        else
            NotificationRequested?.Invoke("Персонаж удалён из локального профиля.");
    }

    private void ClearTransientRowState()
    {
        viewModel.OpenCharacterMenuId = null;
        viewModel.ConfirmingDeleteCharacterId = null;
        viewModel.DeleteCharacterConfirmed = false;
    }

    private BitmapSource GetCharacterHead(CharacterProfile character)
    {
        var skinPath = string.IsNullOrWhiteSpace(character.SkinFile)
            ? null
            : characterService.ResolveSkinPath(character.SkinFile);

        string cacheKey;
        if (skinPath is not null && File.Exists(skinPath))
        {
            var info = new FileInfo(skinPath);
            cacheKey = character.Id + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
        }
        else
        {
            cacheKey = character.Id + "|default";
        }

        if (headCache.TryGetValue(cacheKey, out var cached))
            return cached;

        BitmapSource skin = LoadSkinBitmap(defaultSkinBase64);
        if (skinPath is not null && File.Exists(skinPath))
        {
            try { skin = LoadLocalSkin(skinPath); }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // Keep the default Steve head if the cached skin is damaged.
            }
        }

        var head = CreateCrispHead(skin);
        if (headCache.Count >= 12)
            headCache.Clear();
        headCache[cacheKey] = head;
        return head;
    }

    private static BitmapSource CreateEmptyHead()
        => CreateCrispHead(LoadSkinBitmap(
            "iVBORw0KGgoAAAANSUhEUgAAAEAAAABAAgMAAADXB5lNAAABBmlDQ1BJQ0MgUHJvZmlsZQAAeJxjYGCSYAACFgMGhty8kqIgdyeFiMgoBQYkkJhcXMCAGzAyMHy7BiIZGC7r4lGHC3CmpBYnA+kPQFxSBLQcaGQKkC2SDmFXgNhJEHYPiF0UEuQMZC8AsjXSkdhJSOzykoISIPsESH1yQRGIfQfItsnNKU1GuJuBJzUvNBhIRwCxDEMxQxCDO4MTGX7ACxDhmb+IgcHiKwMD8wSEWNJMBobtrQwMErcQYipAP/C3MDBsO1+QWJQIFmIBYqa0NAaGT8sZGHgjGRiELzAwcEVj2oGICxx+VQD71Z0hHwjTGXIYUoEingx5DMkMekCWEYMBgyGDGQCSpUCz8yM2qAAAAAxQTFRFfn59hYWFgIB9PT09kna3LQAAAohJREFUeNp1k0GIzFEcxz/vN29n/7GY8m+xB/1XqbESLmpr8RSlHJSMg4PmIMnJmeK1os3RATlo2sSapD0oh5V9NiUOWkWtlCYpw07505Zh3sxzmJ3RHLzb+73f+35/v+/v91UFeo/w30DaGwjkegOq94vrwfBgHKlPYdahSX1Os9dh8KkBCbm3S96ziJtfQim0woD6I2YZQwNQDsDgmAY0NVhjgGbte+xQQrxMm6GvOYbRENMIx4DGBpPu62kuJgHBs/LwMYD9L5gO05qUxdldAHG2Eea9JmYxxWsgqH3+gJicAlaXy0Cs+xCXtvJdjQZCRbRv1gGlSjQyziFeL1VwGECq5w/NiB6IDYqTANlPxuvmjreOr6wD9OHaKyQ82+mAswpafRMjyLbMN4BzGvypX9eAoYMAjBWOpgyXkGKjDkAGdLH6CJnDAFy6zoyeHAZk3AD0vytcTCFClqe06t+k2hL9KBS8RUC4sPzimaDfIrbN8VkePq+jLiNJNwFoZZC7E1EHrs/89sjxUrsw3hhOqzGkuNCRK9uwgCSItTDygCFoOWSPa9FmqlAHKLaXLYR5iACSW7bDYhMi5FOuU0neRiQwaaSbQhTDpqwYIARQhtPIlU23qwBNsbGRmtV2wdUgM7j19Xwuyi+9lLqq1AC39ufc9kpwj/WfrhkqYWCxrrS5d8bApTSXM1+qu7/P6VaYHT1BRjF44f4Tds7JkavqIzD6oMpF/aG/pbm58XobZDzJ3tgMIwkWCMExPm6TSEwRAZQy+amnEtUplqRjpS0lgMTSaW4KIsROdVwi7y11KEUCrG8rBIqyAeisagJiu4MisTEkPc7PA4z8u1uAfL4NsKI8VJI7/AWETOEF8bEjWQAAAABJRU5ErkJggg=="));

    private static BitmapSource LoadSkinBitmap(string base64)
    {
        var bytes = Convert.FromBase64String(base64);
        using var stream = new MemoryStream(bytes);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static BitmapSource LoadLocalSkin(string path)
    {
        using (var file = File.OpenRead(path))
        {
            var signature = new byte[8];
            var read = file.Read(signature, 0, signature.Length);
            var expected = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (read != expected.Length || !signature.SequenceEqual(expected))
                throw new InvalidDataException("Файл должен быть изображением PNG.");
        }

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
        bitmap.UriSource = new Uri(path, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();

        if (bitmap.PixelWidth != 64 || bitmap.PixelHeight != 64)
            throw new InvalidDataException("Скин Minecraft Java должен иметь размер 64×64 пикселя.");

        return bitmap;
    }

    private static BitmapSource CreateCrispHead(BitmapSource skin)
    {
        var face = new CroppedBitmap(skin, new Int32Rect(8, 8, 8, 8));
        var bgra = new FormatConvertedBitmap(face, PixelFormats.Bgra32, null, 0);
        const int scale = 16;
        const int sourceSize = 8;
        const int targetSize = sourceSize * scale;
        const int bytesPerPixel = 4;
        var sourceStride = sourceSize * bytesPerPixel;
        var sourcePixels = new byte[sourceStride * sourceSize];
        bgra.CopyPixels(sourcePixels, sourceStride, 0);

        var targetStride = targetSize * bytesPerPixel;
        var targetPixels = new byte[targetStride * targetSize];
        for (var y = 0; y < targetSize; y++)
        {
            var sourceY = y / scale;
            for (var x = 0; x < targetSize; x++)
            {
                var sourceOffset = sourceY * sourceStride + (x / scale) * bytesPerPixel;
                var targetOffset = y * targetStride + x * bytesPerPixel;
                Buffer.BlockCopy(sourcePixels, sourceOffset, targetPixels, targetOffset, bytesPerPixel);
            }
        }

        var result = new WriteableBitmap(targetSize, targetSize, 96, 96, PixelFormats.Bgra32, null);
        result.WritePixels(new Int32Rect(0, 0, targetSize, targetSize), targetPixels, targetStride, 0);
        result.Freeze();
        return result;
    }

    private static Image CreateHeadImage(BitmapSource source)
    {
        var image = new Image
        {
            Source = source,
            Stretch = Stretch.Fill,
            SnapsToDevicePixels = true,
            UseLayoutRounding = true
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        return image;
    }

    private TextBlock CreateText(
        string text,
        double size = 13,
        bool bold = false,
        string color = "#FFF3EEF0")
    {
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            Foreground = IsAccentColor(color) ? accentBrush :
                IsMutedColor(color) ? mutedBrush : CreateBrush(color),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = size * 1.4
        };
    }

    private static bool IsAccentColor(string value)
        => value.Equals("#FFE32636", StringComparison.OrdinalIgnoreCase) ||
           value.Equals("#FFE33D48", StringComparison.OrdinalIgnoreCase) ||
           value.Equals("#FFE05A64", StringComparison.OrdinalIgnoreCase) ||
           value.Equals("#FFFF7580", StringComparison.OrdinalIgnoreCase);

    private static bool IsMutedColor(string value)
        => value.Equals("#FFB8ADB5", StringComparison.OrdinalIgnoreCase);

    private Button CreateButton(string text, RoutedEventHandler? action, bool compact = false)
    {
        var button = new Button
        {
            Style = secondaryButtonStyle,
            Content = text,
            MinHeight = compact ? 28 : 30,
            MinWidth = 0,
            MaxWidth = 420,
            Padding = compact ? new Thickness(10, 5, 10, 5) : new Thickness(11, 6, 11, 6),
            Margin = compact ? new Thickness(0, 7, 7, 0) : new Thickness(0, 6, 7, 0),
            FontSize = compact ? 10 : 11,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand
        };
        InteractionEffects.AttachScaleHover(button);
        button.Click += action ?? ((_, _) => { });
        return button;
    }

    private static Brush CreateBrush(string value)
    {
        var color = (Color)ColorConverter.ConvertFromString(value);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
