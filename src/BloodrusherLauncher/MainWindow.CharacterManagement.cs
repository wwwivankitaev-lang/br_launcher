using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Bloodrusher.Application.Characters;
using Bloodrusher.Core.Characters;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private bool characterLoadErrorShown;
    private IReadOnlyList<CharacterProfile> localCharacters => characterService.Characters;

    private enum CharacterPreviewState { NoActiveCharacter, ActiveCharacter }

    private CharacterPreviewState CurrentCharacterPreviewState =>
        ActiveLocalCharacter is null
            ? CharacterPreviewState.NoActiveCharacter
            : CharacterPreviewState.ActiveCharacter;

    private CharacterProfile? ActiveLocalCharacter => characterService.ActiveCharacter;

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

        profileCharacterPreview.SetSkin(profileSkinBitmap, character is null);
    }

    private FrameworkElement BuildProfileCharacterControls(
        bool includeSkinUpload = true,
        bool homePlacement = false,
        double selectorHeight = 44)
    {
        var selector = homePlacement ? homeCharacterSelector : profileCharacterSelector;
        selector.Configure(
            showSkinUpload: includeSkinUpload,
            isHomePlacement: homePlacement,
            initialHeight: selectorHeight,
            buttonStyle: (Style)FindResource("SecondaryButtonStyle"));
        selector.ApplyTheme(card, muted, accent, line);
        return selector;
    }

    private void ReleaseProfileCharacterControls()
    {
        // Each page owns a separate selector and transient view state. Reset only
        // the selector belonging to the page that is leaving navigation.
        switch (activePage)
        {
            case "Главная":
                homeCharacterSelector.ResetForNavigation();
                break;
            case "Профиль":
                profileCharacterSelector.ResetForNavigation();
                break;
        }
    }

    private void OnCharacterServiceStateChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.CheckAccess())
        {
            ApplyActiveCharacterSkin();
            return;
        }

        _ = Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.DataBind,
            new Action(ApplyActiveCharacterSkin));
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

    private async void UploadSkinForActiveCharacter()
    {
        var character = ActiveLocalCharacter;
        if (character is null)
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

            var modelType = await profileCharacterPreview.GetModelTypeAsync(bitmap);
            SaveSkinPng(bitmap, targetPath);
            var result = characterService.UpdateSkin(
                character.Id,
                safeFileName,
                modelType);

            if (!result.Succeeded)
            {
                ToastMsg(result.Message ?? "Не удалось сохранить данные скина.");
                return;
            }

            profileSkinBitmap = bitmap;
            profileCharacterPreview.SetSkin(bitmap, empty: false);
            ToastMsg("Скин загружен и сохранён для персонажа " + character.Name + ".");
        }
        catch (Exception ex)
        {
            ToastMsg("Не удалось загрузить скин: " + ex.Message);
        }
    }
}
