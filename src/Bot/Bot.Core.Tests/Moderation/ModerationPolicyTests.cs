using Bot.Core.Moderation;

namespace Bot.Core.Tests.Moderation;

public class ModerationPolicyTests
{
    static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    static ModerationPolicy Policy(ChatScopeMode mode = ChatScopeMode.All, bool delete = true) => new(
        WordList.Parse(["дурак"]),
        new ChatScope(mode, [12]),
        new FreezeLadder([10, 60, 1440]),
        new StrikeTracker(TimeSpan.FromHours(24)),
        exemptUserIds: [99],
        deleteMessage: delete);

    [Fact]
    public void LeavesCleanMessages() => Assert.Null(Policy().Evaluate(1, 5, "привет", Start));

    [Fact]
    public void LeavesExemptUsers() => Assert.Null(Policy().Evaluate(1, 99, "дурак", Start));

    [Fact]
    public void LeavesChatsOutOfScope()
    {
        Assert.Null(Policy(ChatScopeMode.Exclude).Evaluate(12, 5, "дурак", Start));
        Assert.Null(Policy(ChatScopeMode.Include).Evaluate(1, 5, "дурак", Start));
        Assert.NotNull(Policy(ChatScopeMode.Include).Evaluate(12, 5, "дурак", Start));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeletesAsConfigured(bool delete) =>
        Assert.Equal(delete, Policy(delete: delete).Evaluate(1, 5, "дурак", Start)!.Delete);

    [Fact]
    public void Escalates()
    {
        var policy = Policy();
        var first = policy.Evaluate(1, 5, "дурак", Start)!;
        Assert.Equal((1, TimeSpan.FromMinutes(10), Start.AddMinutes(10)), (first.Strike, first.Freeze, first.Until));

        var second = policy.Evaluate(1, 5, "дурак", Start.AddMinutes(11))!;
        Assert.Equal((2, TimeSpan.FromMinutes(60)), (second.Strike, second.Freeze));

        var third = policy.Evaluate(1, 5, "дурак", Start.AddMinutes(72))!;
        Assert.Equal((3, TimeSpan.FromMinutes(1440)), (third.Strike, third.Freeze));

        var fourth = policy.Evaluate(1, 5, "дурак", Start.AddDays(2))!;
        // Two days later all three are out of the window: back to the first step
        Assert.Equal((1, TimeSpan.FromMinutes(10)), (fourth.Strike, fourth.Freeze));
    }

    [Fact]
    public void DoesNotCountWhileFrozen()
    {
        var policy = Policy();
        policy.Evaluate(1, 5, "дурак", Start);

        var burst = policy.Evaluate(1, 5, "дурак", Start.AddSeconds(1))!;
        Assert.Equal((0, (TimeSpan?)null, true), (burst.Strike, burst.Freeze, burst.Delete));

        // Another user is counted on their own
        Assert.Equal(1, policy.Evaluate(1, 6, "дурак", Start.AddSeconds(1))!.Strike);
        // After the freeze ends the next one is the second step
        Assert.Equal(2, policy.Evaluate(1, 5, "дурак", Start.AddMinutes(10))!.Strike);
    }

    [Fact]
    public void CountsAgainAfterTheFreezeIsLiftedEarly()
    {
        var policy = Policy();
        var first = policy.Evaluate(1, 5, "дурак", Start)!;
        policy.Applied(5, first.Until!.Value);
        policy.Thawed(5);

        var second = policy.Evaluate(1, 5, "дурак", Start.AddMinutes(1))!;
        Assert.Equal((2, TimeSpan.FromMinutes(60)), (second.Strike, second.Freeze));
    }

    [Fact]
    public void BurstBeforeTheFreezeIsApplied_IsNotCounted()
    {
        var policy = Policy();
        policy.Evaluate(1, 5, "дурак", Start);
        // The server has not frozen the user yet: it tells them as not frozen
        policy.Thawed(5);

        Assert.Equal(0, policy.Evaluate(1, 5, "дурак", Start.AddSeconds(1))!.Strike);
    }

    [Fact]
    public void CountsAgainAfterTheFreezeFailed()
    {
        var policy = Policy();
        var first = policy.Evaluate(1, 5, "дурак", Start)!;
        policy.Failed(5, first.Until!.Value);

        Assert.Equal(2, policy.Evaluate(1, 5, "дурак", Start.AddMinutes(1))!.Strike);
    }

    [Fact]
    public void AnOlderFreezeDoesNotTouchANewerOne()
    {
        var policy = Policy();
        var first = policy.Evaluate(1, 5, "дурак", Start)!;
        policy.Failed(5, first.Until!.Value);
        var second = policy.Evaluate(1, 5, "дурак", Start.AddMinutes(1))!;

        // A late answer about the first freeze leaves the second as it is
        policy.Failed(5, first.Until.Value);
        Assert.Equal(0, policy.Evaluate(1, 5, "дурак", Start.AddMinutes(2))!.Strike);
        Assert.NotEqual(first.Until, second.Until);
    }
}
