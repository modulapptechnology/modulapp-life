using Life.Infrastructure.Translation;

namespace Life.Infrastructure.Tests.Translation;

public sealed class FakeTranslationSource : ITranslationSource
{
    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _languages = [];

    public List<string> Loads { get; } = [];

    public void Add(string language, params (string Key, string Text)[] texts)
    {
        _languages[language] = texts.ToDictionary(pair => pair.Key, pair => pair.Text);
    }

    public Task<IReadOnlyDictionary<string, string>?> LoadAsync(
        string language,
        CancellationToken cancellationToken = default)
    {
        Loads.Add(language);

        return Task.FromResult(_languages.GetValueOrDefault(language));
    }
}
