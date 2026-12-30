using System.Text.RegularExpressions;

namespace Bloodrusher.Api.Domain.Accounts;

/// <summary>Validated E.164 phone number value object.</summary>
public sealed partial record PhoneNumber
{
    private PhoneNumber(string value) => Value = value;

    public string Value { get; }

    public static PhoneNumber Parse(string value)
    {
        if (!IsValid(value))
            throw new FormatException("Phone number must be in E.164 format (for example, +79161234567).");
        return new PhoneNumber(value);
    }

    public static bool IsValid(string? value) =>
        value is not null && E164Regex().IsMatch(value);

    [GeneratedRegex(@"^\+[1-9][0-9]{1,14}$", RegexOptions.CultureInvariant)]
    private static partial Regex E164Regex();
}
