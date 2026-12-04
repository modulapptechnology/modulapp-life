using Life.Infrastructure.Tests.Support;
using Life.Infrastructure.Translation;

namespace Life.Infrastructure.Tests.Translation;

public class CachedTranslatorTests
{
    private static readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(10);

    private readonly FakeTranslationSource _source = new();

    private readonly ManualTimeProvider _time = new();

    private CachedTranslator CreateSut()
    {
        var options = new TranslationOptions(
            null,
            string.Empty,
            string.Empty,
            "es",
            _cacheDuration,
            TimeSpan.FromSeconds(5));

        return new CachedTranslator(_source, options, _time, new CapturingLogger<CachedTranslator>());
    }

    [Fact]
    public async Task TranslateAsync_WhenTheKeyExistsInTheLanguage_ReturnsTheTextWithTheParameters()
    {
        _source.Add("en", ("greeting", "Hello {name}, you have {count} tasks"));
        var sut = CreateSut();
        var parameters = new Dictionary<string, string> { ["name"] = "Ana", ["count"] = "3" };

        var result = await sut.TranslateAsync("greeting", "en", parameters);

        Assert.Equal("Hello Ana, you have 3 tasks", result);
    }

    [Fact]
    public async Task TranslateAsync_WhenTheKeyHasNoTranslationInTheLanguage_UsesTheDefaultLanguage()
    {
        _source.Add("en", ("other", "Other"));
        _source.Add("es", ("greeting", "Hola"));
        var sut = CreateSut();

        var result = await sut.TranslateAsync("greeting", "en");

        Assert.Equal("Hola", result);
    }

    [Fact]
    public async Task TranslateAsync_WhenTheLocaleHasARegion_UsesTheBaseLanguage()
    {
        _source.Add("en", ("greeting", "Hello"));
        var sut = CreateSut();

        var result = await sut.TranslateAsync("greeting", "EN-us");

        Assert.Equal("Hello", result);
    }

    [Fact]
    public async Task TranslateAsync_WhenTheKeyIsNotResolvedAnywhere_ReturnsTheKeyWithoutFailing()
    {
        _source.Add("es", ("other", "Otro"));
        var sut = CreateSut();

        var result = await sut.TranslateAsync("missing.{name}", "en", new Dictionary<string, string> { ["name"] = "x" });

        Assert.Equal("missing.x", result);
    }

    [Fact]
    public async Task TranslateAsync_WhenTheLanguageIsBlank_UsesTheDefaultLanguage()
    {
        _source.Add("es", ("greeting", "Hola"));
        var sut = CreateSut();

        var result = await sut.TranslateAsync("greeting", " ");

        Assert.Equal("Hola", result);
    }

    [Fact]
    public async Task TranslateAsync_WhenCalledAgainBeforeTheExpiration_ReusesTheCache()
    {
        _source.Add("en", ("greeting", "Hello"));
        var sut = CreateSut();
        await sut.TranslateAsync("greeting", "en");
        _time.Advance(_cacheDuration - TimeSpan.FromSeconds(1));

        await sut.TranslateAsync("greeting", "en");

        Assert.Single(_source.Loads);
    }

    [Fact]
    public async Task TranslateAsync_WhenTheCacheExpired_LoadsTheLanguageAgain()
    {
        _source.Add("en", ("greeting", "Hello"));
        var sut = CreateSut();
        await sut.TranslateAsync("greeting", "en");
        _time.Advance(_cacheDuration + TimeSpan.FromSeconds(1));

        await sut.TranslateAsync("greeting", "en");

        Assert.Equal(["en", "en"], _source.Loads);
    }

    [Fact]
    public async Task TranslateAsync_WhenTheServiceFailsAfterAnExpiration_KeepsTheLastKnownTexts()
    {
        var source = new FlakySource();
        var options = new TranslationOptions(null, string.Empty, string.Empty, "es", _cacheDuration, _cacheDuration);
        var sut = new CachedTranslator(source, options, _time, new CapturingLogger<CachedTranslator>());
        await sut.TranslateAsync("greeting", "es");
        source.Available = false;
        _time.Advance(_cacheDuration + TimeSpan.FromSeconds(1));

        var result = await sut.TranslateAsync("greeting", "es");

        Assert.Equal("Hola", result);
    }

    [Fact]
    public async Task TranslateAsync_WhenTheServiceIsDown_DoesNotRetryUntilTheShortDelayPasses()
    {
        var sut = CreateSut();
        await sut.TranslateAsync("greeting", "es");
        _time.Advance(TimeSpan.FromSeconds(10));
        await sut.TranslateAsync("greeting", "es");

        _time.Advance(TimeSpan.FromSeconds(21));
        await sut.TranslateAsync("greeting", "es");

        Assert.Equal(["es", "es"], _source.Loads);
    }

    [Fact]
    public async Task TranslateAsync_WhenTheKeyIsBlank_ThrowsArgumentException()
    {
        var sut = CreateSut();

        var act = () => sut.TranslateAsync(" ", "es");

        await Assert.ThrowsAsync<ArgumentException>(act);
    }

    private sealed class FlakySource : ITranslationSource
    {
        public bool Available { get; set; } = true;

        public Task<IReadOnlyDictionary<string, string>?> LoadAsync(
            string language,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyDictionary<string, string>? texts = Available
                ? new Dictionary<string, string> { ["greeting"] = "Hola" }
                : null;

            return Task.FromResult(texts);
        }
    }
}
