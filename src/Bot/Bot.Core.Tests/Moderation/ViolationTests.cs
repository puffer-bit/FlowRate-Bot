using Bot.Core.Moderation;

namespace Bot.Core.Tests.Moderation;

public class ViolationTests
{
    [Fact]
    public void ReasonKeys()
    {
        // The word itself is never the reason shown
        Assert.Equal("moderation.reason.words", Violation.Word("дурак").ReasonKey);
        Assert.Equal("moderation.reason.violence",
            new Violation(ViolationSource.Ai, ViolationLevel.Unsafe, ViolationCategories.Violence).ReasonKey);
        Assert.Equal("moderation.reason.other",
            new Violation(ViolationSource.Ai, ViolationLevel.Unsafe, "unknown").ReasonKey);
    }

    [Fact]
    public void EveryCategoryHasATextInEveryLanguage()
    {
        foreach (var language in Bot.Localization.Texts.Languages)
        foreach (var category in ViolationCategories.All)
            Assert.NotNull(language.Find("moderation.reason." + category));
    }
}
