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
    public string? DisplayNameNormalized { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void SetVerifiedPhone(string phoneE164, DateTimeOffset verifiedAt)
    {
        PhoneE164 = PhoneNumber.Parse(phoneE164).Value;
        PhoneVerifiedAt = verifiedAt;
        UpdatedAt = verifiedAt;
    }

    public void SetVerifiedEmail(string email, DateTimeOffset verifiedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        var trimmed = email.Trim();
        if (trimmed.Length > 254 || !System.Net.Mail.MailAddress.TryCreate(trimmed, out var parsed) ||
            !string.Equals(parsed.Address, trimmed, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("A valid email address is required.", nameof(email));

        EmailNormalized = trimmed.ToUpperInvariant();
        EmailVerifiedAt = verifiedAt;
        UpdatedAt = verifiedAt;
    }

    public void SetDisplayName(string? displayName, DateTimeOffset updatedAt)
    {
        var normalized = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        if (normalized?.Length > 32) throw new ArgumentOutOfRangeException(nameof(displayName));
        if (normalized is not null && normalized.Any(char.IsControl))
            throw new ArgumentException("Display name cannot contain control characters.", nameof(displayName));
        DisplayName = normalized;
        DisplayNameNormalized = normalized?.ToUpperInvariant();
        UpdatedAt = updatedAt;
    }

    public void Deactivate(DateTimeOffset at)
    {
        IsActive = false;
        UpdatedAt = at;
    }
}
