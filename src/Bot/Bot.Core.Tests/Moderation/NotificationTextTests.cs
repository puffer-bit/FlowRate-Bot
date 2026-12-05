using Bot.Localization;
using Bot.Core.Moderation;

namespace Bot.Core.Tests.Moderation;

public class NotificationTextTests
{
    static readonly Texts Russian = Texts.For("ru")!;

    [Fact]
    public void Format()
    {
        var until = new DateTimeOffset(2026, 12, 5, 14, 30, 0, TimeSpan.FromHours(3));
        var text = NotificationText.Format("{user} в «{chat}»: {duration} до {until}, нарушение {strike}", Russian,
            "Вася", "общий", TimeSpan.FromMinutes(60), until, 2);
        Assert.Equal("Вася в «общий»: 1 ч до 05.12.2026 14:30, нарушение 2", text);
    }

    [Fact]
    public void DefaultTemplates_ComeFromTheLanguage()
    {
        var until = new DateTimeOffset(2026, 12, 5, 14, 30, 0, TimeSpan.Zero);
        Assert.Equal("Вася заморожен на 10 мин за нарушение правил.",
            NotificationText.Format(Russian.Get(NotificationText.ChatKey), Russian, "Вася", "общий",
                TimeSpan.FromMinutes(10), until, 1));
        Assert.Equal("Your message in “general” broke the rules. You cannot write until 12/05/2026 14:30.",
            NotificationText.Format(Texts.English.Get(NotificationText.DirectKey), Texts.English, "Bob", "general",
                TimeSpan.FromMinutes(10), until, 1));
    }

    [Fact]
    public void Reason()
    {
        var until = new DateTimeOffset(2026, 12, 5, 14, 30, 0, TimeSpan.Zero);
        Assert.Equal("Вася: запрещённое слово",
            NotificationText.Format("{user}: {reason}", Russian, "Вася", "общий", TimeSpan.FromMinutes(10), until, 1,
                Russian.Get(Violation.Word("дурак").ReasonKey)));
    }
}
