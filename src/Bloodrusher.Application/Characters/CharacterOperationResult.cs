using Bloodrusher.Core.Characters;

namespace Bloodrusher.Application.Characters;

public enum CharacterOperationError
{
    None,
    InvalidName,
    DuplicateName,
    LimitReached,
    NotFound,
    PersistenceFailure
}

public sealed record CharacterOperationResult(
    CharacterOperationError Error,
    string? Message = null,
    CharacterProfile? Character = null,
    string? WarningMessage = null)
{
    public bool Succeeded => Error == CharacterOperationError.None;

    public static CharacterOperationResult Success(
        CharacterProfile? character = null,
        string? warningMessage = null)
        => new(CharacterOperationError.None, Character: character, WarningMessage: warningMessage);

    public static CharacterOperationResult Failure(
        CharacterOperationError error,
        string message)
        => new(error, message);
}
