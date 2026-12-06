using Bot.Core.Moderation;
using Bot.Localization;

namespace Bot.Core.Tests.Moderation;

public class ModerationReportTests
{
    static readonly Texts Russian = Texts.For("ru")!;
    static readonly Violation Insult = new(ViolationSource.Ai, ViolationLevel.Unsafe, ViolationCategories.Unethical);
    static readonly DateTimeOffset Until = new(2026, 12, 5, 12, 10, 0, TimeSpan.Zero);

    [Fact]
    public void DeletedAndFrozen() =>
        Assert.Equal("Вася в «общий»: оскорбления или неэтичное поведение (ИИ). Удалено, заморозка на 10 мин, "
                     + "нарушение 1.\n> ну ты и ...",
            ModerationReport.Format(Russian, new ModerationDecision(Insult, true, 1, TimeSpan.FromMinutes(10), Until),
                "Вася", "общий", "ну ты\nи ..."));

    [Fact]
    public void Shadow() =>
        Assert.Equal("Вася в «общий»: оскорбления или неэтичное поведение (ИИ). Теневой режим, ничего не сделано. "
                     + "Было бы: Заморозка на 10 мин, нарушение 2.",
            ModerationReport.Format(Russian,
                new ModerationDecision(Insult, false, 2, TimeSpan.FromMinutes(10), Until, Shadow: true),
                "Вася", "общий", null));

    [Fact]
    public void Controversial_LeftForReview() =>
        Assert.StartsWith("Вася в «общий»: политика (ИИ). Оставлено в чате на проверку.",
            ModerationReport.Format(Russian,
                new ModerationDecision(new Violation(ViolationSource.Ai, ViolationLevel.Controversial,
                    ViolationCategories.Political), false, 0, null, null), "Вася", "общий", "текст"));

    [Fact]
    public void Words_AreNamedByKind_AndNotQuoted() =>
        Assert.Equal("Вася в «общий»: запрещённое слово (список слов). Удалено.",
            ModerationReport.Format(Russian, new ModerationDecision(Violation.Word("дурак"), true, 0, null, null),
                "Вася", "общий", "ну ты дурак"));

    [Fact]
    public void LongMessages_AreCut()
    {
        var report = ModerationReport.Format(Russian, new ModerationDecision(Insult, true, 0, null, null), "Вася",
            "общий", new string('а', 1000));
        Assert.EndsWith("\n> " + new string('а', ModerationReport.ExcerptLength) + "…", report);
    }
}
