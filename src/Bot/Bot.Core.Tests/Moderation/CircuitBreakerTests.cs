using Bot.Core.Moderation;

namespace Bot.Core.Tests.Moderation;

public class CircuitBreakerTests
{
    static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void OpensAfterFailuresInARow()
    {
        var breaker = new CircuitBreaker(3, TimeSpan.FromMinutes(1));
        Assert.False(breaker.Failed(Start));
        Assert.False(breaker.Failed(Start));
        Assert.True(breaker.Failed(Start));
        Assert.True(breaker.IsOpen);
        Assert.False(breaker.CanTry(Start.AddSeconds(30)));
    }

    [Fact]
    public void ASuccessResetsTheCount()
    {
        var breaker = new CircuitBreaker(2, TimeSpan.FromMinutes(1));
        breaker.Failed(Start);
        Assert.False(breaker.Succeeded());
        Assert.False(breaker.Failed(Start));
        Assert.False(breaker.IsOpen);
    }

    [Fact]
    public void LetsOneTryAfterThePause()
    {
        var breaker = new CircuitBreaker(1, TimeSpan.FromMinutes(1));
        breaker.Failed(Start);

        Assert.True(breaker.CanTry(Start.AddMinutes(1)));
        // One at a time: the next ones wait for its answer or another pause
        Assert.False(breaker.CanTry(Start.AddMinutes(1)));

        // Still failing: open again, not reported again
        Assert.False(breaker.Failed(Start.AddMinutes(1)));
        Assert.False(breaker.CanTry(Start.AddMinutes(1.5)));

        Assert.True(breaker.CanTry(Start.AddMinutes(2)));
        Assert.True(breaker.Succeeded());
        Assert.False(breaker.IsOpen);
        Assert.True(breaker.CanTry(Start.AddMinutes(2)));
    }
}
