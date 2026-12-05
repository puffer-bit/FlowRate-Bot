namespace Bot.Core.Moderation;

/// <summary>
/// The forbidden words, read from a file: one word a line, empty lines and lines starting with # skipped. A word
/// ending with * matches every word that starts with it ("дурак*" matches "дураки" and "дураков").
/// </summary>
public sealed class WordList
{
    readonly HashSet<string> _words = [];
    readonly List<string> _prefixes = [];
    readonly Dictionary<string, string> _originals = [];

    public int Count => _words.Count + _prefixes.Count;

    public static WordList Parse(IEnumerable<string> lines)
    {
        var list = new WordList();
        foreach (var line in lines)
        {
            var entry = line.Trim();
            if (entry.Length == 0 || entry.StartsWith('#'))
                continue;

            var isPrefix = entry.EndsWith('*');
            if (TextNormalizer.Word(entry.TrimEnd('*')) is not { } word)
                continue;

            if (isPrefix)
            {
                if (!list._prefixes.Contains(word))
                    list._prefixes.Add(word);
            }
            else
                list._words.Add(word);
            list._originals.TryAdd(word, entry);
        }
        return list;
    }

    /// <summary>The entry of the list the text breaks, as it is written in the file; null for a clean text.</summary>
    public string? Match(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || Count == 0)
            return null;

        foreach (var word in TextNormalizer.Words(text))
        {
            if (word.IsSpaced)
            {
                // Its boundaries are lost: an entry anywhere in it counts
                var found = _words.FirstOrDefault(w => word.Text.Contains(w, StringComparison.Ordinal))
                            ?? _prefixes.FirstOrDefault(p => word.Text.Contains(p, StringComparison.Ordinal));
                if (found != null)
                    return _originals[found];
                continue;
            }

            if (_words.Contains(word.Text))
                return _originals[word.Text];
            if (_prefixes.FirstOrDefault(p => word.Text.StartsWith(p, StringComparison.Ordinal)) is { } prefix)
                return _originals[prefix];
        }
        return null;
    }
}
