using Bloodrusher.Application.Common;
using Bloodrusher.Application.Navigation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bloodrusher.Application.Settings;

/// <summary>
/// Editable settings-page state. Preview changes are reported to the shell;
/// persistence occurs only after an explicit Save command.
/// </summary>
public sealed partial class LauncherSettingsViewModel : ViewModelBase, IPageLifecycle
{
    private readonly ILauncherSettingsService settingsService;

    [ObservableProperty] private string theme = LauncherSettings.DefaultTheme;
    [ObservableProperty] private string language = LauncherSettings.DefaultLanguage;
    [ObservableProperty] private int ramGigabytes;
    [ObservableProperty] private bool notificationsEnabled;
    [ObservableProperty] private bool newsNotificationsEnabled;
    [ObservableProperty] private bool updateNotificationsEnabled;
    [ObservableProperty] private bool eventNotificationsEnabled;
    [ObservableProperty] private bool runAtWindowsStartup;
    [ObservableProperty] private string minecraftLaunchBehavior = "Свернуть в трей";
    [ObservableProperty] private string closeBehavior = "Свернуть в трей";

    public LauncherSettingsViewModel(ILauncherSettingsService settingsService)
    {
        this.settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        Apply(settingsService.Current);
    }

    public bool IsPageActive { get; private set; }

    public Task OnNavigatedToAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IsPageActive = true;
        return Task.CompletedTask;
    }

    public Task OnNavigatedFromAsync(CancellationToken cancellationToken)
    {
        IsPageActive = false;
        return Task.CompletedTask;
    }

    public IReadOnlyList<string> Themes { get; } = ["Тёмная", "Кровавая", "Мифическая"];
    public IReadOnlyList<string> Languages { get; } = ["Русский", "English"];
    public IReadOnlyList<string> LaunchBehaviors { get; } =
        ["Оставить открытым", "Свернуть в трей", "Закрыть лаунчер"];
    public IReadOnlyList<string> CloseBehaviors { get; } =
        ["Свернуть в трей", "Полностью закрыть"];

    public event Action<string>? ThemePreviewRequested;
    public event Action<string>? NotificationRequested;

    partial void OnThemeChanged(string value)
    {
        ThemePreviewRequested?.Invoke(value);
    }

    partial void OnNotificationsEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(NotificationCategoriesEnabled));
    }

    public bool NotificationCategoriesEnabled => NotificationsEnabled;

    [RelayCommand]
    private void SelectTheme(string? selectedTheme)
    {
        if (selectedTheme is "Тёмная" or "Кровавая" or "Мифическая")
            Theme = selectedTheme;
    }

    [RelayCommand]
    private void Save()
    {
        var result = settingsService.Save(CreateSettings());
        if (!result.Succeeded)
        {
            ErrorMessage = result.Message;
            NotificationRequested?.Invoke(result.Message ?? "Не удалось сохранить настройки.");
            return;
        }

        ClearError();
        NotificationRequested?.Invoke(Language == "English"
            ? "Настройки сохранены. Английский перевод будет добавлен позже."
            : "Настройки сохранены.");
    }

    [RelayCommand]
    private void Reset()
    {
        Apply(LauncherSettings.Default);
        ClearError();
        NotificationRequested?.Invoke("Настройки сброшены. Нажмите «Сохранить», чтобы применить изменения.");
    }

    private LauncherSettings CreateSettings() => new LauncherSettings
    {
        Theme = Theme,
        Language = Language,
        RamGigabytes = RamGigabytes,
        NotificationsEnabled = NotificationsEnabled,
        NewsNotificationsEnabled = NewsNotificationsEnabled,
        UpdateNotificationsEnabled = UpdateNotificationsEnabled,
        EventNotificationsEnabled = EventNotificationsEnabled,
        RunAtWindowsStartup = RunAtWindowsStartup,
        MinecraftLaunchBehavior = MinecraftLaunchBehavior,
        CloseBehavior = CloseBehavior
    }.Normalize();

    private void Apply(LauncherSettings settings)
    {
        Theme = settings.Theme;
        Language = settings.Language;
        RamGigabytes = settings.RamGigabytes;
        NotificationsEnabled = settings.NotificationsEnabled;
        NewsNotificationsEnabled = settings.NewsNotificationsEnabled;
        UpdateNotificationsEnabled = settings.UpdateNotificationsEnabled;
        EventNotificationsEnabled = settings.EventNotificationsEnabled;
        RunAtWindowsStartup = settings.RunAtWindowsStartup;
        MinecraftLaunchBehavior = settings.MinecraftLaunchBehavior;
        CloseBehavior = settings.CloseBehavior;
    }
}
