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
    private bool syncingPassword;
    private bool loginPasswordVisible;
    private bool registerPasswordVisible;
    private bool confirmPasswordVisible;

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
        var password = loginPasswordVisible ? LoginPasswordVisibleBox.Text : LoginPasswordBox.Password;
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
        var password = registerPasswordVisible ? RegisterPasswordVisibleBox.Text : RegisterPasswordBox.Password;
        var confirmation = confirmPasswordVisible ? ConfirmPasswordVisibleBox.Text : ConfirmPasswordBox.Password;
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


    private void LoginTab_Click(object sender, RoutedEventArgs e) => ShowTab(false);
    private void RegisterTab_Click(object sender, RoutedEventArgs e) => ShowTab(true);

    private void ShowTab(bool register)
    {
        LoginPanel.Visibility = register ? Visibility.Collapsed : Visibility.Visible;
        RegisterPanel.Visibility = register ? Visibility.Visible : Visibility.Collapsed;
        LoginTabButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(register ? "#FF211820" : "#FF8D1D31"));
        LoginTabButton.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(register ? "#FFB9AAB1" : "#FFFFFFFF"));
        RegisterTabButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(register ? "#FF8D1D31" : "#FF211820"));
        RegisterTabButton.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(register ? "#FFFFFFFF" : "#FFB9AAB1"));
        SetStatus(register ? "Заполни данные — проверка телефона начнётся после нажатия «Создать аккаунт»." : "Войди с логином или основным номером и паролем.", true);
    }

    private void TogglePassword_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element || element.Tag is not string field) return;
        syncingPassword = true;
        try
        {
            if (field == "Login")
            {
                loginPasswordVisible = !loginPasswordVisible;
                if (loginPasswordVisible) LoginPasswordVisibleBox.Text = LoginPasswordBox.Password;
                else LoginPasswordBox.Password = LoginPasswordVisibleBox.Text;
                LoginPasswordBox.Visibility = loginPasswordVisible ? Visibility.Collapsed : Visibility.Visible;
                LoginPasswordVisibleBox.Visibility = loginPasswordVisible ? Visibility.Visible : Visibility.Collapsed;
            }
            else if (field == "Register")
            {
                registerPasswordVisible = !registerPasswordVisible;
                if (registerPasswordVisible) RegisterPasswordVisibleBox.Text = RegisterPasswordBox.Password;
                else RegisterPasswordBox.Password = RegisterPasswordVisibleBox.Text;
                RegisterPasswordBox.Visibility = registerPasswordVisible ? Visibility.Collapsed : Visibility.Visible;
                RegisterPasswordVisibleBox.Visibility = registerPasswordVisible ? Visibility.Visible : Visibility.Collapsed;
            }
            else
            {
                confirmPasswordVisible = !confirmPasswordVisible;
                if (confirmPasswordVisible) ConfirmPasswordVisibleBox.Text = ConfirmPasswordBox.Password;
                else ConfirmPasswordBox.Password = ConfirmPasswordVisibleBox.Text;
                ConfirmPasswordBox.Visibility = confirmPasswordVisible ? Visibility.Collapsed : Visibility.Visible;
                ConfirmPasswordVisibleBox.Visibility = confirmPasswordVisible ? Visibility.Visible : Visibility.Collapsed;
            }
            if (element is Button button) button.Content = (field == "Login" ? loginPasswordVisible : field == "Register" ? registerPasswordVisible : confirmPasswordVisible) ? "◉" : "◎";
        }
        finally { syncingPassword = false; }
    }

    private void LoginPassword_Changed(object sender, RoutedEventArgs e)
    {
        if (!syncingPassword && !loginPasswordVisible) return;
    }
    private void LoginPasswordVisible_Changed(object sender, RoutedEventArgs e)
    {
        if (syncingPassword || !loginPasswordVisible) return;
        syncingPassword = true; LoginPasswordBox.Password = LoginPasswordVisibleBox.Text; syncingPassword = false;
    }
    private void RegistrationVisiblePassword_Changed(object sender, RoutedEventArgs e)
    {
        if (syncingPassword || !registerPasswordVisible) return;
        syncingPassword = true; RegisterPasswordBox.Password = RegisterPasswordVisibleBox.Text; syncingPassword = false;
        RegistrationField_Changed(sender, e);
    }
    private void ConfirmVisiblePassword_Changed(object sender, RoutedEventArgs e)
    {
        if (syncingPassword || !confirmPasswordVisible) return;
        syncingPassword = true; ConfirmPasswordBox.Password = ConfirmPasswordVisibleBox.Text; syncingPassword = false;
        RegistrationField_Changed(sender, e);
    }

    private void RegistrationField_Changed(object sender, RoutedEventArgs e)
    {
        if (syncingPassword) return;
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