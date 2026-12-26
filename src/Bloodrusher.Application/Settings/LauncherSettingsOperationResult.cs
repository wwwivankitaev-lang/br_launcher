namespace Bloodrusher.Application.Settings;

public sealed record LauncherSettingsOperationResult(bool Succeeded, string? Message = null)
{
    public static LauncherSettingsOperationResult Success() => new(true);
    public static LauncherSettingsOperationResult Failure(string message) => new(false, message);
}
