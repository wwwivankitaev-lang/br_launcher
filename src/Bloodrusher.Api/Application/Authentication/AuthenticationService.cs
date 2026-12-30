using System.Security.Cryptography;
using System.Text;
using Bloodrusher.Api.Domain.Accounts;
using Bloodrusher.Api.Infrastructure.Persistence;
using Bloodrusher.Api.Infrastructure.Security;
using Bloodrusher.Api.Integrations.FlashCall;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Bloodrusher.Api.Application.Authentication;

public sealed class AuthenticationService(
    BloodrusherDbContext db,
    IPhoneVerificationProvider phoneProvider,
    ITokenIssuer tokenIssuer,
    TimeProvider timeProvider)
{
    public Task<StartPhoneVerificationResponse> StartAsync(
        string phone, CancellationToken cancellationToken) =>
        StartVerificationAsync(phone, PhoneVerificationPurpose.Registration, null, cancellationToken);

    public async Task<StartPhoneVerificationResponse> StartPhoneChangeAsync(
        Guid accountId, string phone, CancellationToken cancellationToken)
    {
        if (accountId == Guid.Empty) throw new AuthenticationFlowException("Invalid account.", 401);
        var accountExists = await db.Accounts.AnyAsync(x => x.Id == accountId && x.IsActive, cancellationToken);
        if (!accountExists) throw new AuthenticationFlowException("Account is unavailable.", 401);
        return await StartVerificationAsync(phone, PhoneVerificationPurpose.ChangePhone, accountId, cancellationToken);
    }

    private async Task<StartPhoneVerificationResponse> StartVerificationAsync(
        string phone, PhoneVerificationPurpose purpose, Guid? accountId, CancellationToken cancellationToken)
    {
        var normalizedPhone = PhoneNumber.Parse(phone).Value;
        var now = timeProvider.GetUtcNow();

        var recentCount = await db.PhoneVerificationSessions.CountAsync(
            x => x.PhoneE164 == normalizedPhone && x.CreatedAt > now.AddHours(-1),
            cancellationToken);
        if (recentCount >= 5)
            throw new AuthenticationFlowException("Too many verification attempts. Try again later.", 429);

        var sessionSecret = Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var provider = await phoneProvider.StartAsync(normalizedPhone, cancellationToken);
        var expiresAt = now.AddSeconds(provider.ExpiresIn);
        var session = new PhoneVerificationSession(Guid.NewGuid(), normalizedPhone,
            purpose, now, expiresAt, HashFingerprint(sessionSecret)!);
        if (accountId is not null) session.AttachAccount(accountId.Value);
        session.AttachProvider(provider.ProviderVerificationId, provider.CallTo);
        db.PhoneVerificationSessions.Add(session);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new AuthenticationFlowException("A verification attempt for this phone is already active. Wait for it to expire before retrying.", 409);
        }

        return new StartPhoneVerificationResponse(session.Id, sessionSecret, provider.CallTo, expiresAt);
    }

    public async Task<AuthTokenResponse?> PollAsync(
        Guid verificationId, string sessionSecret, CancellationToken cancellationToken)
    {
        if (verificationId == Guid.Empty) throw new AuthenticationFlowException("Invalid verification session.", 400);
        var session = await db.PhoneVerificationSessions.SingleOrDefaultAsync(
            x => x.Id == verificationId, cancellationToken);
        if (session is null || !FingerprintMatches(session.SessionSecretHash, sessionSecret))
            throw new AuthenticationFlowException("Verification session was not found.", 404);

        var now = timeProvider.GetUtcNow();
        if (session.State == PhoneVerificationState.Confirmed)
            throw new AuthenticationFlowException("Verification session has already been completed.", 409);
        if (session.State != PhoneVerificationState.Pending)
            throw new AuthenticationFlowException("Verification session is no longer active.", 410);
        if (now >= session.ExpiresAt)
        {
            session.Expire(now);
            await db.SaveChangesAsync(cancellationToken);
            throw new AuthenticationFlowException("Verification session has expired.", 410);
        }

        try
        {
            session.MarkPolled(now);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException)
        {
            throw new AuthenticationFlowException("Please wait before checking verification status again.", 429);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AuthenticationFlowException("Please wait before checking verification status again.", 429);
        }

        var status = await phoneProvider.GetStatusAsync(session.ProviderVerificationId!, cancellationToken);
        if (status.Status == PhoneVerificationStatus.Pending) return null;

        if (status.Status == PhoneVerificationStatus.Expired)
        {
            session.ExpireFromProvider(now);
            await db.SaveChangesAsync(cancellationToken);
            throw new AuthenticationFlowException("Verification session has expired.", 410);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        Account? account;
        if (session.Purpose == PhoneVerificationPurpose.ChangePhone)
        {
            account = await db.Accounts.SingleOrDefaultAsync(
                x => x.Id == session.AccountId && x.IsActive, cancellationToken);
            if (account is null)
                throw new AuthenticationFlowException("Account is unavailable.", 401);

            var phoneInUse = await db.Accounts.AnyAsync(
                x => x.PhoneE164 == session.PhoneE164 && x.Id != account.Id, cancellationToken);
            if (phoneInUse)
                throw new AuthenticationFlowException("This phone number cannot be used.", 409);

            account.SetVerifiedPhone(session.PhoneE164, now);
        }
        else
        {
            account = await db.Accounts.SingleOrDefaultAsync(
                x => x.PhoneE164 == session.PhoneE164, cancellationToken);
            if (account is null)
            {
                account = new Account(Guid.NewGuid(), now);
                account.SetVerifiedPhone(session.PhoneE164, now);
                db.Accounts.Add(account);
            }
            else if (!account.IsActive)
            {
                throw new AuthenticationFlowException("Account is unavailable.", 403);
            }
            session.AttachAccount(account.Id);
        }
        session.Confirm(now);
        var issued = tokenIssuer.Issue(account, now);
        db.RefreshSessions.Add(new RefreshSession(Guid.NewGuid(), account.Id, issued.RefreshTokenHash,
            issued.RefreshFamilyId, now, issued.RefreshTokenExpiresAt));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AuthenticationFlowException("Verification session was already processed.", 409);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new AuthenticationFlowException("Account or verification session already exists. Retry sign-in.", 409);
        }
        await transaction.CommitAsync(cancellationToken);
        return new AuthTokenResponse(account.Id, issued.AccessToken, issued.AccessTokenExpiresAt,
            issued.RefreshToken, issued.RefreshTokenExpiresAt);
    }

    public async Task<AuthTokenResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken) || refreshToken.Length > 256)
            throw new AuthenticationFlowException("Invalid refresh token.", 401);

        var now = timeProvider.GetUtcNow();
        var hash = tokenIssuer.HashRefreshToken(refreshToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var current = await db.RefreshSessions.SingleOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
        if (current is null)
            throw new AuthenticationFlowException("Invalid refresh token.", 401);

        if (!current.IsActive(now))
        {
            if (current.RevokedAt is not null)
            {
                await db.RefreshSessions.Where(x => x.AccountId == current.AccountId && x.FamilyId == current.FamilyId && x.RevokedAt == null)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.RevokedAt, now), cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            throw new AuthenticationFlowException("Refresh token is no longer active.", 401);
        }

        var account = await db.Accounts.SingleOrDefaultAsync(x => x.Id == current.AccountId && x.IsActive, cancellationToken);
        if (account is null) throw new AuthenticationFlowException("Account is unavailable.", 401);

        var issued = tokenIssuer.Issue(account, now, current.FamilyId);
        var replacement = new RefreshSession(Guid.NewGuid(), account.Id, issued.RefreshTokenHash,
            current.FamilyId, now, issued.RefreshTokenExpiresAt);
        current.Revoke(now, replacement.Id);
        db.RefreshSessions.Add(replacement);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();

            // A concurrent request may have won the rotation. Re-read the committed
            // state in a fresh transaction and revoke every still-active descendant.
            await using var replayTransaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var replayed = await db.RefreshSessions.AsNoTracking()
                .SingleOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
            if (replayed?.RevokedAt is not null)
            {
                await db.RefreshSessions
                    .Where(x => x.AccountId == replayed.AccountId &&
                                x.FamilyId == replayed.FamilyId &&
                                x.RevokedAt == null)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.RevokedAt, now), cancellationToken);
            }
            await replayTransaction.CommitAsync(cancellationToken);
            throw new AuthenticationFlowException("Refresh token was already used. Please sign in again.", 401);
        }
        await transaction.CommitAsync(cancellationToken);

        return new AuthTokenResponse(account.Id, issued.AccessToken, issued.AccessTokenExpiresAt,
            issued.RefreshToken, issued.RefreshTokenExpiresAt);
    }

    public async Task RevokeAsync(Guid accountId, string refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken) || refreshToken.Length > 256)
            throw new AuthenticationFlowException("Invalid refresh token.", 401);
        var hash = tokenIssuer.HashRefreshToken(refreshToken);
        var session = await db.RefreshSessions.SingleOrDefaultAsync(
            x => x.TokenHash == hash && x.AccountId == accountId, cancellationToken);
        if (session is null || session.RevokedAt is not null) return;
        session.Revoke(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAllAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (accountId == Guid.Empty)
            throw new AuthenticationFlowException("Invalid account.", 401);

        var now = timeProvider.GetUtcNow();
        await db.RefreshSessions
            .Where(x => x.AccountId == accountId && x.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.RevokedAt, now), cancellationToken);
    }

    private static string HashFingerprint(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }

    private static bool FingerprintMatches(string storedHash, string supplied)
    {
        if (string.IsNullOrWhiteSpace(storedHash) || string.IsNullOrWhiteSpace(supplied)) return false;
        var suppliedHash = HashFingerprint(supplied);
        return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(storedHash), Convert.FromHexString(suppliedHash));
    }
}

public sealed class AuthenticationFlowException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
