using System.Text;
using Life.Application.Email;
using Life.Application.Subscriptions;
using Life.Application.Translation;
using Life.Application.Users;
using Life.Application.Workspaces;
using Life.Infrastructure.Email;
using Life.Infrastructure.Security;
using Life.Infrastructure.Subscriptions;
using Life.Infrastructure.Translation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Life.Infrastructure;

public static class DependencyInjection
{
    public const string EmailProviderKey = "Email:Provider";

    public const string SmtpProvider = "Smtp";

    public const string LogProvider = "Log";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton(BuildEmailVerificationOptions(configuration));
        services.AddSingleton(BuildPasswordRecoveryOptions(configuration));
        services.AddSingleton(BuildWorkspaceInvitationOptions(configuration));
        services.AddSingleton(BuildSmtpOptions(configuration));
        services.AddSingleton(BuildLoginOptions(configuration));
        services.AddSingleton(BuildAccessTokenOptions(configuration));
        services.AddSingleton(BuildRefreshTokenOptions(configuration));
        services.AddSingleton(BuildWorkspaceLimitOptions(configuration));
        AddSubscriptionReconciliation(services, configuration);
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        services.AddSingleton<IVerificationTokenService, VerificationTokenService>();
        AddEmailSender(services, configuration);
        AddTranslation(services, configuration);

