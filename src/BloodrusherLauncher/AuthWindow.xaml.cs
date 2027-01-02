using System.Windows;
using System.Windows.Media;

namespace BloodrusherLauncher;

public partial class AuthWindow : Window
{
    private enum RegistrationStage { Editing, VerificationPending, PhoneVerified }

    private readonly BloodrusherApiClient api = new();
    private string? verificationId;
    private RegistrationStage registrationStage = RegistrationStage.Editing;
    private bool isBusy;

    internal event Action<AuthTokens>? Authenticated;

    public AuthWindow()
    {
        InitializeComponent();
        Closed += (_, _) => api.Dispose();
    }

    private void Recovery_Click(object sender, RoutedEventArgs e)
    {
        var recovery = new RecoveryWindow { Owner = this };
        if (recovery.ShowDialog() == true && recovery.ResultTokens is not null)
            CompleteAuthentication(recovery.ResultTokens, "Аккаунт восстановлен.");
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

    // A single button drives the registration state machine:
    // validate -> request FlashCall -> check verification -> create account.
    private async void Register_Click(object sender, RoutedEventArgs e)
    {
        if (isBusy) return;

        var username = UsernameBox.Text.Trim();
        var password = RegisterPasswordBox.Password;
        var confirmation = ConfirmPasswordBox.Password;
        var phone = PhoneBox.Text.Trim();

        if (username.Length is < 3 or > 32)
        { SetStatus("Имя пользователя должно содержать от 3 до 32 символов.", false); return; }
        if (password.Length is < 10 or > 128)
        { SetStatus("Пароль должен содержать от 10 до 128 символов.", false); return; }
        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        { SetStatus("Пароли не совпадают. Проверьте оба поля.", false); return; }
        if (phone.Length != 12 || !phone.StartsWith("+", StringComparison.Ordinal) || phone.Any(c => !char.IsDigit(c) && c != '+'))
        { SetStatus("Введите основной номер в международном формате, например +79991234567.", false); return; }

        SetBusy(true);
        try
        {
            if (registrationStage == RegistrationStage.Editing)
            {
                SetStatus("Все поля заполнены. Отправляем запрос FlashCall…", true);
                var request = await api.RequestPhoneVerificationAsync(phone, "registration");
                if (!request.Ok || string.IsNullOrWhiteSpace(request.VerificationId))
                {
                    SetStatus(request.Message, false);
                    return;
                }

                verificationId = request.VerificationId;
                registrationStage = RegistrationStage.VerificationPending;
                RegisterButton.Content = "Проверить FlashCall";
                SetStatus("Запрос FlashCall отправлен на указанный номер. После звонка нажмите «Проверить FlashCall».", true);
                return;
            }

            if (registrationStage == RegistrationStage.VerificationPending)
            {
                if (verificationId is null)
                {
                    ResetRegistrationStage();
                    SetStatus("Не найден запрос подтверждения. Нажмите «Создать аккаунт», чтобы начать заново.", false);
                    return;
                }

                SetStatus("Проверяем подтверждение номера…", true);
                var check = await api.CheckPhoneVerificationAsync(verificationId);
                if (!check.Verified)
                {
                    SetStatus(check.Message, false);
                    return;
                }

                registrationStage = RegistrationStage.PhoneVerified;
                RegisterButton.Content = "Завершить регистрацию";
                SetStatus("Номер подтверждён. Нажмите «Завершить регистрацию», чтобы создать аккаунт.", true);
                return;
            }

            if (registrationStage == RegistrationStage.PhoneVerified)
            {
                if (verificationId is null)
                {
                    ResetRegistrationStage();
                    SetStatus("Подтверждение номера потеряно. Начните регистрацию заново.", false);
                    return;
                }

                SetStatus("Создаём аккаунт…", true);
                var result = await api.RegisterAsync(phone, username, password, verificationId);
                if (result.Tokens is null)
                {
                    SetStatus(result.Message, false);
                    return;
                }

                if (!string.IsNullOrWhiteSpace(result.Tokens.RecoveryKey))
                {
                    var keyDialog = new RecoveryKeyDialog(result.Tokens.RecoveryKey) { Owner = this };
                    var saved = keyDialog.ShowDialog() == true;
                    if (saved)
                    {
                        var acknowledged = await api.AcknowledgeRecoveryKeyAsync(result.Tokens.AccessToken);
                        if (!acknowledged)
                            SetStatus("Аккаунт создан. Сервер пока не подтвердил сохранение Recovery Key; повторим это в настройках безопасности.", false);
                    }
                }

                CompleteAuthentication(result.Tokens, result.Message);
            }
        }
        catch (Exception ex)
        {
            SetStatus("Ошибка регистрации: " + ex.Message, false);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void RegistrationField_Changed(object sender, RoutedEventArgs e)
    {
        if (registrationStage == RegistrationStage.Editing) return;
        ResetRegistrationStage();
        SetStatus("Данные регистрации изменились. При нажатии «Создать аккаунт» проверка начнётся заново.", true);
    }

    private void ResetRegistrationStage()
    {
        registrationStage = RegistrationStage.Editing;
        verificationId = null;
        RegisterButton.Content = "Создать аккаунт";
    }

    private void CompleteAuthentication(AuthTokens tokens, string message)
    {
        try { SessionStore.Save(tokens); }
        catch (Exception ex) { SetStatus("Вход выполнен, но не удалось безопасно сохранить сессию: " + ex.Message, false); }
        SetStatus(message, true);
        Authenticated?.Invoke(tokens);
        Close();
    }

    private void SetBusy(bool busy, string? message = null)
    {
        isBusy = busy;
        LoginButton.IsEnabled = !busy;
        RegisterButton.IsEnabled = !busy;
        AuthTabs.IsEnabled = !busy;
        if (message is not null) SetStatus(message, true);
    }

    private void SetStatus(string message, bool good)
    {
        StatusText.Text = message;
        StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(good ? "#FF79C99A" : "#FFFF8790"));
    }
}