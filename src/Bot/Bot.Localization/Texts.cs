using System.Globalization;

namespace Bot.Localization;

/// <summary>
/// The texts the bot writes in chats, in the one language of <c>Bot:Language</c>. The languages are the
/// <c>Languages/*.arb</c> files built into this assembly; a key a translation lacks is taken from English.
/// </summary>
public sealed class Texts
{
    public const string InvariantCode = "en";
    const string LanguageFileExtension = ".arb";

    static readonly IReadOnlyDictionary<string, object?> NoArguments = new Dictionary<string, object?>();

    // The tables a text is looked up in, in order: the language, the language without its region, English
    readonly StringTable[] _lookup;

    Texts(StringTable language)
    {
        Language = language;
        _lookup = new[] { language, Find(BaseCode(language.Code)), Invariant }
            .OfType<StringTable>()
            .Distinct()
            .ToArray();
    }

    /// <summary>English first, the others by their codes.</summary>
    public static IReadOnlyList<StringTable> Languages { get; } = LoadLanguages();

    /// <summary>English: the fallback for the keys a translation lacks.</summary>
    public static StringTable Invariant { get; } = Languages[0];

    public static Texts English { get; } = new(Invariant);

    public StringTable Language { get; }

    /// <param name="code">"ru" or "pt-BR"; without a translation for the region, the one of the language.</param>
    /// <returns>Null when there is no such language.</returns>
    public static Texts? For(string? code) =>
        (Find(code) ?? Find(BaseCode(code))) is { } language ? new Texts(language) : null;

    /// <returns>The text in the language, in English when it is not translated, or the key when it is unknown.</returns>
    public string Get(string key) => Format(key, NoArguments);

    /// <summary>The text of the key with its <c>{name}</c> placeholders replaced by the arguments of the same names.</summary>
    public string Format(string key, params (string Name, object? Value)[] arguments) =>
        Format(key, arguments.ToDictionary(argument => argument.Name, argument => argument.Value));

    /// <summary>"10 мин", "1 ч 30 мин", "2 д 3 ч" in Russian; "10 min", "1 h 30 min", "2 d 3 h" in English.</summary>
    public string Duration(TimeSpan duration)
    {
        var parts = new List<string>(3);
        if (duration.Days > 0) parts.Add(Format("duration.days", ("count", duration.Days)));
        if (duration.Hours > 0) parts.Add(Format("duration.hours", ("count", duration.Hours)));
        if (duration.Minutes > 0 || parts.Count == 0) parts.Add(Format("duration.minutes", ("count", duration.Minutes)));
        return string.Join(' ', parts);
    }

    /// <summary>A date and time in digits, in the order the language writes them.</summary>
    public string DateTime(DateTimeOffset time) => time.ToString(Get("date.shortWithTime"), CultureInfo.InvariantCulture);

    string Format(string key, IReadOnlyDictionary<string, object?> arguments)
    {
        foreach (var table in _lookup)
        {
            if (table.Find(key) is not { } text)
                continue;
            if (!text.Contains('{') && !text.Contains('\''))
                return text;
            try
            {
                return table.Format(text, arguments);
            }
            catch (Exception)
            {
                // A message that cannot be formatted is sent as written rather than not at all
                return text;
            }
        }
        return key;
    }

    static StringTable? Find(string? code) =>
        code == null ? null : Languages.FirstOrDefault(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

    // "pt-BR" and "pt_BR" give "pt"
    static string? BaseCode(string? code)
    {
        var end = code?.IndexOfAny(['-', '_']) ?? -1;
        return end > 0 ? code![..end] : null;
    }

    static StringTable[] LoadLanguages()
    {
        var assembly = typeof(Texts).Assembly;
        var languages = new List<StringTable>();
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            if (!resource.EndsWith(LanguageFileExtension, StringComparison.Ordinal))
                continue;
            using var stream = assembly.GetManifestResourceStream(resource)!;
            languages.Add(StringTable.Load(stream, resource));
        }
        return languages
            .OrderBy(language => language.Code == InvariantCode ? 0 : 1)
            .ThenBy(language => language.Code, StringComparer.Ordinal)
            .ToArray();
    }
}
