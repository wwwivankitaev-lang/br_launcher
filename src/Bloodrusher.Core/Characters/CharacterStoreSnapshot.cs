namespace Bloodrusher.Core.Characters;

/// <summary>
/// Versioned snapshot of all locally stored character records.
/// Property names intentionally match the existing characters.json format.
/// </summary>
public sealed record CharacterStoreSnapshot
{
    public int Version { get; init; } = 1;
    public string? ActiveCharacterId { get; init; }
    public IReadOnlyList<CharacterProfile> Characters { get; init; } = Array.Empty<CharacterProfile>();
}
