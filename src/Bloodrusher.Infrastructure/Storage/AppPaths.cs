using Bloodrusher.Application.Abstractions;

namespace Bloodrusher.Infrastructure.Storage;

/// <summary>
/// Resolves writable per-user folders. Existing character data stays at the
/// same LocalApplicationData location used by the legacy profile implementation.
/// </summary>
public sealed class AppPaths : IAppPaths
{
    public AppPaths()
    {
        var localApplicationData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);

        if (string.IsNullOrWhiteSpace(localApplicationData))
            throw new InvalidOperationException(
                "Windows did not provide a LocalApplicationData directory.");

        RootDirectory = Path.Combine(localApplicationData, "Bloodrusher", "Launcher");
        CharactersDirectory = Path.Combine(RootDirectory, "Characters");
        SettingsDirectory = Path.Combine(RootDirectory, "Settings");
        LogsDirectory = Path.Combine(RootDirectory, "Logs");
    }

    public string RootDirectory { get; }

    public string CharactersDirectory { get; }

    public string SettingsDirectory { get; }

    public string LogsDirectory { get; }
}
