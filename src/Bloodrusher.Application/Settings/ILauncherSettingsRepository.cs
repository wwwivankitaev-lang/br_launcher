namespace Bloodrusher.Application.Settings;

/// <summary>Persistence boundary for per-user launcher preferences.</summary>
public interface ILauncherSettingsRepository
{
    LauncherSettings Load();
    void Save(LauncherSettings settings);
}
