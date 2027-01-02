using System.Windows;
using System.Windows.Media;

namespace BloodrusherLauncher;

public partial class AuthWindow : Window
{
    private readonly BloodrusherApiClient api = new();
    private string? verificationId;
    public event Action<AuthTokens>? Authenticated;

    public AuthWindow()
    {
        InitializeComponent();
        Closed += (_, _) => api.Dispose();
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        var login = LoginBox.Text.Trim();
        var password = LoginPasswordBox.Password;
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrEmpty(password))
        { SetStatus("Введите логин или телефон и пароль.", false); return; }

        SetBusy(true, "Проверяем данные аккаунта…");
        try
        {
            var result = await api.LoginAsync(login, password);
            if (result.Tokens is null) { SetStatus(result.Message, false); return; }
            CompleteAuthentication(result.Tokens, result.Message);
        }
        catch (Exception ex) { SetStatus("Не удалось связаться с API: " + ex.Message, false); }
        finally { SetBusy(false); }
    }

    private async void RequestCall_Click(object sender, RoutedEventArgs e)
    {
        var phone = PhoneBox.Text.Trim();
        if (phone.Length != 12 || !phone.StartsWith("+", StringComparison.Ordinal))
        { SetStatus("Введите номер в международном формате, например +79991234567.", false); return; }
        SetBusy(true, "Отправляем запрос подтверждения…");
        try
        {
            var result = await api.RequestPhoneVerificationAsync(phone);
            verificationId = result.VerificationId;
            CheckCallButton.IsEnabled = result.Ok;
            RegisterButton.IsEnabled = false;
            SetStatus(result.Message, result.Ok);
        }
        catch (Exception ex) { SetStatus("Ошибка запроса FlashCall: " + ex.Message, false); }
        finally { SetBusy(false); }
    }

    private async void CheckCall_Click(object sender, RoutedEventArgs e)
    {
        if (verificationId is null) return;
        SetBusy(true, "Проверяем статус подтверждения…");
        try
        {
            var result = await api.CheckPhoneVerificationAsync(verificationId);
            RegisterButton.IsEnabled = result.Verified;
            SetStatus(result.Message, result.Verified);
        }
        catch (Exception ex) { SetStatus("Ошибка проверки: " + ex.Message, false); }
        finally { SetBusy(false); }
    }

    private async void Register_Click(object sender, RoutedEventArgs e)
    {
        var phone = PhoneBox.Text.Trim();
        var username = UsernameBox.Text.Trim();
        var password = RegisterPasswordBox.Password;
        if (verificationId is null) { SetStatus("Сначала подтвердите основной номер через FlashCall.", false); return; }
        if (username.Length is < 3 or > 32) { SetStatus("Имя пользователя должно содержать от 3 до 32 символов.", false); return; }
        if (password.Length < 10) { SetStatus("Пароль должен содержать не менее 10 символов.", false); return; }

        SetBusy(true, "Создаём аккаунт…");
        try
        {
            var result = await api.RegisterAsync(phone, username, password, verificationId);
            if (result.Tokens is null) { SetStatus(result.Message, false); return; }
            CompleteAuthentication(result.Tokens, result.Message);
        }
        catch (Exception ex) { SetStatus("Ошибка регистрации: " + ex.Message, false); }
        finally { SetBusy(false); }
    }

    private void CompleteAuthentication(AuthTokens tokens, string message)
    {
        try { SessionStore.Save(tokens); }
        catch (Exception ex) { SetStatus("Вход выполнен, но не удалось безопасно сохранить сессию: " + ex.Message, false); }
        SetStatus(message, true);
        Authenticated?.Invoke(tokens);
        DialogResult = true;
        Close();
    }

    private void SetBusy(bool busy, string? message = null)
    {
        LoginButton.IsEnabled = !busy;
        RequestCallButton.IsEnabled = !busy;
        CheckCallButton.IsEnabled = !busy && verificationId is not null;
        RegisterButton.IsEnabled = !busy && RegisterButton.IsEnabled;
        if (message is not null) SetStatus(message, true);
    }

    private void SetStatus(string message, bool good)
    {
        StatusText.Text = message;
        StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(good ? "#FF79C99A" : "#FFFF8790"));
    }
}
