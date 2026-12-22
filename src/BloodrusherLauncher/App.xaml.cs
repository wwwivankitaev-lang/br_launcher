using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace BloodrusherLauncher;

public partial class App : Application
{
    private static readonly object LogLock = new();
    private static string? resolvedLogDirectory;

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    internal static string GetLogPath(string fileName = "launcher-crash.log")
    {
        lock (LogLock)
        {
            resolvedLogDirectory ??= ResolveLogDirectory();
            return Path.Combine(resolvedLogDirectory, fileName);
        }
    }

    private static string ResolveLogDirectory()
    {
        // Prefer a portable Logs folder beside the executable.
        var executableDirectory = AppContext.BaseDirectory;
        var localDirectory = Path.Combine(executableDirectory, "Logs");

        if (CanWriteToDirectory(localDirectory))
            return localDirectory;

        // Some installations (for example, under Program Files) are read-only.
        // Keep diagnostics available in that case and show the actual path.
        var fallbackDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BloodrusherLauncher", "Logs");

        if (CanWriteToDirectory(fallbackDirectory))
            return fallbackDirectory;

        return localDirectory;
    }

    private static bool CanWriteToDirectory(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var probePath = Path.Combine(directory, $".write-test-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probePath, string.Empty);
            File.Delete(probePath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static void WriteException(
        string source,
        Exception exception,
        string fileName = "launcher-crash.log")
    {
        try
        {
            lock (LogLock)
            {
                File.AppendAllText(
                    GetLogPath(fileName),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {source}{Environment.NewLine}" +
                    exception + Environment.NewLine +
                    new string('-', 88) + Environment.NewLine);
            }
        }
        catch
        {
            // Diagnostics must never cause or replace an application failure.
        }
    }

    private void OnDispatcherUnhandledException(
        object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteException("Необработанное исключение WPF Dispatcher", e.Exception);
        e.Handled = true;

        MessageBox.Show(
            "В лаунчере произошла внутренняя ошибка. Приложение осталось открытым, " +
            "если это безопасно. Полный отчёт: " + GetLogPath(),
            "Ошибка Bloodrusher Launcher",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private static void OnDomainUnhandledException(
        object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
            WriteException("Необработанное исключение AppDomain", exception);
        else
            WriteException("Необработанное исключение AppDomain",
                new Exception(Convert.ToString(e.ExceptionObject) ?? "Unknown exception"));
    }

    private static void OnUnobservedTaskException(
        object? sender, UnobservedTaskExceptionEventArgs e)
    {
        WriteException("Необработанное исключение фоновой задачи", e.Exception);
        e.SetObserved();
    }
}
