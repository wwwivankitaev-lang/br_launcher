using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace BloodrusherLauncher;

/// <summary>
/// Loads the five original leaf variants from the project's WebP resources.
/// ImageSharp decodes WebP; WPF receives lossless BGRA pixel buffers.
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

    public static BitmapSource[] CreateSprites()
    {
        var sprites = new BitmapSource[SpriteFiles.Length];
        for (var i = 0; i < SpriteFiles.Length; i++)
            sprites[i] = LoadSprite(SpriteFiles[i]);

        return sprites;
    }

    private static BitmapSource LoadSprite(string fileName)
    {
        var uri = new Uri($"pack://application:,,,/Assets/Leaves/{Uri.EscapeDataString(fileName)}");
        var resource = Application.GetResourceStream(uri)
            ?? throw new FileNotFoundException($"Не найден ресурс листа: {fileName}");

        using var stream = resource.Stream;
        using var image = Image.Load<Rgba32>(stream);

        var width = image.Width;
        var height = image.Height;
        var stride = checked(width * 4);
        var rgba = new byte[checked(stride * height)];
        image.CopyPixelDataTo(rgba);

        // WPF's Bgra32 channel order is blue, green, red, alpha.
        var bgra = new byte[rgba.Length];
        for (var offset = 0; offset < rgba.Length; offset += 4)
        {
            bgra[offset] = rgba[offset + 2];
            bgra[offset + 1] = rgba[offset + 1];
            bgra[offset + 2] = rgba[offset];
            bgra[offset + 3] = rgba[offset + 3];
        }

        var bitmap = BitmapSource.Create(
            width, height, 96, 96, PixelFormats.Bgra32, null, bgra, stride);
        bitmap.Freeze();
        return bitmap;
    }
}
