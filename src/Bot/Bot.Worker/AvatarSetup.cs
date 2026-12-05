using Bot.Core.Profile;
using Client.Application.Coordinator;
using Client.Images;
using Microsoft.Extensions.Options;

namespace Bot.Worker;

/// <summary>Puts the avatar of <see cref="AvatarOptions"/> on the profile of the bot after it logs in.</summary>
sealed class AvatarSetup(IOptions<BotOptions> botOptions, IHostEnvironment environment, ILogger<AvatarSetup> logger)
{
    /// <summary>A missing file or a refusal is logged; the bot goes on without the avatar.</summary>
    public async Task ApplyAsync(ICoordinatorSession session, CancellationToken cancellationToken)
    {
        var options = botOptions.Value.Avatar;
        var configured = !string.IsNullOrWhiteSpace(options.Path);
        var hasAvatar = !string.IsNullOrEmpty(session.GetCurrentUser().AvatarUrl);
        if (!AvatarPolicy.ShouldSet(configured, hasAvatar, options.Force))
        {
            if (configured)
                logger.LogDebug("The profile has an avatar already; Bot:Avatar:Force replaces it");
            return;
        }

        var path = Path.GetFullPath(options.Path!, environment.ContentRootPath);
        if (!File.Exists(path))
        {
            logger.LogWarning("Avatar not set: no file {Path}", path);
            return;
        }

        try
        {
            var (avatar, rejection) = await SkiaAvatars.PrepareAsync(() => Task.FromResult<Stream>(File.OpenRead(path)));
            if (avatar == null)
            {
                logger.LogWarning("Avatar not set: {Path} is refused ({Rejection})", path, rejection);
                return;
            }

            var result = await session.SetAvatar(avatar.Content, avatar.MimeType, cancellationToken);
            if (result.IsSuccess)
                logger.LogInformation("Avatar set from {Path}", path);
            else
                logger.LogWarning("Avatar not set: the server refused it ({Error})", result.Error);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Avatar not set from {Path}", path);
        }
    }
}
