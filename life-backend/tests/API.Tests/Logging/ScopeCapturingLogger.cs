using Microsoft.Extensions.Logging;

namespace Life.API.Tests.Logging;

public sealed class ScopeCapturingLogger<T> : ILogger<T>
{
    public IReadOnlyList<KeyValuePair<string, object>>? Scope { get; private set; }

    public bool ScopeDisposed { get; private set; }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        Scope = state as IReadOnlyList<KeyValuePair<string, object>>;

        return new ScopeHandle(this);
    }

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
    }

    private sealed class ScopeHandle(ScopeCapturingLogger<T> owner) : IDisposable
    {
        public void Dispose() => owner.ScopeDisposed = true;
    }
}
