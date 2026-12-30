using System.Text.RegularExpressions;
using Bloodrusher.Core.Characters;

namespace Bloodrusher.Application.Characters;

/// <summary>
/// Owns character rules and in-memory state. Every mutation is persisted before
/// the new state is published, so a failed write cannot leave the UI ahead of disk.
/// </summary>
public sealed class CharacterService(ICharacterRepository repository) : ICharacterService
{
    private static readonly Regex ValidName = new("^[A-Za-z0-9_]{3,16}$", RegexOptions.Compiled);
    private readonly object syncRoot = new();
    private List<CharacterProfile> characters = new();
    private IReadOnlyList<CharacterProfile> readOnlyCharacters = Array.Empty<CharacterProfile>();
    private string? activeCharacterId;
    private string? loadError;
    private bool isLoaded;

    public bool IsLoaded
    {
        get { lock (syncRoot) return isLoaded; }
    }

    public IReadOnlyList<CharacterProfile> Characters
    {
        get { lock (syncRoot) return readOnlyCharacters; }
    }

    public string? ActiveCharacterId
    {
        get { lock (syncRoot) return activeCharacterId; }
    }

    public CharacterProfile? ActiveCharacter
    {
        get
        {
            lock (syncRoot)
                return FindActiveCharacter();
        }
    }

    public event EventHandler? StateChanged;

