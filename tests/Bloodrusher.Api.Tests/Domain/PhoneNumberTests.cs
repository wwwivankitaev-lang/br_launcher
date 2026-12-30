using Bloodrusher.Api.Domain.Accounts;

namespace Bloodrusher.Api.Tests.Domain;

public sealed class PhoneNumberTests
{
    [Theory]
    [InlineData("+79161234567")]
    [InlineData("+12025550123")]
    [InlineData("+819012345678")]
    public void Parse_AcceptsValidE164Numbers(string value)
    {
        var phone = PhoneNumber.Parse(value);
        Assert.Equal(value, phone.Value);
    }

    [Theory]
    [InlineData("79161234567")]
    [InlineData("+0123456789")]
    [InlineData("+123")]
    [InlineData("+1234567890123456")]
    [InlineData("+7 916 123-45-67")]
    [InlineData("")]
    public void Parse_RejectsInvalidNumbers(string value)
    {
        Assert.Throws<FormatException>(() => PhoneNumber.Parse(value));
    }
}
