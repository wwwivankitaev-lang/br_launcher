using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BloodrusherLauncher;

/// <summary>
/// Typed client for the Bloodrusher Bridge account API. It deliberately keeps
/// access and refresh tokens in memory; durable token storage must use Windows
/// protected storage and is wired separately from the HTTP contract.
/// </summary>
public sealed class BridgeApiClient
{
    public static readonly Uri ProductionBaseUri = new("https://api.bloodrusher.ru/");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient http;

    public BridgeApiClient(HttpClient httpClient, Uri? baseUri = null)
    {
        http = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        http.BaseAddress = baseUri ?? ProductionBaseUri;
        http.Timeout = TimeSpan.FromSeconds(15);
    }

    public async Task<FlashCallChallenge> RequestPhoneVerificationAsync(
        string phone, string purpose = "registration", CancellationToken cancellationToken = default)
    {
        var result = await PostAsync<PhoneVerificationRequest, FlashCallChallenge>(
            "api/v1/auth/phone-verification/request",
            new(phone, purpose), cancellationToken);
        if (string.IsNullOrWhiteSpace(result.VerificationId) ||
            string.IsNullOrWhiteSpace(result.CallNumber) || result.ExpiresIn <= 0)
            throw new BridgeApiException("Bridge вернул неполные данные FlashCall.");
        return result;
    }

    public async Task<FlashCallStatus> GetPhoneVerificationStatusAsync(
        string verificationId, CancellationToken cancellationToken = default)
    {
        var result = await PostAsync<VerificationStatusRequest, FlashCallStatus>(
            "api/v1/auth/phone-verification/status",
            new(verificationId), cancellationToken);
        if (string.IsNullOrWhiteSpace(result.Status))
            throw new BridgeApiException("Bridge вернул пустой статус FlashCall.");
        return result;
    }

    public Task<RegistrationResponse> RegisterAsync(
        RegisterRequest request, CancellationToken cancellationToken = default) =>
        PostAsync<RegisterRequest, RegistrationResponse>(
            "api/v1/auth/register", request, cancellationToken);

    public Task<TokenResponse> LoginAsync(
        string login, string password, CancellationToken cancellationToken = default) =>
        PostAsync<LoginRequest, TokenResponse>(
            "api/v1/auth/login", new(login, password), cancellationToken);

    public Task<TokenResponse> RefreshAsync(
        string refreshToken, CancellationToken cancellationToken = default) =>
        PostAsync<RefreshRequest, TokenResponse>(
            "api/v1/auth/refresh", new(refreshToken), cancellationToken);

    public async Task LogoutAsync(
        string accessToken, string refreshToken, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/auth/logout")
        {
            Content = JsonContent.Create(new LogoutRequest(refreshToken))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private async Task<TResponse> PostAsync<TRequest, TResponse>(
        string path, TRequest payload, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync(path, payload, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        var result = await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken);
        return result ?? throw new BridgeApiException("Bridge вернул пустой ответ.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode) return;
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        string message = $"Ошибка Bridge API: HTTP {(int)response.StatusCode}.";
        try
        {
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.TryGetProperty("detail", out var detail) &&
                detail.ValueKind == JsonValueKind.String)
                message = detail.GetString() ?? message;
        }
        catch (JsonException) { /* Keep the safe HTTP fallback. */ }
        throw new BridgeApiException(message, response.StatusCode);
    }

    private sealed record PhoneVerificationRequest(
        [property: JsonPropertyName("phone")] string Phone,
        [property: JsonPropertyName("purpose")] string Purpose);
    private sealed record VerificationStatusRequest(
        [property: JsonPropertyName("verification_id")] string VerificationId);
    private sealed record LoginRequest(
        [property: JsonPropertyName("login")] string Login,
        [property: JsonPropertyName("password")] string Password);
    private sealed record RefreshRequest(
        [property: JsonPropertyName("refresh_token")] string RefreshToken);
    private sealed record LogoutRequest(
        [property: JsonPropertyName("refresh_token")] string RefreshToken);
}

public sealed class BridgeApiException : Exception
{
    public HttpStatusCode? StatusCode { get; }
    public BridgeApiException(string message, HttpStatusCode? statusCode = null) : base(message)
        => StatusCode = statusCode;
}
