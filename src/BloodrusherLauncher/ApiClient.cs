using System.Net.Http;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BloodrusherLauncher;

public sealed record AuthTokens(string AccessToken, string RefreshToken, int ExpiresIn, string? RecoveryKey = null);
internal sealed record FlashCallRequest(string VerificationId, string CallNumber, int ExpiresIn);
internal sealed record AccountInfo(int Id, string Username, string? Phone);
internal sealed record CharacterData(
    string Id,
    string Name,
    string ModelType,
    bool IsActive,
    bool HasSkin,
    byte[]? SkinPng,
    DateTime CreatedUtc);
internal sealed record CharacterListData(IReadOnlyList<CharacterData> Characters, string? ActiveCharacterId);

internal sealed record SecurityProfileData(
    int Id, string? Phone, string Username, bool IsActive, bool PhoneVerified,
    string? RecoveryPhone, bool RecoveryPhoneVerified, bool RecoveryKeyConfigured, bool RecoveryKeyAcknowledged);
internal sealed record RecoveryKeyStatusData(bool Configured, bool Acknowledged, int? Version, string? IssuedAt);
internal sealed record SecuritySessionData(int Id, string CreatedAt, string ExpiresAt, string? IpAddress, string? UserAgent);
internal sealed record RecoveryKeyIssueData(string RecoveryKey, bool AcknowledgementRequired, int MinimumDisplaySeconds);

internal sealed class BloodrusherApiClient : IDisposable
{
    public const string BaseUrl = "https://api.bloodrusher.ru/";
    private readonly HttpClient http;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    internal BloodrusherApiClient(HttpMessageHandler? handler = null)
    {
        http = handler is null
            ? new HttpClient()
            : new HttpClient(handler, disposeHandler: true);
        http.BaseAddress = new Uri(BaseUrl);
        http.Timeout = TimeSpan.FromSeconds(20);
    }

