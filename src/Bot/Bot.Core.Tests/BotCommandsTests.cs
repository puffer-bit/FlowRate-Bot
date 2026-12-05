using Bot.Core.Commands;
using Bot.Localization;

namespace Bot.Core.Tests;

public class BotCommandsTests
{
    static readonly Texts Russian = Texts.For("ru")!;

    static readonly ModerationRules Ladder =
        new([TimeSpan.FromMinutes(10), TimeSpan.FromHours(1), TimeSpan.FromDays(1)], TimeSpan.FromHours(24), true);

    readonly BotCommands _commands = new(Russian, "1.2.3", Ladder);

    [Theory]
    [InlineData("/ping")]
    [InlineData("  /ping\n")]
    public void Ping_IsAnsweredWithPong(string text) =>
        Assert.Equal("pong", _commands.Reply(text, true));

    [Fact]
    public void Version_ShowsTheVersion() =>
        Assert.Equal("FlowRate Bot 1.2.3", _commands.Reply("/version", true));

    [Fact]
    public void Help_ListsEveryCommand() =>
        Assert.Equal(
            "Команды:\n/help — список команд\n/ping — проверить, что бот на связи\n/version — версия бота\n"
            + "/rules — правила модерации\n/ai — ИИ-модерация, для модераторов: /ai status, /ai test <текст>",
            _commands.Reply("/help", true));

    [Fact]
    public void Help_DescribesEveryCommandInEveryLanguage()
    {
        foreach (var language in Texts.Languages)
        foreach (var name in BotCommands.Names)
            Assert.NotNull(language.Find($"commands.{name[1..]}"));
    }

    [Fact]
    public void Rules_ShowTheLadder() =>
        Assert.Equal(
            "Сообщение с запрещённым словом в канале сервера удаляется, а автор замораживается. "
            + "Срок зависит от числа нарушений за 1 д:\n1-е — 10 мин\n2-е — 1 ч\n3-е и далее — 1 д",
            _commands.Reply("/rules", true));

    [Fact]
    public void Rules_InEnglish() =>
        Assert.Equal(
            "A message with a forbidden word in a server channel is deleted, and its author is frozen. "
            + "The freeze depends on the number of violations within 1 d:\n"
            + "Violation 1: 10 min\nViolation 2: 1 h\nViolation 3 and later: 1 d",
            new BotCommands(Texts.English, "1.2.3", Ladder).Reply("/rules", true));

    [Fact]
    public void Rules_OneStep_KeepTheMessage() =>
        Assert.Equal("За сообщение с запрещённым словом в канале сервера автор замораживается на 30 мин.",
            new BotCommands(Russian, "1.2.3",
                new ModerationRules([TimeSpan.FromMinutes(30)], TimeSpan.FromHours(24), false)).Reply("/rules", true));

    [Fact]
    public void Rules_MentionTheModel() =>
        Assert.Equal("За сообщение с запрещённым словом в канале сервера автор замораживается на 30 мин.\n"
                     + "Сообщения также проверяет ИИ-модель.",
            new BotCommands(Russian, "1.2.3",
                new ModerationRules([TimeSpan.FromMinutes(30)], TimeSpan.FromHours(24), false, Ai: true))
                .Reply("/rules", true));

    [Fact]
    public void Rules_ChatNotModerated_DoNotMentionTheModel() =>
        Assert.Equal("Этот чат не модерируется.",
            new BotCommands(Russian, "1.2.3", Ladder with { Ai = true }).Reply("/rules", chatModerated: false));

    [Fact]
    public void Rules_ChatNotModerated() =>
        Assert.Equal("Этот чат не модерируется.", _commands.Reply("/rules", chatModerated: false));

    [Theory]
    [InlineData("/rules", true)]
    [InlineData(" /help\n", true)]
    [InlineData("/rules now", false)]
    [InlineData("/hello", false)]
    [InlineData(null, false)]
    public void IsCommand(string? text, bool expected) => Assert.Equal(expected, BotCommands.IsCommand(text));

    [Fact]
    public void Rules_ModerationOff() =>
        Assert.Equal("Модерация выключена.", new BotCommands(Russian, "1.2.3", null).Reply("/rules", true));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ping")]
    [InlineData("/ping now")]
    [InlineData("/PING")]
    [InlineData("/hello")]
    public void OtherText_IsNotAnswered(string? text) =>
        Assert.Null(_commands.Reply(text, true));
}
