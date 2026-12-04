namespace Life.Infrastructure.Translation;

public sealed record TranslationOptions(
    Uri? BaseUrl,
    string ApplicationId,
    string ApiKey,
    string DefaultLanguage,
    TimeSpan CacheDuration,
    TimeSpan Timeout,
    int RetryCount = TranslationOptions.DefaultRetryCount,
    TimeSpan? RetryDelay = null,
    int CircuitFailureThreshold = TranslationOptions.DefaultCircuitFailureThreshold,
    TimeSpan? CircuitBreakDuration = null)
{
    public const string SectionName = "Translation";

    public const string BaseUrlKey = "BaseUrl";

    public const string ApplicationIdKey = "ApplicationId";

    public const string ApiKeyKey = "ApiKey";

    public const string DefaultLanguageKey = "DefaultLanguage";

    public const string CacheMinutesKey = "CacheMinutes";

    public const string TimeoutSecondsKey = "TimeoutSeconds";

    public const string DefaultLanguageValue = "es";

    public const int DefaultCacheMinutes = 10;

    public const int DefaultTimeoutSeconds = 5;

    public const string RetryCountKey = "RetryCount";

    public const string RetryDelaySecondsKey = "RetryDelaySeconds";

    public const string CircuitFailureThresholdKey = "CircuitFailureThreshold";

    public const string CircuitBreakSecondsKey = "CircuitBreakSeconds";

    public const int DefaultRetryCount = 3;

    public const int DefaultRetryDelaySeconds = 1;

    public const int DefaultCircuitFailureThreshold = 5;

    public const int DefaultCircuitBreakSeconds = 60;

    public const string ApiKeyHeader = "X-Api-Key";

    public bool IsConfigured => BaseUrl is not null;

    public TimeSpan EffectiveRetryDelay => RetryDelay ?? TimeSpan.FromSeconds(DefaultRetryDelaySeconds);

    public TimeSpan EffectiveCircuitBreakDuration =>
        CircuitBreakDuration ?? TimeSpan.FromSeconds(DefaultCircuitBreakSeconds);
}
