using Bot.Core.Moderation;

namespace Bot.Core.Tests.Moderation;

public class ModerationPolicyTests
{
    static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    static readonly Violation Unsafe = new(ViolationSource.Ai, ViolationLevel.Unsafe, ViolationCategories.Violence);

    static readonly Violation Controversial =
        new(ViolationSource.Ai, ViolationLevel.Controversial, ViolationCategories.Political);

    static ModerationPolicy Policy(ChatScopeMode mode = ChatScopeMode.All, bool delete = true,
        ControversialAction controversial = ControversialAction.Log) => new(
        WordList.Parse(["дурак"]),
        new ChatScope(mode, [12]),
        new FreezeLadder([10, 60, 1440]),
        new StrikeTracker(TimeSpan.FromHours(24)),
        exemptUserIds: [99],
        deleteMessage: delete,
        controversial);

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

    [Fact]
    public void Evaluate_NamesTheWordForTheLog() =>
        Assert.Equal(Violation.Word("дурак"), Policy().Evaluate(1, 5, "ну ты ДУРАК", Start)!.Violation);

    [Fact]
    public void AiViolations_ClimbTheSameLadder()
    {
        var policy = Policy();
        Assert.Equal(1, policy.Evaluate(1, 5, "дурак", Start)!.Strike);

        var second = policy.Decide(1, 5, Unsafe, Start.AddMinutes(11))!;
        Assert.Equal((2, TimeSpan.FromMinutes(60), true, Unsafe), (second.Strike, second.Freeze, second.Delete,
            second.Violation));
        // A burst of the frozen user is deleted, not counted, whatever found it
        Assert.Equal(0, policy.Evaluate(1, 5, "дурак", Start.AddMinutes(12))!.Strike);
    }

    [Fact]
    public void AiViolations_RespectScopeAndExemptUsers()
    {
        Assert.Null(Policy().Decide(1, 99, Unsafe, Start));
        Assert.Null(Policy(ChatScopeMode.Exclude).Decide(12, 5, Unsafe, Start));
        Assert.False(Policy(ChatScopeMode.Include).Watches(1, 5));
    }

    [Fact]
    public void Controversial_IsNeverCounted()
    {
        var policy = Policy(controversial: ControversialAction.Delete);
        var decision = policy.Decide(1, 5, Controversial, Start)!;
        Assert.Equal((true, 0, (TimeSpan?)null), (decision.Delete, decision.Strike, decision.Freeze));
        // The first real violation is still the first step
        Assert.Equal(1, policy.Decide(1, 5, Unsafe, Start.AddMinutes(1))!.Strike);
    }

    [Fact]
    public void Controversial_AsConfigured()
    {
        Assert.Null(Policy(controversial: ControversialAction.None).Decide(1, 5, Controversial, Start));

        var logged = Policy(controversial: ControversialAction.Log).Decide(1, 5, Controversial, Start)!;
        Assert.Equal((false, 0, (TimeSpan?)null), (logged.Delete, logged.Strike, logged.Freeze));

        // Moderation:DeleteMessage off keeps every message
        Assert.False(Policy(delete: false, controversial: ControversialAction.Delete)
            .Decide(1, 5, Controversial, Start)!.Delete);
    }

    [Fact]
    public void Shadow_ChangesNothing()
    {
        var policy = Policy();
        var shadow = policy.Decide(1, 5, Unsafe, Start, shadow: true)!;
        Assert.Equal((true, 1, TimeSpan.FromMinutes(10), true), (shadow.Shadow, shadow.Strike, shadow.Freeze,
            shadow.Delete));
        // Neither counted nor frozen: the same again, and the real first violation is still the first
        Assert.Equal(1, policy.Decide(1, 5, Unsafe, Start.AddSeconds(1), shadow: true)!.Strike);
        Assert.Equal(1, policy.Evaluate(1, 5, "дурак", Start.AddSeconds(2))!.Strike);
        // After a real one, shadow shows the next step
        Assert.Equal(2, policy.Decide(1, 5, Unsafe, Start.AddMinutes(11), shadow: true)!.Strike);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("+", false)]
    [InlineData("👍👍", false)]
    [InlineData("1234", false)]
    [InlineData("a)", false)]
    [InlineData("ок", true)]
    [InlineData("ну ты и гений", true)]
    public void WorthClassifying(string? text, bool expected) =>
        Assert.Equal(expected, ModerationPolicy.WorthClassifying(text));
}
