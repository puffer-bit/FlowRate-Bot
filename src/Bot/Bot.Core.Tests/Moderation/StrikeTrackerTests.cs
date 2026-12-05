using Bot.Core.Moderation;

namespace Bot.Core.Tests.Moderation;

public class StrikeTrackerTests
{
    static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CountsWithinWindow()
    {
        var tracker = new StrikeTracker(TimeSpan.FromHours(24));
        Assert.Equal(1, tracker.Add(1, Start));
        Assert.Equal(2, tracker.Add(1, Start.AddHours(1)));
        Assert.Equal(1, tracker.Add(2, Start.AddHours(1)));
        Assert.Equal(3, tracker.Add(1, Start.AddHours(23)));
    }

    [Fact]
    public void ForgetsOlderThanWindow()
    {
        var tracker = new StrikeTracker(TimeSpan.FromHours(24));
        tracker.Add(1, Start);
        tracker.Add(1, Start.AddHours(10));
        // The first one is out of the window, the second one still in
        Assert.Equal(2, tracker.Add(1, Start.AddHours(24)));
        Assert.Equal(1, tracker.Add(1, Start.AddHours(60)));
    }

    [Fact]
    public void PeekRecordsNothing()
    {
        var tracker = new StrikeTracker(TimeSpan.FromHours(24));
        Assert.Equal(1, tracker.Peek(1, Start));
        tracker.Add(1, Start);
        Assert.Equal(2, tracker.Peek(1, Start.AddHours(1)));
        Assert.Equal(2, tracker.Peek(1, Start.AddHours(1)));
        Assert.Equal(1, tracker.Peek(1, Start.AddHours(25)));
        Assert.Equal(2, tracker.Add(1, Start.AddHours(1)));
    }
}
