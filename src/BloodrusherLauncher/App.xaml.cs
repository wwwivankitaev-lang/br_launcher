using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace BloodrusherLauncher;

public partial class App : Application
{
    private static readonly object LogLock = new();

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private static string GetLogPath()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BloodrusherLauncher", "Logs");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "launcher-crash.log");
    }

    private static void WriteException(string source, Exception exception)
    {
        try
        {
            lock (LogLock)
            {
                File.AppendAllText(
                    GetLogPath(),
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

        // Keep the launcher open so the user can save work and the diagnostic
        // log can be collected. The exception and full stack trace are preserved.
        e.Handled = true;

        MessageBox.Show(
            "В лаунчере произошла внутренняя ошибка. Приложение осталось открытым. " +
            "Полный отчёт сохранён в %LOCALAPPDATA%\\BloodrusherLauncher\\Logs\\launcher-crash.log.",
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
