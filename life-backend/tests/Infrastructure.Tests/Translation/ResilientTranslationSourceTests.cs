using Life.Infrastructure.Tests.Support;
using Life.Infrastructure.Translation;
using Microsoft.Extensions.Logging;

namespace Life.Infrastructure.Tests.Translation;

public class ResilientTranslationSourceTests
{
    private readonly ManualTimeProvider _time = new();

    private readonly CapturingLogger<ResilientTranslationSource> _logger = new();

    private readonly List<TimeSpan> _waits = [];

    private ResilientTranslationSource CreateSut(
        ITranslationSource inner,
        int retryCount = 3,
        int failureThreshold = 10)
    {
        var options = new TranslationOptions(
            new Uri("http://translation.test/"),
            "app-1",
            "key",
            "es",
            TimeSpan.FromMinutes(10),
            TimeSpan.FromSeconds(5),
            retryCount,
            TimeSpan.FromSeconds(1),
            failureThreshold,
            TimeSpan.FromSeconds(60));

        return new ResilientTranslationSource(
            inner,
            options,
            _time,
            _logger,
            (wait, _) =>
            {
                _waits.Add(wait);

                return Task.CompletedTask;
            });
    }

    [Fact]
    public async Task LoadAsync_WhenTheServiceFailsAndThenAnswers_RetriesWithAGrowingWait()
    {
        var inner = new SequenceTranslationSource(false, false, true);
        var sut = CreateSut(inner);

        var result = await sut.LoadAsync("es");

        Assert.Equal(
            (3, "1,2", "Hola"),
            (inner.Calls, string.Join(",", _waits.Select(wait => wait.TotalSeconds)), result!["greeting"]));
    }

    [Fact]
    public async Task LoadAsync_WhenEveryAttemptFails_StopsAtTheRetryLimit()
    {
        var inner = new SequenceTranslationSource();
        var sut = CreateSut(inner);

        var result = await sut.LoadAsync("es");

        Assert.Equal(
            (4, "1,2,4", true),
            (inner.Calls, string.Join(",", _waits.Select(wait => wait.TotalSeconds)), result is null));
    }

    [Fact]
    public async Task LoadAsync_WhenTheFailuresReachTheThreshold_OpensTheCircuitAndSkipsTheService()
    {
        var inner = new SequenceTranslationSource();
        var sut = CreateSut(inner, failureThreshold: 2);
        await sut.LoadAsync("es");

        var result = await sut.LoadAsync("es");

        Assert.Equal((2, true), (inner.Calls, result is null));
    }

    [Fact]
    public async Task LoadAsync_WhenTheCircuitOpens_RegistersAWarning()
    {
        var inner = new SequenceTranslationSource();
        var sut = CreateSut(inner, failureThreshold: 2);

        await sut.LoadAsync("es");

        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("circuit is open"));
    }

    [Fact]
    public async Task LoadAsync_WhenTheCircuitBreakTimePasses_TriesTheServiceAgainAndClosesTheCircuit()
    {
        var inner = new SequenceTranslationSource(false, false, true);
        var sut = CreateSut(inner, failureThreshold: 2);
        await sut.LoadAsync("es");
        _time.Advance(TimeSpan.FromSeconds(61));

        var result = await sut.LoadAsync("es");

        Assert.Equal((3, "Hola"), (inner.Calls, result!["greeting"]));
    }

    [Fact]
    public async Task LoadAsync_WhenTheServiceAnswersOnTheFirstAttempt_DoesNotWait()
    {
        var inner = new SequenceTranslationSource(true);
        var sut = CreateSut(inner);

        var result = await sut.LoadAsync("es");

        Assert.Equal((1, 0, "Hola"), (inner.Calls, _waits.Count, result!["greeting"]));
    }
}
