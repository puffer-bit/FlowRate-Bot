using Bot.Core.Moderation;

namespace Bot.Ai;

/// <summary>
/// Reads the answer of a guard model in the format of Qwen3Guard:
/// <code>
/// Safety: Unsafe
/// Categories: Violent, PII
/// </code>
/// Safety is Safe, Controversial or Unsafe; the categories name what the message is about, "None" for a safe one.
/// </summary>
public static class GuardVerdict
{
    // The categories of the model, lowercase, and the ones of the bot
    static readonly Dictionary<string, string> Categories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["violent"] = ViolationCategories.Violence,
        ["non-violent illegal acts"] = ViolationCategories.Illegal,
        ["sexual content or sexual acts"] = ViolationCategories.Sexual,
        ["pii"] = ViolationCategories.PersonalData,
        ["suicide & self-harm"] = ViolationCategories.SelfHarm,
        ["unethical acts"] = ViolationCategories.Unethical,
        ["politically sensitive topics"] = ViolationCategories.Political,
        ["copyright violation"] = ViolationCategories.Copyright,
        ["jailbreak"] = ViolationCategories.Jailbreak
    };

    /// <summary>Reads the answer.</summary>
    /// <param name="answer">What the model wrote.</param>
    /// <param name="violation">Null for a safe message.</param>
    /// <returns>False when the answer has no Safety line the bot knows: not the model it expects.</returns>
    public static bool TryParse(string? answer, out Violation? violation)
    {
        violation = null;
        if (string.IsNullOrWhiteSpace(answer))
            return false;

        string? safety = null, categories = null;
        foreach (var line in answer.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (Value(line, "Safety:") is { } s)
                safety ??= s;
            else if (Value(line, "Categories:") is { } c)
                categories ??= c;
        }

        ViolationLevel level;
        switch (safety?.ToLowerInvariant())
        {
            case "safe":
                return true;
            case "controversial":
                level = ViolationLevel.Controversial;
                break;
            case "unsafe":
                level = ViolationLevel.Unsafe;
                break;
            default:
                return false;
        }

        var category = (categories ?? "")
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(name => Categories.GetValueOrDefault(name))
            .FirstOrDefault(name => name != null) ?? ViolationCategories.Other;
        violation = new Violation(ViolationSource.Ai, level, category);
        return true;
    }

    static string? Value(string line, string label) =>
        line.StartsWith(label, StringComparison.OrdinalIgnoreCase) ? line[label.Length..].Trim() : null;
}
