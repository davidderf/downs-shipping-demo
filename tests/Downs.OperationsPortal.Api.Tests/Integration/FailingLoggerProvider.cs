using Microsoft.Extensions.Logging;

namespace Downs.OperationsPortal.Api.Tests.Integration;

// Makes a handler fail at one of its log entries, so production code needs no test-only hook
internal sealed class FailingLoggerProvider(string failingMessage) : ILoggerProvider, ILogger
{
    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    )
    {
        if (formatter(state, exception) == failingMessage)
        {
            throw new InvalidOperationException("Simulated failure");
        }
    }

    public void Dispose() { }
}
