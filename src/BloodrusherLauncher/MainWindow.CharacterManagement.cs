using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using Microsoft.Win32;
using Bloodrusher.Application.Characters;
using Bloodrusher.Core.Characters;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private readonly Dictionary<string, BitmapSource> characterHeadBitmapCache = new(StringComparer.Ordinal);
    private IReadOnlyList<CharacterProfile> localCharacters => characterService.Characters;
    private string? activeLocalCharacterId => characterService.ActiveCharacterId;
    private bool characterLoadErrorShown;
    private bool profileCharacterOutsideClickHooked;
    private const int MaxLocalCharacters = ICharacterService.MaximumCharacters;

    private sealed class CharacterSelectorInstance(
        CharacterSelectorViewModel viewModel,
        double selectorHeight,
        int dropdownColumn)
    {
        public CharacterSelectorViewModel ViewModel { get; } = viewModel;
        public double SelectorHeight { get; set; } = selectorHeight;
        public int DropdownColumn { get; } = dropdownColumn;
        public Border? DropdownPanel { get; set; }
        public Grid? ControlsRoot { get; set; }
        public Border? DropdownButton { get; set; }
        public Canvas? DropdownOverlay { get; set; }
        public StackPanel? DropdownContentHost { get; set; }
        public Button? SkinUploadButton { get; set; }
        public TextBox? NewCharacterNameInput { get; set; }
    }

    private readonly CharacterSelectorInstance homeCharacterSelector;
    private readonly CharacterSelectorInstance profileCharacterSelector;
    private CharacterSelectorInstance? activeCharacterSelector;

    private CharacterSelectorInstance CurrentCharacterSelector
        => activeCharacterSelector ?? throw new InvalidOperationException(
            "Character selector controls are not active for the current page.");

    private bool showCreateCharacterPanel
    {
        get => CurrentCharacterSelector.ViewModel.ShowCreateCharacterPanel;
        set => CurrentCharacterSelector.ViewModel.ShowCreateCharacterPanel = value;
    }

    private string? openCharacterMenuId
    {
        get => CurrentCharacterSelector.ViewModel.OpenCharacterMenuId;
        set => CurrentCharacterSelector.ViewModel.OpenCharacterMenuId = value;
    }

    private string? confirmingDeleteCharacterId
    {
        get => CurrentCharacterSelector.ViewModel.ConfirmingDeleteCharacterId;
        set => CurrentCharacterSelector.ViewModel.ConfirmingDeleteCharacterId = value;
    }

    private bool deleteCharacterConfirmed
    {
        get => CurrentCharacterSelector.ViewModel.DeleteCharacterConfirmed;
        set => CurrentCharacterSelector.ViewModel.DeleteCharacterConfirmed = value;
    }

    private string? characterFormError
    {
        get => CurrentCharacterSelector.ViewModel.CharacterFormError;
        set => CurrentCharacterSelector.ViewModel.CharacterFormError = value;
    }

    private string newCharacterNameDraft
    {
        get => CurrentCharacterSelector.ViewModel.NewCharacterNameDraft;
        set => CurrentCharacterSelector.ViewModel.NewCharacterNameDraft = value;
    }

    private bool isCharacterDropdownOpen
    {
        get => CurrentCharacterSelector.ViewModel.IsDropdownOpen;
        set => CurrentCharacterSelector.ViewModel.IsDropdownOpen = value;
    }

    private Border? characterDropdownPanel
    {
        get => CurrentCharacterSelector.DropdownPanel;
        set => CurrentCharacterSelector.DropdownPanel = value;
    }

    private Grid? characterControlsRoot
    {
        get => CurrentCharacterSelector.ControlsRoot;
        set => CurrentCharacterSelector.ControlsRoot = value;
    }

    private Border? characterDropdownButton
    {
        get => CurrentCharacterSelector.DropdownButton;
        set => CurrentCharacterSelector.DropdownButton = value;
    }

    private Canvas? characterDropdownOverlay
    {
        get => CurrentCharacterSelector.DropdownOverlay;
        set => CurrentCharacterSelector.DropdownOverlay = value;
    }

    private StackPanel? characterDropdownContentHost
    {
        get => CurrentCharacterSelector.DropdownContentHost;
        set => CurrentCharacterSelector.DropdownContentHost = value;
    }

    private Button? skinUploadButton
    {
        get => CurrentCharacterSelector.SkinUploadButton;
        set => CurrentCharacterSelector.SkinUploadButton = value;
    }

    private TextBox? newCharacterNameInput
    {
        get => CurrentCharacterSelector.NewCharacterNameInput;
        set => CurrentCharacterSelector.NewCharacterNameInput = value;
    }

    private double characterSelectorHeight => CurrentCharacterSelector.SelectorHeight;
    private int characterDropdownColumn => CurrentCharacterSelector.DropdownColumn;
    private enum CharacterPreviewState { NoActiveCharacter, ActiveCharacter }
    private CharacterPreviewState CurrentCharacterPreviewState =>
        ActiveLocalCharacter is null ? CharacterPreviewState.NoActiveCharacter : CharacterPreviewState.ActiveCharacter;

    private string? ResolveCharacterSkinPath(string? fileName)
        => characterService.ResolveSkinPath(fileName);

    private void EnsureLocalCharactersLoaded()
    {
        var result = characterService.Load();
        if (!result.Succeeded && !characterLoadErrorShown)
        {
            characterLoadErrorShown = true;
            ToastMsg(result.Message ?? "Не удалось загрузить локальных персонажей.");
        }

        ApplyActiveCharacterSkin();
    }

    private CharacterProfile? ActiveLocalCharacter => characterService.ActiveCharacter;

    private void ApplyActiveCharacterSkin()
    {
        var character = ActiveLocalCharacter;
        // A fallback Steve texture is used only for a real character without a
        // custom skin. An empty profile must never retain or load a fallback model.
        profileSkinBitmap = character is null ? null : LoadSkinBitmap(DefaultSteveSkinBase64);
        if (character?.SkinFile is { Length: > 0 } fileName)
        {
            var fullPath = ResolveCharacterSkinPath(fileName);
            if (fullPath is null)
            {
                ToastMsg("В локальных данных персонажа указано недопустимое имя файла скина.");
            }
            else if (File.Exists(fullPath))
            {
                try { profileSkinBitmap = LoadLocalSkin(fullPath); }
                catch (Exception ex) { ToastMsg("Не удалось загрузить скин персонажа: " + ex.Message); }
            }
        }
        SynchronizeCharacterPreview();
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

    private static void SaveSkinPng(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private FrameworkElement BuildProfileCharacterControls(bool includeSkinUpload = true, bool homePlacement = false, double selectorHeight = 44)
    {
        activeCharacterSelector = homePlacement ? homeCharacterSelector : profileCharacterSelector;
        activeCharacterSelector.SelectorHeight = selectorHeight;

        var actions = new Grid { Margin = homePlacement ? new Thickness(0) : new Thickness(0, 12, 0, 0), ClipToBounds = false };
        actions.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (includeSkinUpload)
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.12, GridUnitType.Star) });
        characterControlsRoot = actions;
        if (!profileCharacterOutsideClickHooked)
        {
            PreviewMouseDown += ProfileCharacterOutsideClick;
            profileCharacterOutsideClickHooked = true;
        }

        skinUploadButton = null;
        if (includeSkinUpload)
        {
            skinUploadButton = B("↑   Загрузить скин", (_, _) => UploadSkinForActiveCharacter());
            skinUploadButton.Height = 44;
            skinUploadButton.MinHeight = 44;
            skinUploadButton.Margin = new Thickness(0, 0, 6, 0);
            skinUploadButton.FontSize = 11;
            skinUploadButton.VerticalAlignment = VerticalAlignment.Top;
            actions.Children.Add(skinUploadButton);
        }
        CreateCharacterDropdown();
        RefreshCharacterControls();
        return actions;
    }

    private void ReleaseProfileCharacterControls()
    {
        if (activeCharacterSelector is not { } selector)
            return;

        // A selector owns every visual reference it creates. Drop those
        // references and reset only that page's transient UI state.
        selector.DropdownPanel = null;
        selector.ControlsRoot = null;
        selector.DropdownButton = null;
        selector.DropdownOverlay = null;
        selector.DropdownContentHost = null;
        selector.SkinUploadButton = null;
        selector.NewCharacterNameInput = null;
        selector.ViewModel.ResetForNavigation();
        activeCharacterSelector = null;
    }

    private static BitmapSource CreateEmptyCharacterHeadBitmap()
    {
        const string imageBase64 = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABAAgMAAADXB5lNAAABBmlDQ1BJQ0MgUHJvZmlsZQAAeJxjYGCSYAACFgMGhty8kqIgdyeFiMgoBQYkkJhcXMCAGzAyMHy7BiIZGC7r4lGHC3CmpBYnA+kPQFxSBLQcaGQKkC2SDmFXgNhJEHYPiF0UEuQMZC8AsjXSkdhJSOzykoISIPsESH1yQRGIfQfItsnNKU1GuJuBJzUvNBhIRwCxDEMxQxCDO4MTGX7ACxDhmb+IgcHiKwMD8wSEWNJMBobtrQwMErcQYipAP/C3MDBsO1+QWJQIFmIBYqa0NAaGT8sZGHgjGRiELzAwcEVj2oGICxx+VQD71Z0hHwjTGXIYUoEingx5DMkMekCWEYMBgyGDGQCSpUCz8yM2qAAAAAxQTFRFfn59hYWFgIB9PT09kna3LQAAAohJREFUeNp1k0GIzFEcxz/vN29n/7GY8m+xB/1XqbESLmpr8RSlHJSMg4PmIMnJmeK1os3RATlo2sSapD0oh5V9NiUOWkWtlCYpw07505Zh3sxzmJ3RHLzb+73f+35/v+/v91UFeo/w30DaGwjkegOq94vrwfBgHKlPYdahSX1Os9dh8KkBCbm3S96ziJtfQim0woD6I2YZQwNQDsDgmAY0NVhjgGbte+xQQrxMm6GvOYbRENMIx4DGBpPu62kuJgHBs/LwMYD9L5gO05qUxdldAHG2Eea9JmYxxWsgqH3+gJicAlaXy0Cs+xCXtvJdjQZCRbRv1gGlSjQyziFeL1VwGECq5w/NiB6IDYqTANlPxuvmjreOr6wD9OHaKyQ82+mAswpafRMjyLbMN4BzGvypX9eAoYMAjBWOpgyXkGKjDkAGdLH6CJnDAFy6zoyeHAZk3AD0vytcTCFClqe06t+k2hL9KBS8RUC4sPzimaDfIrbN8VkePq+jLiNJNwFoZZC7E1EHrs/89sjxUrsw3hhOqzGkuNCRK9uwgCSItTDygCFoOWSPa9FmqlAHKLaXLYR5iACSW7bDYhMi5FOuU0neRiQwaaSbQhTDpqwYIARQhtPIlU23qwBNsbGRmtV2wdUgM7j19Xwuyi+9lLqq1AC39ufc9kpwj/WfrhkqYWCxrrS5d8bApTSXM1+qu7/P6VaYHT1BRjF44f4Tds7JkavqIzD6oMpF/aG/pbm58XobZDzJ3tgMIwkWCMExPm6TSEwRAZQy+amnEtUplqRjpS0lgMTSaW4KIsROdVwi7y11KEUCrG8rBIqyAeisagJiu4MisTEkPc7PA4z8u1uAfL4NsKI8VJI7/AWETOEF8bEjWQAAAABJRU5ErkJggg==";
        var bytes = Convert.FromBase64String(imageBase64);
        using var stream = new System.IO.MemoryStream(bytes);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private UIElement BuildCharacterSelectorContent()
    {
        var avatarSize = characterSelectorHeight >= 60 ? 34d : 26d;
        var grid = new Grid { VerticalAlignment = VerticalAlignment.Center };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(avatarSize + 4) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var head = ActiveLocalCharacter is { } active
            ? GetCharacterHead(active)
            : CreateEmptyCharacterHeadBitmap();
        var avatar = new Border
        {
            Width = avatarSize,
            Height = avatarSize,
            CornerRadius = new CornerRadius(5),
            Background = card,
            ClipToBounds = true,
            Child = CreateCharacterHeadImage(head)
        };
        grid.Children.Add(avatar);

        var name = T(ActiveLocalCharacter?.Name ?? "Персонаж отсутствует", characterSelectorHeight >= 60 ? 12 : 10, true);
        name.VerticalAlignment = VerticalAlignment.Center;
        name.Margin = new Thickness(7, 0, 3, 0);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(name, 1);
        grid.Children.Add(name);

        var chevron = T(isCharacterDropdownOpen ? "⌃" : "⌄", 15, true, "#FFB8ADB5");
        chevron.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(chevron, 2);
        grid.Children.Add(chevron);
        return grid;
    }

    private void CreateCharacterDropdown()
    {
        if (characterControlsRoot is null || characterDropdownPanel is not null)
            return;

        // The selector is one continuous surface: the header and expanded list
        // live inside the same Border. There is no Popup or second dropdown card.
        characterDropdownPanel = new Border
        {
            Tag = "CharacterDropdownHost",
            Uid = characterDropdownColumn == 0 ? "home-character-selector" : "profile-character-selector",
            Background = card,
            BorderBrush = line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            // The home dashboard supplies its own shared gutter; the profile
            // selector keeps its original inset beside the skin-upload button.
            Margin = characterDropdownColumn == 0 ? new Thickness(0) : new Thickness(6, 0, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            ClipToBounds = true
        };

        var content = new StackPanel();
        characterDropdownButton = new Border
        {
            Tag = "CharacterDropdownHeader",
            Height = characterSelectorHeight,
            Padding = characterSelectorHeight >= 60 ? new Thickness(12, 8, 12, 8) : new Thickness(10, 5, 10, 5),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = BuildCharacterSelectorContent()
        };
        characterDropdownButton.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            isCharacterDropdownOpen = !isCharacterDropdownOpen;
            if (!isCharacterDropdownOpen)
            {
                openCharacterMenuId = null;
                confirmingDeleteCharacterId = null;
                deleteCharacterConfirmed = false;
                characterFormError = null;
            }
            RebuildCharacterDropdown();
        };
        content.Children.Add(characterDropdownButton);

        characterDropdownContentHost = new StackPanel
        {
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(10, 0, 10, 8)
        };
        content.Children.Add(characterDropdownContentHost);
        characterDropdownPanel.Child = content;
        characterDropdownPanel.MouseLeave += CharacterDropdownPanel_MouseLeave;

        // Keep the layout slot fixed at the selector's closed height. Canvas does
        // not measure its child, so the expanded surface overlays the profile column
        // instead of increasing the shared Grid row and pushing the right column down.
        var selectorInstance = CurrentCharacterSelector;
        var selectorPanel = selectorInstance.DropdownPanel
            ?? throw new InvalidOperationException("Character dropdown panel was not created.");
        var overlay = new Canvas
        {
            Height = selectorInstance.SelectorHeight,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            ClipToBounds = false
        };
        selectorInstance.DropdownOverlay = overlay;
        overlay.SizeChanged += (_, _) =>
        {
            // Layout events can be delivered after navigation. Update only the
            // panel owned by this exact selector instance, never the new page.
            if (ReferenceEquals(selectorInstance.DropdownOverlay, overlay) &&
                overlay.ActualWidth > 0)
                selectorPanel.Width = overlay.ActualWidth;
        };
        selectorPanel.Width = overlay.ActualWidth;
        overlay.Children.Add(selectorPanel);
        Panel.SetZIndex(overlay, 100);
        Grid.SetColumn(overlay, selectorInstance.DropdownColumn);
        characterControlsRoot.Children.Add(overlay);
    }

    private void RebuildCharacterDropdown()
    {
        if (characterDropdownPanel is null ||
            characterDropdownButton is null ||
            characterDropdownContentHost is null)
            return;

        // Preserve the expanded footprint when switching from an empty slot
        // into the create form, so the pointer does not end up outside a newly
        // shortened panel and immediately cancel the form.
        characterDropdownPanel.MinHeight = showCreateCharacterPanel
            ? Math.Max(200, characterDropdownPanel.ActualHeight)
            : 0;

        characterDropdownButton.Child = BuildCharacterSelectorContent();
        characterDropdownContentHost.Visibility =
            isCharacterDropdownOpen ? Visibility.Visible : Visibility.Collapsed;
        if (!isCharacterDropdownOpen)
        {
            characterDropdownContentHost.Children.Clear();
            characterDropdownContentHost.ToolTip = null;
            return;
        }

        var root = new Grid { Background = Brushes.Transparent };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid { Margin = new Thickness(2, 0, 2, 4) };
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var heading = T(showCreateCharacterPanel ? "НОВЫЙ ПЕРСОНАЖ" : "МОИ ПЕРСОНАЖИ", 9, true);
        heading.Foreground = muted;
        heading.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(heading);

        if (showCreateCharacterPanel)
        {
            var back = B("←  Назад", (_, _) =>
            {
                showCreateCharacterPanel = false;
                characterFormError = null;
                newCharacterNameDraft = "";
                RebuildCharacterDropdown();
            }, true);
            back.Margin = new Thickness(0);
            back.Padding = new Thickness(8, 4, 8, 4);
            back.MinHeight = 26;
            Grid.SetColumn(back, 1);
            header.Children.Add(back);

            root.Children.Add(header);
            var createPanel = BuildCreateCharacterPanel();
            Grid.SetRow(createPanel, 1);
            root.Children.Add(createPanel);
        }
        else
        {
            var count = T($"{localCharacters.Count} / {MaxLocalCharacters} слотов занято", 9, false);
            count.Foreground = muted;
            count.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(count, 1);
            header.Children.Add(count);
            root.Children.Add(header);

            var slots = new StackPanel();
            foreach (var character in localCharacters.ToArray())
            {
                var isContextOpen = openCharacterMenuId == character.Id;
                var isConfirming = confirmingDeleteCharacterId == character.Id;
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
                    prompt.Children.Add(T("Подтвердите действие", 10, true));
                    var promptHint = T("Вы точно хотите удалить персонажа?", 8, false);
                    promptHint.Foreground = muted;
                    promptHint.Margin = new Thickness(0, 2, 0, 0);
                    prompt.Children.Add(promptHint);
                    rowGrid.Children.Add(prompt);

                    var check = T(deleteCharacterConfirmed ? "✓" : "□", 17, true);
                    check.Foreground = deleteCharacterConfirmed ? accent : muted;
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
                        check.Foreground = accent;
                    };
                    check.MouseLeave += (_, _) =>
                    {
                        check.FontSize = 17;
                        check.Foreground = deleteCharacterConfirmed ? accent : muted;
                    };
                    check.MouseLeftButtonUp += (_, e) =>
                    {
                        e.Handled = true;
                        deleteCharacterConfirmed = !deleteCharacterConfirmed;
                        RebuildCharacterDropdown();
                    };
                    Grid.SetColumn(check, 1);
                    rowGrid.Children.Add(check);

                    var trashTarget = CreateCharacterTrashTarget(
                        () => DeleteLocalCharacter(character.Id),
                        "Сначала подтвердите удаление галочкой",
                        deleteCharacterConfirmed);
                    Grid.SetColumn(trashTarget, 2);
                    rowGrid.Children.Add(trashTarget);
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
                        Background = card,
                        ClipToBounds = true,
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = CreateCharacterHeadImage(GetCharacterHead(character))
                    };
                    rowGrid.Children.Add(avatar);

                    var labels = new StackPanel
                    {
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(6, 0, 3, 0)
                    };
                    labels.Children.Add(T(character.Name, 10, true));
                    var state = T(
                        character.Id == activeLocalCharacterId ? "СЕЙЧАС ВЫБРАН" : "Локальный персонаж",
                        8, false);
                    state.Foreground = character.Id == activeLocalCharacterId ? accent : muted;
                    labels.Children.Add(state);
                    Grid.SetColumn(labels, 1);
                    rowGrid.Children.Add(labels);

                    if (isContextOpen)
                    {
                        var trashTarget = CreateCharacterTrashTarget(
                            () =>
                            {
                                confirmingDeleteCharacterId = character.Id;
                                deleteCharacterConfirmed = false;
                                RebuildCharacterDropdown();
                            },
                            "Удалить персонажа",
                            true);
                        Grid.SetColumn(trashTarget, 2);
                        rowGrid.Children.Add(trashTarget);
                    }
                    else
                    {
                        var dots = T("⋯", 16, true);
                        dots.Foreground = muted;
                        dots.Width = 30;
                        dots.TextAlignment = TextAlignment.Center;
                        dots.VerticalAlignment = VerticalAlignment.Center;
                        dots.HorizontalAlignment = HorizontalAlignment.Center;
                        dots.Cursor = Cursors.Hand;
                        dots.ToolTip = "Действия персонажа";
                        dots.MouseEnter += (_, _) =>
                        {
                            dots.FontSize = 19;
                            dots.Foreground = accent;
                            dots.Opacity = 1;
                        };
                        dots.MouseLeave += (_, _) =>
                        {
                            dots.FontSize = 16;
                            dots.Foreground = muted;
                            dots.Opacity = .72;
                        };
                        dots.Opacity = .72;
                        dots.MouseLeftButtonUp += (_, e) =>
                        {
                            e.Handled = true;
                            openCharacterMenuId = character.Id;
                            confirmingDeleteCharacterId = null;
                            deleteCharacterConfirmed = false;
                            RebuildCharacterDropdown();
                        };
                        Grid.SetColumn(dots, 2);
                        rowGrid.Children.Add(dots);
                    }
                }

                var rowCard = new Border
                {
                    Background = card,
                    BorderBrush = isConfirming || character.Id == activeLocalCharacterId ? accent : line,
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
                        openCharacterMenuId = null;
                        confirmingDeleteCharacterId = null;
                        deleteCharacterConfirmed = false;
                        RebuildCharacterDropdown();
                        e.Handled = true;
                        return;
                    }

                    e.Handled = true;
                    SelectLocalCharacter(character.Id);
                };

                slots.Children.Add(rowCard);
            }

            for (var slotIndex = localCharacters.Count; slotIndex < MaxLocalCharacters; slotIndex++)
                slots.Children.Add(BuildEmptyCharacterSlot(slotIndex + 1));

            Grid.SetRow(slots, 1);
            root.Children.Add(slots);
        }

        characterDropdownContentHost.Children.Clear();
        characterDropdownContentHost.Children.Add(root);

        root.MouseLeftButtonUp += (_, e) =>
        {
            if (!e.Handled && openCharacterMenuId is not null)
            {
                openCharacterMenuId = null;
                confirmingDeleteCharacterId = null;
                deleteCharacterConfirmed = false;
                RebuildCharacterDropdown();
            }
        };
    }

    private Border BuildEmptyCharacterSlot(int slotNumber)
    {
        var label = T("Пусто", 9, true);
        label.Foreground = muted;
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;

        var createLabel = T("Создать", 9, true);
        createLabel.Foreground = accent;
        createLabel.HorizontalAlignment = HorizontalAlignment.Center;
        createLabel.VerticalAlignment = VerticalAlignment.Center;

        var slotContent = new Grid();
        slotContent.Children.Add(label);
        slotContent.Children.Add(createLabel);
        createLabel.Opacity = 0;
        createLabel.Visibility = Visibility.Collapsed;

        var slot = new Border
        {
            Background = card,
            BorderBrush = line,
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
                    TimeSpan.FromMilliseconds(150))
                { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } });
            createLabel.BeginAnimation(UIElement.OpacityProperty,
                new System.Windows.Media.Animation.DoubleAnimation(0, 1,
                    TimeSpan.FromMilliseconds(190))
                { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } });
            slot.BorderBrush = accent;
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
            slot.BorderBrush = line;
        };
        slot.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (localCharacters.Count >= MaxLocalCharacters)
                return;

            showCreateCharacterPanel = true;
            characterFormError = null;
            newCharacterNameDraft = "";
            newCharacterNameInput = null;
            openCharacterMenuId = null;
            confirmingDeleteCharacterId = null;
            deleteCharacterConfirmed = false;
            RebuildCharacterDropdown();
        };

        return slot;
    }

    private void CharacterDropdownPanel_MouseLeave(object sender, MouseEventArgs e)
    {
        if (activeCharacterSelector is null ||
            !ReferenceEquals(sender, activeCharacterSelector.DropdownPanel) ||
            !isCharacterDropdownOpen)
            return;

        if (showCreateCharacterPanel && !string.IsNullOrWhiteSpace(newCharacterNameDraft))
            return;

        isCharacterDropdownOpen = false;
        showCreateCharacterPanel = false;
        newCharacterNameDraft = "";
        newCharacterNameInput = null;
        characterFormError = null;
        openCharacterMenuId = null;
        confirmingDeleteCharacterId = null;
        deleteCharacterConfirmed = false;
        RebuildCharacterDropdown();
    }

    private Grid CreateCharacterTrashTarget(Action action, string tooltip, bool enabled)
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
            // Keep the hit target active even while visually disabled so a click
            // on the trash glyph cannot bubble to the row and cancel confirmation.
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

    private void ProfileCharacterOutsideClick(object sender, MouseButtonEventArgs e)
    {
        if (activeCharacterSelector is null ||
            !activeCharacterSelector.ViewModel.IsDropdownOpen)
            return;

        // A click outside the selector dismisses any pending row action.
        // The dropdown itself stays open; only the transient delete state resets.
        // Clicks inside the expanded selector are handled by its rows and root.
        if (characterDropdownPanel?.IsMouseOver == true)
            return;

        openCharacterMenuId = null;
        confirmingDeleteCharacterId = null;
        deleteCharacterConfirmed = false;
        RebuildCharacterDropdown();
    }

    private UIElement CreateTrashIcon()
    {
        var icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 3,6 L 21,6 M 8,6 L 8,4 L 16,4 L 16,6 M 6,6 L 7,21 L 17,21 L 18,6 M 10,10 L 10,17 M 14,10 L 14,17"),
            Stroke = accent,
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
        return icon;
    }

    private FrameworkElement BuildCreateCharacterPanel()
    {
        var panel = new StackPanel { Margin = new Thickness(2, 8, 2, 0) };
        panel.Children.Add(T("Игровой никнейм", 11, true));
        var hint = T("От 3 до 16 символов: латинские буквы, цифры и подчёркивание.", 9, false, "#FFB8ADB5");
        hint.Margin = new Thickness(0, 3, 0, 10);
        panel.Children.Add(hint);

        newCharacterNameInput = new TextBox
        {
            Height = 40,
            Text = newCharacterNameDraft,
            Padding = new Thickness(11, 7, 11, 7),
            Background = card,
            Foreground = Brushes.White,
            BorderBrush = line,
            BorderThickness = new Thickness(1),
            FontSize = 12,
            CaretBrush = Brushes.White,
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = "От 3 до 16 символов: латинские буквы, цифры и подчёркивание"
        };
        newCharacterNameInput.TextChanged += (_, _) => newCharacterNameDraft = newCharacterNameInput.Text;
        panel.Children.Add(newCharacterNameInput);

        if (!string.IsNullOrWhiteSpace(characterFormError))
        {
            var error = T(characterFormError, 9, false, "#FFFF7B83");
            error.Margin = new Thickness(0, 7, 0, 0);
            error.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(error);
        }

        var actions = new Grid { Margin = new Thickness(0, 16, 0, 0) };
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        var cancel = B("Отмена", (_, _) =>
        {
            showCreateCharacterPanel = false;
            characterFormError = null;
            newCharacterNameDraft = "";
            RebuildCharacterDropdown();
        }, true);
        cancel.Height = 38;
        cancel.MinHeight = 38;
        cancel.Margin = new Thickness(0, 0, 5, 0);
        actions.Children.Add(cancel);

        var submit = B("Создать", (_, _) => CreateLocalCharacter(newCharacterNameInput?.Text ?? ""), true);
        submit.Height = 38;
        submit.MinHeight = 38;
        submit.Margin = new Thickness(5, 0, 0, 0);
        Grid.SetColumn(submit, 1);
        actions.Children.Add(submit);
        panel.Children.Add(actions);
        return panel;
    }

    private FrameworkElement BuildDeleteCharacterConfirmation(CharacterProfile character)
    {
        var panel = new StackPanel();
        panel.Children.Add(T("Удалить " + character.Name + "?", 11, true));
        var description = T("Персонаж и его локальный скин будут удалены с этого компьютера.", 9, false, "#FFB8ADB5");
        description.Margin = new Thickness(0, 5, 0, 10);
        panel.Children.Add(description);

        Button? remove = null;
        var confirm = new CheckBox
        {
            Content = "Подтверждаю удаление",
            Foreground = Brushes.White,
            FontSize = 10,
            Margin = new Thickness(0, 0, 0, 10)
        };
        confirm.Checked += (_, _) =>
        {
            deleteCharacterConfirmed = true;
            if (remove is not null) remove.IsEnabled = true;
        };
        confirm.Unchecked += (_, _) =>
        {
            deleteCharacterConfirmed = false;
            if (remove is not null) remove.IsEnabled = false;
        };
        panel.Children.Add(confirm);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = B("Отмена", (_, _) =>
        {
            confirmingDeleteCharacterId = null;
            deleteCharacterConfirmed = false;
            RebuildCharacterDropdown();
        }, true);
        cancel.Margin = new Thickness(0, 0, 6, 0);
        actions.Children.Add(cancel);
        remove = B("Удалить", (_, _) => DeleteLocalCharacter(character.Id), true);
        remove.IsEnabled = false;
        actions.Children.Add(remove);
        panel.Children.Add(actions);
        return panel;
    }

    private void RefreshCharacterControls()
    {
        if (characterDropdownButton is not null)
            characterDropdownButton.Child = BuildCharacterSelectorContent();
        if (skinUploadButton is not null)
        {
            skinUploadButton.IsEnabled = ActiveLocalCharacter is not null;
            skinUploadButton.ToolTip = ActiveLocalCharacter is null
                ? "Сначала создайте персонажа"
                : "Загрузить PNG-скин для " + ActiveLocalCharacter.Name;
        }
        RebuildCharacterDropdown();
    }

    private BitmapSource GetDefaultCharacterHead() =>
        CreateCrispCharacterHead(LoadSkinBitmap(DefaultSteveSkinBase64));

    private BitmapSource GetCharacterHead(CharacterProfile character)
    {
        var active = character.Id == activeLocalCharacterId;
        string cacheKey;
        string? skinPath = null;
        if (active && profileSkinBitmap is not null)
        {
            cacheKey = character.Id + "|active|" + character.SkinFile + "|" +
                GetSkinContentKey(profileSkinBitmap);
        }
        else
        {
            skinPath = string.IsNullOrWhiteSpace(character.SkinFile)
                ? null
                : ResolveCharacterSkinPath(character.SkinFile);
            if (skinPath is not null && File.Exists(skinPath))
            {
                var info = new FileInfo(skinPath);
                cacheKey = character.Id + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
            }
            else
            {
                cacheKey = character.Id + "|default";
            }
        }

        if (characterHeadBitmapCache.TryGetValue(cacheKey, out var cached))
            return cached;

        BitmapSource source = active && profileSkinBitmap is not null
            ? profileSkinBitmap
            : LoadSkinBitmap(DefaultSteveSkinBase64);

        if (!active && skinPath is not null && File.Exists(skinPath))
        {
            try { source = LoadLocalSkin(skinPath); }
            catch { /* Keep the default Steve head if the cached skin is damaged. */ }
        }

        var head = CreateCrispCharacterHead(source);
        if (characterHeadBitmapCache.Count >= 12)
            characterHeadBitmapCache.Clear();
        characterHeadBitmapCache[cacheKey] = head;
        return head;
    }

    private static BitmapSource CreateCrispCharacterHead(BitmapSource skin)
    {
        // The Minecraft front-face UV is only 8×8 texels. Upscale it with
        // nearest-neighbour sampling before WPF lays it out at avatar size;
        // this preserves every source pixel instead of smoothing the texture.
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

    private static Image CreateCharacterHeadImage(BitmapSource source)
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

    private void SelectLocalCharacter(string id)
    {
        var result = CurrentCharacterSelector.ViewModel.SelectCharacter(id);
        if (!result.Succeeded)
        {
            ToastMsg(result.Message ?? "Не удалось выбрать персонажа.");
            return;
        }

        ApplyActiveCharacterSkin();
        openCharacterMenuId = null;
        confirmingDeleteCharacterId = null;
        showCreateCharacterPanel = false;
        newCharacterNameDraft = "";
        RefreshCharacterControls();
        RebuildCharacterDropdown();
    }

    private void CreateLocalCharacter(string name)
    {
        var result = CurrentCharacterSelector.ViewModel.CreateCharacter(name);
        if (!result.Succeeded)
        {
            characterFormError = result.Message ?? "Не удалось создать персонажа.";
            RebuildCharacterDropdown();
            return;
        }

        showCreateCharacterPanel = false;
        characterFormError = null;
        newCharacterNameDraft = "";
        ApplyActiveCharacterSkin();
        isCharacterDropdownOpen = true;
        RefreshCharacterControls();
        RebuildCharacterDropdown();
        ToastMsg("Персонаж создан и сохранён на этом компьютере.");
    }

    private void DeleteLocalCharacter(string id)
    {
        if (!deleteCharacterConfirmed)
            return;

        var wasActive = id == activeLocalCharacterId;
        var result = CurrentCharacterSelector.ViewModel.DeleteCharacter(id);
        if (!result.Succeeded)
        {
            characterFormError = result.Message ?? "Не удалось удалить персонажа.";
            RebuildCharacterDropdown();
            return;
        }

        if (wasActive)
            ApplyActiveCharacterSkin();

        openCharacterMenuId = null;
        confirmingDeleteCharacterId = null;
        deleteCharacterConfirmed = false;
        RefreshCharacterControls();

        if (!string.IsNullOrWhiteSpace(result.WarningMessage))
            ToastMsg(result.WarningMessage);
        else
            ToastMsg("Персонаж удалён из локального профиля.");
    }

    private void UploadSkinForActiveCharacter()
    {
        var character = ActiveLocalCharacter;
        if (character is null || profileSkinViewer is null)
            return;

        var dialog = new OpenFileDialog
        {
            Title = "Выберите Minecraft-скин",
            Filter = "PNG Minecraft skin (*.png)|*.png",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var bitmap = LoadLocalSkin(dialog.FileName);
            var safeFileName = character.Id + ".png";
            var targetPath = characterService.ResolveSkinPath(safeFileName);
            if (targetPath is null)
                throw new InvalidDataException("Недопустимый путь для файла скина.");

            SaveSkinPng(bitmap, targetPath);
            var result = characterService.UpdateSkin(
                character.Id,
                safeFileName,
                profileSkinViewer.ModelType);

            if (!result.Succeeded)
            {
                ToastMsg(result.Message ?? "Не удалось сохранить данные скина.");
                return;
            }

            profileSkinBitmap = bitmap;
            SynchronizeCharacterPreview();
            characterHeadBitmapCache.Remove(character.Id);
            RefreshCharacterControls();
            ToastMsg("Скин загружен и сохранён для персонажа " + character.Name + ".");
        }
        catch (Exception ex)
        {
            ToastMsg("Не удалось загрузить скин: " + ex.Message);
        }
    }
}
