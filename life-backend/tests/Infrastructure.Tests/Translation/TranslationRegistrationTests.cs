using Life.Application.Translation;
using Life.Infrastructure.Translation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Life.Infrastructure.Tests.Translation;

public class TranslationRegistrationTests
{
    private static ServiceProvider BuildProvider(params (string Key, string Value)[] values)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Authentication:AccessToken:SigningKey"] = "test-only-signing-key-not-a-secret-0123456789",
        };

        foreach (var (key, value) in values)
        {
            settings[key] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task AddInfrastructure_WithoutTranslationSettings_ResolvesTheKeyAsFallback()
    {
        using var provider = BuildProvider();
        var translator = provider.GetRequiredService<ITranslator>();

        var result = await translator.TranslateAsync("greeting", "en");

        Assert.Equal(
            (typeof(DisabledTranslationSource), "greeting"),
            (provider.GetRequiredService<ITranslationSource>().GetType(), result));
    }

    [Fact]
    public void AddInfrastructure_WithTranslationSettings_RegistersTheHttpSourceWithABaseUrlEndingInSlash()
    {
        using var provider = BuildProvider(
            ("Translation:BaseUrl", "http://translation.test/root"),
            ("Translation:ApplicationId", "app-1"),
            ("Translation:ApiKey", "key"));

        var options = provider.GetRequiredService<TranslationOptions>();

        Assert.Equal(
            (typeof(HttpTranslationSource), "http://translation.test/root/"),
            (provider.GetRequiredService<ITranslationSource>().GetType(), options.BaseUrl!.AbsoluteUri));
    }

    [Theory]
    [InlineData("not a url", "app-1", "key")]
    [InlineData("ftp://translation.test", "app-1", "key")]
    [InlineData("http://translation.test", "", "key")]
    [InlineData("http://translation.test", "app-1", " ")]
    public void AddInfrastructure_WithInvalidTranslationSettings_ThrowsInvalidOperationException(
        string baseUrl,
        string applicationId,
        string apiKey)
    {
        var act = () => BuildProvider(
            ("Translation:BaseUrl", baseUrl),
            ("Translation:ApplicationId", applicationId),
            ("Translation:ApiKey", apiKey));

        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void AddInfrastructure_WithANonPositiveCacheDuration_ThrowsInvalidOperationException()
    {
        var act = () => BuildProvider(("Translation:CacheMinutes", "0"));

        Assert.Throws<InvalidOperationException>(act);
    }
}
