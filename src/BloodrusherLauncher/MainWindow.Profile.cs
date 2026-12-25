using System;
using System.Diagnostics;
using System.IO;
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
    private System.Windows.Media.Imaging.BitmapSource? profileSkinBitmap;
    private BitmapSource? profileSkinAppliedBitmap;
    private System.Windows.Threading.DispatcherOperation? profilePreviewPreparationOperation;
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
        // Keep the prepared preview host alive across navigation. Its child tree
        // contains the viewer, artwork and particle layers and is reused as-is.
        profileSkinPreviewHost ??= new Border
        {
            Height = 560,
            MinHeight = 500,
            Margin = new Thickness(0, 8, 0, 0),
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(68, 43, 53)),
            Background = new SolidColorBrush(Color.FromRgb(20, 15, 21)),
            ClipToBounds = true
        };

        // This is a no-op for an unchanged, already prepared skin. It also
        // completes preparation when the user opens Profile before the idle
        // startup callback has run.
        SynchronizeCharacterPreview();
        return profileSkinPreviewHost;
    }

    private static Image CreateProfileArtwork(string assetName, ScaleTransform artworkScale)
    {
        var source = (PhotoBrush(assetName) as ImageBrush)?.ImageSource
            ?? throw new InvalidOperationException($"Не удалось загрузить Assets/Photos/{assetName}.");
        return new Image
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
    }

    private static Grid CreateProfilePreviewSurface(MinecraftSkinViewer viewer)
    {
        // Empty and populated profiles share the same composition stack.
        var artworkScale = new ScaleTransform(viewer.ZoomFactor, viewer.ZoomFactor);
        var personArtwork = CreateProfileArtwork("person.webp", artworkScale);
        var foregroundArtwork = CreateProfileArtwork("person1-converted.webp", artworkScale);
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
        previewSurface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Far));
        previewSurface.Children.Add(foregroundArtwork);
        previewSurface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Middle));
        previewSurface.Children.Add(viewer);
        previewSurface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Near));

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
            pixels[offset] = gray;     // Blue
            pixels[offset + 1] = gray; // Green
            pixels[offset + 2] = gray; // Red
            pixels[offset + 3] = alpha;
        }

        var bitmap = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
        bitmap.WritePixels(new Int32Rect(0, 0, size, size), pixels, stride, 0);
        bitmap.Freeze();
        return bitmap;
    }

    private void ReleaseProfileSkinViewer()
    {
        // Detach the cached host from the old page so it can be attached to a
        // newly built Profile page. Keep its child tree and viewer alive.
        if (profileSkinPreviewHost?.Parent is Panel parentPanel)
            parentPanel.Children.Remove(profileSkinPreviewHost);

        if (profileSkinPreviewHost is not null && profileSkinViewer is not null)
            ProfilePreviewDiagnostics.Write("viewer-cached", "profile page detached; preview retained for reuse");
    }

    private void SynchronizeCharacterPreview(bool recreateViewer = false)
    {
        if (profileSkinPreviewHost is null)
            return;

        var isEmptyState = CurrentCharacterPreviewState != CharacterPreviewState.ActiveCharacter;
        var currentViewerMatchesState = profileSkinViewer is not null &&
            profileSkinPreviewIsEmpty == isEmptyState;

        if (!recreateViewer && currentViewerMatchesState)
        {
            if (isEmptyState)
            {
                profileSkinViewer!.Opacity = 0.5;
                return;
            }

            profileSkinBitmap ??= LoadSkinBitmap(DefaultSteveSkinBase64);
            profileSkinViewer!.Opacity = 1.0;
            if (!ReferenceEquals(profileSkinAppliedBitmap, profileSkinBitmap))
            {
                profileSkinViewer.LoadSkin(profileSkinBitmap);
                profileSkinAppliedBitmap = profileSkinBitmap;
                ProfilePreviewDiagnostics.Write("skin-updated", $"model={profileSkinViewer.ModelType}");
            }
            else
            {
                ProfilePreviewDiagnostics.Write("skin-cache-hit", $"model={profileSkinViewer.ModelType}");
            }
            return;
        }

        // Preserve user-controlled orientation and zoom while replacing the
        // complete WPF control. The placeholder bitmap is presentation-only
        // and never overwrites the selected character's real skin bitmap.
        var viewState = profileSkinViewer?.CaptureViewState() ?? MinecraftSkinViewerState.Default;
        BitmapSource skinToDisplay;
        if (isEmptyState)
        {
            skinToDisplay = CreateEmptyCharacterSkinBitmap();
        }
        else
        {
            profileSkinBitmap ??= LoadSkinBitmap(DefaultSteveSkinBase64);
            skinToDisplay = profileSkinBitmap;
        }

        var viewer = new MinecraftSkinViewer(skinToDisplay)
        {
            Height = 560,
            MinHeight = 500,
            Opacity = isEmptyState ? 0.5 : 1.0
        };
        viewer.RestoreViewState(viewState);

        // Build replacement content before detaching the previous viewer. If
        // resource/artwork construction fails, the last valid preview remains.
        var replacementSurface = CreateProfilePreviewSurface(viewer);
        profileSkinViewer = viewer;
        profileSkinAppliedBitmap = skinToDisplay;
        profileSkinPreviewIsEmpty = isEmptyState;
        profileSkinPreviewHost.Child = replacementSurface;

        ProfilePreviewDiagnostics.Write(
            "viewer-recreated",
            $"state={(isEmptyState ? "empty" : "active")}; model={viewer.ModelType}; zoom={viewer.ZoomFactor:F3}");
    }

    private void QueueProfilePreviewPreparation()
    {
        if (!IsLoaded || isClosing ||
            (profileSkinPreviewHost is not null && profileSkinViewer is not null) ||
            profilePreviewPreparationOperation?.Status == System.Windows.Threading.DispatcherOperationStatus.Pending)
            return;

        ProfilePreviewDiagnostics.Write("preload-queued", "startup; priority=ContextIdle");
        profilePreviewPreparationOperation = Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.ContextIdle,
            new Action(PrepareProfilePreviewAtStartup));
    }

    private void PrepareProfilePreviewAtStartup()
    {
        profilePreviewPreparationOperation = null;
        if (!IsLoaded || isClosing)
            return;

        if (profileSkinPreviewHost is not null && profileSkinViewer is not null)
        {
            ProfilePreviewDiagnostics.Write("preload-skipped", "preview was already prepared before startup callback");
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        ProfilePreviewDiagnostics.Write("preload-started", "startup");
        try
        {
            // Character metadata and the selected skin are loaded before the
            // viewer is built. All WPF controls and 3D objects stay on this
            // window's Dispatcher; the callback runs after the first UI render.
            EnsureLocalCharactersLoaded();
            BuildMinecraftCharacterPreview();
            stopwatch.Stop();
            ProfilePreviewDiagnostics.Write(
                "preload-completed",
                $"elapsedMs={stopwatch.ElapsedMilliseconds}; state={(profileSkinPreviewIsEmpty ? "empty" : "active")}; model={profileSkinViewer?.ModelType ?? "none"}");
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            ProfilePreviewDiagnostics.Write(
                "preload-failed",
                $"elapsedMs={stopwatch.ElapsedMilliseconds}; {ex}");
            // Do not block or interrupt the Home page. Opening Profile later
            // will retry through BuildMinecraftCharacterPreview().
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
        if (profileSkinPreviewHost?.Parent is Panel parentPanel)
            parentPanel.Children.Remove(profileSkinPreviewHost);
        if (profileSkinPreviewHost is not null)
            profileSkinPreviewHost.Child = null;

        profileSkinPreviewHost = null;
        profileSkinViewer = null;
        profileSkinBitmap = null;
        profileSkinAppliedBitmap = null;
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
