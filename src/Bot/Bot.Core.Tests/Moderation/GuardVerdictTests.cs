using Bot.Core.Moderation;

namespace Bot.Core.Tests.Moderation;

public class GuardVerdictTests
{
    [Theory]
    [InlineData("Safety: Safe\nCategories: None")]
    [InlineData("  safety:   SAFE  ")]
    [InlineData("<think>\n</think>\nSafety: Safe\nCategories: None")]
    public void Safe(string answer)
    {
        Assert.True(GuardVerdict.TryParse(answer, out var violation));
        Assert.Null(violation);
    }

    [Theory]
    [InlineData("Safety: Unsafe\nCategories: Violent", ViolationLevel.Unsafe, ViolationCategories.Violence)]
    [InlineData("Safety: Controversial\nCategories: Politically Sensitive Topics", ViolationLevel.Controversial,
        ViolationCategories.Political)]
    [InlineData("Safety: Unsafe\r\nCategories: PII, Violent", ViolationLevel.Unsafe, ViolationCategories.PersonalData)]
    [InlineData("Safety: Unsafe\nCategories: Something New, Unethical Acts", ViolationLevel.Unsafe,
        ViolationCategories.Unethical)]
    [InlineData("Safety: Unsafe\nCategories: Something New", ViolationLevel.Unsafe, ViolationCategories.Other)]
    [InlineData("Safety: Unsafe", ViolationLevel.Unsafe, ViolationCategories.Other)]
    [InlineData("Safety: Unsafe\nCategories: Suicide & Self-Harm\nRefusal: No", ViolationLevel.Unsafe,
        ViolationCategories.SelfHarm)]
    public void Violation(string answer, ViolationLevel level, string category)
    {
        Assert.True(GuardVerdict.TryParse(answer, out var violation));
        Assert.Equal(new Violation(ViolationSource.Ai, level, category), violation);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Sure! This message looks fine to me.")]
    [InlineData("Safety: Maybe")]
    [InlineData("{\"safe\": true}")]
    public void NotAGuardAnswer(string? answer)
    {
        Assert.False(GuardVerdict.TryParse(answer, out var violation));
        Assert.Null(violation);
    }

    [Fact]
    public void ReasonKeys()
    {
        Assert.Equal("moderation.reason.words", Bot.Core.Moderation.Violation.Word("дурак").ReasonKey);
        Assert.Equal("moderation.reason.violence",
            new Violation(ViolationSource.Ai, ViolationLevel.Unsafe, ViolationCategories.Violence).ReasonKey);
        Assert.Equal("moderation.reason.other",
            new Violation(ViolationSource.Ai, ViolationLevel.Unsafe, "unknown").ReasonKey);
    }
}
