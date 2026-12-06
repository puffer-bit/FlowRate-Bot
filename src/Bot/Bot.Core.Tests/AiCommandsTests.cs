using Bot.Core.Commands;
using Bot.Core.Moderation;
using Bot.Localization;

namespace Bot.Core.Tests;

public class AiCommandsTests
{
    readonly AiCommands _commands = new(Texts.For("ru")!);

    [Theory]
    [InlineData("/ai")]
    [InlineData(" /ai \n")]
    [InlineData("/ai help")]
    [InlineData("/ai test")]
    [InlineData("/ai status now")]
    public void Parse_Usage(string text) => Assert.IsType<AiCommand.Usage>(AiCommands.Parse(text));

    [Theory]
    [InlineData("/ai status")]
    [InlineData("  /ai   status  ")]
    public void Parse_Status(string text) => Assert.IsType<AiCommand.Status>(AiCommands.Parse(text));

    [Fact]
    public void Parse_Test_KeepsTheText() =>
        Assert.Equal(new AiCommand.Test("ты  ну и\nгений"), AiCommands.Parse("/ai test ты  ну и\nгений "));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/aid")]
    [InlineData("/AI status")]
    [InlineData("hi /ai status")]
    public void Parse_OtherText_IsNotACommand(string? text) => Assert.Null(AiCommands.Parse(text));

    [Fact]
    public void Status() =>
        Assert.Equal("ИИ-модерация: теневой режим, только отчёты модераторам. Модель qwen3guard:0.6b на "
                     + "http://10.0.0.5:11434/: отвечает.\nПроверено: 1200, нарушений: 7, в очереди: 0, пропущено: 3.",
            _commands.Status(new AiStatus(AiMode.Shadow, "qwen3guard:0.6b", "http://10.0.0.5:11434/", true, 1200, 7,
                0, 3)));

    [Fact]
    public void Status_Unavailable() =>
        Assert.Contains("не отвечает, проверяется только список слов",
            _commands.Status(new AiStatus(AiMode.Enforce, "m", "e", false, 0, 0, 0, 0)));

    [Fact]
    public void TestResult()
    {
        Assert.Equal("Модель не видит нарушений.", _commands.TestResult(null));
        Assert.Equal("Нарушение: насилие.",
            _commands.TestResult(new Violation(ViolationSource.Ai, ViolationLevel.Unsafe, ViolationCategories.Violence)));
        Assert.Equal("Возможное нарушение: нарушение правил.",
            _commands.TestResult(new Violation(ViolationSource.Ai, ViolationLevel.Controversial, "whatever")));
    }
}
