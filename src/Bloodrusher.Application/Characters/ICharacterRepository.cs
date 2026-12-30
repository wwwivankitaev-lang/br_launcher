using Bloodrusher.Core.Characters;

namespace Bloodrusher.Application.Characters;

/// <summary>
/// Persistence boundary for local character data and skin files.
/// Implementations own path validation and atomic disk writes.
/// </summary>
public interface ICharacterRepository
{
    CharacterStoreSnapshot Load();

    void Save(CharacterStoreSnapshot snapshot);

    string? ResolveSkinPath(string? fileName);

    void DeleteSkinFile(string? fileName);
}
