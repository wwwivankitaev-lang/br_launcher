using System.Text.Json;
using Bloodrusher.Application.Abstractions;
using Bloodrusher.Application.Characters;
using Bloodrusher.Core.Characters;

namespace Bloodrusher.Infrastructure.Storage;

/// <summary>
/// JSON persistence for local characters. Uses the same characters.json
/// and skin filenames as the previous launcher implementation.
/// </summary>
public sealed class JsonCharacterRepository(IAppPaths paths) : ICharacterRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private string StorePath => Path.Combine(paths.CharactersDirectory, "characters.json");
    private string BackupPath => StorePath + ".bak";

    public CharacterStoreSnapshot Load()
    {
        Directory.CreateDirectory(paths.CharactersDirectory);

        if (!File.Exists(StorePath))
        {
            if (File.Exists(BackupPath))
                return ReadSnapshot(BackupPath);

            return new CharacterStoreSnapshot();
        }

        try
        {
            return ReadSnapshot(StorePath);
        }
        catch (Exception primaryException) when (
            primaryException is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            if (!File.Exists(BackupPath))
                throw new InvalidDataException(
                    "Файл персонажей повреждён, резервная копия отсутствует.",
                    primaryException);

            try
            {
                return ReadSnapshot(BackupPath);
            }
            catch (Exception backupException) when (
                backupException is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                throw new InvalidDataException(
                    "Основной файл и резервная копия персонажей повреждены.",
                    new AggregateException(primaryException, backupException));
            }
        }
    }

    public void Save(CharacterStoreSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Directory.CreateDirectory(paths.CharactersDirectory);

        var temporaryPath = StorePath + ".tmp";
        try
        {
            var json = JsonSerializer.Serialize(snapshot, JsonOptions);
            using (var stream = new FileStream(
                temporaryPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.WriteThrough))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(StorePath))
            {
                try
                {
                    File.Replace(temporaryPath, StorePath, BackupPath, ignoreMetadataErrors: true);
                }
                catch (PlatformNotSupportedException)
                {
                    File.Move(temporaryPath, StorePath, overwrite: true);
                }
            }
            else
            {
                File.Move(temporaryPath, StorePath);
            }
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                try { File.Delete(temporaryPath); }
                catch (IOException) { }
            }
        }
    }

    public string? ResolveSkinPath(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) ||
            !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal) ||
            !string.Equals(Path.GetExtension(fileName), ".png", StringComparison.OrdinalIgnoreCase))
            return null;

        var root = Path.GetFullPath(paths.CharactersDirectory);
        var candidate = Path.GetFullPath(Path.Combine(root, fileName));
        var rootPrefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        return candidate.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)
            ? candidate
            : null;
    }

    public void DeleteSkinFile(string? fileName)
    {
        var path = ResolveSkinPath(fileName);
        if (path is not null && File.Exists(path))
            File.Delete(path);
    }

    private static CharacterStoreSnapshot ReadSnapshot(string path)
    {
        var snapshot = JsonSerializer.Deserialize<CharacterStoreSnapshot>(
            File.ReadAllText(path), JsonOptions);

        if (snapshot is null || snapshot.Version != 1 || snapshot.Characters is null)
            throw new InvalidDataException("Неподдерживаемый формат локальных персонажей.");

        return snapshot;
    }
}
