using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace BloodrusherLauncher;

/// <summary>
/// Frozen photo and leaf bitmap resources needed by the profile preview.
/// Resource bytes are captured on the UI dispatcher; image decoding is done on a worker.
/// </summary>
internal sealed class ProfilePreviewAssets
{
    public BitmapSource PersonBackground { get; }
    public BitmapSource PersonForeground { get; }
    public BitmapSource[] LeafSprites { get; }

    private ProfilePreviewAssets(
        BitmapSource personBackground,
        BitmapSource personForeground,
        BitmapSource[] leafSprites)
    {
        PersonBackground = personBackground;
        PersonForeground = personForeground;
        LeafSprites = leafSprites;
    }

    public static Task<ProfilePreviewAssets> PrepareAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var application = Application.Current;
        if (application is not null && !application.Dispatcher.CheckAccess())
            throw new InvalidOperationException("Profile resource bytes must be read on the WPF dispatcher.");

        // Pack-resource access is kept on the owning dispatcher. The relatively
        // small compressed streams are then decoded entirely on the worker.
        var backgroundBytes = ReadPhotoResource("person.webp");
        var foregroundBytes = ReadPhotoResource("person1-converted.webp");
        var leafBytes = LeafSpriteData.ReadSpriteResources();

        return Task.Run(() =>
        {
            var timer = Stopwatch.StartNew();
            var assets = Prepare(backgroundBytes, foregroundBytes, leafBytes, cancellationToken);
            timer.Stop();
            ProfilePreviewDiagnostics.Write(
                "profile-assets-prepared",
                $"elapsedMs={timer.ElapsedMilliseconds}; photoBitmaps=2; leafSprites={assets.LeafSprites.Length}");
            return assets;
        }, cancellationToken);
    }

    private static ProfilePreviewAssets Prepare(
        byte[] backgroundBytes,
        byte[] foregroundBytes,
        byte[][] leafBytes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var background = DecodePhoto(backgroundBytes, cancellationToken);
        var foreground = DecodePhoto(foregroundBytes, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var leaves = LeafSpriteData.CreateSprites(leafBytes);
        cancellationToken.ThrowIfCancellationRequested();

        return new ProfilePreviewAssets(background, foreground, leaves);
    }

    private static byte[] ReadPhotoResource(string fileName)
    {
        var uri = new Uri(
            $"pack://application:,,,/Assets/Photos/{Uri.EscapeDataString(fileName)}",
            UriKind.Absolute);
        var resource = Application.GetResourceStream(uri)
            ?? throw new FileNotFoundException($"Не найдено изображение профиля: {fileName}");

        using var stream = resource.Stream;
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static BitmapSource DecodePhoto(byte[] compressedBytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = new MemoryStream(compressedBytes, writable: false);
        using var image = Image.Load<Rgba32>(stream);
        var pixels = new byte[checked(image.Width * image.Height * 4)];
        image.CopyPixelDataTo(pixels);

        // ImageSharp returns RGBA; WPF Bgra32 stores blue in the first byte.
        for (var i = 0; i < pixels.Length; i += 4)
        {
            if ((i & 0xFFFF) == 0)
                cancellationToken.ThrowIfCancellationRequested();
            (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
        }

        var bitmap = BitmapSource.Create(
            image.Width, image.Height, 96, 96,
            PixelFormats.Bgra32, null, pixels, checked(image.Width * 4));
        bitmap.Freeze();
        return bitmap;
    }
}
