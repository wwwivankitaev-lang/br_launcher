using System.Data;
using Bloodrusher.Api.Domain.Characters;
using Bloodrusher.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Bloodrusher.Api.Application.Characters;

public sealed class CharacterService(BloodrusherDbContext db, TimeProvider timeProvider)
{
    private const int MaxCharactersPerAccount = 10;

    public async Task<IReadOnlyList<CharacterResponse>> ListAsync(Guid accountId, CancellationToken cancellationToken)
    {
        EnsureAccountId(accountId);
        await EnsureActiveAccountAsync(accountId, cancellationToken);
        return await db.Characters.AsNoTracking()
            .Where(x => x.AccountId == accountId)
            .OrderByDescending(x => x.IsActive)
            .ThenBy(x => x.CreatedAt)
            .Select(x => new CharacterResponse(x.Id, x.Name, x.SkinId, x.IsActive, x.CreatedAt, x.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<CharacterResponse> CreateAsync(Guid accountId, string name, CancellationToken cancellationToken)
    {
        EnsureAccountId(accountId);
        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var accountExists = await db.Accounts.AnyAsync(x => x.Id == accountId && x.IsActive, cancellationToken);
        if (!accountExists) throw new CharacterFlowException("Account was not found.", 404);

        var count = await db.Characters.CountAsync(x => x.AccountId == accountId, cancellationToken);
        if (count >= MaxCharactersPerAccount)
            throw new CharacterFlowException("The character limit for this account has been reached.", 409);

        var hasActive = await db.Characters.AnyAsync(x => x.AccountId == accountId && x.IsActive, cancellationToken);
        var character = new Character(Guid.NewGuid(), accountId, name, now, !hasActive);
        db.Characters.Add(character);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new CharacterFlowException("A character with this name already exists.", 409);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure })
        {
            throw new CharacterFlowException("Character list changed concurrently. Retry the request.", 409);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure)
        {
            throw new CharacterFlowException("Character list changed concurrently. Retry the request.", 409);
        }
        return Map(character);
    }

    public async Task<CharacterResponse> RenameAsync(
        Guid accountId, Guid characterId, RenameCharacterRequest request, CancellationToken cancellationToken)
    {
        EnsureAccountId(accountId);
        await EnsureActiveAccountAsync(accountId, cancellationToken);
        if (request.ExpectedUpdatedAt == default)
            throw new CharacterFlowException("ExpectedUpdatedAt is required.", 400);

        var character = await db.Characters.SingleOrDefaultAsync(
            x => x.Id == characterId && x.AccountId == accountId, cancellationToken);
        if (character is null) throw new CharacterFlowException("Character was not found.", 404);
        if (character.UpdatedAt != request.ExpectedUpdatedAt)
            throw new CharacterFlowException("Character was changed by another request. Reload and retry.", 409);

        character.Rename(request.Name, timeProvider.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new CharacterFlowException("Character was changed by another request. Reload and retry.", 409);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new CharacterFlowException("A character with this name already exists.", 409);
        }
        return Map(character);
    }

    public async Task<CharacterResponse> SetActiveAsync(
        Guid accountId, Guid characterId, CancellationToken cancellationToken)
    {
        EnsureAccountId(accountId);
        await EnsureActiveAccountAsync(accountId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var character = await db.Characters.SingleOrDefaultAsync(
            x => x.Id == characterId && x.AccountId == accountId, cancellationToken);
        if (character is null) throw new CharacterFlowException("Character was not found.", 404);
        if (character.IsActive)
        {
            await transaction.CommitAsync(cancellationToken);
            return Map(character);
        }

        var now = timeProvider.GetUtcNow();
        await db.Characters
            .Where(x => x.AccountId == accountId && x.IsActive)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.IsActive, false)
                .SetProperty(x => x.UpdatedAt, now), cancellationToken);

        character.SetActive(true, now);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new CharacterFlowException("Character selection changed concurrently. Reload and retry.", 409);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new CharacterFlowException("Character selection changed concurrently. Reload and retry.", 409);
        }
        return Map(character);
    }

    public async Task DeleteAsync(Guid accountId, Guid characterId, CancellationToken cancellationToken)
    {
        EnsureAccountId(accountId);
        await EnsureActiveAccountAsync(accountId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var character = await db.Characters.SingleOrDefaultAsync(
            x => x.Id == characterId && x.AccountId == accountId, cancellationToken);
        if (character is null) throw new CharacterFlowException("Character was not found.", 404);

        Character? replacement = null;
        if (character.IsActive)
        {
            replacement = await db.Characters
                .Where(x => x.AccountId == accountId && x.Id != characterId)
                .OrderBy(x => x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            await db.Characters
                .Where(x => x.Id == characterId && x.AccountId == accountId && x.IsActive)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsActive, false), cancellationToken);
            if (replacement is not null)
                replacement.SetActive(true, timeProvider.GetUtcNow());
        }

        db.Characters.Remove(character);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task EnsureActiveAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (!await db.Accounts.AnyAsync(x => x.Id == accountId && x.IsActive, cancellationToken))
            throw new CharacterFlowException("Account was not found.", 404);
    }

    private static void EnsureAccountId(Guid accountId)
    {
        if (accountId == Guid.Empty) throw new CharacterFlowException("Invalid account.", 401);
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static CharacterResponse Map(Character character) =>
        new(character.Id, character.Name, character.SkinId, character.IsActive, character.CreatedAt, character.UpdatedAt);
}

public sealed class CharacterFlowException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
