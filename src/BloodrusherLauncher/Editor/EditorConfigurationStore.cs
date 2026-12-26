using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BloodrusherLauncher.Editor;

public sealed class EditorTextSettings
{
    public string Text { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
}

public sealed class EditorButtonSettings
{
    public string Text { get; set; } = "";
    public double Width { get; set; }
    public double Height { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double HoverScale { get; set; } = 1.02;
}

public sealed class EditorCardSettings
{
    public string Id { get; set; } = "";
    public double PanelX { get; set; }
    public double PanelY { get; set; }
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
    public int SchemaVersion { get; set; } = 2;
    public Dictionary<string, EditorCardSettings> Cards { get; set; } = new(StringComparer.Ordinal);
}

public sealed class EditorConfigurationStore
{
    private readonly string path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BloodrusherLauncher", "editor-layout.json");

    public EditorConfiguration Load()
    {
        try
        {
            if (!File.Exists(path)) return new();
            return JsonSerializer.Deserialize<EditorConfiguration>(File.ReadAllText(path)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Save(EditorConfiguration configuration)
    {
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(configuration, new JsonSerializerOptions { WriteIndented = true }));
        if (File.Exists(path)) File.Replace(temporary, path, null);
        else File.Move(temporary, path);
    }

    public static string CreateId(string category, string title, int index)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(category + "|" + title + "|" + index));
        return Convert.ToHexString(hash.AsSpan(0, 8)).ToLowerInvariant();
    }
}
