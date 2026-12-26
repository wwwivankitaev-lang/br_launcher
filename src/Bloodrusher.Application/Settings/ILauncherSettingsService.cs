namespace Bloodrusher.Application.Settings;

/// <summary>
/// Application-wide settings state. Views never access the JSON repository.
/// </summary>
public interface ILauncherSettingsService
{
    LauncherSettings Current { get; }
    event EventHandler? Changed;
    LauncherSettingsOperationResult Load();
    LauncherSettingsOperationResult Save(LauncherSettings settings);
}
