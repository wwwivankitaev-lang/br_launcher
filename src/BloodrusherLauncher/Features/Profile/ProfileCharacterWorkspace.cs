using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Bloodrusher.Application.Characters;
using Bloodrusher.Application.Features;
using Bloodrusher.Core.Characters;
using Microsoft.Win32;

namespace BloodrusherLauncher;

/// <summary>
/// Owns the Profile feature's WPF-specific composition and lifecycle:
/// character selection, local skin import, skin-to-preview synchronization,
/// and the expensive 3D preview control. The shell only composes this workspace
/// into the page and forwards window lifecycle/theme events.
/// </summary>
public sealed class ProfileCharacterWorkspace : IDisposable
{
    private readonly Window owner;
    private readonly ICharacterService characterService;
    private readonly ProfilePageViewModel viewModel;
    private readonly string defaultSkinBase64;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Action<string> notify;
    private bool characterLoadErrorShown;
    private bool disposed;

    public ProfileCharacterWorkspace(
        Window owner,
        ICharacterService characterService,
        ProfilePageViewModel viewModel,
        string defaultSkinBase64,
        Style selectorButtonStyle,
        Action<string> notify)
    {
        this.owner = owner ?? throw new ArgumentNullException(nameof(owner));
        this.characterService = characterService ?? throw new ArgumentNullException(nameof(characterService));
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        this.defaultSkinBase64 = defaultSkinBase64 ?? throw new ArgumentNullException(nameof(defaultSkinBase64));
        this.notify = notify ?? throw new ArgumentNullException(nameof(notify));

        Preview = new MinecraftCharacterPreview { Margin = new Thickness(0, 8, 0, 0) };
        Selector = new CharacterSelectorView(
            this.characterService,
            this.viewModel.CharacterSelector,
            this.defaultSkinBase64);
        Selector.Configure(
            showSkinUpload: true,
            isHomePlacement: false,
            initialHeight: 44,
            buttonStyle: selectorButtonStyle);

        Preview.ErrorOccurred += OnPreviewError;
        Selector.NotificationRequested += OnNotificationRequested;
        Selector.SkinUploadRequested += OnSkinUploadRequested;
        this.characterService.StateChanged += OnCharacterServiceStateChanged;
    }

    public MinecraftCharacterPreview Preview { get; }

    public CharacterSelectorView Selector { get; }

    public bool CanRefresh => !disposed && Preview.IsLoaded && Preview.IsVisible;

    public bool IsPreviewLoaded => Preview.IsLoaded;

    public bool HasViewer => Preview.HasViewer;

    public void ApplyTheme(Brush card, Brush muted, Brush accent, Brush line)
    {
        ThrowIfDisposed();
        Selector.ApplyTheme(card, muted, accent, line);
    }

    public void EnsureCharactersLoaded()
    {
        ThrowIfDisposed();

        if (!characterService.IsLoaded)
        {
            var result = characterService.Load();
            if (!result.Succeeded && !characterLoadErrorShown)
            {
                characterLoadErrorShown = true;
                notify(result.Message ?? "Не удалось загрузить локальных персонажей.");
            }
        }

        ApplyActiveCharacterSkin();
    }

    public void Warmup()
    {
        if (!disposed)
            Preview.Warmup();
    }

    public void Deactivate()
    {
        if (!disposed)
            Preview.Deactivate();
    }

    public void Refresh()
    {
        ThrowIfDisposed();
        if (CanRefresh)
            Preview.Refresh();
    }

    public void ResetForNavigation()
    {
        if (!disposed)
            Selector.ResetForNavigation();
    }

    private void ApplyActiveCharacterSkin()
    {
        if (disposed)
            return;

        var character = characterService.ActiveCharacter;
        BitmapSource? skin = character is null ? null : LoadSkinBitmap(defaultSkinBase64);

        if (character?.SkinFile is { Length: > 0 } fileName)
        {
            var fullPath = characterService.ResolveSkinPath(fileName);
            if (fullPath is null)
            {
                notify("В локальных данных персонажа указано недопустимое имя файла скина.");
            }
            else if (File.Exists(fullPath))
            {
                try
                {
                    skin = LoadLocalSkin(fullPath);
                }
                catch (Exception exception)
                {
                    // A persisted skin is optional user data. WPF image decoding can
                    // throw FileFormatException/COM exceptions as well as IO errors;
                    // never let one damaged PNG terminate launcher startup/navigation.
                    ProfilePreviewDiagnostics.Write(
                        "character-skin-load-failed",
                        $"characterId={character.Id}; file={fileName}; error={exception}");
                    notify("Не удалось загрузить скин персонажа. Используется стандартный скин. " + exception.Message);
                }
            }
        }

        Preview.SetSkin(skin, empty: character is null);
    }

