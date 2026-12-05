using System.Text;

namespace Bot.Core.Moderation;

/// <summary>
/// Brings a text and the words of the list to one form, so that common disguises match: case, ё, Latin letters and
/// digits that look like Cyrillic ones, repeated letters, and letters spaced out one by one.
/// </summary>
public static class TextNormalizer
{
    // Latin letters and digits that pass for Cyrillic ones; applied to both sides, so Latin words still match each other
    static readonly Dictionary<char, char> Lookalikes = new()
    {
        ['a'] = 'а', ['b'] = 'в', ['c'] = 'с', ['e'] = 'е', ['h'] = 'н', ['k'] = 'к', ['m'] = 'м', ['o'] = 'о',
        ['p'] = 'р', ['t'] = 'т', ['x'] = 'х', ['y'] = 'у', ['ё'] = 'е',
        ['0'] = 'о', ['3'] = 'з', ['4'] = 'ч', ['6'] = 'б', ['@'] = 'а', ['$'] = 'с'
    };

    /// <summary>The words of the text in normalized form, in order.</summary>
    public static IReadOnlyList<NormalizedWord> Words(string text)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        foreach (var raw in text)
        {
            var c = Map(char.ToLowerInvariant(raw));
            if (char.IsLetter(c))
            {
                // Repeated letters count once: "дууурак" is "дурак"
                if (current.Length == 0 || current[^1] != c)
                    current.Append(c);
            }
            else if (current.Length > 0)
            {
                tokens.Add(current.ToString());
                current.Clear();
            }
        }
        if (current.Length > 0)
            tokens.Add(current.ToString());

        return JoinSpacedLetters(tokens);
    }

    /// <summary>One word of the list in normalized form; null when no letter of it is left.</summary>
    public static string? Word(string word)
    {
        var words = Words(word);
        return words.Count == 0 ? null : string.Concat(words.Select(w => w.Text));
    }

    static char Map(char c) => Lookalikes.TryGetValue(c, out var mapped) ? mapped : c;

    // "д у р а к" and "д.у.р.а.к" become one spaced word: a run of single letters, joined
    static List<NormalizedWord> JoinSpacedLetters(List<string> tokens)
    {
        var result = new List<NormalizedWord>(tokens.Count);
        var run = new StringBuilder();
        var runLength = 0;
        foreach (var token in tokens)
        {
            if (token.Length == 1)
            {
                if (run.Length == 0 || run[^1] != token[0])
                    run.Append(token);
                runLength++;
                continue;
            }
            Flush();
            result.Add(new NormalizedWord(token, IsSpaced: false));
        }
        Flush();
        return result;

        void Flush()
        {
            if (runLength > 0)
                result.Add(new NormalizedWord(run.ToString(), IsSpaced: runLength > 1));
            run.Clear();
            runLength = 0;
        }
    }
}

/// <summary>
/// A word of a text after <see cref="TextNormalizer"/>. A spaced word is a run of single letters joined together
/// ("я д у р а к" gives "ядурак"): its word boundaries are lost, so a word of the list may sit anywhere in it.
/// </summary>
public readonly record struct NormalizedWord(string Text, bool IsSpaced);