    public async Task<(FlashCallRequest? Request, string Message)> RequestPhoneVerificationAsync(string phone, string purpose = "registration", CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/phone-verification/request",
            new { phone, purpose }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var json = Parse(body);
        var id = FindString(json, "verification_id", "verificationId");
        var callNumber = FindString(json, "call_number", "callNumber", "call_phone", "callPhone");
        var expiresIn = FindInt(json, "expires_in", "expiresIn");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(callNumber) || expiresIn is null or <= 0)
            return (null, "API вернул неполные данные FlashCall. Регистрация остановлена: сервер должен вернуть verification_id, call_number и expires_in.");
        return (new FlashCallRequest(id, callNumber, expiresIn.Value), "Ожидаем звонок для подтверждения номера.");
    }

    public async Task<(bool Verified, bool Expired, string Message)> CheckPhoneVerificationAsync(string verificationId, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/phone-verification/status",
            new { verification_id = verificationId }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            return (false, false, ReadError(body, response.StatusCode));

        var json = Parse(body);
        var responseId = FindString(json, "verification_id", "verificationId");
        if (!string.IsNullOrWhiteSpace(responseId) &&
            !string.Equals(responseId, verificationId, StringComparison.Ordinal))
            return (false, true, "Ответ API не соответствует текущему запросу подтверждения.");

        var verified = FindBool(json, "verified", "is_verified", "confirmed");
        var state = FindString(json, "status", "state");
        var isVerified = verified == true ||
            state?.Equals("verified", StringComparison.OrdinalIgnoreCase) == true ||
            state?.Equals("confirmed", StringComparison.OrdinalIgnoreCase) == true;

        var expired = state?.Equals("expired", StringComparison.OrdinalIgnoreCase) == true ||
            state?.Equals("failed", StringComparison.OrdinalIgnoreCase) == true ||
            state?.Equals("replaced", StringComparison.OrdinalIgnoreCase) == true ||
            state?.Equals("revoked", StringComparison.OrdinalIgnoreCase) == true;

        return (isVerified, expired, isVerified ? "Номер подтверждён." :
            expired ? "Срок подтверждения истёк. Запросите новый звонок." : "Ожидаем входящий звонок…");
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

    public async Task<(CharacterListData? Data, string Message)> GetCharactersAsync(
        string accessToken,
        CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/v1/users/me/characters");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            return (null, ReadError(body, response.StatusCode));

        var json = Parse(body);
        if (json?["characters"] is not JsonArray items)
            return (null, "Сервер вернул некорректный список персонажей.");

        var characters = new List<CharacterData>();
        foreach (var item in items)
        {
            var character = ReadCharacter(item);
            if (character is null)
                return (null, "Сервер вернул неполные данные персонажа.");
            characters.Add(character);
        }

        return (
            new CharacterListData(characters, FindString(json, "active_character_id", "activeCharacterId")),
            "Персонажи загружены из серверного профиля.");
    }

    public async Task<(CharacterData? Character, string Message)> CreateCharacterAsync(
        string accessToken,
        string name,
        CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/users/me/characters", new { name }, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            return (null, ReadError(body, response.StatusCode));
        var character = ReadCharacter(Parse(body));
        return character is null
            ? (null, "Сервер создал персонажа, но вернул неполные данные.")
            : (character, "Персонаж создан в серверном профиле.");
    }

    public async Task<(string? ActiveCharacterId, string Message)> ActivateCharacterAsync(
        string accessToken,
        string characterId,
        CancellationToken ct = default)
    {
        using var response = await PostAsync(
            $"api/v1/users/me/characters/{Uri.EscapeDataString(characterId)}/activate",
            new { }, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            return (null, ReadError(body, response.StatusCode));
        return (FindString(Parse(body), "active_character_id", "activeCharacterId"),
            "Активный персонаж изменён на сервере.");
    }

    public async Task<(bool Deleted, string? ActiveCharacterId, string Message)> DeleteCharacterAsync(
        string accessToken,
        string characterId,
        CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Delete,
            $"api/v1/users/me/characters/{Uri.EscapeDataString(characterId)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            return (false, null, ReadError(body, response.StatusCode));
        var json = Parse(body);
        return (
            FindBool(json, "deleted") == true,
            FindString(json, "active_character_id", "activeCharacterId"),
            "Персонаж удалён из серверного профиля.");
    }

    public async Task<(CharacterData? Character, string Message)> UploadCharacterSkinAsync(
        string accessToken,
        string characterId,
        byte[] png,
        string modelType,
        CancellationToken ct = default)
    {
        if (png is null || png.Length == 0)
            return (null, "Файл скина пуст.");
        if (modelType is not ("classic" or "slim"))
            return (null, "Неизвестный тип модели Minecraft.");

        using var request = new HttpRequestMessage(
            HttpMethod.Put,
            $"api/v1/users/me/characters/{Uri.EscapeDataString(characterId)}/skin?model_type={Uri.EscapeDataString(modelType)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = new ByteArrayContent(png);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            return (null, ReadError(body, response.StatusCode));
        var character = ReadCharacter(Parse(body));
        return character is null
            ? (null, "Скин загружен, но сервер вернул неполные данные персонажа.")
            : (character, "Скин сохранён в серверном профиле.");
    }

    private static CharacterData? ReadCharacter(JsonNode? json)
    {
        if (json is not JsonObject)
            return null;

        var id = FindString(json, "id");
        var name = FindString(json, "name");
        var modelType = FindString(json, "model_type", "modelType") ?? "classic";
        var created = FindString(json, "created_at", "createdAt");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) ||
            !DateTime.TryParse(created, null, System.Globalization.DateTimeStyles.RoundtripKind, out var createdUtc))
            return null;

        byte[]? skin = null;
        var encodedSkin = FindString(json, "skin_png_base64", "skinPngBase64");
        if (!string.IsNullOrWhiteSpace(encodedSkin))
        {
            try { skin = Convert.FromBase64String(encodedSkin); }
            catch (FormatException) { return null; }
        }

        return new CharacterData(
            id,
            name,
            modelType,
            FindBool(json, "is_active", "isActive") == true,
            FindBool(json, "has_skin", "hasSkin") == true || skin is not null,
            skin,
            createdUtc);
    }


    public async Task<SecurityProfileData?> GetSecurityProfileAsync(string accessToken, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/v1/users/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return null;
        var json = Parse(body);
        if (json is null) return null;
        return new SecurityProfileData(
            FindInt(json, "id") ?? 0,
            FindString(json, "phone"),
            FindString(json, "username") ?? "Игрок",
            FindBool(json, "is_active") == true,
            FindBool(json, "phone_verified") == true,
            FindString(json, "recovery_phone"),
            FindBool(json, "recovery_phone_verified") == true,
            FindBool(json, "recovery_key_configured") == true,
            FindBool(json, "recovery_key_acknowledged") == true);
    }

    public async Task<RecoveryKeyStatusData?> GetRecoveryKeyStatusAsync(string accessToken, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/v1/users/me/recovery-key/status");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return null;
        var json = Parse(body);
        if (json is null) return null;
        return new RecoveryKeyStatusData(
            FindBool(json, "configured") == true,
            FindBool(json, "acknowledged") == true,
            FindInt(json, "version"),
            FindString(json, "issued_at"));
    }

    public async Task<IReadOnlyList<SecuritySessionData>?> GetSecuritySessionsAsync(string accessToken, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/v1/users/me/sessions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode || Parse(body) is not JsonArray items) return null;
        var sessions = new List<SecuritySessionData>();
        foreach (var item in items)
        {
            if (item is null) continue;
            sessions.Add(new SecuritySessionData(
                FindInt(item, "id") ?? 0,
                FindString(item, "created_at") ?? "",
                FindString(item, "expires_at") ?? "",
                FindString(item, "ip_address"),
                FindString(item, "user_agent")));
        }
        return sessions;
    }

    public async Task<(AuthTokens? Tokens, string Message)> ChangePasswordAsync(
        string accessToken, string currentPassword, string newPassword, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/users/me/password",
            new { current_password = currentPassword, new_password = newPassword }, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var tokens = ReadTokens(Parse(body));
        return tokens is null
            ? (null, "Пароль изменён, но сервер не вернул новую сессию.")
            : (tokens, "Пароль изменён. Текущая сессия обновлена.");
    }

    public async Task<(FlashCallRequest? Request, string Message)> RequestPrimaryPhoneChangeAsync(
        string accessToken, string phone, string password, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/users/me/phone-change/request",
            new { phone, password }, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var call = ReadFlashCallRequest(Parse(body));
        return call is null ? (null, "Сервер не вернул данные FlashCall.")
            : (call, "Позвоните на показанный номер с нового основного телефона.");
    }

    public async Task<(bool Success, string Message)> ConfirmPrimaryPhoneChangeAsync(
        string accessToken, string verificationId, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/users/me/phone-change/confirm",
            new { verification_id = verificationId }, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return (response.IsSuccessStatusCode,
            response.IsSuccessStatusCode ? (FindString(Parse(body), "message") ?? "Основной телефон изменён.")
                : ReadError(body, response.StatusCode));
    }

    public async Task<(FlashCallRequest? Request, string Message)> RequestRecoveryPhoneChangeAsync(
        string accessToken, string phone, string password, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/users/me/recovery-phone/request",
            new { phone, password }, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var call = ReadFlashCallRequest(Parse(body));
        return call is null ? (null, "Сервер не вернул данные FlashCall.")
            : (call, "Позвоните на показанный номер с резервного телефона.");
    }

    public async Task<(bool Success, string Message)> ConfirmRecoveryPhoneChangeAsync(
        string accessToken, string verificationId, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/users/me/recovery-phone/confirm",
            new { verification_id = verificationId }, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return (response.IsSuccessStatusCode,
            response.IsSuccessStatusCode ? "Резервный телефон подтверждён."
                : ReadError(body, response.StatusCode));
    }

    public async Task<(bool Success, string Message)> RemoveRecoveryPhoneAsync(
        string accessToken, string password, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/users/me/recovery-phone/remove",
            new { password }, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return (response.IsSuccessStatusCode,
            response.IsSuccessStatusCode ? "Резервный телефон удалён."
                : ReadError(body, response.StatusCode));
    }

    public async Task<(FlashCallRequest? Request, string Message)> RequestRecoveryKeyRotationAsync(
        string accessToken, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/users/me/recovery-key/rotate/phone/request",
            new { }, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var call = ReadFlashCallRequest(Parse(body));
        return call is null ? (null, "Сервер не вернул данные FlashCall.")
            : (call, "Подтвердите получение нового Recovery Key звонком на основной телефон.");
    }

    public async Task<(RecoveryKeyIssueData? Key, string Message)> RotateRecoveryKeyAsync(
        string accessToken, string verificationId, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/users/me/recovery-key/rotate",
            new { verification_id = verificationId }, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var json = Parse(body);
        var key = FindString(json, "recovery_key");
        if (string.IsNullOrWhiteSpace(key)) return (null, "Сервер не вернул новый Recovery Key.");
        return (new RecoveryKeyIssueData(key,
            FindBool(json, "recovery_key_ack_required") == true,
            FindInt(json, "recovery_key_min_display_seconds") ?? 15), "Новый Recovery Key создан.");
    }

    public async Task<(bool Success, int Revoked, string Message)> RevokeAllSecuritySessionsAsync(
        string accessToken, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/users/me/sessions/revoke-all",
            new { }, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (false, 0, ReadError(body, response.StatusCode));
        return (true, FindInt(Parse(body), "revoked_sessions") ?? 0, "Все сеансы завершены.");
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


    public async Task<(FlashCallRequest? Request, string Message)> RequestPasswordResetAsync(string phone, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/password-reset/request", new { phone }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));

        var json = Parse(body);
        var request = ReadFlashCallRequest(json);
        var message = FindString(json, "message") ??
            "Если номер является основным для аккаунта, подтвердите звонок для сброса пароля.";
        return request is null
            ? (null, "Сервер не вернул данные для FlashCall. Повторите попытку позже.")
            : (request, message);
    }

    public async Task<(AuthTokens? Tokens, string Message)> ConfirmPasswordResetAsync(string verificationId, string newPassword, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/password-reset/confirm",
            new { verification_id = verificationId, new_password = newPassword }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));

        var tokens = ReadTokens(Parse(body));
        return tokens is null
            ? (null, "Пароль изменён, но сервер не вернул данные сессии. Попробуйте войти вручную.")
            : (tokens, "Пароль изменён. Вход выполнен.");
    }

    public async Task<(FlashCallRequest? Request, string Message)> RequestTrustedPhoneRecoveryAsync(string username, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/recovery/phone/request", new { username }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));

        var json = Parse(body);
        var request = ReadFlashCallRequest(json);
        var message = FindString(json, "message") ??
            "Если для аккаунта настроен резервный номер, на него будет отправлен звонок.";
        return request is null ? (null, message) : (request, "Позвоните на номер, показанный на следующем шаге.");
    }

    public async Task<(string? RecoveryToken, string Message)> ConfirmTrustedPhoneRecoveryAsync(string verificationId, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/recovery/phone/confirm", new { verification_id = verificationId }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var token = FindString(Parse(body), "recovery_token");
        return token is null ? (null, "Сервер не вернул токен восстановления.") : (token, "Доверенный номер подтверждён.");
    }

    public async Task<(string? RecoveryToken, string Message)> StartRecoveryWithKeyAsync(string username, string recoveryKey, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/recovery/key/start", new { username, recovery_key = recoveryKey }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var token = FindString(Parse(body), "recovery_token");
        return token is null ? (null, "Сервер не вернул токен восстановления.") : (token, "Ключ принят. Теперь подтвердите новый основной номер.");
    }

    public async Task<(FlashCallRequest? Request, string Message)> RequestRecoveryPrimaryPhoneAsync(string recoveryToken, string phone, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/recovery/primary-phone/request",
            new { recovery_token = recoveryToken, phone }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));

        var request = ReadFlashCallRequest(Parse(body));
        return request is null
            ? (null, "Сервер не вернул данные для подтверждения нового номера.")
            : (request, "Позвоните на показанный номер с нового основного телефона.");
    }

    public async Task<(AuthTokens? Tokens, string Message)> CompleteRecoveryAsync(string recoveryToken, string password, string primaryVerificationId, CancellationToken ct = default)
    {
        using var response = await PostAsync("api/v1/auth/recovery/complete",
            new { recovery_token = recoveryToken, new_password = password, primary_phone_verification_id = primaryVerificationId, recovery_phone_verification_id = (string?)null, clear_recovery_phone = false }, null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) return (null, ReadError(body, response.StatusCode));
        var tokens = ReadTokens(Parse(body));
        return tokens is null ? (null, "Восстановление завершилось, но сервер не вернул токены.") : (tokens, "Аккаунт восстановлен. Старый Recovery Key больше не действует.");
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

    private static FlashCallRequest? ReadFlashCallRequest(JsonNode? json)
    {
        var id = FindString(json, "verification_id", "verificationId", "id");
        var callNumber = FindString(json, "call_number", "callNumber", "call_phone", "callPhone");
        var expiresIn = FindInt(json, "expires_in", "expiresIn");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(callNumber) || expiresIn is null or <= 0)
            return null;
        return new FlashCallRequest(id, callNumber, Math.Clamp(expiresIn.Value, 1, 900));
    }

    private static AuthTokens? ReadTokens(JsonNode? json)
    {
        if (json is null) return null;
        var access = FindString(json, "access_token");
        var refresh = FindString(json, "refresh_token");
        if (string.IsNullOrWhiteSpace(access) || string.IsNullOrWhiteSpace(refresh)) return null;
        return new AuthTokens(access, refresh, (int?)json["expires_in"] ?? 900, FindString(json, "recovery_key"));
    }

    private static string? FindString(JsonNode? node, params string[] names)
    {
        if (node is not JsonObject obj) return null;
        foreach (var name in names)
            if (obj[name] is JsonValue value && value.TryGetValue<string>(out var s)) return s;
        return null;
    }

    private static int? FindInt(JsonNode? node, params string[] names)
    {
        if (node is not JsonObject obj) return null;
        foreach (var name in names)
            if (obj[name] is JsonValue value && value.TryGetValue<int>(out var number)) return number;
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
