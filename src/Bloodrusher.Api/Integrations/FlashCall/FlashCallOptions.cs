namespace Bloodrusher.Api.Integrations.FlashCall;

public sealed class FlashCallOptions
{
    public const string SectionName = "FlashCall";

    public string BaseUrl { get; set; } = "https://flashcall.ru/api/v1/";
    public string? Token { get; set; }
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(10);
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);
}
