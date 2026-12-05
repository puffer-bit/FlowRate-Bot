using Bot.Core.Moderation;

namespace Bot.Core.Tests.Moderation;

public class FreezeLadderTests
{
    [Theory]
    [InlineData(1, 10)]
    [InlineData(2, 60)]
    [InlineData(3, 1440)]
    [InlineData(7, 1440)] // past the last step
    public void For(int strike, int minutes) =>
        Assert.Equal(TimeSpan.FromMinutes(minutes), new FreezeLadder([10, 60, 1440]).For(strike));

    [Fact]
    public void RefusesEmptySteps() => Assert.Throws<ArgumentException>(() => new FreezeLadder([]));

    [Fact]
    public void RefusesZeroSteps() => Assert.Throws<ArgumentException>(() => new FreezeLadder([10, 0]));
}
