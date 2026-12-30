using System.IO;
using System.Windows;
using System.Windows.Threading;
using Bloodrusher.Application.Characters;
using Bloodrusher.Application.Settings;
using Bloodrusher.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BloodrusherLauncher;

/// <summary>
/// WPF application entry point and composition root.
/// The host owns dependency lifetimes; views are resolved from DI.
/// </summary>
public partial class App : Application
{
    private IHost? host;
    private ILogger<App>? logger;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            host = Host.CreateDefaultBuilder()
                .UseContentRoot(AppContext.BaseDirectory)
                .ConfigureLogging(logging =>
                {
                    logging.ClearProviders();
                    logging.SetMinimumLevel(LogLevel.Information);
                })
                .ConfigureServices((_, services) =>
                {
                    services.AddInfrastructure();
                    services.AddSingleton<ICharacterService, CharacterService>();
                    services.AddSingleton<ILauncherSettingsService, LauncherSettingsService>();
                    services.AddTransient<LauncherSettingsViewModel>();
                    services.AddSingleton<TimeProvider>(TimeProvider.System);
                    services.AddSingleton<MainWindow>();
                })
                .Build();

            await host.StartAsync();

            logger = host.Services.GetRequiredService<ILogger<App>>();
            AttachGlobalExceptionHandlers();

            var settingsService = host.Services.GetRequiredService<ILauncherSettingsService>();
            var settingsLoad = settingsService.Load();
            if (!settingsLoad.Succeeded)
                logger.LogWarning("Launcher settings load failed: {Message}", settingsLoad.Message);

            var mainWindow = host.Services.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;

#if DEVELOPER_BUILD
            const string edition = "Developer";
#else
            const string edition = "Player";
#endif
            logger.LogInformation(
                "Bloodrusher Launcher started. Edition={Edition}, Framework={Framework}",
                edition,
                Environment.Version);

            mainWindow.Show();
        }
        catch (Exception exception)
        {
            if (logger is not null)
                logger.LogCritical(exception, "Application startup failed.");
            else
                WriteEmergencyStartupLog(exception);

            MessageBox.Show(
                $"Не удалось запустить Bloodrusher Launcher. Журнал: Logs\\launcher-crash.log\n\n{exception.Message}",
                "Ошибка запуска",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            host?.Dispose();
            host = null;
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DetachGlobalExceptionHandlers();

        try
        {
            // OnExit is synchronous in WPF. Complete host shutdown before the
            // dispatcher exits so file logs and future hosted services are flushed.
            host?.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        }
        catch (Exception exception)
        {
            logger?.LogError(exception, "An error occurred while stopping application services.");
        }
        finally
        {
            host?.Dispose();
            host = null;
            logger = null;
        }

        base.OnExit(e);
    }

    private static void WriteEmergencyStartupLog(Exception exception)
    {
        try
        {
            var directory = Path.Combine(AppContext.BaseDirectory, "Logs");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "launcher-crash.log");
            File.AppendAllText(
                path,
                $"{DateTimeOffset.Now:O} [Critical] Application startup failed before logging was initialized.{Environment.NewLine}{exception}{Environment.NewLine}");
        }
        catch
        {
            // A failure to write diagnostics must not hide the original startup exception.
        }
    }

    private void AttachGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private void DetachGlobalExceptionHandlers()
    {
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        logger?.LogCritical(e.Exception, "Unhandled exception on the WPF dispatcher.");
        // Do not mark an unknown exception as handled. The default WPF failure
        // behavior remains intact; the exception is now captured in the log.
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
            logger?.LogCritical(exception, "Unhandled application-domain exception. IsTerminating={IsTerminating}", e.IsTerminating);
        else
            logger?.LogCritical("Unhandled application-domain exception: {ExceptionObject}", e.ExceptionObject);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        logger?.LogError(e.Exception, "An unobserved background task exception occurred.");
        // Deliberately do not suppress the exception. Its originating operation
        // must be corrected instead of silently hiding a failure.
    }
}
