using System.Collections.Concurrent;
using System.Globalization;
using Life.Application.Translation;
using Microsoft.Extensions.Logging;

namespace Life.Infrastructure.Translation;

public sealed class CachedTranslator(
    ITranslationSource source,
    TranslationOptions options,
    TimeProvider timeProvider,
    ILogger<CachedTranslator> logger) : ITranslator
{
    // The language comes from user input, so the number of cached languages is bounded.
    private const int _maxCachedLanguages = 64;

    private static readonly TimeSpan _failureRetryDelay = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new(StringComparer.Ordinal);

    private readonly SemaphoreSlim _loadGate = new(1, 1);

    public async Task<string> TranslateAsync(
        string key,
        string language,
        IReadOnlyDictionary<string, string>? parameters = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        foreach (var candidate in GetLanguageCandidates(language))
        {
            var texts = await GetTextsAsync(candidate, cancellationToken);

            if (texts is not null && texts.TryGetValue(key, out var text))
            {
                return Format(text, parameters);
            }
        }

        logger.LogDebug("No translation was resolved for the key {Key}; the key is used instead.", key);

        return Format(key, parameters);
    }

    private static string Format(string text, IReadOnlyDictionary<string, string>? parameters)
    {
        if (parameters is null)
        {
            return text;
        }

        foreach (var (name, value) in parameters)
        {
            text = text.Replace("{" + name + "}", value, StringComparison.Ordinal);
        }

        return text;
    }

    private List<string> GetLanguageCandidates(string? language)
    {
        var requested = string.IsNullOrWhiteSpace(language)
            ? options.DefaultLanguage
            : language.Trim().ToLower(CultureInfo.InvariantCulture);
        var separator = requested.IndexOf('-', StringComparison.Ordinal);
        var candidates = new List<string> { requested };

        if (separator > 0)
        {
            candidates.Add(requested[..separator]);
        }

        candidates.Add(options.DefaultLanguage);

        return [.. candidates.Distinct(StringComparer.Ordinal)];
    }

    private async Task<IReadOnlyDictionary<string, string>?> GetTextsAsync(
        string language,
        CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(language, out var cached) && cached.ExpiresAt > timeProvider.GetUtcNow())
        {
            return cached.Texts;
        }

        await _loadGate.WaitAsync(cancellationToken);

        try
        {
            _cache.TryGetValue(language, out cached);

            if (cached is not null && cached.ExpiresAt > timeProvider.GetUtcNow())
            {
                return cached.Texts;
            }

            var loaded = await source.LoadAsync(language, cancellationToken);
            var texts = loaded ?? cached?.Texts;
            var lifetime = loaded is null && _failureRetryDelay < options.CacheDuration
                ? _failureRetryDelay
                : options.CacheDuration;

            Store(language, new CacheEntry(texts, timeProvider.GetUtcNow() + lifetime));

            return texts;
        }
        finally
        {
            _loadGate.Release();
        }
    }

    private void Store(string language, CacheEntry entry)
    {
        if (!_cache.ContainsKey(language) && _cache.Count >= _maxCachedLanguages)
        {
            var now = timeProvider.GetUtcNow();

            foreach (var expired in _cache.Where(pair => pair.Value.ExpiresAt <= now).Select(pair => pair.Key))
            {
                _cache.TryRemove(expired, out _);
            }

            if (_cache.Count >= _maxCachedLanguages)
            {
                return;
            }
        }

        _cache[language] = entry;
    }

    private sealed record CacheEntry(IReadOnlyDictionary<string, string>? Texts, DateTimeOffset ExpiresAt);
}
