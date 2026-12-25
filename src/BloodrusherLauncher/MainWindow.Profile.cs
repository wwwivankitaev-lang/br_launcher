using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BloodrusherLauncher;

public partial class MainWindow : Window
{
    private MinecraftSkinViewer? profileSkinViewer;
    private Border? profileSkinPreviewHost;
    private BitmapSource? profileSkinBitmap;
    private string? profileSkinAppliedKey;
    private readonly Dictionary<string, Task<PreparedMinecraftSkin>> preparedProfileSkins = new(StringComparer.Ordinal);
    private Task<ProfilePreviewAssets>? profilePreviewAssetsTask;
    private readonly CancellationTokenSource profilePreviewLifetime = new();
    private System.Windows.Threading.DispatcherOperation? profilePreviewPreparationOperation;
    private MinecraftSkinViewerState profilePreviewViewState = MinecraftSkinViewerState.Default;
    private long profilePreviewGeneration;
    private bool profileSkinPreviewIsEmpty;
    private const string DefaultSteveSkinBase64 = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAADY0lEQVR4Xu2ZP2/UQBTEU4ciRSISRRFKCDUFBXU+AE26FCDRIVHzQVLyzeiQUkEQVSQaEDIZS3N6+d3a672zT/iyoxut7fd2/Wb8b33e2cng6f5+c3x42LiNy2rfXL5trt59bKllrnO8KeD9kcxbCRL67Pi4Faw2Lqv1zhgftYgedO2na3sxdJSfn54uBHpZrWIWn+IoBWTQt4++2GBYbMoAtTrNfeTJTVwCfSL7YoORM8Db//78/oC+FDje7JC7BESKNxXjeLODhbuNy2p/f/2yJNxUjOPNDrnH4KYM4P4ZXxk5gVPHWU8X2J/xlaEB+07xqeOsJ4Wu/sxbCRos3ti8g3iXHxpXLPWU6OvPeiLcP4qO+3Kc/YqQK7AkvrUG7O4+adn8umua+5ub1ylwSgO07vG97PjDXoXIFSheXl41Z2cvFgZoWdsocCoD4jYb0BUvRnx7U3HxdFOrO+63H3fN9fXn5s/9Y03Usrb5zhz7iB6Pb4ekY+8/fGrJ2laFx/N++tYfGKBli1ar53juOS/GPhwvt66Cvd4WtCY4dtxGxn4LnJ+fN6KTIm5ubtKdAnJHnEc9Ho1YdBc4Fg8K84tRDRjRABfFoqsB/5MBFkx6R110nguJdNxFeTzmxfwUc7EclUe9S6Bw8+TkpDk4OEhSsSEGuNh1DOCZYnKMFJVHvUug8DEM0I4Vc7FeZl7MTzEXy1F51LsECh/LgMgpDODZEs+ajRrAAkQW21d0n8i+GMepBlQDttQA1mUeHR0lyTzqXQI7iAaF04BXL18vCZqdAWGitwTN/FKMoKBHZ0C85uK1lyLzhuRTUJcB0lJiwIVw30xiQOos8NFOsS+fc/1SUrhx0f5aVlRUVKShGxG3VVRUDIInJxU71YyKdcApcpwqp6bQJMfbeuReggbBLzrcPgcUGxDf7Ai9+TGfb4OMj429vb1mHXK82YGCSsnxKqaG786+FksvmfgniTj0D47/BtWAasAjM8CFkvx3lnQe/yCN4rsYc1nPxsGPJvxy1EV/eaJ4kdNZshqwTQbw9BYpmKwGVAOqAQuyb64/c6mnGBRfagA/cnZ95Y3kR9HRcXt724jcngLFi+7PwmdhAGdufeBX49TX4z4ol8JLDeDrbympvxgUXw0oNIBz/VKynlL8A2pCifZGHIBsAAAAAElFTkSuQmCC";

