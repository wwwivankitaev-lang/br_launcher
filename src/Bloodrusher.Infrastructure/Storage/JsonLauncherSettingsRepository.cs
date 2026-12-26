using System.Text.Json;
using System.Text.Json.Serialization;
using Bloodrusher.Application.Settings;

namespace Bloodrusher.Infrastructure.Storage;

/// <summary>
/// Atomic JSON persistence with a last-known-good backup.
/// </summary>
public sealed class JsonLauncherSettingsRepository : ILauncherSettingsRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    private readonly string filePath;
    private readonly string backupPath;

    public JsonLauncherSettingsRepository(Bloodrusher.Application.Abstractions.IAppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        filePath = Path.Combine(paths.SettingsDirectory, "settings.json");
        backupPath = filePath + ".bak";
    }

    public LauncherSettings Load()
    {
        if (!File.Exists(filePath) && !File.Exists(backupPath))
            return LauncherSettings.Default;

        if (File.Exists(filePath))
        {
            try
            {
                return Deserialize(filePath);
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                // A failed primary file is recovered from the backup below.
            }
        }

        if (File.Exists(backupPath))
        {
            try
            {
                var recovered = Deserialize(backupPath);

                // Repair the primary file immediately. Otherwise the next Save
                // would rotate the damaged primary over the last good backup.
                var recoveryPath = filePath + ".recovery.tmp";
                try
                {
                    File.Copy(backupPath, recoveryPath, overwrite: true);
                    File.Move(recoveryPath, filePath, overwrite: true);
                }
                finally
                {
                    if (File.Exists(recoveryPath))
                        File.Delete(recoveryPath);
                }

                return recovered;
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                throw new InvalidDataException(
                    "Основной файл и резервная копия настроек повреждены или не удалось восстановить основной файл.",
                    exception);
            }
        }

        throw new InvalidDataException("Файл настроек повреждён.");
    }

    public void Save(LauncherSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

        var temporaryPath = filePath + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings.Normalize(), JsonOptions));
            if (File.Exists(filePath))
            {
                try
                {
                    File.Replace(temporaryPath, filePath, backupPath, ignoreMetadataErrors: true);
                }
                catch (PlatformNotSupportedException)
                {
                    File.Copy(filePath, backupPath, overwrite: true);
                    File.Move(temporaryPath, filePath, overwrite: true);
                }
            }
            else
            {
                File.Move(temporaryPath, filePath);
            }
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private static LauncherSettings Deserialize(string path)
    {
        var json = File.ReadAllText(path);
        var settings = JsonSerializer.Deserialize<LauncherSettings>(json, JsonOptions);
        return settings ?? throw new InvalidDataException("Файл настроек не содержит данных.");
    }
}
