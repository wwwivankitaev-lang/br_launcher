using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BloodrusherLauncher;

/// <summary>
/// Owns the WPF 3D preview, preparation cache and its visual lifetime.
/// The owner supplies a frozen skin bitmap; no profile page controls are
/// referenced from this component.
/// </summary>
public partial class MinecraftCharacterPreview : UserControl, IDisposable
{
    private readonly Dictionary<string, Task<PreparedMinecraftSkin>> preparedSkins =
        new(StringComparer.Ordinal);
    private readonly CancellationTokenSource lifetime = new();

    private Task<ProfilePreviewAssets>? assetsTask;
    private MinecraftSkinViewer? viewer;
    private BitmapSource? requestedSkin;
    private string? appliedSkinKey;
    private MinecraftSkinViewerState viewState = MinecraftSkinViewerState.Default;
    private long generation;
    private bool isEmpty;
    private bool disposed;

    public MinecraftCharacterPreview()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public event Action<string>? ErrorOccurred;

    public bool HasViewer => viewer is not null;

    public string ModelType => viewer?.ModelType ?? "classic";

    public void SetSkin(BitmapSource? skin, bool empty)
    {
        ThrowIfDisposed();
        if (skin is not null && !skin.IsFrozen)
        {
            var copy = new WriteableBitmap(skin);
            copy.Freeze();
            skin = copy;
        }

        requestedSkin = skin;
        isEmpty = empty;
        if (IsLoaded)
            Synchronize(recreateViewer: false);
    }


    /// <summary>
    /// Starts cache preparation without requiring the control to be attached
    /// to the visual tree. The page attaches the live Viewport3D only on demand.
    /// </summary>
    public void Warmup()
    {
        if (!disposed)
            _ = WarmupCacheAsync();
    }

    private async Task WarmupCacheAsync()
    {
        try
        {
            await PreloadAsync();
        }
        catch (OperationCanceledException)
        {
            // Expected during application shutdown.
        }
        catch (Exception exception)
        {
            ProfilePreviewDiagnostics.Write("preview-warmup-failed", exception.ToString());
        }
    }

    public void Refresh()
    {
        if (disposed || !IsLoaded)
            return;

        Synchronize(recreateViewer: true);
    }

