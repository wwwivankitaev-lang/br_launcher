using Bloodrusher.Application.Abstractions;
using Bloodrusher.Application.Characters;
using Bloodrusher.Application.Settings;
using Bloodrusher.Infrastructure.Logging;
using Bloodrusher.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Bloodrusher.Infrastructure;

/// <summary>
/// Composition root for infrastructure implementations.
/// Register services here instead of constructing storage/logging dependencies
/// inside UI code or feature view models.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IAppPaths, AppPaths>();
        services.TryAddSingleton<ICharacterRepository, JsonCharacterRepository>();
        services.TryAddSingleton<ILauncherSettingsRepository, JsonLauncherSettingsRepository>();
        services.TryAddSingleton<ILoggerProvider, FileLoggerProvider>();

        return services;
    }
}