    public CharacterOperationResult Load()
    {
        lock (syncRoot)
        {
            if (isLoaded)
                return loadError is null
                    ? CharacterOperationResult.Success(FindActiveCharacter())
                    : CharacterOperationResult.Failure(CharacterOperationError.PersistenceFailure, loadError);

            try
            {
                var snapshot = repository.Load();
                var uniqueCharacters = new List<CharacterProfile>();
                var ids = new HashSet<string>(StringComparer.Ordinal);
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var character in snapshot.Characters)
                {
                    if (character is null)
                        continue;

                    var characterName = character.Name;
                    if (string.IsNullOrWhiteSpace(character.Id) ||
                        character.Id.Length > 64 ||
                        string.IsNullOrWhiteSpace(characterName) ||
                        !ValidName.IsMatch(characterName) ||
                        !ids.Add(character.Id) ||
                        !names.Add(characterName))
                        continue;

                    var safeSkinFile = repository.ResolveSkinPath(character.SkinFile) is null
                        ? null
                        : character.SkinFile;

                    uniqueCharacters.Add(character with
                    {
                        SkinFile = safeSkinFile,
                        ModelType = string.Equals(character.ModelType, "slim", StringComparison.OrdinalIgnoreCase)
                            ? "slim"
                            : "classic"
                    });
                }

                activeCharacterId = snapshot.ActiveCharacterId;
                if (activeCharacterId is not null &&
                    !uniqueCharacters.Any(character => character.Id == activeCharacterId))
                    activeCharacterId = null;

                characters = uniqueCharacters
                    .OrderBy(character => character.Id == activeCharacterId ? 0 : 1)
                    .ThenBy(character => character.CreatedUtc)
                    .Take(ICharacterService.MaximumCharacters)
                    .ToList();

                if (activeCharacterId is not null &&
                    !characters.Any(character => character.Id == activeCharacterId))
                    activeCharacterId = null;

                PublishSnapshot();
                isLoaded = true;
                return CharacterOperationResult.Success(FindActiveCharacter());
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
                    or InvalidDataException or ArgumentException)
            {
                characters = new List<CharacterProfile>();
                activeCharacterId = null;
                PublishSnapshot();
                loadError = "Не удалось прочитать локальных персонажей: " + exception.Message;
                isLoaded = true;
                return CharacterOperationResult.Failure(
                    CharacterOperationError.PersistenceFailure,
                    loadError);
            }
        }
    }

    public CharacterOperationResult Create(string name)
    {
        var load = EnsureLoaded();
        if (load is not null) return load;
        name = (name ?? string.Empty).Trim();

        lock (syncRoot)
        {
            if (!ValidName.IsMatch(name))
                return CharacterOperationResult.Failure(
                    CharacterOperationError.InvalidName,
                    "Никнейм должен содержать от 3 до 16 символов: A–Z, a–z, 0–9 или _.");

            if (characters.Count >= ICharacterService.MaximumCharacters)
                return CharacterOperationResult.Failure(
                    CharacterOperationError.LimitReached,
                    "Достигнут лимит: можно создать не более трёх персонажей.");

            if (characters.Any(character =>
                string.Equals(character.Name, name, StringComparison.OrdinalIgnoreCase)))
                return CharacterOperationResult.Failure(
                    CharacterOperationError.DuplicateName,
                    "Персонаж с таким никнеймом уже существует в этом лаунчере.");

            var created = new CharacterProfile { Name = name };
            var nextCharacters = new List<CharacterProfile>(characters) { created };
            var save = TrySave(nextCharacters, created.Id);
            if (save is not null)
                return save;

            characters = nextCharacters;
            activeCharacterId = created.Id;
            PublishSnapshot();
            RaiseStateChanged();
            return CharacterOperationResult.Success(created);
        }
    }

    public CharacterOperationResult Select(string id)
    {
        var load = EnsureLoaded();
        if (load is not null) return load;

        lock (syncRoot)
        {
            if (!characters.Any(character => character.Id == id))
                return CharacterOperationResult.Failure(
                    CharacterOperationError.NotFound,
                    "Персонаж больше не существует.");

            if (activeCharacterId == id)
                return CharacterOperationResult.Success(FindActiveCharacter());

            var save = TrySave(characters, id);
            if (save is not null)
                return save;

            activeCharacterId = id;
            RaiseStateChanged();
            return CharacterOperationResult.Success(FindActiveCharacter());
        }
    }

    public CharacterOperationResult Delete(string id)
    {
        var load = EnsureLoaded();
        if (load is not null) return load;

        lock (syncRoot)
        {
            var character = characters.FirstOrDefault(item => item.Id == id);
            if (character is null)
                return CharacterOperationResult.Failure(
                    CharacterOperationError.NotFound,
                    "Персонаж больше не существует.");

            var nextCharacters = characters.Where(item => item.Id != id).ToList();
            var nextActiveId = activeCharacterId == id
                ? nextCharacters.FirstOrDefault()?.Id
                : activeCharacterId;

            var save = TrySave(nextCharacters, nextActiveId);
            if (save is not null)
                return save;

            characters = nextCharacters;
            activeCharacterId = nextActiveId;
            PublishSnapshot();

            string? cleanupWarning = null;
            if (!string.IsNullOrWhiteSpace(character.SkinFile))
            {
                try { repository.DeleteSkinFile(character.SkinFile); }
                catch (Exception exception) when (
                    exception is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    cleanupWarning = "Персонаж удалён, но файл скина не удалось очистить: " + exception.Message;
                }
            }

            RaiseStateChanged();
            return CharacterOperationResult.Success(character, cleanupWarning);
        }
    }

    public CharacterOperationResult UpdateSkin(string id, string skinFile, string modelType)
    {
        var load = EnsureLoaded();
        if (load is not null) return load;

        lock (syncRoot)
        {
            var index = characters.FindIndex(character => character.Id == id);
            if (index < 0)
                return CharacterOperationResult.Failure(
                    CharacterOperationError.NotFound,
                    "Персонаж больше не существует.");

            var skinPath = repository.ResolveSkinPath(skinFile);
            if (skinPath is null || !File.Exists(skinPath))
                return CharacterOperationResult.Failure(
                    CharacterOperationError.PersistenceFailure,
                    "Файл скина не найден или содержит недопустимый путь.");

            var updated = characters[index] with
            {
                SkinFile = skinFile,
                ModelType = string.Equals(modelType, "slim", StringComparison.OrdinalIgnoreCase)
                    ? "slim"
                    : "classic"
            };
            var nextCharacters = new List<CharacterProfile>(characters);
            nextCharacters[index] = updated;

            var save = TrySave(nextCharacters, activeCharacterId);
            if (save is not null)
                return save;

            characters = nextCharacters;
            PublishSnapshot();
            RaiseStateChanged();
            return CharacterOperationResult.Success(updated);
        }
    }

    public string? ResolveSkinPath(string? fileName)
        => repository.ResolveSkinPath(fileName);

    private CharacterOperationResult? EnsureLoaded()
    {
        if (!IsLoaded)
        {
            var result = Load();
            if (!result.Succeeded)
                return result;
        }

        lock (syncRoot)
            return loadError is null
                ? null
                : CharacterOperationResult.Failure(CharacterOperationError.PersistenceFailure, loadError);
    }

    private CharacterOperationResult? TrySave(
        IReadOnlyList<CharacterProfile> nextCharacters,
        string? nextActiveId)
    {
        try
        {
            repository.Save(new CharacterStoreSnapshot
            {
                Version = 1,
                ActiveCharacterId = nextActiveId,
                Characters = nextCharacters.ToArray()
            });
            return null;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
                or ArgumentException)
        {
            return CharacterOperationResult.Failure(
                CharacterOperationError.PersistenceFailure,
                "Не удалось сохранить персонажей: " + exception.Message);
        }
    }

    private CharacterProfile? FindActiveCharacter()
        => characters.FirstOrDefault(character => character.Id == activeCharacterId);

    private void PublishSnapshot()
        => readOnlyCharacters = Array.AsReadOnly(characters.ToArray());

    private void RaiseStateChanged()
        => StateChanged?.Invoke(this, EventArgs.Empty);
}
