namespace Bloodrusher.Api.Integrations.FlashCall;

public interface IPhoneVerificationProvider
{
    Task<PhoneVerificationStart> StartAsync(string e164Phone, CancellationToken cancellationToken);
    Task<PhoneVerificationResult> GetStatusAsync(string providerVerificationId, CancellationToken cancellationToken);
}
