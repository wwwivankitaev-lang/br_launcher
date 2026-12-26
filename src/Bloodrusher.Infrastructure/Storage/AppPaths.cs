using Bloodrusher.Application.Abstractions;

namespace Bloodrusher.Infrastructure.Storage;

/// <summary>
/// Resolves writable application data. Character and settings data remain in
/// LocalApplicationData for compatibility; diagnostic logs live beside the
/// launcher executable so they are easy to find and attach to a bug report.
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
        LogsDirectory = Path.Combine(AppContext.BaseDirectory, "Logs");
    }

    public string RootDirectory { get; }

    public string CharactersDirectory { get; }

    public string SettingsDirectory { get; }

    public string LogsDirectory { get; }
}
