namespace Bloodrusher.Api.Domain.Accounts;

public sealed class Account
{
    private Account() { }

    public Account(Guid id, DateTimeOffset createdAt)
    {
        if (id == Guid.Empty) throw new ArgumentException("Account ID cannot be empty.", nameof(id));
        Id = id;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        IsActive = true;
    }

    public Guid Id { get; private set; }
    public string? PhoneE164 { get; private set; }
    public DateTimeOffset? PhoneVerifiedAt { get; private set; }
    public string? EmailNormalized { get; private set; }
    public DateTimeOffset? EmailVerifiedAt { get; private set; }
    public string? DisplayName { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void SetVerifiedPhone(string phoneE164, DateTimeOffset verifiedAt)
    {
        if (string.IsNullOrWhiteSpace(phoneE164) || phoneE164.Length > 16 || phoneE164[0] != '+')
            throw new ArgumentException("Phone must be a normalized E.164 value.", nameof(phoneE164));
        PhoneE164 = phoneE164;
        PhoneVerifiedAt = verifiedAt;
        UpdatedAt = verifiedAt;
    }

    public void SetDisplayName(string? displayName, DateTimeOffset updatedAt)
    {
        if (displayName?.Length > 32) throw new ArgumentOutOfRangeException(nameof(displayName));
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        UpdatedAt = updatedAt;
    }

    public void Deactivate(DateTimeOffset at)
    {
        IsActive = false;
        UpdatedAt = at;
    }
}