    /// <summary>Warm the immutable skin and artwork caches without creating a Viewport3D.</summary>
    public async Task PreloadAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        var skin = GetRequestedSkin();
        var key = GetSkinContentKey(skin);
        try
        {
            var skinTask = GetPreparedSkinTask(skin, key);
            var backgroundTask = GetAssetsTask();
            await Task.WhenAll(skinTask, backgroundTask).WaitAsync(cancellationToken);
            ProfilePreviewDiagnostics.Write(
                "preload-completed",
                $"model={(await skinTask).ModelType}; generation={generation}");
        }
        catch (OperationCanceledException)
        {
            ProfilePreviewDiagnostics.Write("preload-cancelled", "caller cancelled preview preload");
            throw;
        }
        catch (Exception exception)
        {
            ProfilePreviewDiagnostics.Write("preload-failed", exception.ToString());
            throw;
        }
    }

    /// <summary>
    /// Determines the model arm type using the same cached background preparation
    /// that will be used to render the uploaded skin.
    /// </summary>
    public async Task<string> GetModelTypeAsync(
        BitmapSource skin,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(skin);
        var safeSkin = FreezeCopyIfNeeded(skin);
        var key = GetSkinContentKey(safeSkin);
        var prepared = await GetPreparedSkinTask(safeSkin, key).WaitAsync(cancellationToken);
        return prepared.ModelType;
    }

    public void Deactivate()
    {
        if (viewer is not null)
        {
            viewState = viewer.CaptureViewState();
            ProfilePreviewDiagnostics.Write("viewer-released", "page navigation; WPF viewer disposed");
        }

        generation++;
        PreviewHost.Child = CreatePreviewPlaceholder("Загружаем 3D-персонажа…");
        viewer = null;
        appliedSkinKey = null;
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        generation++;
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
        DeactivateVisuals();
        lifetime.Cancel();
        lifetime.Dispose();
        ErrorOccurred = null;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (disposed)
            return;

        _ = PreloadAndAttachAsync();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
        => Deactivate();

    private async Task PreloadAndAttachAsync()
    {
        try
        {
            await PreloadAsync();
            if (!disposed && IsLoaded)
                Synchronize(recreateViewer: false);
        }
        catch (OperationCanceledException)
        {
            // Expected when the application is closing.
        }
        catch (Exception exception)
        {
            ProfilePreviewDiagnostics.Write("preview-warmup-failed", exception.ToString());
            if (!disposed && IsLoaded)
                ErrorOccurred?.Invoke("Не удалось подготовить 3D-превью. Подробности записаны в журнал.");
        }
    }

    private void Synchronize(bool recreateViewer)
    {
        if (disposed || !IsLoaded)
            return;

        var skin = GetRequestedSkin();
        var key = GetSkinContentKey(skin);
        if (!recreateViewer && viewer is not null &&
            string.Equals(appliedSkinKey, key, StringComparison.Ordinal))
        {
            ProfilePreviewDiagnostics.Write("viewer-cache-hit", "prepared skin unchanged");
            return;
        }

        if (viewer is not null)
            viewState = viewer.CaptureViewState();

        viewer = null;
        appliedSkinKey = null;
        PreviewHost.Child = CreatePreviewPlaceholder("Загружаем 3D-персонажа…");
        var currentGeneration = ++generation;
        _ = AttachPreparedPreviewAsync(currentGeneration, skin, key, viewState, isEmpty);
    }

    private async Task AttachPreparedPreviewAsync(
        long currentGeneration,
        BitmapSource skin,
        string contentKey,
        MinecraftSkinViewerState state,
        bool emptyState)
    {
        var waitTimer = Stopwatch.StartNew();
        try
        {
            await Dispatcher.Yield(DispatcherPriority.Background);
            var skinTask = GetPreparedSkinTask(skin, contentKey);
            var backgroundTask = GetAssetsTask();
            await Task.WhenAll(skinTask, backgroundTask);

            if (!CanAttach(currentGeneration))
                return;

            var currentSkin = GetRequestedSkin();
            if (!string.Equals(GetSkinContentKey(currentSkin), contentKey, StringComparison.Ordinal))
            {
                Synchronize(recreateViewer: false);
                return;
            }

            var prepared = await skinTask;
            var assets = await backgroundTask;
            var assemblyTimer = Stopwatch.StartNew();
            var nextViewer = new MinecraftSkinViewer(prepared)
            {
                Height = 560,
                MinHeight = 500,
                Opacity = emptyState ? .5 : 1.0
            };
            nextViewer.RestoreViewState(state);
            var surface = CreatePreviewSurface(nextViewer, assets);
            assemblyTimer.Stop();

            if (!CanAttach(currentGeneration))
                return;

            PreviewHost.Child = surface;
            viewer = nextViewer;
            appliedSkinKey = contentKey;
            waitTimer.Stop();
            ProfilePreviewDiagnostics.Write(
                "viewer-attached",
                $"model={nextViewer.ModelType}; waitMs={waitTimer.ElapsedMilliseconds}; uiAssemblyMs={assemblyTimer.ElapsedMilliseconds}; generation={currentGeneration}");
        }
        catch (OperationCanceledException)
        {
            ProfilePreviewDiagnostics.Write("preview-preparation-cancelled", $"generation={currentGeneration}");
        }
        catch (Exception exception)
        {
            waitTimer.Stop();
            ProfilePreviewDiagnostics.Write(
                "preview-attach-failed",
                $"waitMs={waitTimer.ElapsedMilliseconds}; generation={currentGeneration}; {exception}");
            if (CanAttach(currentGeneration))
            {
                PreviewHost.Child = CreatePreviewPlaceholder("Не удалось подготовить 3D-модель");
                ErrorOccurred?.Invoke("Не удалось подготовить 3D-персонажа. Подробности записаны в журнал.");
            }
        }
    }

    private bool CanAttach(long requestedGeneration)
        => !disposed && !lifetime.IsCancellationRequested &&
           requestedGeneration == generation && IsLoaded;

    private Task<PreparedMinecraftSkin> GetPreparedSkinTask(BitmapSource skin, string contentKey)
    {
        if (preparedSkins.TryGetValue(contentKey, out var cached) &&
            !cached.IsFaulted && !cached.IsCanceled)
            return cached;

        preparedSkins.Remove(contentKey);
        var token = lifetime.Token;
        var task = Task.Run(() =>
        {
            var timer = Stopwatch.StartNew();
            var prepared = PreparedMinecraftSkin.Prepare(skin, token);
            timer.Stop();
            ProfilePreviewDiagnostics.Write(
                "skin-geometry-prepared",
                $"elapsedMs={timer.ElapsedMilliseconds}; model={prepared.ModelType}; content={contentKey[..Math.Min(12, contentKey.Length)]}");
            return prepared;
        }, token);
        preparedSkins[contentKey] = task;

        if (preparedSkins.Count > 4)
        {
            foreach (var oldKey in new List<string>(preparedSkins.Keys))
            {
                if (oldKey == contentKey)
                    continue;
                if (preparedSkins[oldKey].IsCompleted)
                {
                    preparedSkins.Remove(oldKey);
                    if (preparedSkins.Count <= 4)
                        break;
                }
            }
        }

        return task;
    }

    private Task<ProfilePreviewAssets> GetAssetsTask()
    {
        if (assetsTask is null || assetsTask.IsFaulted || assetsTask.IsCanceled)
            assetsTask = ProfilePreviewAssets.PrepareAsync(lifetime.Token);
        return assetsTask;
    }

    private BitmapSource GetRequestedSkin()
    {
        if (requestedSkin is not null)
            return requestedSkin;

        return isEmpty ? CreateEmptySkin() : CreateFallbackSkin();
    }

    private static BitmapSource CreateFallbackSkin()
    {
        const string skin = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAADY0lEQVR4Xu2ZP2/UQBTEU4ciRSISRRFKCDUFBXU+AE26FCDRIVHzQVLyzeiQUkEQVSQaEDIZS3N6+d3a672zT/iyoxut7fd2/Wb8b33e2cng6f5+c3x42LiNy2rfXL5trt59bKllrnO8KeD9kcxbCRL67Pi4Faw2Lqv1zhgftYgedO2na3sxdJSfn54uBHpZrWIWn+IoBWTQt4++2GBYbMoAtTrNfeTJTVwCfSL7YoORM8Db//78/oC+FDje7JC7BESKNxXjeLODhbuNy2p/f/2yJNxUjOPNDrnH4KYM4P4ZXxk5gVPHWU8X2J/xlaEB+07xqeOsJ4Wu/sxbCRos3ti8g3iXHxpXLPWU6OvPeiLcP4qO+3Kc/YqQK7AkvrUG7O4+adn8umua+5ub1ylwSgO07vG97PjDXoXIFSheXl41Z2cvFgZoWdsocCoD4jYb0BUvRnx7U3HxdFOrO+63H3fN9fXn5s/9Y03Usrb5zhz7iB6Pb4ekY+8/fGrJ2laFx/N++tYfGKBli1ar53juOS/GPhwvt66Cvd4WtCY4dtxGxn4LnJ+fN6KTIm5ubtKdAnJHnEc9Ho1YdBc4Fg8K84tRDRjRABfFoqsB/5MBFkx6R110nguJdNxFeTzmxfwUc7EclUe9S6Bw8+TkpDk4OEhSsSEGuNh1DOCZYnKMFJVHvUug8DEM0I4Vc7FeZl7MTzEXy1F51LsECh/LgMgpDODZEs+ajRrAAkQW21d0n8i+GMepBlQDttQA1mUeHR0lyTzqXQI7iAaF04BXL18vCZqdAWGitwTN/FKMoKBHZ0C85uK1lyLzhuRTUJcB0lJiwIVw30xiQOos8NFOsS+fc/1SUrhx0f5aVlRUVKShGxG3VVRUDIInJxU71YyKdcApcpwqp6bQJMfbeuReggbBLzrcPgcUGxDf7Ai9+TGfb4OMj429vb1mHXK82YGCSsnxKqaG786+FksvmfgniTj0D47/BtWAasAjM8CFkvx3lnQe/yCN4rsYc1nPxsGPJvxy1EV/eaJ4kdNZshqwTQbw9BYpmKwGVAOqAQuyb64/c6mnGBRfagA/cnZ95Y3kR9HRcXt724jcngLFi+7PwmdhAGdufeBX49TX4z4ol8JLDeDrbympvxgUXw0oNIBz/VKynlL8A2pCifZGHIBsAAAAAElFTkSuQmCC";
        var bytes = Convert.FromBase64String(skin);
        using var stream = new System.IO.MemoryStream(bytes);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static BitmapSource CreateEmptySkin()
    {
        const int size = 64;
        const int stride = size * 4;
        var pixels = new byte[stride * size];
        for (var index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = 132;
            pixels[index + 1] = 132;
            pixels[index + 2] = 132;
            pixels[index + 3] = 255;
        }

        var bitmap = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
        bitmap.WritePixels(new Int32Rect(0, 0, size, size), pixels, stride, 0);
        bitmap.Freeze();
        return bitmap;
    }

    private static BitmapSource FreezeCopyIfNeeded(BitmapSource source)
    {
        if (source.IsFrozen)
            return source;

        var copy = new WriteableBitmap(source);
        copy.Freeze();
        return copy;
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

    private static Grid CreatePreviewPlaceholder(string message)
    {
        var grid = new Grid { Background = Brushes.Transparent };
        grid.Children.Add(new TextBlock
        {
            Text = message,
            Foreground = new SolidColorBrush(Color.FromRgb(184, 173, 181)),
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });
        return grid;
    }

    private static Grid CreatePreviewSurface(MinecraftSkinViewer skinViewer, ProfilePreviewAssets assets)
    {
        var artworkScale = new ScaleTransform(skinViewer.ZoomFactor, skinViewer.ZoomFactor);
        Image CreateArtwork(BitmapSource source) => new()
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

        skinViewer.ZoomChanged += zoom =>
        {
            artworkScale.ScaleX = zoom;
            artworkScale.ScaleY = zoom;
        };

        var surface = new Grid
        {
            ClipToBounds = true,
            Background = new SolidColorBrush(Color.FromRgb(20, 15, 21))
        };
        surface.Children.Add(CreateArtwork(assets.PersonBackground));
        surface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Far, assets.LeafSprites));
        surface.Children.Add(CreateArtwork(assets.PersonForeground));
        surface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Middle, assets.LeafSprites));
        surface.Children.Add(skinViewer);
        surface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Near, assets.LeafSprites));

        var clip = new RectangleGeometry { RadiusX = 9, RadiusY = 9 };
        void UpdateClip()
        {
            if (surface.ActualWidth > 0 && surface.ActualHeight > 0)
                clip.Rect = new Rect(0, 0, surface.ActualWidth, surface.ActualHeight);
        }

        surface.Clip = clip;
        surface.SizeChanged += (_, _) => UpdateClip();
        surface.Loaded += (_, _) => UpdateClip();
        return surface;
    }

    private void DeactivateVisuals()
    {
        if (viewer is not null)
        {
            viewState = viewer.CaptureViewState();
            viewer = null;
        }
        PreviewHost.Child = null;
        appliedSkinKey = null;
    }


    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
    }
}
