using Bloodrusher.Api.Domain.Characters;

namespace Bloodrusher.Api.Tests.Domain;

public sealed class CharacterTests
{
    [Fact]
    public void Constructor_TrimsAndNormalizesName()
    {
        var character = new Character(Guid.NewGuid(), Guid.NewGuid(), "  Builder  ", DateTimeOffset.UtcNow, true);

        Assert.Equal("Builder", character.Name);
        Assert.Equal("BUILDER", character.NameNormalized);
        Assert.True(character.IsActive);
    }

    [Fact]
    public void Rename_RejectsControlCharacters()
    {
        var character = new Character(Guid.NewGuid(), Guid.NewGuid(), "Builder", DateTimeOffset.UtcNow, true);

        Assert.Throws<ArgumentException>(() => character.Rename("Builder\nAdmin", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Constructor_RejectsNameLongerThan24Characters()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Character(Guid.NewGuid(), Guid.NewGuid(), new string('x', 25), DateTimeOffset.UtcNow, false));
    }
}
