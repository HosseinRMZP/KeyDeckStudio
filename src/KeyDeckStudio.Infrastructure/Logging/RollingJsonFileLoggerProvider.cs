using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace KeyDeckStudio.Infrastructure.Logging;

/// <summary>A small bounded rolling JSON-lines logger for local diagnostics.</summary>
public sealed class RollingJsonFileLoggerProvider : ILoggerProvider
{
    private const long DefaultMaximumBytes = 5 * 1024 * 1024;
    private const int DefaultRetainedFiles = 3;
    private readonly object sync = new();
    private readonly string logPath;
    private readonly long maximumBytes;
    private readonly int retainedFiles;
    private bool disposed;

    /// <summary>Initializes the provider.</summary>
    public RollingJsonFileLoggerProvider(
        string logPath,
        long maximumBytes = DefaultMaximumBytes,
        int retainedFiles = DefaultRetainedFiles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logPath);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(retainedFiles);

        this.logPath = Path.GetFullPath(logPath);
        this.maximumBytes = maximumBytes;
        this.retainedFiles = retainedFiles;
        Directory.CreateDirectory(Path.GetDirectoryName(this.logPath)!);
    }

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new RollingJsonFileLogger(this, categoryName);

    /// <inheritdoc />
    public void Dispose() => disposed = true;

    private void Write(LogLevel level, string category, EventId eventId, string message, Exception? exception)
    {
        if (disposed)
        {
            return;
        }

        var record = new
        {
            TimestampUtc = DateTimeOffset.UtcNow,
            Level = level.ToString(),
            Category = category,
            EventId = eventId.Id,
            Message = SensitiveValueRedactor.Redact(message),
            Exception = exception is null ? null : SensitiveValueRedactor.Redact(exception.ToString()),
        };

        var line = JsonSerializer.Serialize(record) + Environment.NewLine;
        lock (sync)
        {
            RollIfNeeded(line.Length * sizeof(char));
            File.AppendAllText(logPath, line);
        }
    }

    private void RollIfNeeded(long incomingBytes)
    {
        var currentLength = File.Exists(logPath) ? new FileInfo(logPath).Length : 0;
        if (currentLength + incomingBytes <= maximumBytes)
        {
            return;
        }

        if (retainedFiles == 0)
        {
            File.Delete(logPath);
            return;
        }

        var oldest = $"{logPath}.{retainedFiles}";
        File.Delete(oldest);
        for (var index = retainedFiles - 1; index >= 1; index--)
        {
            var source = $"{logPath}.{index}";
            if (File.Exists(source))
            {
                File.Move(source, $"{logPath}.{index + 1}", overwrite: true);
            }
        }

        if (File.Exists(logPath))
        {
            File.Move(logPath, $"{logPath}.1", overwrite: true);
        }
    }

    private sealed class RollingJsonFileLogger(
        RollingJsonFileLoggerProvider provider,
        string categoryName) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            if (IsEnabled(logLevel))
            {
                provider.Write(logLevel, categoryName, eventId, formatter(state, exception), exception);
            }
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static NullScope Instance { get; } = new();

        public void Dispose()
        {
        }
    }
}
