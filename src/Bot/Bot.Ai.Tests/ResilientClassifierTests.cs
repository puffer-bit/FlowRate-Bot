using Bot.Core.Moderation;

namespace Bot.Ai.Tests;

public class ResilientClassifierTests
{
    static readonly Violation Insult = new(ViolationSource.Ai, ViolationLevel.Unsafe, ViolationCategories.Unethical);

    readonly ManualTime _time = new(new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero));
    readonly FakeModel _model = new();

    ResilientClassifier Classifier() => new(_model, _time, failures: 2, pause: TimeSpan.FromMinutes(1));

    [Fact]
    public async Task CountsTheAnswers()
    {
        var classifier = Classifier();
        _model.Answer = text => text == "плохо" ? Insult : null;

        Assert.Equal(new ClassifierAnswer(true, null, null, Availability.Unchanged),
            await classifier.AskAsync("хорошо", false, CancellationToken.None));
        Assert.Equal(new ClassifierAnswer(true, Insult, null, Availability.Unchanged),
            await classifier.AskAsync("плохо", false, CancellationToken.None));
        Assert.Equal((2L, 1L, 0L, true), (classifier.Checked, classifier.Flagged, classifier.Skipped,
            classifier.Available));
    }

    [Fact]
    public async Task AFailure_IsAnAnswerNotGiven()
    {
        var classifier = Classifier();
        _model.Answer = _ => throw new HttpRequestException("connection refused");

        var answer = await classifier.AskAsync("x", false, CancellationToken.None);
        Assert.Equal(new ClassifierAnswer(false, null, "connection refused", Availability.Unchanged), answer);
        Assert.True(classifier.Available);
    }

    [Fact]
    public async Task IsLost_LeftAlone_ThenRestored()
    {
        var classifier = Classifier();
        _model.Answer = _ => throw new TimeoutException("timeout");
        await classifier.AskAsync("1", false, CancellationToken.None);
        Assert.Equal(Availability.Lost, (await classifier.AskAsync("2", false, CancellationToken.None)).Change);
        Assert.False(classifier.Available);

        // Within the pause the model is not asked at all
        var skipped = await classifier.AskAsync("3", false, CancellationToken.None);
        Assert.Equal(new ClassifierAnswer(false, null, null, Availability.Unchanged), skipped);
        Assert.Equal(2, _model.Calls);

        // Past it, one message tries again
        _time.Now += TimeSpan.FromMinutes(1);
        _model.Answer = _ => null;
        Assert.Equal(Availability.Restored, (await classifier.AskAsync("4", false, CancellationToken.None)).Change);
        Assert.True(classifier.Available);
        Assert.Equal((1L, 3L), (classifier.Checked, classifier.Skipped));
    }

    [Fact]
    public async Task Forced_AsksWhileUnavailable()
    {
        var classifier = Classifier();
        _model.Answer = _ => throw new TimeoutException("timeout");
        await classifier.AskAsync("1", false, CancellationToken.None);
        await classifier.AskAsync("2", false, CancellationToken.None);

        _model.Answer = _ => Insult;
        var answer = await classifier.AskAsync("3", force: true, CancellationToken.None);
        Assert.Equal(new ClassifierAnswer(true, Insult, null, Availability.Restored), answer);
    }

    [Fact]
    public async Task Cancelled_Throws()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        _model.Answer = _ => throw new OperationCanceledException(cancel.Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Classifier().AskAsync("x", false, cancel.Token));
    }
}
