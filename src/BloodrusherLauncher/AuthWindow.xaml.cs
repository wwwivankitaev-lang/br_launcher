using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace BloodrusherLauncher;

public partial class AuthWindow : Window
{
    private enum VerificationFlow
    {
        Registration,
        PasswordReset,
        TrustedPhone,
        RecoveryPrimaryPhone
    }

    private enum RecoveryMethod
    {
        None,
        RecoveryKey,
        TrustedPhone
    }

    private enum PasswordFlow
    {
        PasswordReset,
        FullRecovery
    }

    private readonly BloodrusherApiClient api = new();
    private readonly FrameworkElement[] panels;
    private CancellationTokenSource? verificationLifetime;
    private DispatcherTimer? recoveryKeyTimer;

    private bool isBusy;
    private bool mustAcknowledgeRecoveryKey;
    private int recoveryKeySeconds;
    private VerificationFlow activeVerificationFlow;
    private RecoveryMethod recoveryMethod;
    private PasswordFlow passwordFlow;

    private string? activeVerificationId;
    private string? resetVerificationId;
    private string? recoveryPrimaryVerificationId;
    private string? recoveryToken;

    private string? pendingRegistrationPhone;
    private string? pendingRegistrationUsername;
    private string? pendingRegistrationPassword;
    private AuthTokens? pendingAuthTokens;

    internal event Action<AuthTokens>? Authenticated;

