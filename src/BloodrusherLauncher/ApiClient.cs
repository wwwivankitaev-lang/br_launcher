using System.Net.Http;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BloodrusherLauncher;

internal sealed record AuthTokens(string AccessToken, string RefreshToken, int ExpiresIn, string? RecoveryKey = null);
internal sealed record AccountInfo(int Id, string Username, string? Phone);

internal sealed class BloodrusherApiClient : IDisposable
{
    public const string BaseUrl = "https://api.bloodrusher.ru/";
    private readonly HttpClient http = new() { BaseAddress = new Uri(BaseUrl), Timeout = TimeSpan.FromSeconds(20) };
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<(bool Ok, string Message, string? VerificationId)> RequestPhoneVerificationAsync(string phone, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/phone-verification/request",
            new { phone, purpose = "registration" }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (false, ReadError(body, response.StatusCode), null);
        var json = Parse(body);
        var id = FindString(json, "verification_id", "verificationId", "id");
        return id is null
            ? (false, "Сервер принял запрос, но не вернул идентификатор проверки. Нужна проверка ответа API.", null)
            : (true, "Запрос FlashCall отправлен. Дождитесь звонка и нажмите «Проверить подтверждение».", id);
    }

    public async Task<(bool Verified, string Message)> CheckPhoneVerificationAsync(string verificationId, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/phone-verification/status", new { verification_id = verificationId }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (false, ReadError(body, response.StatusCode));
        var json = Parse(body);
        var verified = FindBool(json, "verified", "is_verified", "confirmed", "success");
        var state = FindString(json, "status", "state", "result");
        if (verified == true || (state?.Equals("verified", StringComparison.OrdinalIgnoreCase) == true) ||
            (state?.Equals("confirmed", StringComparison.OrdinalIgnoreCase) == true))
            return (true, "Номер подтверждён.");
        if (verified == false || state is not null)
            return (false, "Подтверждение пока не получено. Если звонок уже был, повторите проверку.");
        return (false, "Сервер вернул неизвестный формат статуса проверки. Нужна сверка контракта ответа.");
    }

    public async Task<(AuthTokens? Tokens, string Message)> RegisterAsync(string phone, string username, string password, string verificationId, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/register",
            new { phone, username, password, verification_id = verificationId, recovery_phone = (string?)null, recovery_phone_verification_id = (string?)null }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var json = Parse(body);
        var tokens = ReadTokens(json);
        if (tokens is null) return (null, "Аккаунт создан, но сервер не вернул ожидаемые токены. Не повторяйте регистрацию; обратитесь к поддержке.");
        var key = FindString(json, "recovery_key");
        return (tokens with { RecoveryKey = key }, "Регистрация завершена.");
    }

    public async Task<(AuthTokens? Tokens, string Message)> LoginAsync(string login, string password, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/login", new { login, password }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var tokens = ReadTokens(Parse(body));
        return tokens is null ? (null, "Сервер вернул неполный ответ авторизации.") : (tokens, "Вход выполнен.");
    }

    public async Task<(AuthTokens? Tokens, string Message)> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/refresh", new { refresh_token = refreshToken }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var tokens = ReadTokens(Parse(body));
        return tokens is null ? (null, "Не удалось обновить сессию: ответ сервера неполный.") : (tokens, "Сессия обновлена.");
    }

    public async Task<AccountInfo?> GetMeAsync(string accessToken, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/v1/users/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return null;
        var json = Parse(body);
        if (json is null) return null;
        return new AccountInfo((int?)json["id"] ?? 0, (string?)json["username"] ?? "Игрок", (string?)json["phone"]);
    }

    public async Task LogoutAsync(string refreshToken, string accessToken, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/logout", new { refresh_token = refreshToken }, accessToken, ct);
    }

    public async Task<bool> AcknowledgeRecoveryKeyAsync(string accessToken, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/users/me/recovery-key/acknowledge", new { saved = true }, accessToken, ct);
        return response.IsSuccessStatusCode;
    }

    private async Task<HttpResponseMessage> PostAsync(string path, object payload, string? accessToken, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        if (!string.IsNullOrWhiteSpace(accessToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await http.SendAsync(request, ct);
    }

    private static JsonNode? Parse(string body)
    {
        try { return JsonNode.Parse(body); } catch { return null; }
    }

    private static AuthTokens? ReadTokens(JsonNode? json)
    {
        if (json is null) return null;
        var access = FindString(json, "access_token");
        var refresh = FindString(json, "refresh_token");
        if (string.IsNullOrWhiteSpace(access) || string.IsNullOrWhiteSpace(refresh)) return null;
        return new AuthTokens(access, refresh, (int?)json["expires_in"] ?? 900);
    }

    private static string? FindString(JsonNode? node, params string[] names)
    {
        if (node is not JsonObject obj) return null;
        foreach (var name in names)
            if (obj[name] is JsonValue value && value.TryGetValue<string>(out var s)) return s;
        return null;
    }

    private static bool? FindBool(JsonNode? node, params string[] names)
    {
        if (node is not JsonObject obj) return null;
        foreach (var name in names)
            if (obj[name] is JsonValue value && value.TryGetValue<bool>(out var b)) return b;
        return null;
    }

    private static string ReadError(string body, HttpStatusCode status)
    {
        var json = Parse(body);
        var detail = FindString(json, "message", "detail", "error");
        if (detail is null && json?["detail"] is JsonArray errors)
            detail = string.Join("; ", errors.Select(x => (string?)x?["msg"] ?? x?.ToJsonString()));
        return detail ?? status switch
        {
            HttpStatusCode.Unauthorized => "Неверный логин или пароль либо истекла сессия.",
            HttpStatusCode.Conflict => "Аккаунт с такими данными уже существует.",
            HttpStatusCode.TooManyRequests => "Слишком много запросов. Попробуйте позже.",
            _ => $"Сервер вернул ошибку {(int)status}. Попробуйте ещё раз."
        };
    }

    public void Dispose() => http.Dispose();
}
