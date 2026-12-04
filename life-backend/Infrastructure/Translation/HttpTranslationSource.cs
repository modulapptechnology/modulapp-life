using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Life.Infrastructure.Translation;

public sealed class HttpTranslationSource(
    HttpClient client,
    TranslationOptions options,
    ILogger<HttpTranslationSource> logger) : ITranslationSource, IDisposable
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyDictionary<string, string>?> LoadAsync(
        string language,
        CancellationToken cancellationToken = default)
    {
        var path = $"api/v1/applications/{Uri.EscapeDataString(options.ApplicationId)}"
            + $"/translations/{Uri.EscapeDataString(language)}";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add(TranslationOptions.ApiKeyHeader, options.ApiKey);

            using var response = await client.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "ModulApp Translation answered {StatusCode} for the language {Language}.",
                    (int)response.StatusCode,
                    language);

                return null;
            }

            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            var envelope = await JsonSerializer.DeserializeAsync<Envelope>(body, _json, cancellationToken);

            return Flatten(envelope);
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(
                "ModulApp Translation could not be read for the language {Language} ({ExceptionType}).",
                language,
                exception.GetType().Name);

            return null;
        }
    }

    public void Dispose()
    {
        client.Dispose();
    }

    private static Dictionary<string, string>? Flatten(Envelope? envelope)
    {
        if (envelope?.Data?.Catalogs is null)
        {
            return null;
        }

        var texts = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var translation in envelope.Data.Catalogs.SelectMany(catalog => catalog.Translations ?? []))
        {
            if (translation.Key is not null && translation.Text is not null)
            {
                texts.TryAdd(translation.Key, translation.Text);
            }
        }

        return texts;
    }

    private sealed record Envelope(Payload? Data);

    private sealed record Payload(List<Catalog>? Catalogs);

    private sealed record Catalog(List<Entry>? Translations);

    private sealed record Entry(string? Key, string? Text);
}
