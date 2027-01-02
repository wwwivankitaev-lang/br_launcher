using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BloodrusherLauncher;

/// <summary>
/// Reads compressed leaf resource bytes on the UI thread and decodes the sprites
/// into frozen WPF bitmaps on the profile preparation worker.
/// </summary>
internal static class LeafSpriteData
{
    private static readonly string[] SpriteFiles =
    [
        "Красный пиксельный листок-4-converted.webp",
        "Пиксельный красный листик-6-converted.webp",
        "Пиксельный красный листок-2-converted.webp",
        "Пиксельный красный листок-5-converted.webp",
        "Пиксельный красный листочек-3-converted.webp"
    ];

    public static byte[][] ReadSpriteResources()
    {
        var resources = new byte[SpriteFiles.Length][];
        for (var i = 0; i < SpriteFiles.Length; i++)
        {
            var uri = new Uri($"pack://application:,,,/Assets/Leaves/{Uri.EscapeDataString(SpriteFiles[i])}");
            var resource = Application.GetResourceStream(uri)
                ?? throw new FileNotFoundException($"Не найден ресурс листа: {SpriteFiles[i]}");

            using var stream = resource.Stream;
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            resources[i] = memory.ToArray();
        }

        return resources;
    }

    public static BitmapSource[] CreateSprites(byte[][] compressedResources)
    {
        ArgumentNullException.ThrowIfNull(compressedResources);
        if (compressedResources.Length != SpriteFiles.Length)
            throw new ArgumentException("Unexpected number of leaf sprite resources.", nameof(compressedResources));

        var sprites = new BitmapSource[compressedResources.Length];
        for (var i = 0; i < compressedResources.Length; i++)
        {
            using var stream = new MemoryStream(compressedResources[i], writable: false);
            using var image = SkiaSharp.SKBitmap.Decode(stream)
                ?? throw new InvalidDataException("Не удалось декодировать изображение листа.");
            using var skImage = SkiaSharp.SKImage.FromBitmap(image);
            using var encoded = skImage.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100)
                ?? throw new InvalidDataException("Не удалось преобразовать изображение листа в PNG.");
            using var pngStream = new MemoryStream(encoded.ToArray(), writable: false);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = pngStream;
            bitmap.EndInit();
            bitmap.Freeze();
            sprites[i] = bitmap;
        }

        return sprites;
    }
}
