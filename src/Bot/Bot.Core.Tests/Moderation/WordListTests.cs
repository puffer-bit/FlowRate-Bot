using Bot.Core.Moderation;

namespace Bot.Core.Tests.Moderation;

public class WordListTests
{
    static readonly WordList List = WordList.Parse([
        "# comment",
        "",
        "  дурак  ",
        "идиот*",
        "Spam"
    ]);

    [Fact]
    public void Parse_SkipsCommentsAndEmptyLines() => Assert.Equal(3, List.Count);

    [Theory]
    [InlineData("ты дурак", "дурак")]
    [InlineData("ТЫ ДУРАК!", "дурак")]
    [InlineData("ты дуууурак", "дурак")]
    [InlineData("ты дypak", "дурак")]          // Latin letters
    [InlineData("ты д у р а к", "дурак")]       // spaced out
    [InlineData("ты д.у.р.а.к", "дурак")]
    [InlineData("я д у р а к", "дурак")]        // spaced out after another one-letter word
    [InlineData("идиоты все", "идиот*")]        // prefix
    [InlineData("SPAM here", "Spam")]
    [InlineData("ѕраm", null)]                  // other scripts are not mapped
    [InlineData("ёжик", null)]
    public void Match(string text, string? expected) => Assert.Equal(expected, List.Match(text));

    [Theory]
    [InlineData("дураками")]                    // a whole word only, without *
    [InlineData("придурак")]
    [InlineData("видиот")]                      // a prefix only at the start
    [InlineData("")]
    [InlineData(null)]
    public void Match_LeavesOtherWords(string? text) => Assert.Null(List.Match(text));

    [Fact]
    public void Match_TreatsЁAsЕ() => Assert.Equal("ёлка", WordList.Parse(["ёлка"]).Match("елка"));
}

public class WordListEnglishTests
{
    static readonly WordList List = WordList.Parse(["stupid", "idiot*"]);

    [Theory]
    [InlineData("you are STUPID", "stupid")]
    [InlineData("stuuupid", "stupid")]
    [InlineData("s t u p i d", "stupid")]
    [InlineData("s.t.u.p.i.d", "stupid")]
    [InlineData("stuрid", "stupid")]   // Cyrillic р
    [InlineData("idiots", "idiot*")]
    [InlineData("idiotic", "idiot*")]
    [InlineData("stupidity", null)]
    [InlineData("hello", null)]
    public void Match(string text, string? expected) => Assert.Equal(expected, List.Match(text));
}
