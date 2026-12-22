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
/// ImageSharp decodes WebP directly into BGRA pixel buffers for WPF.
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
        using var image = Image.Load<Bgra32>(stream);

        var width = image.Width;
        var height = image.Height;
        var stride = checked(width * 4);
        var pixels = new byte[checked(stride * height)];
        image.CopyPixelDataTo(pixels);

        var bitmap = BitmapSource.Create(
            width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        bitmap.Freeze();
        return bitmap;
    }
}
