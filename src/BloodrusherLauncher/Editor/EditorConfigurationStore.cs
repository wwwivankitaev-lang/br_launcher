using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BloodrusherLauncher.Editor;

public sealed class EditorCardSettings
{
    public string Id { get; set; } = "";
    public string Category { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string? ImagePath { get; set; }
    public double ImageScale { get; set; } = 1.03;
}

public sealed class EditorConfiguration
{
    public int SchemaVersion { get; set; } = 1;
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
            return File.Exists(path)
                ? JsonSerializer.Deserialize<EditorConfiguration>(File.ReadAllText(path)) ?? new()
                : new();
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

    public static string CreateId(string category, string title)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(category + "|" + title));
        return Convert.ToHexString(hash.AsSpan(0, 8)).ToLowerInvariant();
    }
}
