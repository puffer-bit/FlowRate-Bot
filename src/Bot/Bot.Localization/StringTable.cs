using System.Globalization;
using System.Text.Json;
using Jeffijoe.MessageFormat;

namespace Bot.Localization;

/// <summary>
/// The texts of one language, read from an ARB file, as in the client: a JSON object of keys and texts, where the
/// names that start with <c>@</c> describe a text for translators and are not texts themselves. A text is an ICU
/// message: <c>{name}</c> is replaced by an argument, <c>{count, plural, one{...} other{...}}</c> picks a form by the
/// rules of the language.
/// </summary>
public sealed class StringTable
{
    const string LocaleProperty = "@@locale";
    const string NameKey = "language.name";

    readonly Dictionary<string, string> _texts;
    readonly MessageFormatter _formatter;

    StringTable(string code, Dictionary<string, string> texts)
    {
        Code = code;
        _texts = texts;
        _formatter = new MessageFormatter(useCache: true, culture: FindCulture(code));
    }

    /// <summary>The code of the language as its file names it: "en", "ru".</summary>
    public string Code { get; }

    /// <summary>The name of the language in the language itself.</summary>
    public string Name => Find(NameKey) ?? Code;

    public IReadOnlyCollection<string> Keys => _texts.Keys;

    /// <returns>The text as written in the file, or null when this language has no text for the key.</returns>
    public string? Find(string key) => _texts.GetValueOrDefault(key);

    /// <summary>Puts the arguments into a text of this language, plural forms by the rules of this language.</summary>
    /// <exception cref="Exception">The text is not a valid message, or it names an argument that is not given.</exception>
    public string Format(string text, IReadOnlyDictionary<string, object?> arguments)
    {
        // The formatter caches parsed messages and is not thread safe
        lock (_formatter)
            return _formatter.FormatMessage(text, arguments);
    }

    /// <exception cref="InvalidDataException">The file is not an ARB file: the message tells what is wrong.</exception>
    public static StringTable Load(Stream stream, string source)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(stream, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{source} is not valid JSON: {exception.Message}", exception);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"{source} must be a JSON object of keys and texts");

            string? code = null;
            var texts = new Dictionary<string, string>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Name == LocaleProperty)
                {
                    code = property.Value.GetString();
                    continue;
                }

                // "@key" describes the text of "key", "@@name" the file
                if (property.Name.StartsWith('@'))
                    continue;

                if (property.Value.ValueKind != JsonValueKind.String)
                    throw new InvalidDataException($"{source}: the text of \"{property.Name}\" must be a string");

                // JSON allows a name twice and keeps the last one, which hides a mistake
                if (!texts.TryAdd(property.Name, property.Value.GetString()!))
                    throw new InvalidDataException($"{source}: \"{property.Name}\" is defined twice");
            }

            if (string.IsNullOrWhiteSpace(code))
                throw new InvalidDataException($"{source} has no \"{LocaleProperty}\"");

            return new StringTable(code, texts);
        }
    }

    // The culture only names the language for the plural rules
    static CultureInfo FindCulture(string code)
    {
        try
        {
            return new CultureInfo(code);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }
}
