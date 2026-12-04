namespace Life.Application.Translation;

public interface ITranslator
{
    Task<string> TranslateAsync(
        string key,
        string language,
        IReadOnlyDictionary<string, string>? parameters = null,
        CancellationToken cancellationToken = default);
}
