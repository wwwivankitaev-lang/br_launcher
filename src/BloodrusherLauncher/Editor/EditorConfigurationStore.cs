using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace BloodrusherLauncher.Editor;

public sealed class EditorTextSettings
{
    public string Text { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Scale { get; set; } = 1.0;
}

public sealed class EditorButtonSettings
{
    public string Text { get; set; } = "";
    public double Width { get; set; }
    public double Height { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double RestScale { get; set; } = .98;
    public double HoverScale { get; set; } = 1.0;
}

public sealed class EditorCardSettings
{
    public string Id { get; set; } = "";
    public double PanelX { get; set; }
    public double PanelY { get; set; }
    public double PanelWidth { get; set; }
    public double PanelHeight { get; set; }
    public double CardRestScale { get; set; } = .98;
    public double CardHoverScale { get; set; } = 1.0;
    public double ParallaxStrength { get; set; } = .51;
    public double ImageScale { get; set; } = 1.03;
    public double ImageHoverScale { get; set; } = 1.02;
    public double ImageX { get; set; }
    public double ImageY { get; set; }
    public string? ImagePath { get; set; }
    public List<EditorTextSettings> Texts { get; set; } = new();
    public List<EditorButtonSettings> Buttons { get; set; } = new();
}

public sealed class EditorConfiguration
{
    public int SchemaVersion { get; set; } = 3;
    public Dictionary<string, EditorCardSettings> Cards { get; set; } = new(StringComparer.Ordinal);
}

public sealed class EditorConfigurationStore
{
    private readonly string fallbackPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BloodrusherLauncher", "editor-layout.json");

    // Keep user-customized layout and artwork beside the launcher executable.
    // This folder can be copied to the developer or player build without rebuilding.
    public string AssetDirectory => Path.Combine(AppContext.BaseDirectory, "EditorLayout");

    private string? LegacyAssetDirectory
    {
        get
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, "src", "BloodrusherLauncher", "Assets", "EditorLayout");
                if (Directory.Exists(candidate) && !string.Equals(candidate, AssetDirectory, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }
            return null;
        }
    }

    private void MigrateLegacyAssets()
    {
        var legacy = LegacyAssetDirectory;
        if (legacy == null) return;
        foreach (var source in Directory.EnumerateFiles(legacy, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(legacy, source);
            var destination = Path.Combine(AssetDirectory, relative);
            if (File.Exists(destination)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(source, destination);
        }
    }

    public string ResolveImagePath(string? storedPath)
    {
        if (string.IsNullOrWhiteSpace(storedPath)) return "";
        if (Path.IsPathRooted(storedPath)) return storedPath;
        return Path.Combine(AssetDirectory, storedPath.Replace('/', Path.DirectorySeparatorChar));
    }

    public EditorConfiguration Load()
    {
        try
        {
            MigrateLegacyAssets();
            var path = Path.Combine(AssetDirectory, "editor-layout.json");
            if (File.Exists(path))
                return JsonSerializer.Deserialize<EditorConfiguration>(File.ReadAllText(path)) ?? new();
#if PLAYER_BUILD
            var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/EditorLayout/editor-layout.json", UriKind.Absolute));
            if (resource == null) return new();
            using (resource.Stream)
                return JsonSerializer.Deserialize<EditorConfiguration>(resource.Stream) ?? new();
#else
            return File.Exists(fallbackPath)
                ? JsonSerializer.Deserialize<EditorConfiguration>(File.ReadAllText(fallbackPath)) ?? new()
                : new();
#endif
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or UriFormatException or ArgumentException)
        {
            return new();
        }
    }

    public void Save(EditorConfiguration configuration)
    {
        var path = Path.Combine(AssetDirectory, "editor-layout.json");
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(configuration, new JsonSerializerOptions { WriteIndented = true }));
        if (File.Exists(path)) File.Replace(temporary, path, null);
        else File.Move(temporary, path);
    }

    public static void LoadPackagedImage(Image image, string relativePath)
    {
        var uri = new Uri("pack://application:,,,/Assets/EditorLayout/" + relativePath.Replace(Path.DirectorySeparatorChar, '/'), UriKind.Absolute);
        var bitmap = new System.Windows.Media.Imaging.BitmapImage();
        bitmap.BeginInit();
        bitmap.UriSource = uri;
        bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
        bitmap.EndInit();
        bitmap.Freeze();
        image.Source = bitmap;
    }

    public static string CreateId(string category, string title, int index)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(category + "|" + title + "|" + index));
        return Convert.ToHexString(hash.AsSpan(0, 8)).ToLowerInvariant();
    }
}
