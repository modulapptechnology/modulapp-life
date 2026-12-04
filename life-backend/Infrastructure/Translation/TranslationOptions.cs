namespace Life.Infrastructure.Translation;

public sealed record TranslationOptions(
    Uri? BaseUrl,
    string ApplicationId,
    string ApiKey,
    string DefaultLanguage,
    TimeSpan CacheDuration,
    TimeSpan Timeout)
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

    public const string ApiKeyHeader = "X-Api-Key";

    public bool IsConfigured => BaseUrl is not null;
}
