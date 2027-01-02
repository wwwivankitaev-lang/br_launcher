using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private readonly BloodrusherApiClient securityApi = new();
    private StackPanel? securityContent;
    private TextBlock? securityStatusText;
    private SecurityProfileData? securityProfile;
    private RecoveryKeyStatusData? securityKeyStatus;
    private DispatcherTimer? securityKeyDisplayTimer;
    private string? pendingSecurityVerificationId;
    private bool securityDataLoaded;
    private bool securityDataLoading;
    private bool securitySubpageActive;
    private bool securityCleanupHooked;
    private const double SecurityCardMinHeight = 300;

    private Border BuildSecurityCenter()
    {
        securityContent = new StackPanel { Orientation = Orientation.Vertical };
        securityStatusText = T("Загружаем настройки защиты…", 9, false, "#FFB8ADB5");
        var header = new StackPanel { Orientation = Orientation.Vertical };
        header.Children.Add(T("Аккаунт и безопасность", 14, true));
        header.Children.Add(T("Управление доступом и защитой учётной записи", 8.5, false, "#FFB8ADB5"));
        header.Children.Add(securityStatusText);

        // A star-sized scroll row lets the security panel grow with the free
        // profile-column height while keeping long forms scrollable inside it.
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            CanContentScroll = true,
            Content = securityContent
        };

        var body = new Grid { ClipToBounds = true };
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        body.Children.Add(header);
        Grid.SetRow(scroll, 2);
        body.Children.Add(scroll);

        var card = C(body, new Thickness(10, 9, 8, 8), hover: false);
        // Height remains Auto so AdaptiveStackPanel can allocate the spare
        // vertical space here instead of stretching the statistics grid.
        card.MinHeight = SecurityCardMinHeight;
        card.VerticalAlignment = VerticalAlignment.Stretch;
        card.ClipToBounds = true;
        card.Margin = new Thickness(0, 0, 10, 10);

        ShowSecurityMenu();
        if (!securityCleanupHooked)
        {
            securityCleanupHooked = true;
            Closed += (_, _) => { StopSecurityKeyDisplayTimer(); securityApi.Dispose(); };
        }
        _ = LoadSecurityDataAsync();
        return card;
    }

    private async Task<string?> GetSecurityAccessTokenAsync()
    {
        var saved = SessionStore.Load();
        if (saved is null)
            return null;

        try
        {
            if (await securityApi.GetMeAsync(saved.Value.Access) is not null)
                return saved.Value.Access;

            var refreshed = await securityApi.RefreshAsync(saved.Value.Refresh);
            if (refreshed.Tokens is null)
                return null;

            SessionStore.Save(refreshed.Tokens);
            return refreshed.Tokens.AccessToken;
        }
        catch
        {
            return null;
        }
    }

    private async Task LoadSecurityDataAsync()
    {
        if (securityDataLoading || isClosing)
            return;

        securityDataLoading = true;
        try
        {
            var access = await GetSecurityAccessTokenAsync();
            if (string.IsNullOrWhiteSpace(access))
            {
                SetSecurityStatus("Не удалось подтвердить сессию. Войди в аккаунт заново.", false);
                return;
            }

            var profile = await securityApi.GetSecurityProfileAsync(access);
            var keyStatus = await securityApi.GetRecoveryKeyStatusAsync(access);
            if (isClosing)
                return;

            securityProfile = profile;
            securityKeyStatus = keyStatus;
            securityDataLoaded = profile is not null;
            if (profile is null)
            {
                SetSecurityStatus("Не удалось получить данные аккаунта.", false);
                return;
            }

            var phoneState = profile.PhoneVerified ? "основной телефон подтверждён" : "телефон не подтверждён";
            var keyState = keyStatus?.Acknowledged == true ? "Recovery Key сохранён" : "Recovery Key требует внимания";
            SetSecurityStatus(phoneState + " • " + keyState, true);
            if (!securitySubpageActive)
                ShowSecurityMenu();
        }
        catch (Exception ex)
        {
            SetSecurityStatus("Ошибка загрузки настроек: " + ex.Message, false);
        }
        finally
        {
            securityDataLoading = false;
        }
    }

    private void SetSecurityStatus(string message, bool good)
    {
        if (securityStatusText is null)
            return;
        securityStatusText.Text = message;
        securityStatusText.Foreground = good ? Brush("#FF69D889") : Brush("#FFFF8B96");
    }

    private void ShowSecurityMenu()
    {
        if (securityContent is null)
            return;

        StopSecurityKeyDisplayTimer();
        securitySubpageActive = false;
        securityContent.Children.Clear();

        if (!securityDataLoaded || securityProfile is null)
        {
            securityContent.Children.Add(T("Настройки безопасности загружаются с Bridge.", 10, false, "#FFB8ADB5"));
            securityContent.Children.Add(SecurityButton("Обновить данные", async (_, _) =>
            {
                securityDataLoaded = false;
                await LoadSecurityDataAsync();
                ShowSecurityMenu();
            }));
            return;
        }

        AddSecurityMenuItem("Пароль", "Изменение и сброс",
            () => ShowPasswordSection());
        AddSecurityMenuItem("Основной телефон", MaskSecurityPhone(securityProfile.Phone),
            () => ShowPrimaryPhoneSection());
        AddSecurityMenuItem("Резервный телефон",
            securityProfile.RecoveryPhoneVerified ? securityProfile.RecoveryPhone ?? "Привязан" : "Не настроен",
            () => ShowRecoveryPhoneSection());
        AddSecurityMenuItem("Recovery Key",
            securityKeyStatus?.Acknowledged == true ? "Сохранён" : "Не подтверждён",
            () => ShowRecoveryKeySection());
        AddSecurityMenuItem("Активные сеансы", "Устройства и подключения",
            () => _ = ShowSessionsSectionAsync());
        AddSecurityMenuItem("Состояние защиты", "Проверка настроек аккаунта",
            () => ShowSecuritySummary());
    }

    private void AddSecurityMenuItem(string title, string detail, Action open)
    {
        if (securityContent is null)
            return;

        var labels = new StackPanel
        {
            Orientation = Orientation.Vertical,
            VerticalAlignment = VerticalAlignment.Center
        };
        labels.Children.Add(T(title, 11, true));
        labels.Children.Add(T(detail, 8.5, false, "#FFB8ADB5"));

        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(1, GridUnitType.Star)
        });
        content.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = GridLength.Auto
        });
        Grid.SetColumn(labels, 0);
        content.Children.Add(labels);

        // A subtle chevron indicates navigation, while the entire card is clickable.
        var chevron = T("›", 20, true, "#FFD29AA5");
        chevron.VerticalAlignment = VerticalAlignment.Center;
        chevron.Margin = new Thickness(12, 0, 2, 0);
        Grid.SetColumn(chevron, 1);
        content.Children.Add(chevron);

        var button = new Button
        {
            Style = (Style)FindResource("SecondaryButtonStyle"),
            Content = content,
            MinHeight = 60,
            MinWidth = 0,
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 4, 2, 4),
            FontSize = 10,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = card,
            BorderBrush = line,
            BorderThickness = new Thickness(1)
        };
        button.Click += (_, _) => open();
        securityContent.Children.Add(button);
    }

    private void ShowSecuritySubpage(string title, string description)
    {
        if (securityContent is null)
            return;

        StopSecurityKeyDisplayTimer();
        securitySubpageActive = true;
        securityContent.Children.Clear();
        var nav = B("‹ Назад к безопасности", (_, _) => ShowSecurityMenu(), compact: true);
        nav.HorizontalAlignment = HorizontalAlignment.Left;
        nav.Margin = new Thickness(0, 0, 0, 4);
        securityContent.Children.Add(nav);
        securityContent.Children.Add(T(title, 12, true));
        if (!string.IsNullOrWhiteSpace(description))
            securityContent.Children.Add(T(description, 8.5, false, "#FFB8ADB5"));
    }

    private Button SecurityButton(string text, RoutedEventHandler action)
    {
        var button = B(text, action, compact: true);
        button.MinHeight = 29;
        button.FontSize = 9.5;
        button.Margin = new Thickness(0, 5, 6, 0);
        button.Padding = new Thickness(9, 4, 9, 4);
        return button;
    }

    private TextBox NewSecurityTextBox(string initial = "")
        => new()
        {
            Text = initial,
            Height = 29,
            MinHeight = 29,
            FontSize = 10,
            Padding = new Thickness(7, 4, 7, 4),
            Foreground = Brush("#FFF5EFF1"),
            Background = Brush("#FF160D13"),
            BorderBrush = line,
            BorderThickness = new Thickness(1),
            CaretBrush = accent,
            VerticalContentAlignment = VerticalAlignment.Center
        };

    private PasswordBox NewSecurityPasswordBox()
        => new()
        {
            Height = 29,
            MinHeight = 29,
            FontSize = 10,
            Padding = new Thickness(7, 4, 7, 4),
            Foreground = Brush("#FFF5EFF1"),
            Background = Brush("#FF160D13"),
            BorderBrush = line,
            BorderThickness = new Thickness(1),
            CaretBrush = accent,
            VerticalContentAlignment = VerticalAlignment.Center
        };

    private void AddSecurityField(string label, Control control)
    {
        if (securityContent is null)
            return;
        securityContent.Children.Add(T(label, 8.5, true, "#FFD8C9CF"));
        control.Margin = new Thickness(0, 2, 6, 4);
        securityContent.Children.Add(control);
    }

    private void AddSecurityText(string value, bool good = true)
    {
        securityContent?.Children.Add(T(value, 8.5, false, good ? "#FF69D889" : "#FFFF8B96"));
    }

    private static string MaskSecurityPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return "Не привязан";
        if (phone.Length < 7)
            return "••••";
        return phone[..3] + "•••••" + phone[^4..];
    }

    private bool ValidSecurityPhone(string value)
        => value.Length == 12 && value.StartsWith("+7", StringComparison.Ordinal) &&
           value[1..].All(char.IsDigit);

    private async Task<string?> RequireSecurityAccessAsync()
    {
        var access = await GetSecurityAccessTokenAsync();
        if (access is null)
            SetSecurityStatus("Сессия истекла. Войди в аккаунт заново.", false);
        return access;
    }

    private void ShowPasswordSection()
    {
        ShowSecuritySubpage("Пароль", "Для смены укажи действующий пароль.");
        var current = NewSecurityPasswordBox();
        var next = NewSecurityPasswordBox();
        var confirm = NewSecurityPasswordBox();
        AddSecurityField("ТЕКУЩИЙ ПАРОЛЬ", current);
        AddSecurityField("НОВЫЙ ПАРОЛЬ", next);
        AddSecurityField("ПОВТОРИ НОВЫЙ ПАРОЛЬ", confirm);

        securityContent?.Children.Add(SecurityButton("Изменить пароль", async (_, _) =>
        {
            if (next.Password.Length is < 10 or > 128 || next.Password != confirm.Password)
            {
                AddSecurityText("Пароли должны совпадать и содержать не менее 10 символов.", false);
                return;
            }
            var access = await RequireSecurityAccessAsync();
            if (access is null) return;
            var result = await securityApi.ChangePasswordAsync(access, current.Password, next.Password);
            if (result.Tokens is null)
            {
                AddSecurityText(result.Message, false);
                return;
            }
            SessionStore.Save(result.Tokens);
            current.Clear(); next.Clear(); confirm.Clear();
            SetSecurityStatus("Пароль обновлён. Текущая сессия сохранена.", true);
            ToastMsg(result.Message);
            await LoadSecurityDataAsync();
            ShowSecurityMenu();
        }));
        securityContent?.Children.Add(SecurityButton("Забыл пароль", (_, _) => ShowForgotPasswordSection()));
    }

    private void ShowForgotPasswordSection()
    {
        if (securityProfile?.Phone is not { Length: > 0 } phone)
        {
            ShowSecuritySubpage("Сброс пароля", "У аккаунта не найден основной телефон.");
            AddSecurityText("Обратись в поддержку для восстановления доступа.", false);
            return;
        }

        ShowSecuritySubpage("Сброс забытого пароля", "Подтверждение выполняется звонком на основной телефон.");
        securityContent?.Children.Add(T("Основной номер: " + MaskSecurityPhone(phone), 9, true));
        securityContent?.Children.Add(SecurityButton("Запросить FlashCall", async (_, _) =>
        {
            var result = await securityApi.RequestPasswordResetAsync(phone);
            if (result.Request is null)
            {
                AddSecurityText(result.Message, false);
                return;
            }
            RenderSecurityFlashCall(result.Request, async () =>
                ShowForgotPasswordCompletion(result.Request.VerificationId));
        }));
    }

    private void ShowForgotPasswordCompletion(string verificationId)
    {
        ShowSecuritySubpage("Новый пароль", "Телефон подтверждён. Задай новый пароль.");
        var next = NewSecurityPasswordBox();
        var confirm = NewSecurityPasswordBox();
        AddSecurityField("НОВЫЙ ПАРОЛЬ", next);
        AddSecurityField("ПОВТОРИ НОВЫЙ ПАРОЛЬ", confirm);
        securityContent?.Children.Add(SecurityButton("Сохранить новый пароль", async (_, _) =>
        {
            if (next.Password.Length is < 10 or > 128 || next.Password != confirm.Password)
            {
                AddSecurityText("Пароли должны совпадать и содержать не менее 10 символов.", false);
                return;
            }
            var result = await securityApi.ConfirmPasswordResetAsync(verificationId, next.Password);
            if (result.Tokens is null)
            {
                AddSecurityText(result.Message, false);
                return;
            }
            SessionStore.Save(result.Tokens);
            next.Clear(); confirm.Clear();
            ToastMsg("Пароль сброшен. Новая сессия сохранена.");
            await LoadSecurityDataAsync();
            ShowSecurityMenu();
        }));
    }

    private void ShowPrimaryPhoneSection()
    {
        ShowSecuritySubpage("Основной телефон", "Для смены нужны текущий пароль и FlashCall на новый номер.");
        securityContent?.Children.Add(T("Сейчас: " + MaskSecurityPhone(securityProfile?.Phone), 9, true));
        var phone = NewSecurityTextBox();
        var password = NewSecurityPasswordBox();
        AddSecurityField("НОВЫЙ ОСНОВНОЙ НОМЕР (+7XXXXXXXXXX)", phone);
        AddSecurityField("ТЕКУЩИЙ ПАРОЛЬ", password);
        securityContent?.Children.Add(SecurityButton("Запросить FlashCall", async (_, _) =>
        {
            var normalized = phone.Text.Trim();
            if (!ValidSecurityPhone(normalized))
            {
                AddSecurityText("Введи номер в формате +7XXXXXXXXXX.", false);
                return;
            }
            var access = await RequireSecurityAccessAsync();
            if (access is null) return;
            var result = await securityApi.RequestPrimaryPhoneChangeAsync(access, normalized, password.Password);
            if (result.Request is null)
            {
                AddSecurityText(result.Message, false);
                return;
            }
            var challengeId = result.Request.VerificationId;
            RenderSecurityFlashCall(result.Request, async () =>
            {
                var confirm = await securityApi.ConfirmPrimaryPhoneChangeAsync(access, challengeId);
                if (!confirm.Success)
                {
                    AddSecurityText(confirm.Message, false);
                    return;
                }
                SessionStore.Clear();
                ToastMsg("Основной телефон изменён. Выполни вход с новым номером.");
                (Application.Current as App)?.LogoutToAuthentication();
            });
        }));
    }

    private void ShowRecoveryPhoneSection()
    {
        var existing = securityProfile?.RecoveryPhoneVerified == true;
        ShowSecuritySubpage(existing ? "Резервный телефон" : "Добавить резервный телефон",
            existing ? "Номер используется только для полного восстановления аккаунта." :
                "Резервный номер используется только для полного восстановления аккаунта.");
        securityContent?.Children.Add(T("Сейчас: " + (existing ? securityProfile?.RecoveryPhone : "Не настроен"),
            9, true));
        var phone = NewSecurityTextBox();
        var password = NewSecurityPasswordBox();
        AddSecurityField(existing ? "НОВЫЙ РЕЗЕРВНЫЙ НОМЕР" : "РЕЗЕРВНЫЙ НОМЕР", phone);
        AddSecurityField("ТЕКУЩИЙ ПАРОЛЬ", password);

        securityContent?.Children.Add(SecurityButton(existing ? "Заменить номер • FlashCall" : "Добавить номер • FlashCall",
            async (_, _) =>
            {
                var normalized = phone.Text.Trim();
                if (!ValidSecurityPhone(normalized))
                {
                    AddSecurityText("Введи номер в формате +7XXXXXXXXXX.", false);
                    return;
                }
                var access = await RequireSecurityAccessAsync();
                if (access is null) return;
                var result = await securityApi.RequestRecoveryPhoneChangeAsync(access, normalized, password.Password);
                if (result.Request is null)
                {
                    AddSecurityText(result.Message, false);
                    return;
                }
                var challengeId = result.Request.VerificationId;
                RenderSecurityFlashCall(result.Request, async () =>
                {
                    var confirm = await securityApi.ConfirmRecoveryPhoneChangeAsync(access, challengeId);
                    if (!confirm.Success)
                    {
                        AddSecurityText(confirm.Message, false);
                        return;
                    }
                    ToastMsg(confirm.Message);
                    await LoadSecurityDataAsync();
                    ShowRecoveryPhoneSection();
                });
            }));

        if (existing)
        {
            securityContent?.Children.Add(T("Удаление резервного номера не требует FlashCall.", 8, false, "#FFB8ADB5"));
            securityContent?.Children.Add(SecurityButton("Удалить резервный номер", async (_, _) =>
            {
                if (string.IsNullOrEmpty(password.Password))
                {
                    AddSecurityText("Введи текущий пароль.", false);
                    return;
                }
                var access = await RequireSecurityAccessAsync();
                if (access is null) return;
                var result = await securityApi.RemoveRecoveryPhoneAsync(access, password.Password);
                if (!result.Success)
                {
                    AddSecurityText(result.Message, false);
                    return;
                }
                password.Clear();
                ToastMsg(result.Message);
                await LoadSecurityDataAsync();
                ShowSecurityMenu();
            }));
        }
    }

    private void ShowRecoveryKeySection()
    {
        ShowSecuritySubpage("Recovery Key", "Новый ключ можно выпустить после FlashCall на основной телефон.");
        var status = securityKeyStatus;
        securityContent?.Children.Add(T(status?.Configured == true
            ? (status.Acknowledged ? "Текущий ключ сохранён и подтверждён." : "Ключ выпущен, но сохранение не подтверждено.")
            : "Recovery Key не настроен.", 9, true,
            status?.Acknowledged == true ? "#FF69D889" : "#FFFFC16B"));
        securityContent?.Children.Add(SecurityButton("Получить новый Recovery Key", async (_, _) =>
        {
            var access = await RequireSecurityAccessAsync();
            if (access is null) return;
            var result = await securityApi.RequestRecoveryKeyRotationAsync(access);
            if (result.Request is null)
            {
                AddSecurityText(result.Message, false);
                return;
            }
            var challengeId = result.Request.VerificationId;
            RenderSecurityFlashCall(result.Request, async () =>
            {
                var rotated = await securityApi.RotateRecoveryKeyAsync(access, challengeId);
                if (rotated.Key is null)
                {
                    AddSecurityText(rotated.Message, false);
                    return;
                }
                ShowNewRecoveryKey(rotated.Key);
            });
        }));
    }

    private void ShowNewRecoveryKey(RecoveryKeyIssueData key)
    {
        ShowSecuritySubpage("Новый Recovery Key", "Скопируй ключ и сохрани его вне компьютера. Старый ключ уже недействителен.");
        var keyText = T(key.RecoveryKey, 10, true, "#FFFFD8A8");
        keyText.TextWrapping = TextWrapping.Wrap;
        keyText.Margin = new Thickness(0, 5, 6, 5);
        var keyFrame = new Border
        {
            Background = Brush("#FF160D13"),
            BorderBrush = line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(7),
            Child = keyText
        };
        securityContent?.Children.Add(keyFrame);
        securityContent?.Children.Add(SecurityButton("Скопировать Recovery Key", (_, _) =>
        {
            try
            {
                Clipboard.SetText(key.RecoveryKey);
                AddSecurityText("Ключ скопирован. Сохрани его в надёжном месте.", true);
            }
            catch
            {
                AddSecurityText("Не удалось скопировать ключ. Выдели его и скопируй вручную.", false);
            }
        }));

        var remaining = Math.Max(15, key.MinimumDisplaySeconds);
        var countdown = T($"Подтверждение сохранения станет доступно через {remaining} сек.", 8.5, false, "#FFB8ADB5");
        securityContent?.Children.Add(countdown);
        var acknowledge = SecurityButton("Я сохранил Recovery Key", async (_, _) =>
        {
            var access = await RequireSecurityAccessAsync();
            if (access is null) return;
            var saved = await securityApi.AcknowledgeRecoveryKeyAsync(access);
            if (!saved)
            {
                AddSecurityText("Bridge не подтвердил сохранение. Попробуй ещё раз.", false);
                return;
            }
            StopSecurityKeyDisplayTimer();
            await LoadSecurityDataAsync();
            ToastMsg("Сохранение нового Recovery Key подтверждено.");
            ShowSecurityMenu();
        });
        acknowledge.IsEnabled = false;
        securityContent?.Children.Add(acknowledge);

        securityKeyDisplayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        securityKeyDisplayTimer.Tick += (_, _) =>
        {
            if (activePage != "Профиль")
            {
                StopSecurityKeyDisplayTimer();
                return;
            }
            remaining--;
            countdown.Text = remaining > 0
                ? $"Подтверждение сохранения станет доступно через {remaining} сек."
                : "Теперь подтверди, что сохранил ключ.";
            if (remaining <= 0)
            {
                acknowledge.IsEnabled = true;
                StopSecurityKeyDisplayTimer();
            }
        };
        securityKeyDisplayTimer.Start();
    }

    private void StopSecurityKeyDisplayTimer()
    {
        securityKeyDisplayTimer?.Stop();
        securityKeyDisplayTimer = null;
    }

    private void RenderSecurityFlashCall(FlashCallRequest call, Func<Task> onVerified)
    {
        if (securityContent is null)
            return;

        ShowSecuritySubpage("Подтверждение FlashCall", "Позвони с подтверждаемого телефона на номер ниже.");
        securityContent.Children.Add(T("Номер для звонка", 8.5, false, "#FFB8ADB5"));
        securityContent.Children.Add(T(call.CallNumber, 16, true, "#FFFFD8A8"));
        securityContent.Children.Add(T($"Запрос активен примерно {call.ExpiresIn} сек.", 8, false, "#FFB8ADB5"));
        var state = T("После звонка нажми кнопку проверки.", 8.5, false, "#FFB8ADB5");
        securityContent.Children.Add(state);
        Button? check = null;
        check = SecurityButton("Проверить подтверждение", async (_, _) =>
        {
            if (check is not null) check.IsEnabled = false;
            try
            {
                var result = await securityApi.CheckPhoneVerificationAsync(call.VerificationId);
                if (!result.Verified)
                {
                    state.Text = result.Message;
                    state.Foreground = Brush(result.Expired ? "#FFFF8B96" : "#FFFFC16B");
                    return;
                }
                state.Text = "Звонок подтверждён. Завершаем операцию…";
                state.Foreground = Brush("#FF69D889");
                await onVerified();
            }
            catch (Exception ex)
            {
                state.Text = "Ошибка проверки: " + ex.Message;
                state.Foreground = Brush("#FFFF8B96");
            }
            finally
            {
                if (check is { IsLoaded: true })
                    check.IsEnabled = true;
            }
        });
        securityContent.Children.Add(check);
    }

    private async Task ShowSessionsSectionAsync()
    {
        ShowSecuritySubpage("Активные сеансы", "Список устройств с действующим доступом к аккаунту.");
        var access = await RequireSecurityAccessAsync();
        if (access is null) return;
        var sessions = await securityApi.GetSecuritySessionsAsync(access);
        if (sessions is null)
        {
            AddSecurityText("Не удалось загрузить список сеансов.", false);
            return;
        }

        securityContent?.Children.Add(T($"Активных сеансов: {sessions.Count}", 9, true));
        foreach (var session in sessions)
        {
            var item = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 4, 4, 4) };
            item.Children.Add(T(session.UserAgent ?? "Неизвестное устройство", 8.5, true));
            item.Children.Add(T($"IP: {session.IpAddress ?? "не определён"}", 8, false, "#FFB8ADB5"));
            item.Children.Add(T($"Создан: {session.CreatedAt}", 7.5, false, "#FFB8ADB5"));
            securityContent?.Children.Add(new Border
            {
                BorderBrush = line,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(2, 2, 2, 4),
                Child = item
            });
        }
        securityContent?.Children.Add(SecurityButton("Завершить все сеансы", (_, _) =>
            ShowRevokeSessionsConfirmation()));
    }

    private void ShowRevokeSessionsConfirmation()
    {
        ShowSecuritySubpage("Завершение сеансов", "Действие завершит все активные входы, включая этот лаунчер.");
        securityContent?.Children.Add(T("После операции потребуется войти в аккаунт заново.", 9, false, "#FFFFC16B"));
        securityContent?.Children.Add(SecurityButton("Да, завершить все сеансы", async (_, _) =>
        {
            var access = await RequireSecurityAccessAsync();
            if (access is null) return;
            var result = await securityApi.RevokeAllSecuritySessionsAsync(access);
            if (!result.Success)
            {
                AddSecurityText(result.Message, false);
                return;
            }
            SessionStore.Clear();
            ToastMsg($"Завершено сеансов: {result.Revoked}. Выполни вход заново.");
            (Application.Current as App)?.LogoutToAuthentication();
        }));
        securityContent?.Children.Add(SecurityButton("Отмена", (_, _) => _ = ShowSessionsSectionAsync()));
    }

    private void ShowSecuritySummary()
    {
        ShowSecuritySubpage("Состояние защиты", "Сводка получена с сервера Bloodrusher Bridge.");
        if (securityProfile is null)
        {
            AddSecurityText("Нет данных аккаунта.", false);
            return;
        }

        AddSummaryRow("Основной телефон", securityProfile.PhoneVerified ? MaskSecurityPhone(securityProfile.Phone) + " • подтверждён" : "Не подтверждён",
            securityProfile.PhoneVerified);
        AddSummaryRow("Резервный телефон", securityProfile.RecoveryPhoneVerified
            ? (securityProfile.RecoveryPhone ?? "Привязан") + " • подтверждён" : "Не настроен",
            securityProfile.RecoveryPhoneVerified);
        AddSummaryRow("Recovery Key", securityKeyStatus?.Acknowledged == true ? "Сохранён" : "Не подтверждён",
            securityKeyStatus?.Acknowledged == true);
        AddSummaryRow("Обычный вход", "Основной телефон / имя пользователя + пароль", true);
        AddSummaryRow("Резервный номер", "Используется только для полного восстановления", true);
        AddSummaryRow("Email и 2FA", "Не подключены в Bridge", false);
    }

    private void AddSummaryRow(string title, string detail, bool good)
    {
        var row = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 3, 4, 3) };
        row.Children.Add(T(title, 8.5, true));
        row.Children.Add(T(detail, 8, false, good ? "#FF69D889" : "#FFFFC16B"));
        securityContent?.Children.Add(row);
    }
}
