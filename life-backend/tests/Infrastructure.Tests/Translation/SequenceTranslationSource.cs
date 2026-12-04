using Life.Infrastructure.Translation;

namespace Life.Infrastructure.Tests.Translation;

public sealed class SequenceTranslationSource(params bool[] answers) : ITranslationSource
{
    private readonly Queue<bool> _answers = new(answers);

    public int Calls { get; private set; }

    public Task<IReadOnlyDictionary<string, string>?> LoadAsync(
        string language,
        CancellationToken cancellationToken = default)
    {
        Calls++;
        var answered = _answers.Count > 0 && _answers.Dequeue();
        IReadOnlyDictionary<string, string>? texts = answered
            ? new Dictionary<string, string> { ["greeting"] = "Hola" }
            : null;

        return Task.FromResult(texts);
    }
}
