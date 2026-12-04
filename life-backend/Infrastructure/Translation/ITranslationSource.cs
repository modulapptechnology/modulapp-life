namespace Life.Infrastructure.Translation;

public interface ITranslationSource
{
    // Null means the service could not provide the language (unreachable, rejected or malformed).
    Task<IReadOnlyDictionary<string, string>?> LoadAsync(
        string language,
        CancellationToken cancellationToken = default);
}
