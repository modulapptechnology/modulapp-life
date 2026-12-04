using System.Net.Http.Json;
using System.Text.Json;
using Life.API.Auditing;
using Life.API.Tests.Support;

namespace Life.API.Tests.Security;

[Collection(ApiCollection.Name)]
public class CorrelationIdEndpointTests(ApiFactory api)
{
    private const string _validationRoute = "/api/v1/TestValidation";

    private const string _failureRoute = "/api/v1/TestFailure";

    private static string? ReadHeader(HttpResponseMessage response)
    {
        return response.Headers.TryGetValues(HttpCorrelationIdAccessor.HeaderName, out var values)
            ? values.Single()
            : null;
    }

    private static async Task<string?> ReadProblemCorrelationIdAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return body.RootElement.TryGetProperty("correlationId", out var value) ? value.GetString() : null;
    }

    [Fact]
    public async Task Request_WithAValidIdentifier_EchoesItInTheResponseHeader()
    {
        var client = api.CreateApiClient(Guid.NewGuid());
        client.DefaultRequestHeaders.Add(HttpCorrelationIdAccessor.HeaderName, "client-req-1");

        var response = await client.PostAsJsonAsync(_validationRoute, new { name = "Sample", quantity = 5 });

        Assert.Equal("client-req-1", ReadHeader(response));
    }

    [Theory]
    [InlineData("has spaces")]
    [InlineData("user@example.com")]
    public async Task Request_WithAnInvalidIdentifier_ReplacesItWithAGeneratedOne(string supplied)
    {
        var client = api.CreateApiClient(Guid.NewGuid());
        client.DefaultRequestHeaders.TryAddWithoutValidation(HttpCorrelationIdAccessor.HeaderName, supplied);

        var response = await client.PostAsJsonAsync(_validationRoute, new { name = "Sample", quantity = 5 });

        var returned = ReadHeader(response);
        Assert.False(string.IsNullOrEmpty(returned) || returned == supplied);
    }

    [Fact]
    public async Task Request_WithATooLongIdentifier_ReplacesItWithAGeneratedOne()
    {
        var supplied = new string('a', 65);
        var client = api.CreateApiClient(Guid.NewGuid());
        client.DefaultRequestHeaders.Add(HttpCorrelationIdAccessor.HeaderName, supplied);

        var response = await client.PostAsJsonAsync(_validationRoute, new { name = "Sample", quantity = 5 });

        var returned = ReadHeader(response);
        Assert.False(string.IsNullOrEmpty(returned) || returned == supplied);
    }

    [Fact]
    public async Task Request_WithoutAnIdentifier_ReturnsAGeneratedOneInTheHeader()
    {
        var client = api.CreateApiClient(Guid.NewGuid());

        var response = await client.PostAsJsonAsync(_validationRoute, new { name = "Sample", quantity = 5 });

        Assert.False(string.IsNullOrEmpty(ReadHeader(response)));
    }

    [Fact]
    public async Task Request_ToAnUnknownRoute_StillReturnsTheHeader()
    {
        var client = api.CreateApiClient();
        client.DefaultRequestHeaders.Add(HttpCorrelationIdAccessor.HeaderName, "client-req-404");

        var response = await client.GetAsync("/api/v1/does-not-exist");

        Assert.Equal("client-req-404", ReadHeader(response));
    }

    [Fact]
    public async Task ValidationError_IncludesTheIdentifierInTheHeaderAndTheBody()
    {
        var client = api.CreateApiClient(Guid.NewGuid());
        client.DefaultRequestHeaders.Add(HttpCorrelationIdAccessor.HeaderName, "client-req-400");

        var response = await client.PostAsJsonAsync(_validationRoute, new { name = "", quantity = 5 });

        Assert.Equal(
            ("client-req-400", "client-req-400"),
            (ReadHeader(response), await ReadProblemCorrelationIdAsync(response)));
    }

    [Fact]
    public async Task UnhandledException_Returns500WithTheIdentifierAndWithoutInternalDetails()
    {
        var client = api.CreateApiClient(Guid.NewGuid());
        client.DefaultRequestHeaders.Add(HttpCorrelationIdAccessor.HeaderName, "client-req-500");

        var response = await client.GetAsync(_failureRoute);

        var text = await response.Content.ReadAsStringAsync();
        Assert.Equal(
            (500, "client-req-500", "client-req-500", false),
            (
                (int)response.StatusCode,
                ReadHeader(response),
                await ReadProblemCorrelationIdAsync(response),
                text.Contains("secret internal detail")));
    }

    [Fact]
    public async Task UnauthorizedProblem_IncludesTheIdentifierInTheHeaderAndTheBody()
    {
        var client = api.CreateApiClient();
        client.DefaultRequestHeaders.Add(HttpCorrelationIdAccessor.HeaderName, "client-req-401");

        var response = await client.GetAsync("/api/v1/TestPolicies/unmarked");

        Assert.Equal(
            (401, "client-req-401", "client-req-401"),
            ((int)response.StatusCode, ReadHeader(response), await ReadProblemCorrelationIdAsync(response)));
    }
}
