using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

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
            using var image = Image.Load<Bgra32>(stream);
            var stride = checked(image.Width * 4);
            var pixels = new byte[checked(stride * image.Height)];
            image.CopyPixelDataTo(pixels);

            var bitmap = BitmapSource.Create(
                image.Width, image.Height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            bitmap.Freeze();
            sprites[i] = bitmap;
        }

        return sprites;
    }
}
