namespace Bloodrusher.Application.Settings;

public sealed class LauncherSettingsService : ILauncherSettingsService
{
    private readonly ILauncherSettingsRepository repository;
    private LauncherSettings current = LauncherSettings.Default;

    public LauncherSettingsService(ILauncherSettingsRepository repository)
    {
        this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public LauncherSettings Current => current;

    public event EventHandler? Changed;

    public LauncherSettingsOperationResult Load()
    {
        try
        {
            current = repository.Load().Normalize();
            Changed?.Invoke(this, EventArgs.Empty);
            return LauncherSettingsOperationResult.Success();
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or
            System.Text.Json.JsonException or InvalidDataException)
        {
            return LauncherSettingsOperationResult.Failure(
                "Не удалось загрузить настройки. Используются значения по умолчанию. " + exception.Message);
        }
    }

    public LauncherSettingsOperationResult Save(LauncherSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var normalized = settings.Normalize();

        try
        {
            repository.Save(normalized);
            current = normalized;
            Changed?.Invoke(this, EventArgs.Empty);
            return LauncherSettingsOperationResult.Success();
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or
            System.Text.Json.JsonException or InvalidDataException)
        {
            return LauncherSettingsOperationResult.Failure(
                "Не удалось сохранить настройки. " + exception.Message);
        }
    }
}
