namespace Bloodrusher.Api.Integrations.FlashCall;

public sealed class FlashCallProviderException : Exception
{
    public FlashCallProviderException(string message, int? statusCode = null, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    public int? StatusCode { get; }
}
