using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private sealed class LocalCharacter
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "";
        public string? SkinFile { get; set; }
        public string ModelType { get; set; } = "classic";
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    }

    private sealed class LocalCharacterStore
    {
        public int Version { get; set; } = 1;
        public string? ActiveCharacterId { get; set; }
        public List<LocalCharacter> Characters { get; set; } = new();
    }

    private readonly List<LocalCharacter> localCharacters = new();
    private string? activeLocalCharacterId;
    private bool localCharactersLoaded;
    private bool showCreateCharacterPanel;
    private string? openCharacterMenuId;
    private string? confirmingDeleteCharacterId;
    private bool deleteCharacterConfirmed;
    private string? characterFormError;
    private Popup? characterDropdownPopup;
    private Button? characterDropdownButton;
    private Button? skinUploadButton;
    private TextBox? newCharacterNameInput;

    private static string CharacterDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Bloodrusher", "Launcher", "Characters");

    private static string CharacterStorePath => Path.Combine(CharacterDataDirectory, "characters.json");

    private void EnsureLocalCharactersLoaded()
    {
        if (localCharactersLoaded)
            return;

        localCharactersLoaded = true;
        try
        {
            Directory.CreateDirectory(CharacterDataDirectory);
            if (File.Exists(CharacterStorePath))
            {
                var store = JsonSerializer.Deserialize<LocalCharacterStore>(File.ReadAllText(CharacterStorePath));
                if (store is not null)
                {
                    localCharacters.AddRange(store.Characters.Where(c =>
                        !string.IsNullOrWhiteSpace(c.Id) &&
                        !string.IsNullOrWhiteSpace(c.Name) &&
                        Regex.IsMatch(c.Name, "^[A-Za-z0-9_]{3,16}$")));
                    activeLocalCharacterId = store.ActiveCharacterId;
                }
            }

            if (!localCharacters.Any(c => c.Id == activeLocalCharacterId))
                activeLocalCharacterId = localCharacters.FirstOrDefault()?.Id;
        }
        catch (Exception ex)
        {
            localCharacters.Clear();
            activeLocalCharacterId = null;
            ToastMsg("Не удалось прочитать локальные персонажи: " + ex.Message);
        }

        ApplyActiveCharacterSkin();
    }

    private void SaveLocalCharacters()
    {
        Directory.CreateDirectory(CharacterDataDirectory);
        var store = new LocalCharacterStore
        {
            ActiveCharacterId = activeLocalCharacterId,
            Characters = localCharacters
        };
        var json = JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true });
        var temporaryPath = CharacterStorePath + ".tmp";
        File.WriteAllText(temporaryPath, json);
        File.Move(temporaryPath, CharacterStorePath, true);
    }

    private LocalCharacter? ActiveLocalCharacter =>
        localCharacters.FirstOrDefault(c => c.Id == activeLocalCharacterId);

    private void ApplyActiveCharacterSkin()
    {
        var character = ActiveLocalCharacter;
        // Always begin with the built-in Steve skin so a character without a
        // custom texture never inherits the previous character's appearance.
        profileSkinBitmap = LoadSkinBitmap(DefaultSteveSkinBase64);
        if (character?.SkinFile is { Length: > 0 } fileName)
        {
            var fullPath = Path.Combine(CharacterDataDirectory, fileName);
            if (File.Exists(fullPath))
            {
                try
                {
                    profileSkinBitmap = LoadLocalSkin(fullPath);
                }
                catch (Exception ex)
                {
                    ToastMsg("Не удалось загрузить скин персонажа: " + ex.Message);
                }
            }
        }

        if (profileSkinViewer is not null && profileSkinBitmap is not null)
            profileSkinViewer.LoadSkin(profileSkinBitmap);
    }

    private static BitmapSource LoadLocalSkin(string path)
    {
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

    private FrameworkElement BuildProfileCharacterControls()
    {
        var panel = new StackPanel { Margin = new Thickness(0, 7, 0, 0) };

        skinUploadButton = B("⇧   Загрузить скин", (_, _) => UploadSkinForActiveCharacter());
        skinUploadButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        skinUploadButton.Height = 38;
        skinUploadButton.MinHeight = 38;
        skinUploadButton.Margin = new Thickness(0, 0, 0, 7);
        panel.Children.Add(skinUploadButton);

        characterDropdownButton = B("Нет персонажа  ▾", (_, _) =>
        {
            if (characterDropdownPopup is null)
                CreateCharacterDropdown();
            if (characterDropdownPopup is not null)
                characterDropdownPopup.IsOpen = !characterDropdownPopup.IsOpen;
        });
        characterDropdownButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        characterDropdownButton.Height = 42;
        characterDropdownButton.MinHeight = 42;
        panel.Children.Add(characterDropdownButton);

        CreateCharacterDropdown();
        RefreshCharacterControls();
        return panel;
    }

    private void CreateCharacterDropdown()
    {
        if (characterDropdownButton is null)
            return;

        characterDropdownPopup = new Popup
        {
            PlacementTarget = characterDropdownButton,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade,
            HorizontalOffset = 0,
            VerticalOffset = 5
        };
        RebuildCharacterDropdown();
    }

    private void RebuildCharacterDropdown()
    {
        if (characterDropdownPopup is null || characterDropdownButton is null)
            return;

        var content = new StackPanel();
        content.Children.Add(T("МОИ ПЕРСОНАЖИ", 9, true, "#FFB8ADB5"));

        if (localCharacters.Count == 0)
        {
            var empty = new Border
            {
                Background = card,
                BorderBrush = line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 7, 0, 7)
            };
            empty.Child = S(T("Нет персонажей", 12, true), T("Создайте первого персонажа, чтобы загрузить собственный скин.", 9, false, "#FFB8ADB5"));
            content.Children.Add(empty);
        }

        foreach (var character in localCharacters.ToArray())
        {
            var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var avatar = new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(6),
                Background = Brush("#FF17131A"),
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Image
                {
                    Source = GetCharacterHead(character),
                    Stretch = Stretch.Fill,
                    SnapsToDevicePixels = true
                }
            };
            row.Children.Add(avatar);

            var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            labels.Children.Add(T(character.Name, 11, true));
            labels.Children.Add(T(character.Id == activeLocalCharacterId ? "Активный персонаж" : "Персонаж", 8, false, "#FFB8ADB5"));
            Grid.SetColumn(labels, 1);
            row.Children.Add(labels);

            var more = B("⋯", (sender, args) =>
            {
                args.Handled = true;
                openCharacterMenuId = openCharacterMenuId == character.Id ? null : character.Id;
                confirmingDeleteCharacterId = null;
                deleteCharacterConfirmed = false;
                showCreateCharacterPanel = false;
                RebuildCharacterDropdown();
            }, true);
            more.Width = 34;
            more.MinWidth = 34;
            more.Height = 30;
            Grid.SetColumn(more, 2);
            row.Children.Add(more);

            var select = new Button
            {
                Content = row,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = character.Id == activeLocalCharacterId ? Brush("#332A141D") : Brushes.Transparent,
                BorderBrush = character.Id == activeLocalCharacterId ? accent : line,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 5, 7, 5),
                Margin = new Thickness(0, 2, 0, 2),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            select.Click += (_, _) => SelectLocalCharacter(character.Id);
            content.Children.Add(select);

            if (openCharacterMenuId == character.Id)
            {
                if (confirmingDeleteCharacterId == character.Id)
                    content.Children.Add(BuildDeleteCharacterConfirmation(character));
                else
                {
                    var delete = B("Удалить персонажа", (_, _) =>
                    {
                        confirmingDeleteCharacterId = character.Id;
                        deleteCharacterConfirmed = false;
                        RebuildCharacterDropdown();
                    });
                    delete.HorizontalAlignment = HorizontalAlignment.Stretch;
                    delete.Margin = new Thickness(38, 0, 0, 5);
                    content.Children.Add(delete);
                }
            }
        }

        var create = B("+  Создать нового персонажа", (_, _) =>
        {
            showCreateCharacterPanel = !showCreateCharacterPanel;
            openCharacterMenuId = null;
            confirmingDeleteCharacterId = null;
            characterFormError = null;
            RebuildCharacterDropdown();
        });
        create.HorizontalAlignment = HorizontalAlignment.Stretch;
        create.Margin = new Thickness(0, 8, 0, 0);
        content.Children.Add(create);

        if (showCreateCharacterPanel)
            content.Children.Add(BuildCreateCharacterPanel());

        var scroll = new ScrollViewer
        {
            Content = content,
            MaxHeight = 390,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        characterDropdownPopup.Child = new Border
        {
            Width = Math.Max(260, characterDropdownButton.ActualWidth),
            MaxHeight = 430,
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(10),
            Background = card,
            BorderBrush = line,
            BorderThickness = new Thickness(1),
            Child = scroll,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 22,
                ShadowDepth = 5,
                Opacity = .48
            }
        };
    }

    private FrameworkElement BuildCreateCharacterPanel()
    {
        var panel = new StackPanel { Margin = new Thickness(0, 9, 0, 0) };
        panel.Children.Add(T("НОВЫЙ ПЕРСОНАЖ", 9, true, "#FFB8ADB5"));
        newCharacterNameInput = new TextBox
        {
            Height = 36,
            Margin = new Thickness(0, 7, 0, 4),
            Padding = new Thickness(9, 6, 9, 6),
            Background = Brush("#FF17131A"),
            Foreground = Brushes.White,
            BorderBrush = line,
            BorderThickness = new Thickness(1),
            FontSize = 12,
            CaretBrush = Brushes.White,
            ToolTip = "От 3 до 16 символов: латинские буквы, цифры и подчёркивание"
        };
        panel.Children.Add(newCharacterNameInput);

        if (!string.IsNullOrWhiteSpace(characterFormError))
        {
            var error = T(characterFormError, 9, false, "#FFFF7B83");
            error.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(error);
        }

        var actions = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        var cancel = B("Отмена", (_, _) =>
        {
            showCreateCharacterPanel = false;
            characterFormError = null;
            RebuildCharacterDropdown();
        }, true);
        cancel.Margin = new Thickness(0, 0, 4, 0);
        actions.Children.Add(cancel);
        var submit = B("Создать", (_, _) => CreateLocalCharacter(newCharacterNameInput?.Text ?? ""), true);
        submit.Margin = new Thickness(4, 0, 0, 0);
        Grid.SetColumn(submit, 1);
        actions.Children.Add(submit);
        panel.Children.Add(actions);
        return new Border
        {
            Padding = new Thickness(10),
            Margin = new Thickness(0, 7, 0, 0),
            CornerRadius = new CornerRadius(8),
            Background = Brush("#221A1118"),
            BorderBrush = line,
            BorderThickness = new Thickness(1),
            Child = panel
        };
    }

    private FrameworkElement BuildDeleteCharacterConfirmation(LocalCharacter character)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 6, 0, 7) };
        panel.Children.Add(T("Удаление персонажа", 11, true));
        var description = T($"Вы действительно хотите удалить персонажа {character.Name}? Его локальные данные и скин будут удалены.", 9, false, "#FFB8ADB5");
        description.TextWrapping = TextWrapping.Wrap;
        description.Margin = new Thickness(0, 4, 0, 7);
        panel.Children.Add(description);

        var confirm = new CheckBox
        {
            Content = "Да, подтверждаю удаление",
            Foreground = Brushes.White,
            FontSize = 9,
            Margin = new Thickness(0, 0, 0, 8)
        };
        confirm.Checked += (_, _) => deleteCharacterConfirmed = true;
        confirm.Unchecked += (_, _) => deleteCharacterConfirmed = false;
        panel.Children.Add(confirm);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = B("Отмена", (_, _) =>
        {
            confirmingDeleteCharacterId = null;
            deleteCharacterConfirmed = false;
            RebuildCharacterDropdown();
        }, true);
        cancel.Margin = new Thickness(0, 0, 5, 0);
        actions.Children.Add(cancel);
        var remove = B("Удалить", (_, _) => DeleteLocalCharacter(character.Id), true);
        remove.IsEnabled = deleteCharacterConfirmed;
        actions.Children.Add(remove);
        panel.Children.Add(actions);
        return new Border
        {
            Padding = new Thickness(10),
            Margin = new Thickness(38, 0, 0, 6),
            CornerRadius = new CornerRadius(8),
            Background = Brush("#332A1118"),
            BorderBrush = Brush("#FF8B3542"),
            BorderThickness = new Thickness(1),
            Child = panel
        };
    }

    private void RefreshCharacterControls()
    {
        if (characterDropdownButton is not null)
        {
            characterDropdownButton.Content = (ActiveLocalCharacter?.Name ?? "Нет персонажа") + "  ▾";
        }
        if (skinUploadButton is not null)
            skinUploadButton.IsEnabled = ActiveLocalCharacter is not null;
        RebuildCharacterDropdown();
    }

    private BitmapSource GetCharacterHead(LocalCharacter character)
    {
        BitmapSource source = profileSkinBitmap!;
        if (!string.IsNullOrWhiteSpace(character.SkinFile))
        {
            var path = Path.Combine(CharacterDataDirectory, character.SkinFile);
            if (File.Exists(path))
            {
                try { source = LoadLocalSkin(path); }
                catch { /* Keep the default head if a cached skin is damaged. */ }
            }
        }
        var head = new CroppedBitmap(source, new Int32Rect(8, 8, 8, 8));
        head.Freeze();
        return head;
    }

    private void SelectLocalCharacter(string id)
    {
        if (!localCharacters.Any(c => c.Id == id))
            return;

        activeLocalCharacterId = id;
        openCharacterMenuId = null;
        confirmingDeleteCharacterId = null;
        showCreateCharacterPanel = false;
        ApplyActiveCharacterSkin();
        SaveLocalCharacters();
        RefreshCharacterControls();
        if (characterDropdownPopup is not null)
            characterDropdownPopup.IsOpen = false;
    }

    private void CreateLocalCharacter(string name)
    {
        name = name.Trim();
        if (!Regex.IsMatch(name, "^[A-Za-z0-9_]{3,16}$"))
        {
            characterFormError = "Никнейм должен содержать от 3 до 16 символов: A–Z, a–z, 0–9 или _.";
            RebuildCharacterDropdown();
            return;
        }
        if (localCharacters.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            characterFormError = "Персонаж с таким никнеймом уже существует в этом лаунчере.";
            RebuildCharacterDropdown();
            return;
        }

        var character = new LocalCharacter { Name = name };
        localCharacters.Add(character);
        activeLocalCharacterId = character.Id;
        showCreateCharacterPanel = false;
        characterFormError = null;
        try
        {
            SaveLocalCharacters();
            ApplyActiveCharacterSkin();
            RefreshCharacterControls();
            if (characterDropdownPopup is not null)
                characterDropdownPopup.IsOpen = false;
            ToastMsg("Персонаж создан и сохранён на этом компьютере.");
        }
        catch (Exception ex)
        {
            localCharacters.Remove(character);
            activeLocalCharacterId = localCharacters.FirstOrDefault()?.Id;
            characterFormError = "Не удалось сохранить персонажа: " + ex.Message;
            RebuildCharacterDropdown();
        }
    }

    private void DeleteLocalCharacter(string id)
    {
        if (!deleteCharacterConfirmed)
            return;

        var character = localCharacters.FirstOrDefault(c => c.Id == id);
        if (character is null)
            return;

        var wasActive = character.Id == activeLocalCharacterId;
        localCharacters.Remove(character);
        if (wasActive)
            activeLocalCharacterId = localCharacters.FirstOrDefault()?.Id;

        try
        {
            if (!string.IsNullOrWhiteSpace(character.SkinFile))
            {
                var skinPath = Path.Combine(CharacterDataDirectory, character.SkinFile);
                if (File.Exists(skinPath))
                    File.Delete(skinPath);
            }
            SaveLocalCharacters();
            if (wasActive)
                ApplyActiveCharacterSkin();
            openCharacterMenuId = null;
            confirmingDeleteCharacterId = null;
            deleteCharacterConfirmed = false;
            RefreshCharacterControls();
            ToastMsg("Персонаж удалён из локального профиля.");
        }
        catch (Exception ex)
        {
            localCharacters.Add(character);
            if (wasActive)
                activeLocalCharacterId = character.Id;
            characterFormError = "Не удалось удалить персонажа: " + ex.Message;
            RebuildCharacterDropdown();
        }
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
            var targetPath = Path.Combine(CharacterDataDirectory, safeFileName);
            SaveSkinPng(bitmap, targetPath);

            profileSkinViewer.LoadSkin(bitmap);
            profileSkinBitmap = profileSkinViewer.SkinSource ?? bitmap;
            character.SkinFile = safeFileName;
            character.ModelType = profileSkinViewer.ModelType;
            SaveLocalCharacters();
            RefreshCharacterControls();
            ToastMsg("Скин загружен и сохранён для персонажа " + character.Name + ".");
        }
        catch (Exception ex)
        {
            ToastMsg("Не удалось загрузить скин: " + ex.Message);
        }
    }
}