    private void OnCharacterServiceStateChanged(object? sender, EventArgs e)
    {
        if (disposed || Preview.Dispatcher.HasShutdownStarted || Preview.Dispatcher.HasShutdownFinished)
            return;

        if (Preview.Dispatcher.CheckAccess())
        {
            ApplyActiveCharacterSkin();
            return;
        }

        _ = Preview.Dispatcher.BeginInvoke(
            DispatcherPriority.DataBind,
            new Action(ApplyActiveCharacterSkin));
    }

    private void OnPreviewError(string message)
    {
        if (!disposed)
            notify(message);
    }

    private void OnNotificationRequested(string message)
    {
        if (!disposed)
            notify(message);
    }

    private async void OnSkinUploadRequested(object? sender, EventArgs e)
        => await UploadSkinAsync();

    private async Task UploadSkinAsync()
    {
        var character = characterService.ActiveCharacter;
        if (disposed || character is null)
            return;

        var dialog = new OpenFileDialog
        {
            Title = "Выберите Minecraft-скин",
            Filter = "PNG Minecraft skin (*.png)|*.png",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(owner) != true)
            return;

        string? createdSkinPath = null;
        var cancellationToken = lifetime.Token;
        try
        {
            var bitmap = LoadLocalSkin(dialog.FileName);
            var modelType = await Preview.GetModelTypeAsync(bitmap, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            // Do not write a skin against a character that the user switched
            // while background model detection was running.
            if (characterService.ActiveCharacter?.Id != character.Id)
                return;

            // Immutable filenames let the metadata switch atomically to the new
            // image. The previous skin remains valid if persistence fails.
            var safeFileName = character.Id + "-" + Guid.NewGuid().ToString("N") + ".png";
            createdSkinPath = characterService.ResolveSkinPath(safeFileName)
                ?? throw new InvalidDataException("Недопустимый путь для файла скина.");

            SaveSkinPng(bitmap, createdSkinPath);
            var result = characterService.UpdateSkin(character.Id, safeFileName, modelType);
            if (!result.Succeeded)
            {
                TryDelete(createdSkinPath);
                notify(result.Message ?? "Не удалось сохранить данные скина.");
                return;
            }

            Preview.SetSkin(bitmap, empty: false);
            if (!string.IsNullOrWhiteSpace(character.SkinFile))
            {
                var previousPath = characterService.ResolveSkinPath(character.SkinFile);
                if (previousPath is not null &&
                    !string.Equals(previousPath, createdSkinPath, StringComparison.OrdinalIgnoreCase))
                    TryDelete(previousPath);
            }

            notify("Скин загружен и сохранён для персонажа " + character.Name + ".");
        }
        catch (OperationCanceledException)
        {
            if (createdSkinPath is not null)
                TryDelete(createdSkinPath);
        }
        catch (Exception exception)
        {
            if (createdSkinPath is not null)
                TryDelete(createdSkinPath);
            notify("Не удалось загрузить скин: " + exception.Message);
        }
    }

    private static BitmapSource LoadSkinBitmap(string base64)
    {
        var bytes = Convert.FromBase64String(base64);
        using var stream = new MemoryStream(bytes);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();

        if (bitmap.PixelWidth != 64 || bitmap.PixelHeight != 64)
            throw new InvalidDataException(
                $"Minecraft Java skin must be 64x64 pixels; received {bitmap.PixelWidth}x{bitmap.PixelHeight}.");

        return bitmap;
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
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        encoder.Save(stream);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException)
        {
            // A stale immutable skin file is harmless; persisted metadata remains authoritative.
        }
        catch (UnauthorizedAccessException)
        {
            // A stale immutable skin file is harmless; persisted metadata remains authoritative.
        }
    }

    private void ThrowIfDisposed()
        => ObjectDisposedException.ThrowIf(disposed, this);

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        characterService.StateChanged -= OnCharacterServiceStateChanged;
        Preview.ErrorOccurred -= OnPreviewError;
        Selector.NotificationRequested -= OnNotificationRequested;
        Selector.SkinUploadRequested -= OnSkinUploadRequested;
        lifetime.Cancel();
        Preview.Dispose();
        Selector.Dispose();
        lifetime.Dispose();
    }
}
