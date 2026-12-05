namespace Bot.Core.Profile;

/// <summary>Whether the bot puts its configured avatar on its profile when it logs in.</summary>
public static class AvatarPolicy
{
    /// <param name="configured">An avatar file is set in the settings.</param>
    /// <param name="hasAvatar">The profile on the server has an avatar already.</param>
    /// <param name="force">Replace the avatar on the server even when there is one.</param>
    public static bool ShouldSet(bool configured, bool hasAvatar, bool force) =>
        configured && (force || !hasAvatar);
}