    private void Profile()
    {
        var columns = TwoColumns(1.08, .92);
        columns.Tag = "FillRemainingSpace";

        EnsureLocalCharactersLoaded();
        var character = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
        character.Children.Add(T("ИГРОВОЙ ПЕРСОНАЖ", 9, false, "#FFB8ADB5"));
        character.Children.Add(BuildMinecraftCharacterPreview());

        var characterHint = T("Зажмите левую кнопку мыши и перемещайте курсор, чтобы вращать персонажа", 9, false, "#FFB8ADB5");
        characterHint.TextWrapping = TextWrapping.Wrap;
        characterHint.HorizontalAlignment = HorizontalAlignment.Center;
        characterHint.Margin = new Thickness(8, 8, 8, 2);
        character.Children.Add(characterHint);
        character.Children.Add(BuildProfileCharacterControls());
        columns.Children.Add(C(character, new Thickness(12)));

        var right = S(T("Статистика персонажа", 15, true));
        var statGrid = ResponsiveGrid(2, 2, 1);
        foreach (var st in new[] { ("Время в игре", "127 ч. 34 мин."), ("Дни на сервере", "48 дней"),
            ("Достижения", "24 / 68"), ("Уровень", "42") })
            statGrid.Children.Add(C(S(T(st.Item1, 9, false, "#FFB8ADB5"), T(st.Item2, 15, true)), new Thickness(9)));
        right.Children.Add(statGrid);

        var security = S(T("Аккаунт и безопасность", 15, true),
            T("Управление доступом и защитой учётной записи", 9, false, "#FFB8ADB5"));
        foreach (var item in new[] { ("Пароль", "Изменение пароля аккаунта", "Настроено"),
            ("Электронная почта", "Привязка и подтверждение почты", "Не привязана"),
            ("Телефон", "Привязка номера для защиты", "Не привязан"),
            ("Двухфакторная аутентификация", "Дополнительная защита аккаунта", "Не настроена") })
        {
            var rowContent = new Grid { Margin = new Thickness(2, 5, 2, 5) };
            rowContent.ColumnDefinitions.Add(new ColumnDefinition());
            rowContent.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var labels = S(T(item.Item1, 11, true), T(item.Item2, 9, false, "#FFB8ADB5"));
            Grid.SetColumn(labels, 0);
            rowContent.Children.Add(labels);
            var state = T(item.Item3, 9, true,
                item.Item3 == "Настроено" ? "#FF69D889" : "#FFB8ADB5");
            state.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(state, 1);
            rowContent.Children.Add(state);

            var rowButton = B("", (_, _) =>
                ShowModal(item.Item1, item.Item2 + ". Настройка будет подключена на следующем этапе."), true);
            rowButton.Content = rowContent;
            rowButton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            rowButton.Padding = new Thickness(10, 5, 10, 5);
            rowButton.Margin = new Thickness(0, 3, 0, 0);
            rowButton.MinHeight = 48;
            rowButton.BorderBrush = line;
            rowButton.BorderThickness = new Thickness(1);
            security.Children.Add(rowButton);
        }
        right.Children.Add(C(security, new Thickness(10)));
        Grid.SetColumn(right, 1);
        columns.Children.Add(right);
        PageContent.Children.Add(columns);
    }


    private FrameworkElement BuildMinecraftCharacterPreview()
    {
        profileSkinPreviewHost = new Border
        {
            Height = 560,
            MinHeight = 500,
            Margin = new Thickness(0, 8, 0, 0),
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(68, 43, 53)),
            Background = new SolidColorBrush(Color.FromRgb(20, 15, 21)),
            ClipToBounds = true,
            Child = CreateProfilePreviewPlaceholder("Загружаем 3D-персонажа…")
        };

