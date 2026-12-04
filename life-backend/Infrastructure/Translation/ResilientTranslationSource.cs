using Microsoft.Extensions.Logging;

namespace Life.Infrastructure.Translation;

public sealed class ResilientTranslationSource(
    ITranslationSource inner,
    TranslationOptions options,
    TimeProvider timeProvider,
    ILogger<ResilientTranslationSource> logger,
    Func<TimeSpan, CancellationToken, Task>? delay = null) : ITranslationSource, IDisposable
{
    private readonly Func<TimeSpan, CancellationToken, Task> _delay =
        delay ?? ((time, cancellationToken) => Task.Delay(time, timeProvider, cancellationToken));

    private readonly Lock _gate = new();

    private int _consecutiveFailures;

    private DateTimeOffset _openUntil = DateTimeOffset.MinValue;

    public async Task<IReadOnlyDictionary<string, string>?> LoadAsync(
        string language,
        CancellationToken cancellationToken = default)
    {
        if (IsCircuitOpen())
        {
            logger.LogDebug(
                "ModulApp Translation is skipped for the language {Language} while the circuit is open.",
                language);

            return null;
        }

        for (var attempt = 0; attempt <= options.RetryCount; attempt++)
        {
            var texts = await inner.LoadAsync(language, cancellationToken);

            if (texts is not null)
            {
                RecordSuccess();

                return texts;
            }

            if (RecordFailure() || attempt == options.RetryCount)
            {
                return null;
            }

            var wait = options.EffectiveRetryDelay * Math.Pow(2, attempt);

            logger.LogWarning(
                "Retrying ModulApp Translation for the language {Language} in {Seconds} s (retry {Retry} of {Max}).",
                language,
                wait.TotalSeconds,
                attempt + 1,
                options.RetryCount);

            await _delay(wait, cancellationToken);
        }

        return null;
    }

    public void Dispose()
    {
        if (inner is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

    private bool IsCircuitOpen()
    {
        lock (_gate)
        {
            return _openUntil > timeProvider.GetUtcNow();
        }
    }

    private void RecordSuccess()
    {
        lock (_gate)
        {
            if (_consecutiveFailures >= options.CircuitFailureThreshold)
            {
                logger.LogInformation("ModulApp Translation answered again; the circuit is closed.");
            }

            _consecutiveFailures = 0;
            _openUntil = DateTimeOffset.MinValue;
        }
    }

    // Returns true when this failure opens the circuit: the attempts stop until it closes again.
    private bool RecordFailure()
    {
        lock (_gate)
        {
            _consecutiveFailures++;

            if (_consecutiveFailures < options.CircuitFailureThreshold)
            {
                return false;
            }

            _openUntil = timeProvider.GetUtcNow() + options.EffectiveCircuitBreakDuration;

            logger.LogWarning(
                "ModulApp Translation failed {Failures} times in a row; the circuit is open for {Seconds} s.",
                _consecutiveFailures,
                options.EffectiveCircuitBreakDuration.TotalSeconds);

            return true;
        }
    }
}
