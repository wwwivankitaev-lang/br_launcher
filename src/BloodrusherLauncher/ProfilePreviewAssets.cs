using System;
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
/// Decoded away from the UI dispatcher and reused across viewer instances.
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
        => Task.Run(() => Prepare(cancellationToken), cancellationToken);

    private static ProfilePreviewAssets Prepare(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var background = LoadPhoto("person.webp", cancellationToken);
        var foreground = LoadPhoto("person1-converted.webp", cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var leaves = LeafSpriteData.CreateSprites();
        cancellationToken.ThrowIfCancellationRequested();

        return new ProfilePreviewAssets(background, foreground, leaves);
    }

    private static BitmapSource LoadPhoto(string fileName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = new Uri(
            $"pack://application:,,,/Assets/Photos/{Uri.EscapeDataString(fileName)}",
            UriKind.Absolute);
        var resource = Application.GetResourceStream(uri)
            ?? throw new FileNotFoundException($"Не найдено изображение профиля: {fileName}");

        using var stream = resource.Stream;
        using var image = Image.Load<Rgba32>(stream);
        var pixels = new byte[checked(image.Width * image.Height * 4)];
        image.CopyPixelDataTo(pixels);

        // ImageSharp returns RGBA; WPF Bgra32 stores blue in the first byte.
        for (var i = 0; i < pixels.Length; i += 4)
        {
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
