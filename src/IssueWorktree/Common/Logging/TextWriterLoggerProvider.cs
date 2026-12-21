using Microsoft.Extensions.Logging;

namespace IssueWorktree.Common.Logging;

/// <summary>
/// Log provider to a given stream: stderr by default or a file (`--log`). CLI output goes to stdout,
/// so the log does not mix with it and `--json` stays machine-readable.
/// </summary>
public sealed class TextWriterLoggerProvider(TextWriter writer, LogLevel minLevel) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new TextWriterLogger(categoryName, writer, minLevel);

    public void Dispose()
    {
        // The stream belongs to the caller: stderr must not be closed, a file is closed by Program.
    }
}

internal sealed class TextWriterLogger(string category, TextWriter writer, LogLevel minLevel) : ILogger
{
    private readonly Lock gate = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None && logLevel >= minLevel;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
        {
            return;
        }

        var line = $"{DateTimeOffset.Now:HH:mm:ss} {Level(logLevel)} {category}: {formatter(state, exception)}";
        lock (gate)
        {
            writer.WriteLine(line);
            if (exception is not null)
            {
                writer.WriteLine(exception);
            }
        }
    }

    private static string Level(LogLevel level) => level switch
    {
        LogLevel.Trace => "trc",
        LogLevel.Debug => "dbg",
        LogLevel.Information => "inf",
        LogLevel.Warning => "wrn",
        LogLevel.Error => "err",
        LogLevel.Critical => "crt",
        _ => "???",
    };
}
