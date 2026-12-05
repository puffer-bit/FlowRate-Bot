using System.Text;
using System.Text.RegularExpressions;
using Bot.Localization;

namespace Bot.Localization.Tests;

/// <summary>Checks the language files themselves, as the client does. A translation may lack texts, then English.</summary>
public partial class TextsTests
{
    static readonly StringTable English = Texts.Invariant;

    public static TheoryData<string> Translations =>
        new(Texts.Languages.Where(language => language != English).Select(language => language.Code));

    public static TheoryData<string> AllLanguages => new(Texts.Languages.Select(language => language.Code));

    [Fact]
    public void EnglishAndRussianAreBuiltIn()
    {
        Assert.Equal("en", Texts.Languages[0].Code);
        Assert.Contains(Texts.Languages, language => language.Code == "ru");
    }

    [Theory]
    [MemberData(nameof(Translations))]
    public void TranslationHasEveryKeyOfEnglishAndNoOther(string code)
    {
        var table = Table(code);
        Assert.Empty(table.Keys.Except(English.Keys).Order());
        Assert.Empty(English.Keys.Except(table.Keys).Order());
    }

    [Theory]
    [MemberData(nameof(Translations))]
    public void TranslationKeepsThePlaceholders(string code)
    {
        var table = Table(code);
        Assert.Empty(table.Keys
            .Where(key => !Placeholders(English.Find(key)!).SetEquals(Placeholders(table.Find(key)!)))
            .Order());
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void EveryTextIsAValidMessage(string code)
    {
        var table = Table(code);
        var broken = new List<string>();
        foreach (var key in table.Keys)
        {
            var text = table.Find(key)!;
            if (text.Length == 0)
                broken.Add($"{key}: blank");
            foreach (var number in (int[])[0, 1, 2, 3, 5, 11, 21, 100])
            {
                try
                {
                    table.Format(text, Placeholders(text).ToDictionary(name => name, _ => (object?)number));
                }
                catch (Exception exception)
                {
                    broken.Add($"{key}: {exception.Message}");
                    break;
                }
            }
        }
        Assert.Empty(broken);
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void LanguageNamesItself(string code) => Assert.NotEqual(code, Table(code).Name);

    [Theory]
    [InlineData("ru", "ru")]
    [InlineData("RU", "ru")]
    [InlineData("ru-RU", "ru")]
    [InlineData("en_US", "en")]
    public void For_FindsTheLanguage(string code, string expected) => Assert.Equal(expected, Texts.For(code)!.Language.Code);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("xx")]
    public void For_UnknownLanguage_IsNull(string? code) => Assert.Null(Texts.For(code));

    [Fact]
    public void UnknownKey_IsTheKey() => Assert.Equal("no.such.key", Texts.English.Get("no.such.key"));

    [Theory]
    [InlineData(10, "10 мин")]
    [InlineData(60, "1 ч")]
    [InlineData(90, "1 ч 30 мин")]
    [InlineData(1440, "1 д")]
    [InlineData(1620, "1 д 3 ч")]
    [InlineData(0, "0 мин")]
    public void Duration_Russian(int minutes, string expected) =>
        Assert.Equal(expected, Texts.For("ru")!.Duration(TimeSpan.FromMinutes(minutes)));

    [Theory]
    [InlineData(90, "1 h 30 min")]
    [InlineData(1620, "1 d 3 h")]
    public void Duration_English(int minutes, string expected) =>
        Assert.Equal(expected, Texts.English.Duration(TimeSpan.FromMinutes(minutes)));

    [Theory]
    [InlineData("""{ "a": "Text" }""", "@@locale")]
    [InlineData("""{ "@@locale": "xx", "a": "One", "a": "Two" }""", "twice")]
    [InlineData("""{ "@@locale": "xx", "a": 5 }""", "string")]
    [InlineData("""[]""", "object")]
    [InlineData("""{""", "JSON")]
    public void BrokenFile_IsRefused(string json, string message) =>
        Assert.Contains(message, Assert.Throws<InvalidDataException>(() => Load(json)).Message);

    static StringTable Table(string code) => Texts.Languages.Single(language => language.Code == code);

    static StringTable Load(string json) => StringTable.Load(new MemoryStream(Encoding.UTF8.GetBytes(json)), "test.arb");

    // The names of {name} and {name, plural, ...}, not the words inside the plural forms
    static HashSet<string> Placeholders(string text) =>
        Placeholder().Matches(text).Select(match => match.Groups[1].Value).ToHashSet();

    [GeneratedRegex(@"\{\s*([A-Za-z_][A-Za-z0-9_]*)\s*[,}]")]
    private static partial Regex Placeholder();
}
