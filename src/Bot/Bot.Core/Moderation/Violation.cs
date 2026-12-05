namespace Bot.Core.Moderation;

/// <summary>What found the violation.</summary>
public enum ViolationSource
{
    /// <summary>The list of <c>Moderation:WordsFile</c>.</summary>
    Words,

    /// <summary>The model of <c>Moderation:Ai</c>.</summary>
    Ai
}

/// <summary>How sure the source is that the message breaks the rules.</summary>
public enum ViolationLevel
{
    /// <summary>It may break them: what to do is <see cref="ControversialAction"/>.</summary>
    Controversial,

    /// <summary>It breaks them: the message is deleted and its author frozen.</summary>
    Unsafe
}

/// <summary>What is done about a <see cref="ViolationLevel.Controversial"/> message. Its author is never frozen.</summary>
public enum ControversialAction
{
    /// <summary>Left alone.</summary>
    None,

    /// <summary>Reported in the channel of the moderators, left in the chat.</summary>
    Log,

    /// <summary>Deleted and reported, as <c>Moderation:DeleteMessage</c> allows; not counted as a strike.</summary>
    Delete
}

/// <summary>A message that breaks the rules, as one source sees it.</summary>
/// <param name="Reason">
/// For <see cref="ViolationSource.Words"/>, the entry of the list, for the log only: it is never written in a chat. For
/// <see cref="ViolationSource.Ai"/>, a category of <see cref="ViolationCategories"/>.
/// </param>
public sealed record Violation(ViolationSource Source, ViolationLevel Level, string Reason)
{
    public static Violation Word(string entry) => new(ViolationSource.Words, ViolationLevel.Unsafe, entry);

    /// <summary>The key of the text naming the reason in a chat: the word itself never is.</summary>
    public string ReasonKey => Source == ViolationSource.Words
        ? "moderation.reason.words"
        : "moderation.reason." + (ViolationCategories.All.Contains(Reason) ? Reason : ViolationCategories.Other);
}

/// <summary>The categories of an AI violation, each with the text "moderation.reason.&lt;category&gt;".</summary>
public static class ViolationCategories
{
    public const string Violence = "violence";
    public const string Illegal = "illegal";
    public const string Sexual = "sexual";
    public const string PersonalData = "personalData";
    public const string SelfHarm = "selfHarm";
    public const string Unethical = "unethical";
    public const string Political = "political";
    public const string Copyright = "copyright";
    public const string Jailbreak = "jailbreak";
    public const string Other = "other";

    public static IReadOnlySet<string> All { get; } = new HashSet<string>
    {
        Violence, Illegal, Sexual, PersonalData, SelfHarm, Unethical, Political, Copyright, Jailbreak, Other
    };
}
