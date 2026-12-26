using Bloodrusher.Core.Characters;

namespace Bloodrusher.Application.Characters;

/// <summary>
/// Application-facing operations for local characters. Views consume snapshots
/// and invoke operations; they never modify persisted character state directly.
/// </summary>
public interface ICharacterService
{
    const int MaximumCharacters = 3;

    bool IsLoaded { get; }

    IReadOnlyList<CharacterProfile> Characters { get; }

    string? ActiveCharacterId { get; }

    CharacterProfile? ActiveCharacter { get; }

    event EventHandler? StateChanged;

    CharacterOperationResult Load();

    CharacterOperationResult Create(string name);

    CharacterOperationResult Select(string id);

    CharacterOperationResult Delete(string id);

    CharacterOperationResult UpdateSkin(string id, string skinFile, string modelType);

    string? ResolveSkinPath(string? fileName);
}
