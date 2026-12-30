using Bloodrusher.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Update;
using Npgsql;

namespace Bloodrusher.Api.Application.Accounts;

public sealed class AccountService(BloodrusherDbContext db, TimeProvider timeProvider)
{
    public async Task<ProfileResponse> GetProfileAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (accountId == Guid.Empty) throw new AccountFlowException("Invalid account.", 401);
        var account = await db.Accounts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == accountId && x.IsActive, cancellationToken);
        if (account is null) throw new AccountFlowException("Account was not found.", 404);
        return Map(account);
    }

    public async Task<ProfileResponse> UpdateProfileAsync(
        Guid accountId, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        if (accountId == Guid.Empty) throw new AccountFlowException("Invalid account.", 401);
        if (request.ExpectedUpdatedAt == default)
            throw new AccountFlowException("ExpectedUpdatedAt is required.", 400);

        var account = await db.Accounts
            .SingleOrDefaultAsync(x => x.Id == accountId && x.IsActive, cancellationToken);
        if (account is null) throw new AccountFlowException("Account was not found.", 404);
        if (account.UpdatedAt != request.ExpectedUpdatedAt)
            throw new AccountFlowException("Profile was changed by another request. Reload and retry.", 409);

        account.SetDisplayName(request.DisplayName, timeProvider.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AccountFlowException("Profile was changed by another request. Reload and retry.", 409);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new AccountFlowException("Display name is already in use.", 409);
        }

        return Map(account);
    }

    private static ProfileResponse Map(Domain.Accounts.Account account) =>
        new(account.Id, account.DisplayName, account.PhoneE164, account.PhoneVerifiedAt,
            account.EmailNormalized, account.EmailVerifiedAt, account.CreatedAt, account.UpdatedAt);
}

public sealed class AccountFlowException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
