namespace Bloodrusher.Application.Settings;

/// <summary>
/// Persisted, user-owned launcher preferences. Values are normalized at the
/// application boundary before they reach presentation or game launch code.
/// </summary>
public sealed record LauncherSettings
{
    public const string DefaultTheme = "Кровавая";
    public const string DefaultLanguage = "Русский";
    public const int DefaultRamGigabytes = 6;

    public string Theme { get; init; } = DefaultTheme;
    public string Language { get; init; } = DefaultLanguage;
    public int RamGigabytes { get; init; } = DefaultRamGigabytes;
    public bool NotificationsEnabled { get; init; } = true;
    public bool NewsNotificationsEnabled { get; init; } = true;
    public bool UpdateNotificationsEnabled { get; init; } = true;
    public bool EventNotificationsEnabled { get; init; } = true;
    public bool RunAtWindowsStartup { get; init; }
    public string MinecraftLaunchBehavior { get; init; } = "Свернуть в трей";
    public string CloseBehavior { get; init; } = "Свернуть в трей";

    public static LauncherSettings Default => new();

    public LauncherSettings Normalize()
    {
        var theme = Theme is "Тёмная" or "Кровавая" or "Мифическая"
            ? Theme
            : DefaultTheme;
        var language = Language is "Русский" or "English"
            ? Language
            : DefaultLanguage;
        var launchBehavior = MinecraftLaunchBehavior is "Оставить открытым" or "Свернуть в трей" or "Закрыть лаунчер"
            ? MinecraftLaunchBehavior
            : "Свернуть в трей";
        var closeBehavior = CloseBehavior is "Свернуть в трей" or "Полностью закрыть"
            ? CloseBehavior
            : "Свернуть в трей";

        return this with
        {
            Theme = theme,
            Language = language,
            RamGigabytes = Math.Clamp(RamGigabytes, 2, 16),
            MinecraftLaunchBehavior = launchBehavior,
            CloseBehavior = closeBehavior
        };
    }
}
