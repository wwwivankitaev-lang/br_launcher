namespace Bloodrusher.Application.Abstractions;

/// <summary>
/// Centralized locations for user-owned application data.
/// Consumers depend on these paths rather than assembling paths themselves.
/// </summary>
public interface IAppPaths
{
    string RootDirectory { get; }

    string CharactersDirectory { get; }

    string SettingsDirectory { get; }

    string LogsDirectory { get; }
}
