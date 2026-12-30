namespace Bloodrusher.Api.Domain.Accounts;

public enum PhoneVerificationPurpose
{
    Registration = 1,
    Login = 2,
    ChangePhone = 3,
    Recovery = 4
}

public enum PhoneVerificationState
{
    Pending = 1,
    Confirmed = 2,
    Expired = 3,
    Failed = 4,
    Cancelled = 5
}

public sealed class PhoneVerificationSession
{
    private PhoneVerificationSession() { }

    public PhoneVerificationSession(
        Guid id,
        string phoneE164,
        PhoneVerificationPurpose purpose,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt,
        string sessionSecretHash)
    {
        if (id == Guid.Empty) throw new ArgumentException("Session ID cannot be empty.", nameof(id));
        PhoneE164 = PhoneNumber.Parse(phoneE164).Value;
        if (expiresAt <= createdAt) throw new ArgumentException("Expiry must be after creation.", nameof(expiresAt));
        if (string.IsNullOrWhiteSpace(sessionSecretHash) || sessionSecretHash.Length != 64)
            throw new ArgumentException("A SHA-256 session secret hash is required.", nameof(sessionSecretHash));

        Id = id;
        Purpose = purpose;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        State = PhoneVerificationState.Pending;
        SessionSecretHash = sessionSecretHash;
    }

    public Guid Id { get; private set; }
    public Guid? AccountId { get; private set; }
    public string PhoneE164 { get; private set; } = null!;
    public PhoneVerificationPurpose Purpose { get; private set; }
    public PhoneVerificationState State { get; private set; }
    public string? ProviderVerificationId { get; private set; }
    public string? ProviderCallTo { get; private set; }
    public string SessionSecretHash { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? ConfirmedAt { get; private set; }
    public DateTimeOffset? LastPolledAt { get; private set; }

    public void AttachAccount(Guid accountId)
    {
        if (accountId == Guid.Empty) throw new ArgumentException("Account ID cannot be empty.", nameof(accountId));
        if (AccountId is not null && AccountId != accountId)
            throw new InvalidOperationException("Verification session is already bound to another account.");
        AccountId = accountId;
    }

    public void AttachProvider(string providerId, string callTo)
    {
        EnsurePending();
        if (string.IsNullOrWhiteSpace(providerId) || providerId.Length > 128)
            throw new ArgumentException("Invalid provider verification ID.", nameof(providerId));
        if (string.IsNullOrWhiteSpace(callTo) || callTo.Length > 32)
            throw new ArgumentException("Invalid provider call destination.", nameof(callTo));
        if (ProviderVerificationId is not null && !string.Equals(ProviderVerificationId, providerId, StringComparison.Ordinal))
            throw new InvalidOperationException("A provider verification is already attached.");
        ProviderVerificationId = providerId;
        ProviderCallTo = callTo;
    }

    public void MarkPolled(DateTimeOffset at)
    {
        EnsurePending();
        if (at < CreatedAt) throw new ArgumentOutOfRangeException(nameof(at));
        if (LastPolledAt is not null && at - LastPolledAt < TimeSpan.FromSeconds(2))
            throw new InvalidOperationException("Status polling is too frequent.");
        LastPolledAt = at;
    }

    public void Confirm(DateTimeOffset at)
    {
        EnsurePending();
        if (at > ExpiresAt) throw new InvalidOperationException("Verification session has expired.");
        State = PhoneVerificationState.Confirmed;
        ConfirmedAt = at;
    }

    public void Expire(DateTimeOffset at)
    {
        EnsurePending();
        if (at < ExpiresAt) throw new InvalidOperationException("Verification session has not expired.");
        State = PhoneVerificationState.Expired;
    }

    public void ExpireFromProvider(DateTimeOffset at)
    {
        EnsurePending();
        if (at < CreatedAt) throw new ArgumentOutOfRangeException(nameof(at));
        State = PhoneVerificationState.Expired;
    }

    public void Cancel()
    {
        EnsurePending();
        State = PhoneVerificationState.Cancelled;
    }

    private void EnsurePending()
    {
        if (State != PhoneVerificationState.Pending)
            throw new InvalidOperationException("Only pending sessions can be changed.");
    }
}
