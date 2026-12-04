namespace Life.Infrastructure.Translation;

public sealed class DisabledTranslationSource : ITranslationSource
{
    public Task<IReadOnlyDictionary<string, string>?> LoadAsync(
        string language,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyDictionary<string, string>?>(null);
    }
}
