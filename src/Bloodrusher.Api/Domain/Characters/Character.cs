namespace Bloodrusher.Api.Domain.Characters;

public sealed class Character
{
    private Character() { }

    public Character(Guid id, Guid accountId, string name, DateTimeOffset createdAt, bool isActive)
    {
        if (id == Guid.Empty || accountId == Guid.Empty)
            throw new ArgumentException("Character and account IDs must be non-empty.");
        Id = id;
        AccountId = accountId;
        SetName(name);
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        IsActive = isActive;
    }

    public Guid Id { get; private set; }
    public Guid AccountId { get; private set; }
    public string Name { get; private set; } = null!;
    public string NameNormalized { get; private set; } = null!;
    public Guid? SkinId { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Rename(string name, DateTimeOffset at)
    {
        SetName(name);
        UpdatedAt = at;
    }

    public void SetActive(bool active, DateTimeOffset at)
    {
        IsActive = active;
        UpdatedAt = at;
    }

    public void SetSkin(Guid? skinId, DateTimeOffset at)
    {
        if (skinId == Guid.Empty) throw new ArgumentException("Skin ID cannot be empty.", nameof(skinId));
        SkinId = skinId;
        UpdatedAt = at;
    }

    private void SetName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var normalized = name.Trim();
        if (normalized.Length is < 1 or > 24)
            throw new ArgumentOutOfRangeException(nameof(name), "Character name must be between 1 and 24 characters.");
        if (normalized.Any(char.IsControl))
            throw new ArgumentException("Character name cannot contain control characters.", nameof(name));

        Name = normalized;
        NameNormalized = normalized.ToUpperInvariant();
    }
}