        return services;
    }

    private static void AddTranslation(IServiceCollection services, IConfiguration configuration)
    {
        var options = BuildTranslationOptions(configuration);

        services.AddSingleton(options);
        services.TryAddSingleton(TimeProvider.System);

        if (options.IsConfigured)
        {
            services.AddSingleton<ITranslationSource>(provider => new ResilientTranslationSource(
                new HttpTranslationSource(
                    CreateTranslationClient(options),
                    options,
                    provider.GetRequiredService<ILogger<HttpTranslationSource>>()),
                options,
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<ILogger<ResilientTranslationSource>>()));
        }
        else
        {
            services.AddSingleton<ITranslationSource, DisabledTranslationSource>();
        }

        services.AddSingleton<ITranslator, CachedTranslator>();
    }

    private static HttpClient CreateTranslationClient(TranslationOptions options)
    {
        var handler = new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) };

        return new HttpClient(handler) { BaseAddress = options.BaseUrl, Timeout = options.Timeout };
    }

    private static TranslationOptions BuildTranslationOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(TranslationOptions.SectionName);
        var baseUrlValue = section[TranslationOptions.BaseUrlKey];
        var applicationId = section[TranslationOptions.ApplicationIdKey]?.Trim() ?? string.Empty;
        var apiKey = section[TranslationOptions.ApiKeyKey]?.Trim() ?? string.Empty;
        var defaultLanguage = section[TranslationOptions.DefaultLanguageKey];
        Uri? baseUrl = null;

        if (!string.IsNullOrWhiteSpace(baseUrlValue))
        {
            if (!Uri.TryCreate(baseUrlValue.Trim(), UriKind.Absolute, out baseUrl)
                || (baseUrl.Scheme != Uri.UriSchemeHttp && baseUrl.Scheme != Uri.UriSchemeHttps))
            {
                throw new InvalidOperationException(
                    $"The setting '{section.Path}:{TranslationOptions.BaseUrlKey}' must be an absolute "
                        + "http or https URL.");
            }

            if (applicationId.Length == 0 || apiKey.Length == 0)
            {
                throw new InvalidOperationException(
                    $"The settings '{section.Path}:{TranslationOptions.ApplicationIdKey}' and "
                        + $"'{section.Path}:{TranslationOptions.ApiKeyKey}' are required when "
                        + $"'{section.Path}:{TranslationOptions.BaseUrlKey}' is set. "
                        + "Set the key with user-secrets or an environment variable.");
            }

            baseUrl = new Uri(baseUrl.AbsoluteUri.TrimEnd('/') + "/", UriKind.Absolute);
        }

        var minutes = ReadPositiveNumber(
            section,
            TranslationOptions.CacheMinutesKey,
            TranslationOptions.DefaultCacheMinutes);
        var seconds = ReadPositiveNumber(
            section,
            TranslationOptions.TimeoutSecondsKey,
            TranslationOptions.DefaultTimeoutSeconds);

        return new TranslationOptions(
            baseUrl,
            applicationId,
            apiKey,
            string.IsNullOrWhiteSpace(defaultLanguage)
                ? TranslationOptions.DefaultLanguageValue
                : defaultLanguage.Trim().ToLowerInvariant(),
            TimeSpan.FromMinutes(minutes),
            TimeSpan.FromSeconds(seconds),
            ReadPositiveNumber(
                section,
                TranslationOptions.RetryCountKey,
                TranslationOptions.DefaultRetryCount),
            TimeSpan.FromSeconds(ReadPositiveNumber(
                section,
                TranslationOptions.RetryDelaySecondsKey,
                TranslationOptions.DefaultRetryDelaySeconds)),
            ReadPositiveNumber(
                section,
                TranslationOptions.CircuitFailureThresholdKey,
                TranslationOptions.DefaultCircuitFailureThreshold),
            TimeSpan.FromSeconds(ReadPositiveNumber(
                section,
                TranslationOptions.CircuitBreakSecondsKey,
                TranslationOptions.DefaultCircuitBreakSeconds)));
    }

    private static void AddSubscriptionReconciliation(
        IServiceCollection services,
        IConfiguration configuration)
    {
        var options = BuildSubscriptionReconciliationOptions(configuration);

        services.AddSingleton(options);
        services.TryAddSingleton<IReconciliationLock, InProcessReconciliationLock>();
        services.TryAddSingleton<IReconciliationAlerts, LoggingReconciliationAlerts>();

        if (options.Enabled)
        {
            services.TryAddScoped<ReconcileSubscriptions>();
        }
    }

    private static SubscriptionReconciliationOptions BuildSubscriptionReconciliationOptions(
        IConfiguration configuration)
    {
        var section = configuration.GetSection(SubscriptionReconciliationOptions.SectionName);
        var enabledValue = section[SubscriptionReconciliationOptions.EnabledKey];
        var enabled = false;

        if (enabledValue is not null && !bool.TryParse(enabledValue, out enabled))
        {
            throw new InvalidOperationException(
                $"The setting '{section.Path}:{SubscriptionReconciliationOptions.EnabledKey}' must be "
                    + $"'true' or 'false', but was '{enabledValue}'.");
        }

        var minutes = ReadPositiveNumber(
            section,
            SubscriptionReconciliationOptions.IntervalMinutesKey,
            SubscriptionReconciliationOptions.DefaultIntervalMinutes);
        var batchSize = ReadPositiveNumber(
            section,
            SubscriptionReconciliationOptions.BatchSizeKey,
            SubscriptionReconciliationOptions.DefaultBatchSize);

        return new SubscriptionReconciliationOptions(enabled, TimeSpan.FromMinutes(minutes), batchSize);
    }

    private static void AddEmailSender(IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration[EmailProviderKey] ?? SmtpProvider;

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(BuildEmailRetryOptions(configuration));
        services.AddSingleton<EmailTemplateRenderer>();
        services.AddSingleton<IEmailSender, RetryingEmailSender>();

        if (provider.Equals(SmtpProvider, StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEmailTransport, SmtpEmailTransport>();
        }
        else if (provider.Equals(LogProvider, StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEmailTransport, LoggingEmailTransport>();
        }
        else
        {
            throw new InvalidOperationException(
                $"The setting '{EmailProviderKey}' must be '{SmtpProvider}' or '{LogProvider}', "
                    + $"but was '{provider}'.");
        }
    }

    private static EmailRetryOptions BuildEmailRetryOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(EmailRetryOptions.SectionName);
        var attempts = ReadPositiveNumber(
            section,
            EmailRetryOptions.MaxAttemptsKey,
            EmailRetryOptions.DefaultMaxAttempts);
        var milliseconds = ReadPositiveNumber(
            section,
            EmailRetryOptions.InitialDelayMillisecondsKey,
            EmailRetryOptions.DefaultInitialDelayMilliseconds);

        return new EmailRetryOptions(attempts, TimeSpan.FromMilliseconds(milliseconds));
    }

    private static EmailVerificationOptions BuildEmailVerificationOptions(IConfiguration configuration)
    {
        const string section = EmailVerificationOptions.SectionName;
        var lifetimeKey = $"{section}:{EmailVerificationOptions.TokenLifetimeMinutesKey}";
        var lifetime = EmailVerificationOptions.DefaultTokenLifetime;
        var lifetimeValue = configuration[lifetimeKey];

        if (lifetimeValue is not null)
        {
            if (!int.TryParse(lifetimeValue, out var minutes) || minutes <= 0)
            {
                throw new InvalidOperationException(
                    $"The setting '{lifetimeKey}' must be a positive number of minutes, "
                        + $"but was '{lifetimeValue}'.");
            }

            lifetime = TimeSpan.FromMinutes(minutes);
        }

        return new EmailVerificationOptions(lifetime);
    }

    private static PasswordRecoveryOptions BuildPasswordRecoveryOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(PasswordRecoveryOptions.SectionName);
        var minutes = ReadPositiveNumber(
            section,
            PasswordRecoveryOptions.TokenLifetimeMinutesKey,
            (int)PasswordRecoveryOptions.DefaultTokenLifetime.TotalMinutes);
        var resetUrl = section[PasswordRecoveryOptions.ResetUrlKey];

        if (string.IsNullOrWhiteSpace(resetUrl))
        {
            resetUrl = PasswordRecoveryOptions.DefaultResetUrl;
        }
        else if (!Uri.TryCreate(resetUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                $"The setting '{section.Path}:{PasswordRecoveryOptions.ResetUrlKey}' must be an absolute "
                    + $"http or https URL, but was '{resetUrl}'.");
        }

        return new PasswordRecoveryOptions(TimeSpan.FromMinutes(minutes), resetUrl);
    }

    private static WorkspaceInvitationOptions BuildWorkspaceInvitationOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(WorkspaceInvitationOptions.SectionName);
        var days = ReadPositiveNumber(
            section,
            WorkspaceInvitationOptions.TokenLifetimeDaysKey,
            (int)WorkspaceInvitationOptions.DefaultTokenLifetime.TotalDays);
        var acceptUrl = section[WorkspaceInvitationOptions.AcceptUrlKey];

        if (string.IsNullOrWhiteSpace(acceptUrl))
        {
            acceptUrl = WorkspaceInvitationOptions.DefaultAcceptUrl;
        }
        else if (!Uri.TryCreate(acceptUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                $"The setting '{section.Path}:{WorkspaceInvitationOptions.AcceptUrlKey}' must be an absolute "
                    + $"http or https URL, but was '{acceptUrl}'.");
        }

        return new WorkspaceInvitationOptions(TimeSpan.FromDays(days), acceptUrl);
    }

    private static LoginOptions BuildLoginOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(LoginOptions.SectionName);
        var attempts = ReadPositiveNumber(
            section,
            LoginOptions.MaxFailedAttemptsKey,
            LoginOptions.DefaultMaxFailedAttempts);
        var minutes = ReadPositiveNumber(
            section,
            LoginOptions.LockoutMinutesKey,
            (int)LoginOptions.DefaultLockoutDuration.TotalMinutes);

        return new LoginOptions(attempts, TimeSpan.FromMinutes(minutes));
    }

    private static AccessTokenOptions BuildAccessTokenOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(AccessTokenOptions.SectionName);
        var signingKey = section[AccessTokenOptions.SigningKeyKey] ?? string.Empty;

        if (Encoding.UTF8.GetByteCount(signingKey) < AccessTokenOptions.SigningKeyMinBytes)
        {
            throw new InvalidOperationException(
                $"The setting '{AccessTokenOptions.SectionName}:{AccessTokenOptions.SigningKeyKey}' must be "
                    + $"at least {AccessTokenOptions.SigningKeyMinBytes} bytes long. "
                    + "Set it with user-secrets or an environment variable.");
        }

        var minutes = ReadPositiveNumber(
            section,
            AccessTokenOptions.LifetimeMinutesKey,
            (int)AccessTokenOptions.DefaultLifetime.TotalMinutes);

        return new AccessTokenOptions(
            signingKey,
            section[AccessTokenOptions.IssuerKey] ?? AccessTokenOptions.DefaultIssuer,
            section[AccessTokenOptions.AudienceKey] ?? AccessTokenOptions.DefaultAudience,
            TimeSpan.FromMinutes(minutes));
    }

    private static RefreshTokenOptions BuildRefreshTokenOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(RefreshTokenOptions.SectionName);
        var days = ReadPositiveNumber(
            section,
            RefreshTokenOptions.LifetimeDaysKey,
            RefreshTokenOptions.DefaultLifetimeDays);

        return new RefreshTokenOptions(TimeSpan.FromDays(days));
    }

    private static WorkspaceLimitOptions BuildWorkspaceLimitOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(WorkspaceLimitOptions.SectionName);
        var maxOwned = ReadPositiveNumber(
            section,
            WorkspaceLimitOptions.MaxOwnedWorkspacesKey,
            WorkspaceLimitOptions.DefaultMaxOwnedWorkspaces);

        return new WorkspaceLimitOptions(maxOwned);
    }

    private static int ReadPositiveNumber(IConfigurationSection section, string key, int defaultValue)
    {
        var value = section[key];

        if (value is null)
        {
            return defaultValue;
        }

        if (!int.TryParse(value, out var number) || number <= 0)
        {
            throw new InvalidOperationException(
                $"The setting '{section.Path}:{key}' must be a positive number, but was '{value}'.");
        }

        return number;
    }

    private static SmtpOptions BuildSmtpOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(SmtpOptions.SectionName);
        var portValue = section["Port"];
        var port = SmtpOptions.DefaultPort;

        if (portValue is not null && (!int.TryParse(portValue, out port) || port <= 0))
        {
            throw new InvalidOperationException(
                $"The setting '{SmtpOptions.SectionName}:Port' must be a positive number, "
                    + $"but was '{portValue}'.");
        }

        var enableSsl = !bool.TryParse(section["EnableSsl"], out var parsedSsl) || parsedSsl;

        return new SmtpOptions(
            section["Host"] ?? string.Empty,
            port,
            enableSsl,
            section["UserName"] ?? string.Empty,
            section["Password"] ?? string.Empty,
            section["FromAddress"] ?? string.Empty,
            section["FromName"] ?? string.Empty);
    }
}
