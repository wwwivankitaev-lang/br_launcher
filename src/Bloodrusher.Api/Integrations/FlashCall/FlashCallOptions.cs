namespace Bloodrusher.Api.Integrations.FlashCall;

public sealed class FlashCallOptions
{
    public const string SectionName = "FlashCall";

    public string BaseUrl { get; init; } = "https://flashcall.ru/api/v1/";
    public string? Token { get; init; }
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(2);
}