    public AuthWindow()
    {
        InitializeComponent();

        panels =
        [
            LoginPanel,
            RegisterPanel,
            RecoveryHomePanel,
            PasswordResetStartPanel,
            RecoveryKeyStartPanel,
            TrustedRecoveryStartPanel,
            RecoveryPrimaryPhonePanel,
            NewPasswordPanel,
            FlashCallPanel,
            RecoveryKeyPanel
        ];

        Closing += (_, e) =>
        {
            if (mustAcknowledgeRecoveryKey)
            {
                e.Cancel = true;
                SetStatus("Сначала скопируй и подтверди сохранение Recovery Key. Это единственный ключ для восстановления аккаунта.", false);
                return;
            }

            verificationLifetime?.Cancel();
        };

        Closed += (_, _) =>
        {
            verificationLifetime?.Cancel();
            verificationLifetime?.Dispose();
            recoveryKeyTimer?.Stop();
            api.Dispose();
        };

        ShowLogin();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void LoginTab_Click(object sender, RoutedEventArgs e) => ShowLogin();
    private void RegisterTab_Click(object sender, RoutedEventArgs e) => ShowRegister();
    private void RecoveryTab_Click(object sender, RoutedEventArgs e) => ShowRecoveryHome();
    private void Recovery_Click(object sender, RoutedEventArgs e) => ShowRecoveryHome();

    private void ShowLogin()
    {
        ShowPanel(LoginPanel, "Добро пожаловать", "Войди с именем пользователя или основным номером телефона.",
            "login", "Введи логин или основной номер и пароль.", true);
    }

    private void ShowRegister()
    {
        ShowPanel(RegisterPanel, "Создай аккаунт", "Укажи данные. Подтверждение телефона будет следующим шагом.",
            "register", "После отправки формы покажем номер для FlashCall прямо здесь.", true);
    }

    private void ShowRecoveryHome()
    {
        ShowPanel(RecoveryHomePanel, "Восстановление доступа", "Выбери один способ. Интерфейс покажет только поля текущего шага.",
            "recovery", "Если не помнишь имя пользователя, для обычного входа можно использовать основной номер телефона.", true);
    }

    private void ShowPanel(FrameworkElement panel, string title, string description, string activeTab, string status, bool good)
    {
        foreach (var item in panels)
            item.Visibility = Visibility.Collapsed;

        panel.Visibility = Visibility.Visible;
        HeaderTitleText.Text = title;
        HeaderDescriptionText.Text = description;

        SetTabState(LoginTabButton, activeTab == "login");
        SetTabState(RegisterTabButton, activeTab == "register");
        SetTabState(RecoveryTabButton, activeTab == "recovery");

        var allowNavigation = !isBusy && !mustAcknowledgeRecoveryKey && activeTab != "none";
        LoginTabButton.IsEnabled = allowNavigation;
        RegisterTabButton.IsEnabled = allowNavigation;
        RecoveryTabButton.IsEnabled = allowNavigation;

        CloseButton.IsEnabled = !mustAcknowledgeRecoveryKey;
        SetStatus(status, good);
    }

    private static void SetTabState(Button button, bool active)
    {
        button.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(
            active ? "#FF8D1D31" : "#FF1A151C"));
        button.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(
            active ? "#FFFFFFFF" : "#FFB8ADB5"));
        button.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(
            active ? "#FFB83A4B" : "#FF3A2B34"));
    }

    private void SetBusy(bool busy, string? message = null)
    {
        isBusy = busy;
        var allowNavigation = !busy && !mustAcknowledgeRecoveryKey;
        LoginTabButton.IsEnabled = allowNavigation;
        RegisterTabButton.IsEnabled = allowNavigation;
        RecoveryTabButton.IsEnabled = allowNavigation;
        CloseButton.IsEnabled = !mustAcknowledgeRecoveryKey;

        if (message is not null)
            SetStatus(message, true);
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        if (isBusy) return;

        var login = LoginBox.Text.Trim();
        var password = LoginPasswordBox.Password;
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrEmpty(password))
        {
            SetStatus("Введи логин или основной номер телефона и пароль.", false);
            return;
        }

        SetBusy(true, "Проверяем данные аккаунта…");
        try
        {
            var result = await api.LoginAsync(login, password);
            if (result.Tokens is null)
            {
                SetStatus(result.Message, false);
                return;
            }

            CompleteAuthentication(result.Tokens, result.Message);
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось связаться с API: " + ex.Message, false);
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
        }
    }

    private async void Register_Click(object sender, RoutedEventArgs e)
    {
        if (isBusy) return;

        var username = UsernameBox.Text.Trim();
        var password = RegisterPasswordBox.Password;
        var phone = NormalizePhone(PhoneBox.Text);

        if (username.Length is < 3 or > 32)
        {
            SetStatus("Имя пользователя должно содержать от 3 до 32 символов.", false);
            return;
        }

        if (password.Length is < 10 or > 128)
        {
            SetStatus("Пароль должен содержать от 10 до 128 символов.", false);
            return;
        }

        if (!ValidPhone(phone))
        {
            SetStatus("Введи номер в международном формате, например +79991234567.", false);
            return;
        }

        SetBusy(true, "Запрашиваем подтверждение основного номера…");
        try
        {
            var response = await api.RequestPhoneVerificationAsync(phone, "registration");
            if (response.Request is null)
            {
                SetStatus(response.Message, false);
                return;
            }

            pendingRegistrationPhone = phone;
            pendingRegistrationUsername = username;
            pendingRegistrationPassword = password;
            StartFlashCall(response.Request, VerificationFlow.Registration);
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось запросить FlashCall: " + ex.Message, false);
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
        }
    }

    private async void PasswordReset_Click(object sender, RoutedEventArgs e)
    {
        ResetPhoneBox.Clear();
        ShowPanel(PasswordResetStartPanel, "Сброс пароля", "Укажи основной номер телефона, привязанный к аккаунту.",
            "recovery", "После запроса номер для звонка появится на следующем шаге.", true);
    }

    private async void PasswordResetRequest_Click(object sender, RoutedEventArgs e)
    {
        if (isBusy) return;

        var phone = NormalizePhone(ResetPhoneBox.Text);
        if (!ValidPhone(phone))
        {
            SetStatus("Введи основной номер в формате +79991234567.", false);
            return;
        }

        SetBusy(true, "Запрашиваем FlashCall на основной номер…");
        try
        {
            var response = await api.RequestPasswordResetAsync(phone);
            if (response.Request is null)
            {
                SetStatus(response.Message, false);
                return;
            }

            StartFlashCall(response.Request, VerificationFlow.PasswordReset);
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось запросить FlashCall: " + ex.Message, false);
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
        }
    }

    private void RecoveryKey_Click(object sender, RoutedEventArgs e)
    {
        RecoveryUsernameBox.Clear();
        RecoveryKeyBox.Clear();
        ShowPanel(RecoveryKeyStartPanel, "Восстановление через Recovery Key",
            "Введи имя пользователя и сохранённый Recovery Key. После проверки мы попросим подтвердить новый основной номер.",
            "recovery", "Recovery Key используется только для полного восстановления, а не для обычного входа.", true);
    }

    private async void RecoveryKeyStart_Click(object sender, RoutedEventArgs e)
    {
        if (isBusy) return;

        var username = RecoveryUsernameBox.Text.Trim();
        var key = RecoveryKeyBox.Text.Trim();
        if (username.Length < 3 || key.Length < 32)
        {
            SetStatus("Проверь имя пользователя и Recovery Key.", false);
            return;
        }

        SetBusy(true, "Проверяем Recovery Key…");
        try
        {
            var response = await api.StartRecoveryWithKeyAsync(username, key);
            if (response.RecoveryToken is null)
            {
                SetStatus(response.Message, false);
                return;
            }

            recoveryMethod = RecoveryMethod.RecoveryKey;
            recoveryToken = response.RecoveryToken;
            recoveryPrimaryVerificationId = null;
            RecoveryPrimaryPhoneBox.Clear();
            RecoveryPrimaryPhoneDescriptionText.Text =
                "Recovery Key принят. Введи новый основной номер телефона. Он будет использоваться для обычного входа.";
            ShowRecoveryPrimaryPhone();
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось начать восстановление: " + ex.Message, false);
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
        }
    }

    private void TrustedRecovery_Click(object sender, RoutedEventArgs e)
    {
        TrustedUsernameBox.Clear();
        ShowPanel(TrustedRecoveryStartPanel, "Резервный телефон",
            "Укажи имя пользователя. FlashCall будет отправлен на заранее привязанный доверенный номер.",
            "recovery", "Резервный телефон подтверждает только восстановление и не подходит для обычного входа.", true);
    }

    private async void TrustedRecoveryRequest_Click(object sender, RoutedEventArgs e)
    {
        if (isBusy) return;

        var username = TrustedUsernameBox.Text.Trim();
        if (username.Length < 3)
        {
            SetStatus("Введи имя пользователя аккаунта.", false);
            return;
        }

        SetBusy(true, "Запрашиваем подтверждение резервного телефона…");
        try
        {
            var response = await api.RequestTrustedPhoneRecoveryAsync(username);
            if (response.Request is null)
            {
                SetStatus(response.Message, false);
                return;
            }

            StartFlashCall(response.Request, VerificationFlow.TrustedPhone);
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось запросить подтверждение: " + ex.Message, false);
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
        }
    }

    private void ShowRecoveryPrimaryPhone()
    {
        ShowPanel(RecoveryPrimaryPhonePanel, "Новый основной номер",
            "Следующий шаг — подтвердить номер, который будет привязан к аккаунту.",
            "recovery", "Введи номер, с которого ты сможешь входить в Bloodrusher.", true);
    }

    private async void RecoveryPrimaryPhoneRequest_Click(object sender, RoutedEventArgs e)
    {
        if (isBusy) return;
        if (string.IsNullOrWhiteSpace(recoveryToken))
        {
            SetStatus("Сессия восстановления не найдена. Начни восстановление заново.", false);
            ShowRecoveryHome();
            return;
        }

        var phone = NormalizePhone(RecoveryPrimaryPhoneBox.Text);
        if (!ValidPhone(phone))
        {
            SetStatus("Введи новый основной номер в формате +79991234567.", false);
            return;
        }

        SetBusy(true, "Запрашиваем подтверждение нового номера…");
        try
        {
            var response = await api.RequestRecoveryPrimaryPhoneAsync(recoveryToken, phone);
            if (response.Request is null)
            {
                SetStatus(response.Message, false);
                return;
            }

            StartFlashCall(response.Request, VerificationFlow.RecoveryPrimaryPhone);
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось запросить подтверждение: " + ex.Message, false);
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
        }
    }

    private void StartFlashCall(FlashCallRequest request, VerificationFlow flow)
    {
        verificationLifetime?.Cancel();
        verificationLifetime?.Dispose();

        activeVerificationId = request.VerificationId;
        activeVerificationFlow = flow;
        var lifetime = new CancellationTokenSource();
        verificationLifetime = lifetime;

        FlashCallNumberText.Text = FormatCallNumber(request.CallNumber);
        FlashCallCountdownText.Text = FormatCountdown(request.ExpiresIn);
        FlashCallStatusText.Text = "Автоматически проверяем подтверждение…";

        FlashCallInstructionText.Text = flow switch
        {
            VerificationFlow.Registration =>
                "Позвони на этот номер с телефона, который ты указал для регистрации.",
            VerificationFlow.PasswordReset =>
                "Позвони на этот номер с основного телефона, привязанного к аккаунту. После подтверждения откроется форма нового пароля.",
            VerificationFlow.TrustedPhone =>
                "Позвони на этот номер с заранее привязанного резервного телефона. Он не используется для обычного входа.",
            VerificationFlow.RecoveryPrimaryPhone =>
                "Позвони на этот номер с нового телефона, который ты привязываешь как основной.",
            _ => "Позвони на показанный номер с телефона, который подтверждаешь."
        };

        ShowPanel(FlashCallPanel, "Подтверждение телефона",
            "Сделай звонок. После подтверждения следующий шаг откроется автоматически.",
            flow == VerificationFlow.Registration ? "register" : "recovery",
            "Ожидаем входящий FlashCall. Нажимать дополнительные кнопки для проверки не нужно.", true);

        _ = PollFlashCallAsync(request.VerificationId, flow, request.ExpiresIn, lifetime.Token);
    }

    private async Task PollFlashCallAsync(string verificationId, VerificationFlow flow, int expiresIn, CancellationToken cancellationToken)
    {
        var expiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Clamp(expiresIn, 1, 900));

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var remaining = (int)Math.Ceiling((expiresAt - DateTimeOffset.UtcNow).TotalSeconds);
                if (remaining <= 0)
                {
                    FlashCallCountdownText.Text = "00:00";
                    FlashCallStatusText.Text = "Время подтверждения истекло. Вернись на предыдущий шаг и запроси новый звонок.";
                    SetStatus("Срок FlashCall истёк. Запроси новый звонок.", false);
                    return;
                }

                FlashCallCountdownText.Text = FormatCountdown(remaining);
                var result = await api.CheckPhoneVerificationAsync(verificationId, cancellationToken);

                if (result.Verified)
                {
                    FlashCallCountdownText.Text = "✓";
                    FlashCallStatusText.Text = "Номер подтверждён. Переходим к следующему шагу…";
                    SetStatus("Номер подтверждён.", true);
                    await Task.Delay(350, cancellationToken);
                    await HandleVerificationConfirmedAsync(flow, verificationId, cancellationToken);
                    return;
                }

                if (result.Expired)
                {
                    FlashCallStatusText.Text = result.Message;
                    SetStatus(result.Message, false);
                    return;
                }

                if (!string.IsNullOrWhiteSpace(result.Message) &&
                    result.Message != "Ожидаем входящий звонок…")
                    FlashCallStatusText.Text = result.Message;

                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (IsLoaded && !cancellationToken.IsCancellationRequested)
            {
                FlashCallStatusText.Text = "Связь временно прервалась. Продолжаем проверять звонок…";
                SetStatus("Ошибка проверки FlashCall: " + ex.Message, false);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
                    if (IsLoaded && !cancellationToken.IsCancellationRequested)
                        _ = PollFlashCallAsync(verificationId, flow,
                            Math.Max(1, (int)Math.Ceiling((expiresAt - DateTimeOffset.UtcNow).TotalSeconds)),
                            cancellationToken);
                }
                catch (OperationCanceledException) { }
            }
        }
    }

    private async Task HandleVerificationConfirmedAsync(VerificationFlow flow, string verificationId, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return;

        SetBusy(true, "Подтверждение получено. Выполняем следующий шаг…");
        try
        {
            switch (flow)
            {
                case VerificationFlow.Registration:
                {
                    if (pendingRegistrationPhone is null ||
                        pendingRegistrationUsername is null ||
                        pendingRegistrationPassword is null)
                    {
                        SetStatus("Данные регистрации потеряны. Вернись к форме регистрации и повтори запрос.", false);
                        ShowRegister();
                        return;
                    }

                    var result = await api.RegisterAsync(
                        pendingRegistrationPhone,
                        pendingRegistrationUsername,
                        pendingRegistrationPassword,
                        verificationId,
                        cancellationToken);

                    if (result.Tokens is null)
                    {
                        SetStatus(result.Message, false);
                        ShowRegister();
                        return;
                    }

                    pendingRegistrationPassword = null;
                    if (!string.IsNullOrWhiteSpace(result.Tokens.RecoveryKey))
                        ShowRecoveryKey(result.Tokens, "Регистрация завершена. Сохрани ключ восстановления.");
                    else
                        CompleteAuthentication(result.Tokens, "Регистрация прошла успешно.");
                    break;
                }

                case VerificationFlow.PasswordReset:
                    resetVerificationId = verificationId;
                    passwordFlow = PasswordFlow.PasswordReset;
                    NewPasswordBox.Clear();
                    ConfirmNewPasswordBox.Clear();
                    NewPasswordTitleText.Text = "Задай новый пароль";
                    NewPasswordDescriptionText.Text =
                        "Основной номер подтверждён. Придумай новый пароль и повтори его для проверки.";
                    ShowPanel(NewPasswordPanel, "Сброс пароля", "Подтверждение успешно. Остался последний шаг.",
                        "recovery", "Создай новый пароль длиной от 10 до 128 символов.", true);
                    break;

                case VerificationFlow.TrustedPhone:
                {
                    var trusted = await api.ConfirmTrustedPhoneRecoveryAsync(verificationId, cancellationToken);
                    if (trusted.RecoveryToken is null)
                    {
                        SetStatus(trusted.Message, false);
                        ShowRecoveryHome();
                        return;
                    }

                    recoveryMethod = RecoveryMethod.TrustedPhone;
                    recoveryToken = trusted.RecoveryToken;
                    recoveryPrimaryVerificationId = null;
                    RecoveryPrimaryPhoneBox.Clear();
                    RecoveryPrimaryPhoneDescriptionText.Text =
                        "Резервный телефон подтверждён. Теперь укажи новый основной номер для обычного входа.";
                    ShowRecoveryPrimaryPhone();
                    break;
                }

                case VerificationFlow.RecoveryPrimaryPhone:
                    recoveryPrimaryVerificationId = verificationId;
                    passwordFlow = PasswordFlow.FullRecovery;
                    NewPasswordBox.Clear();
                    ConfirmNewPasswordBox.Clear();
                    NewPasswordTitleText.Text = "Создай новый пароль";
                    NewPasswordDescriptionText.Text =
                        "Новый основной номер подтверждён. Укажи пароль для восстановленного аккаунта.";
                    ShowPanel(NewPasswordPanel, "Завершение восстановления", "Телефон подтверждён. Осталось задать новый пароль.",
                        "recovery", "После завершения будет выдан новый Recovery Key, а старый перестанет действовать.", true);
                    break;
            }
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось завершить следующий шаг: " + ex.Message, false);
            switch (flow)
            {
                case VerificationFlow.Registration:
                    ShowRegister();
                    break;
                case VerificationFlow.PasswordReset:
                    ShowPanel(PasswordResetStartPanel, "Сброс пароля", "Повтори запрос подтверждения основного номера.",
                        "recovery", "Не удалось перейти к установке нового пароля.", false);
                    break;
                case VerificationFlow.TrustedPhone:
                    ShowRecoveryHome();
                    break;
                case VerificationFlow.RecoveryPrimaryPhone:
                    ShowRecoveryPrimaryPhone();
                    break;
            }
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
        }
    }

    private async void SaveNewPassword_Click(object sender, RoutedEventArgs e)
    {
        if (isBusy) return;

        var password = NewPasswordBox.Password;
        var confirmation = ConfirmNewPasswordBox.Password;
        if (password.Length is < 10 or > 128)
        {
            SetStatus("Пароль должен содержать от 10 до 128 символов.", false);
            return;
        }

        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            SetStatus("Пароли не совпадают. Проверь оба поля.", false);
            return;
        }

        SetBusy(true, "Сохраняем новый пароль…");
        try
        {
            if (passwordFlow == PasswordFlow.PasswordReset)
            {
                if (string.IsNullOrWhiteSpace(resetVerificationId))
                {
                    SetStatus("Не найдено подтверждение сброса пароля. Начни процесс заново.", false);
                    ShowRecoveryHome();
                    return;
                }

                var reset = await api.ConfirmPasswordResetAsync(resetVerificationId, password);
                if (reset.Tokens is null)
                {
                    SetStatus(reset.Message, false);
                    return;
                }

                CompleteAuthentication(reset.Tokens, "Пароль изменён. Вход выполнен.");
                return;
            }

            if (string.IsNullOrWhiteSpace(recoveryToken) || string.IsNullOrWhiteSpace(recoveryPrimaryVerificationId))
            {
                SetStatus("Данные восстановления неполные. Начни восстановление заново.", false);
                ShowRecoveryHome();
                return;
            }

            var recovery = await api.CompleteRecoveryAsync(recoveryToken, password, recoveryPrimaryVerificationId);
            if (recovery.Tokens is null)
            {
                SetStatus(recovery.Message, false);
                return;
            }

            if (!string.IsNullOrWhiteSpace(recovery.Tokens.RecoveryKey))
                ShowRecoveryKey(recovery.Tokens, "Аккаунт восстановлен. Старый Recovery Key больше не действует.");
            else
                CompleteAuthentication(recovery.Tokens, recovery.Message);
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось сохранить новый пароль: " + ex.Message, false);
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
        }
    }

    private void ShowRecoveryKey(AuthTokens tokens, string message)
    {
        pendingAuthTokens = tokens;
        mustAcknowledgeRecoveryKey = true;
        recoveryKeySeconds = 20;
        RecoveryKeyTextBox.Text = tokens.RecoveryKey ?? string.Empty;
        RecoveryKeyTimerText.Text = "Подтверждение станет доступно через 20 секунд.";
        RecoveryKeyContinueButton.IsEnabled = false;

        recoveryKeyTimer?.Stop();
        recoveryKeyTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        recoveryKeyTimer.Tick += RecoveryKeyTimer_Tick;
        recoveryKeyTimer.Start();

        ShowPanel(RecoveryKeyPanel, "Сохрани Recovery Key",
            "Ключ показывается только сейчас. Сохрани его перед переходом к лаунчеру.",
            "none", message, true);
        CloseButton.IsEnabled = false;
    }

    private void RecoveryKeyTimer_Tick(object? sender, EventArgs e)
    {
        recoveryKeySeconds--;
        if (recoveryKeySeconds > 0)
        {
            RecoveryKeyTimerText.Text = $"Подтверждение станет доступно через {recoveryKeySeconds} сек.";
            return;
        }

        recoveryKeyTimer?.Stop();
        RecoveryKeyTimerText.Text = "Теперь подтверди, что сохранил ключ.";
        RecoveryKeyContinueButton.IsEnabled = true;
    }

    private void RecoveryKeyCopy_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(RecoveryKeyTextBox.Text))
        {
            SetStatus("Ключ не получен от сервера. Не закрывай окно — сначала проверь ответ API.", false);
            return;
        }

        Clipboard.SetText(RecoveryKeyTextBox.Text);
        SetStatus("Recovery Key скопирован. Сохрани его в надёжном месте.", true);
    }

    private async void RecoveryKeyContinue_Click(object sender, RoutedEventArgs e)
    {
        if (!mustAcknowledgeRecoveryKey || recoveryKeySeconds > 0 || pendingAuthTokens is null)
            return;

        SetBusy(true, "Подтверждаем сохранение Recovery Key…");
        try
        {
            var acknowledged = await api.AcknowledgeRecoveryKeyAsync(pendingAuthTokens.AccessToken);
            if (!acknowledged)
            {
                SetStatus("Сервер не подтвердил сохранение ключа. Нажми кнопку ещё раз после проверки соединения.", false);
                return;
            }

            var tokens = pendingAuthTokens;
            pendingAuthTokens = null;
            mustAcknowledgeRecoveryKey = false;
            recoveryKeyTimer?.Stop();
            CompleteAuthentication(tokens, "Готово. Аккаунт защищён новым Recovery Key.");
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось подтвердить сохранение ключа: " + ex.Message, false);
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
        }
    }

    private void FlashCallBack_Click(object sender, RoutedEventArgs e)
    {
        verificationLifetime?.Cancel();

        switch (activeVerificationFlow)
        {
            case VerificationFlow.Registration:
                ShowRegister();
                break;
            case VerificationFlow.PasswordReset:
                ShowPanel(PasswordResetStartPanel, "Сброс пароля", "Запроси FlashCall повторно на основной номер.",
                    "recovery", "Вернулся к вводу основного номера.", true);
                break;
            case VerificationFlow.TrustedPhone:
                ShowPanel(TrustedRecoveryStartPanel, "Резервный телефон", "Повтори запрос подтверждения доверенного номера.",
                    "recovery", "Вернулся к шагу ввода имени пользователя.", true);
                break;
            case VerificationFlow.RecoveryPrimaryPhone:
                ShowRecoveryPrimaryPhone();
                break;
        }
    }

    private void BackFromPrimaryPhone_Click(object sender, RoutedEventArgs e) => ShowRecoveryHome();

    private void BackFromNewPassword_Click(object sender, RoutedEventArgs e)
    {
        NewPasswordBox.Clear();
        ConfirmNewPasswordBox.Clear();

        if (passwordFlow == PasswordFlow.PasswordReset)
            ShowPanel(PasswordResetStartPanel, "Сброс пароля", "При необходимости можно запросить новый FlashCall.",
                "recovery", "Вернулся к вводу основного номера.", true);
        else
            ShowRecoveryPrimaryPhone();
    }

    private void BackToLogin_Click(object sender, RoutedEventArgs e) => ShowLogin();
    private void BackToRecoveryHome_Click(object sender, RoutedEventArgs e) => ShowRecoveryHome();

    private void CompleteAuthentication(AuthTokens tokens, string message)
    {
        mustAcknowledgeRecoveryKey = false;
        recoveryKeyTimer?.Stop();
        try
        {
            SessionStore.Save(tokens);
        }
        catch (Exception ex)
        {
            SetStatus("Вход выполнен, но безопасно сохранить сессию не удалось: " + ex.Message, false);
        }

        SetStatus(message, true);
        Authenticated?.Invoke(tokens);
        Close();
    }

    private static string NormalizePhone(string value) =>
        new(value.Where(ch => char.IsDigit(ch) || ch == '+').ToArray());

    private static bool ValidPhone(string phone)
    {
        if (phone.Length is < 9 or > 16 || phone[0] != '+')
            return false;
        return phone.Skip(1).All(char.IsDigit) && phone[1] != '0';
    }

    private static string FormatCallNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "Номер не указан";

        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length == 11 && digits[0] == '7')
            return $"+7 {digits.Substring(1, 3)} {digits.Substring(4, 3)}-{digits.Substring(7, 2)}-{digits.Substring(9, 2)}";

        return value.Trim();
    }

    private static string FormatCountdown(int seconds) =>
        $"{Math.Max(0, seconds) / 60:00}:{Math.Max(0, seconds) % 60:00}";

    private void SetStatus(string message, bool good)
    {
        StatusText.Text = message;
        StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(
            good ? "#FF79C99A" : "#FFFF8790"));
    }
}
