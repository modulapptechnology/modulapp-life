using System.Net;
using Life.Infrastructure.Tests.Support;
using Life.Infrastructure.Translation;

namespace Life.Infrastructure.Tests.Translation;

public class HttpTranslationSourceTests
{
    private const string _apiKey = "secret-api-key";

    private const string _body = """
        {"data":{"catalogs":[
          {"catalogId":"a","versionId":"v1","translations":[{"key":"hello","text":"Hola"}]},
          {"catalogId":"b","versionId":"v2","translations":[{"key":"hello","text":"Otro"},{"key":"bye","text":"Adiós"}]}
        ]}}
        """;

    private readonly CapturingLogger<HttpTranslationSource> _logger = new();

    private HttpTranslationSource CreateSut(StubHttpHandler handler)
    {
        var options = new TranslationOptions(
            new Uri("http://translation.test/"),
            "app-1",
            _apiKey,
            "es",
            TimeSpan.FromMinutes(10),
            TimeSpan.FromSeconds(5));
        var client = new HttpClient(handler) { BaseAddress = options.BaseUrl };

        return new HttpTranslationSource(client, options, _logger);
    }

    [Fact]
    public async Task LoadAsync_WhenTheServiceAnswers_ReturnsTheTextsKeepingTheFirstCatalogOnDuplicates()
    {
        var handler = new StubHttpHandler(HttpStatusCode.OK, _body);
        var sut = CreateSut(handler);

        var result = await sut.LoadAsync("es");

        Assert.Equal(
            new Dictionary<string, string> { ["hello"] = "Hola", ["bye"] = "Adiós" },
            result);
    }

    [Fact]
    public async Task LoadAsync_WhenCalled_SendsTheApiKeyHeaderToTheApplicationLanguageRoute()
    {
        var handler = new StubHttpHandler(HttpStatusCode.OK, _body);
        var sut = CreateSut(handler);

        await sut.LoadAsync("es");

        Assert.Equal(
            ("http://translation.test/api/v1/applications/app-1/translations/es", _apiKey),
            (handler.Request!.RequestUri!.ToString(), handler.Request.Headers.GetValues("X-Api-Key").Single()));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task LoadAsync_WhenTheServiceRejects_ReturnsNullAndNeverLogsTheKey(HttpStatusCode status)
    {
        var sut = CreateSut(new StubHttpHandler(status, string.Empty));

        var result = await sut.LoadAsync("es");

        Assert.Equal(
            (true, false),
            (result is null, _logger.Entries.Any(entry => entry.Message.Contains(_apiKey, StringComparison.Ordinal))));
    }

    [Fact]
    public async Task LoadAsync_WhenTheBodyIsNotValid_ReturnsNull()
    {
        var sut = CreateSut(new StubHttpHandler(HttpStatusCode.OK, "<html>"));

        var result = await sut.LoadAsync("es");

        Assert.Null(result);
    }

    [Fact]
    public async Task LoadAsync_WhenTheServiceIsUnreachable_ReturnsNull()
    {
        var sut = CreateSut(new StubHttpHandler(HttpStatusCode.OK, string.Empty, new HttpRequestException("down")));

        var result = await sut.LoadAsync("es");

        Assert.Null(result);
    }

    [Fact]
    public async Task LoadAsync_WhenTheCallerCancels_ThrowsOperationCanceledException()
    {
        var sut = CreateSut(new StubHttpHandler(HttpStatusCode.OK, string.Empty, new OperationCanceledException()));
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        var act = () => sut.LoadAsync("es", source.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(act);
    }
}
