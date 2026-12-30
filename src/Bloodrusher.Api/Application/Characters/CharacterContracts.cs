namespace Bloodrusher.Api.Application.Characters;

public sealed record CreateCharacterRequest(string Name);
public sealed record RenameCharacterRequest(string Name, DateTimeOffset ExpectedUpdatedAt);
public sealed record CharacterResponse(
    Guid CharacterId,
    string Name,
    Guid? SkinId,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
