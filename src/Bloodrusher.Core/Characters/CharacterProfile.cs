namespace Bloodrusher.Core.Characters;

/// <summary>
/// User-owned local Minecraft character. This model contains no WPF types and
/// can safely be shared by the UI, services and persistence layer.
/// </summary>
public sealed record CharacterProfile
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Name { get; init; } = string.Empty;
    public string? SkinFile { get; init; }
    public string ModelType { get; init; } = "classic";
    public DateTime CreatedUtc { get; init; } = DateTime.UtcNow;
}
