using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace SC3Studio.Core;

public sealed class JsonFileLoggerProvider : ILoggerProvider
{
    private static readonly object Gate = new();
    private readonly string directory;
    private readonly string currentPath;
    private readonly string previousPath;
    private readonly long maxBytes;
    private volatile bool disposed;

    public JsonFileLoggerProvider(string? directory = null, long maxBytes = 1_048_576)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);
        this.directory = Path.GetFullPath(directory ?? Path.Combine(SettingsStore.LocalDirectory, "logs"));
        currentPath = Path.Combine(this.directory, "studio.jsonl");
        previousPath = Path.Combine(this.directory, "studio.previous.jsonl");
        this.maxBytes = maxBytes;
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
        lock (Gate)
            disposed = true;
    }

    private void Append(string line)
    {
        lock (Gate)
        {
            if (disposed)
                return;

            Directory.CreateDirectory(directory);
            var file = new FileInfo(currentPath);
            if (file.Exists && file.Length > 0 && file.Length > maxBytes - Encoding.UTF8.GetByteCount(line))
                File.Move(currentPath, previousPath, overwrite: true);
            File.AppendAllText(currentPath, line);
        }
    }

    private sealed class FileLogger(JsonFileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => !provider.disposed && logLevel is >= LogLevel.Trace and < LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;
            try
            {
                string line = JsonSerializer.Serialize(new
                {
                    timestamp = DateTimeOffset.UtcNow,
                    level = logLevel.ToString(),
                    category,
                    message = formatter(state, exception),
                    exception = exception?.ToString()
                });
                provider.Append(line + "\n");
            }
            catch (Exception)
            {
                // Logging must not interrupt callers, even if formatting or file I/O fails.
            }
        }
    }
}
