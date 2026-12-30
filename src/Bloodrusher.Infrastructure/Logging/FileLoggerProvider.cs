using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Bloodrusher.Infrastructure.Logging;

/// <summary>
/// Small, dependency-free file logger. Logging failures are deliberately
/// non-fatal: diagnostics must never be able to crash the launcher.
/// The active log is kept beside the launcher executable for easy access.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private const long MaximumLogBytes = 5 * 1024 * 1024;
    private readonly object syncRoot = new();
    private readonly StreamWriter? writer;
    private volatile bool disposed;

    public FileLoggerProvider(Bloodrusher.Application.Abstractions.IAppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        try
        {
            Directory.CreateDirectory(paths.LogsDirectory);
            var filePath = Path.Combine(paths.LogsDirectory, "launcher-crash.log");
            if (File.Exists(filePath) && new FileInfo(filePath).Length >= MaximumLogBytes)
            {
                var previous = filePath + ".1";
                if (File.Exists(previous))
                    File.Delete(previous);
                File.Move(filePath, previous);
            }

            var stream = new FileStream(
                filePath,
                FileMode.Append,
                FileAccess.Write,
                FileShare.ReadWrite);

            writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
            {
                AutoFlush = true
            };
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Trace.WriteLine($"Bloodrusher file logging is unavailable: {exception}");
        }
    }

    public ILogger CreateLogger(string categoryName)
        => new FileLogger(this, categoryName);

    internal bool IsEnabled(LogLevel logLevel)
        => !disposed && logLevel != LogLevel.None && logLevel >= LogLevel.Information;

    internal void Write(
        string categoryName,
        LogLevel logLevel,
        EventId eventId,
        string message,
        Exception? exception)
    {
        var line = $"{DateTimeOffset.Now:O} [{logLevel}] {categoryName} " +
                   $"EventId={eventId.Id} {message}";

        if (exception is not null)
            line += Environment.NewLine + exception;

        lock (syncRoot)
        {
            if (disposed)
                return;

            try
            {
                if (writer is null)
                    Trace.WriteLine(line);
                else
                    writer.WriteLine(line);
            }
            catch (Exception writeException) when (
                writeException is IOException or UnauthorizedAccessException or ObjectDisposedException)
            {
                Trace.WriteLine(line);
                Trace.WriteLine(writeException);
            }
        }
    }

    public void Dispose()
    {
        lock (syncRoot)
        {
            if (disposed)
                return;

            disposed = true;

            try
            {
                writer?.Dispose();
            }
            catch (IOException exception)
            {
                Trace.WriteLine(exception);
            }
        }
    }

    private sealed class FileLogger(FileLoggerProvider provider, string categoryName) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
            => EmptyScope.Instance;

        public bool IsEnabled(LogLevel logLevel)
            => provider.IsEnabled(logLevel);

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            ArgumentNullException.ThrowIfNull(formatter);

            string message;
            try
            {
                message = formatter(state, exception);
            }
            catch (Exception formatterException)
            {
                message = "Log message formatter failed.";
                exception ??= formatterException;
            }

            provider.Write(categoryName, logLevel, eventId, message, exception);
        }
    }

    private sealed class EmptyScope : IDisposable
    {
        public static EmptyScope Instance { get; } = new();

        public void Dispose() { }
    }
}
