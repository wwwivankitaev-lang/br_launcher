namespace Bloodrusher.Api.Domain.Accounts;

public sealed class RefreshSession
{
    private RefreshSession() { }

    public RefreshSession(
        Guid id,
        Guid accountId,
        string tokenHash,
        string familyId,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt)
    {
        if (id == Guid.Empty || accountId == Guid.Empty)
            throw new ArgumentException("Session and account IDs must be non-empty.");
        if (string.IsNullOrWhiteSpace(tokenHash) || tokenHash.Length > 128)
            throw new ArgumentException("A token hash is required.", nameof(tokenHash));
        if (string.IsNullOrWhiteSpace(familyId) || familyId.Length > 64)
            throw new ArgumentException("A token family ID is required.", nameof(familyId));
        if (expiresAt <= createdAt) throw new ArgumentException("Expiry must be after creation.");

        Id = id;
        AccountId = accountId;
        TokenHash = tokenHash;
        FamilyId = familyId;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid Id { get; private set; }
    public Guid AccountId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public string FamilyId { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public Guid? ReplacedBySessionId { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public void Revoke(DateTimeOffset at, Guid? replacedBySessionId = null)
    {
        if (RevokedAt is not null) return;
        RevokedAt = at;
        ReplacedBySessionId = replacedBySessionId;
    }
}