        // Build the page shell immediately; wait for immutable geometry and artwork asynchronously.
        SynchronizeCharacterPreview();
        return profileSkinPreviewHost;
    }

    private static FrameworkElement CreateProfilePreviewPlaceholder(string message)
        => new Grid
        {
            Background = Brushes.Transparent,
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    Foreground = new SolidColorBrush(Color.FromRgb(184, 173, 181)),
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            }
        };

    private static Image CreateProfileArtwork(BitmapSource source, ScaleTransform artworkScale)
        => new()
        {
            Source = source,
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.Both,
            SnapsToDevicePixels = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsHitTestVisible = false,
            RenderTransformOrigin = new Point(.5, .5),
            RenderTransform = artworkScale
        };

    private static Grid CreateProfilePreviewSurface(MinecraftSkinViewer viewer, ProfilePreviewAssets assets)
    {
        var artworkScale = new ScaleTransform(viewer.ZoomFactor, viewer.ZoomFactor);
        var personArtwork = CreateProfileArtwork(assets.PersonBackground, artworkScale);
        var foregroundArtwork = CreateProfileArtwork(assets.PersonForeground, artworkScale);
        viewer.ZoomChanged += zoom =>
        {
            artworkScale.ScaleX = zoom;
            artworkScale.ScaleY = zoom;
        };

        var previewSurface = new Grid
        {
            ClipToBounds = true,
            Background = new SolidColorBrush(Color.FromRgb(20, 15, 21))
        };
        previewSurface.Children.Add(personArtwork);
        previewSurface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Far, assets.LeafSprites));
        previewSurface.Children.Add(foregroundArtwork);
        previewSurface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Middle, assets.LeafSprites));
        previewSurface.Children.Add(viewer);
        previewSurface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Near, assets.LeafSprites));

        var roundedClip = new RectangleGeometry { RadiusX = 9, RadiusY = 9 };
        void UpdatePreviewClip()
        {
            if (previewSurface.ActualWidth > 0 && previewSurface.ActualHeight > 0)
                roundedClip.Rect = new Rect(0, 0, previewSurface.ActualWidth, previewSurface.ActualHeight);
        }
        previewSurface.Clip = roundedClip;
        previewSurface.SizeChanged += (_, _) => UpdatePreviewClip();
        previewSurface.Loaded += (_, _) => UpdatePreviewClip();
        return previewSurface;
    }

    private static BitmapSource CreateEmptyCharacterSkinBitmap()
    {
        const int size = 64;
        const byte gray = 132;
        const byte alpha = 255;
        const int bytesPerPixel = 4;
        var stride = size * bytesPerPixel;
        var pixels = new byte[stride * size];

        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var offset = y * stride + x * bytesPerPixel;
            pixels[offset] = gray;
            pixels[offset + 1] = gray;
            pixels[offset + 2] = gray;
            pixels[offset + 3] = alpha;
        }

        var bitmap = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
        bitmap.WritePixels(new Int32Rect(0, 0, size, size), pixels, stride, 0);
        bitmap.Freeze();
        return bitmap;
    }

    private BitmapSource GetCurrentProfileSkin()
    {
        if (CurrentCharacterPreviewState != CharacterPreviewState.ActiveCharacter)
            return CreateEmptyCharacterSkinBitmap();

        profileSkinBitmap ??= LoadSkinBitmap(DefaultSteveSkinBase64);
        return profileSkinBitmap;
    }

    private static string GetSkinContentKey(BitmapSource source)
    {
        BitmapSource bgra = source.Format == PixelFormats.Bgra32
            ? source
            : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        var stride = checked(bgra.PixelWidth * 4);
        var pixels = new byte[checked(stride * bgra.PixelHeight)];
        bgra.CopyPixels(pixels, stride, 0);
        return Convert.ToHexString(SHA256.HashData(pixels));
    }

    private string GetPreparedProfileSkinKey(BitmapSource source)
    {
        var characterId = ActiveLocalCharacter?.Id ?? "empty-profile";
        return characterId + "|" + GetSkinContentKey(source);
    }

    private Task<PreparedMinecraftSkin> GetPreparedProfileSkinTask(BitmapSource source, string contentKey)
    {
        if (preparedProfileSkins.TryGetValue(contentKey, out var cached) && !cached.IsFaulted && !cached.IsCanceled)
            return cached;

        preparedProfileSkins.Remove(contentKey);
        var token = profilePreviewLifetime.Token;
        var task = Task.Run(() =>
        {
            var timer = Stopwatch.StartNew();
            var prepared = PreparedMinecraftSkin.Prepare(source, token);
            timer.Stop();
            ProfilePreviewDiagnostics.Write(
                "skin-geometry-prepared",
                $"elapsedMs={timer.ElapsedMilliseconds}; model={prepared.ModelType}; content={contentKey[..Math.Min(12, contentKey.Length)]}");
            return prepared;
        }, token);
        preparedProfileSkins[contentKey] = task;

        if (preparedProfileSkins.Count > 4)
        {
            foreach (var old in new List<string>(preparedProfileSkins.Keys))
            {
                if (old == contentKey)
                    continue;
                if (preparedProfileSkins[old].IsCompleted)
                {
                    preparedProfileSkins.Remove(old);
                    if (preparedProfileSkins.Count <= 4)
                        break;
                }
            }
        }
        return task;
    }

    private Task<ProfilePreviewAssets> GetProfilePreviewAssetsTask()
    {
        if (profilePreviewAssetsTask is null || profilePreviewAssetsTask.IsFaulted || profilePreviewAssetsTask.IsCanceled)
            profilePreviewAssetsTask = ProfilePreviewAssets.PrepareAsync(profilePreviewLifetime.Token);
        return profilePreviewAssetsTask;
    }

    private void ReleaseProfileSkinViewer()
    {
        if (profileSkinViewer is not null)
        {
            profilePreviewViewState = profileSkinViewer.CaptureViewState();
            ProfilePreviewDiagnostics.Write("viewer-released", "page navigation; WPF viewer disposed");
        }

        // Never keep a live Viewport3D across page navigation. Only frozen preparation data remains cached.
        profilePreviewGeneration++;
        if (profileSkinPreviewHost is not null)
            profileSkinPreviewHost.Child = null;
        profileSkinViewer = null;
        profileSkinPreviewHost = null;
        profileSkinAppliedKey = null;
        profileSkinPreviewIsEmpty = false;
    }

    private void SynchronizeCharacterPreview(bool recreateViewer = false)
    {
        var host = profileSkinPreviewHost;
        if (host is null)
            return;

        var isEmptyState = CurrentCharacterPreviewState != CharacterPreviewState.ActiveCharacter;
        var skin = GetCurrentProfileSkin();
        var contentKey = GetPreparedProfileSkinKey(skin);

        if (!recreateViewer && profileSkinViewer is not null &&
            profileSkinPreviewIsEmpty == isEmptyState &&
            string.Equals(profileSkinAppliedKey, contentKey, StringComparison.Ordinal))
        {
            ProfilePreviewDiagnostics.Write("viewer-cache-hit", "prepared skin unchanged; page viewer retained");
            return;
        }

        if (profileSkinViewer is not null)
            profilePreviewViewState = profileSkinViewer.CaptureViewState();

        profileSkinViewer = null;
        profileSkinAppliedKey = null;
        profileSkinPreviewIsEmpty = isEmptyState;
        host.Child = CreateProfilePreviewPlaceholder("Загружаем 3D-персонажа…");

        var generation = ++profilePreviewGeneration;
        _ = AttachPreparedProfilePreviewAsync(host, generation, isEmptyState, skin, contentKey, profilePreviewViewState);
    }

    private async Task AttachPreparedProfilePreviewAsync(
        Border host, long generation, bool isEmptyState, BitmapSource skin, string contentKey, MinecraftSkinViewerState viewState)
    {
        var waitTimer = Stopwatch.StartNew();
        try
        {
            // Let Navigate finish and allow WPF to render the lightweight page
            // shell before any viewer/Viewport3D wrappers are assembled.
            await System.Windows.Threading.Dispatcher.Yield(
                System.Windows.Threading.DispatcherPriority.Background);

            var skinTask = GetPreparedProfileSkinTask(skin, contentKey);
            var assetsTask = GetProfilePreviewAssetsTask();
            await Task.WhenAll(skinTask, assetsTask);

            if (isClosing || generation != profilePreviewGeneration ||
                !ReferenceEquals(host, profileSkinPreviewHost) || activePage != "Профиль")
                return;

            var currentSkin = GetCurrentProfileSkin();
            if (!string.Equals(GetPreparedProfileSkinKey(currentSkin), contentKey, StringComparison.Ordinal) ||
                (CurrentCharacterPreviewState != CharacterPreviewState.ActiveCharacter) != isEmptyState)
            {
                SynchronizeCharacterPreview();
                return;
            }

            var prepared = await skinTask;
            var assets = await assetsTask;
            var assemblyTimer = Stopwatch.StartNew();
            var viewer = new MinecraftSkinViewer(prepared)
            {
                Height = 560,
                MinHeight = 500,
                Opacity = isEmptyState ? 0.5 : 1.0
            };
            viewer.RestoreViewState(viewState);
            var surface = CreateProfilePreviewSurface(viewer, assets);
            assemblyTimer.Stop();

            if (isClosing || generation != profilePreviewGeneration ||
                !ReferenceEquals(host, profileSkinPreviewHost) || activePage != "Профиль")
                return;

            host.Child = surface;
            profileSkinViewer = viewer;
            profileSkinAppliedKey = contentKey;
            profileSkinPreviewIsEmpty = isEmptyState;
            waitTimer.Stop();
            ProfilePreviewDiagnostics.Write("viewer-attached",
                $"model={viewer.ModelType}; waitMs={waitTimer.ElapsedMilliseconds}; uiAssemblyMs={assemblyTimer.ElapsedMilliseconds}; generation={generation}");
        }
        catch (OperationCanceledException)
        {
            ProfilePreviewDiagnostics.Write("preview-preparation-cancelled", $"generation={generation}");
        }
        catch (Exception ex)
        {
            waitTimer.Stop();
            ProfilePreviewDiagnostics.Write("preview-attach-failed",
                $"waitMs={waitTimer.ElapsedMilliseconds}; generation={generation}; {ex}");
            if (!isClosing && generation == profilePreviewGeneration &&
                ReferenceEquals(host, profileSkinPreviewHost) && activePage == "Профиль")
            {
                host.Child = CreateProfilePreviewPlaceholder("Не удалось подготовить 3D-модель");
                ToastMsg("Не удалось подготовить 3D-персонажа. Подробности записаны в журнале.");
            }
        }
    }

    private void QueueProfilePreviewPreparation()
    {
        if (!IsLoaded || isClosing ||
            profilePreviewPreparationOperation?.Status == System.Windows.Threading.DispatcherOperationStatus.Pending)
            return;

        ProfilePreviewDiagnostics.Write("preload-queued", "background geometry and artwork preparation");
        profilePreviewPreparationOperation = Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.ContextIdle,
            new Action(StartProfilePreviewPreparation));
    }

    private void StartProfilePreviewPreparation()
    {
        profilePreviewPreparationOperation = null;
        if (!IsLoaded || isClosing)
            return;

        var stopwatch = Stopwatch.StartNew();
        try
        {
            EnsureLocalCharactersLoaded();
            var skin = GetCurrentProfileSkin();
            var key = GetPreparedProfileSkinKey(skin);
            var skinTask = GetPreparedProfileSkinTask(skin, key);
            var assetsTask = GetProfilePreviewAssetsTask();
            _ = LogStartupPreviewPreparationAsync(skinTask, assetsTask, stopwatch);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            ProfilePreviewDiagnostics.Write("preload-start-failed", ex.ToString());
        }
    }

    private async Task LogStartupPreviewPreparationAsync(
        Task<PreparedMinecraftSkin> skinTask, Task<ProfilePreviewAssets> assetsTask, Stopwatch stopwatch)
    {
        try
        {
            await Task.WhenAll(skinTask, assetsTask);
            stopwatch.Stop();
            var prepared = await skinTask;
            ProfilePreviewDiagnostics.Write("preload-completed",
                $"elapsedMs={stopwatch.ElapsedMilliseconds}; model={prepared.ModelType}; geometryParts={prepared.Parts.Count}; assets=ready");
        }
        catch (OperationCanceledException)
        {
            stopwatch.Stop();
            ProfilePreviewDiagnostics.Write("preload-cancelled", $"elapsedMs={stopwatch.ElapsedMilliseconds}");
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            ProfilePreviewDiagnostics.Write("preload-failed", $"elapsedMs={stopwatch.ElapsedMilliseconds}; {ex}");
        }
    }

    private void CancelProfilePreviewPreparation()
    {
        if (profilePreviewPreparationOperation?.Status == System.Windows.Threading.DispatcherOperationStatus.Pending)
            profilePreviewPreparationOperation.Abort();
        profilePreviewPreparationOperation = null;
    }

    private void DisposeProfileSkinPreviewCache()
    {
        profilePreviewGeneration++;
        if (profileSkinPreviewHost is not null)
            profileSkinPreviewHost.Child = null;
        profileSkinViewer = null;
        profileSkinPreviewHost = null;
        profileSkinBitmap = null;
        profileSkinAppliedKey = null;
        preparedProfileSkins.Clear();
        profilePreviewAssetsTask = null;
        profilePreviewLifetime.Cancel();
        profilePreviewLifetime.Dispose();
    }
    private static System.Windows.Media.Imaging.BitmapSource LoadSkinBitmap(string base64)
    {
        var bytes = Convert.FromBase64String(base64);
        using var stream = new System.IO.MemoryStream(bytes);
        var bitmap = new System.Windows.Media.Imaging.BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();

        if (bitmap.PixelWidth != 64 || bitmap.PixelHeight != 64)
            throw new InvalidOperationException(
                $"Minecraft Java skin must be 64x64 pixels; received {bitmap.PixelWidth}x{bitmap.PixelHeight}.");

        return bitmap;
    }

}


/// <summary>
/// Non-fatal diagnostics for profile preview lifecycle events.
/// </summary>
internal static class ProfilePreviewDiagnostics
{
    private static readonly object Sync = new();
    private const long MaximumLogBytes = 1_048_576;

    private static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Bloodrusher", "Launcher", "Logs", "profile-preview.log");

    public static void Write(string eventName, string? details = null)
    {
        try
        {
            var safeEvent = (eventName ?? "unknown").Replace('\r', ' ').Replace('\n', ' ');
            var safeDetails = (details ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
            var line = $"{DateTimeOffset.UtcNow:O}\t{safeEvent}\t{safeDetails}{Environment.NewLine}";
            lock (Sync)
            {
                var path = LogPath;
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);
                if (File.Exists(path) && new FileInfo(path).Length >= MaximumLogBytes)
                {
                    var previous = path + ".1";
                    if (File.Exists(previous))
                        File.Delete(previous);
                    File.Move(path, previous);
                }
                File.AppendAllText(path, line);
            }
        }
        catch
        {
            // Diagnostics must never interfere with rendering or navigation.
        }
    }
}
