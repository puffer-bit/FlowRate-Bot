# FlowRate Bot

FlowRate Bot is a bot for self-hosted FlowRate servers, built with .NET 10 on the `FlowRate.*` client packages from
nuget.org. The main solution is `src/FlowRateBot.sln`.

## Project conventions

- Write all project documentation in English, including instruction files and code comments.
- Follow the naming, formatting, and implementation patterns of the surrounding code.
- Keep documentation consistent with implemented behavior.
- Keep changes focused on the requested behavior and preserve unrelated work.

## Architecture

Project paths in this table are relative to `src/`.

| Layer | Projects | Responsibility |
|---|---|---|
| Domain | `Bot/Bot.Core` | Commands and their replies, the avatar policy, moderation decisions (`Moderation/`: word list and text normalization, chat scope, strikes, freeze ladder, warning text). No reference to the FlowRate packages, so it is tested without a server. |
| Localization | `Bot/Bot.Localization` | The texts the bot writes in chats: `Languages/*.arb`, one file per language, ICU messages, as in the client (`Texts`, `StringTable`). Referenced by `Bot.Core`. |
| Host | `Bot/Bot.Worker` | Generic Host worker: settings from `appsettings.json` (`ServerOptions`, `BotOptions`, `StorageOptions`), the FlowRate client, the avatar at login (`AvatarSetup`, `FlowRate.Client.Images`), routing chat messages to `Bot.Core`, moderation actions (`Moderation/ModerationService`: delete, freeze, warn), the music of /play and /stop (`Music/MusicService`: `FlowRate.Client.Hybrid` voice from PCM, `AudioPlayer` of `FlowRate.Client.GStreamer`; links of YouTube and VK through yt-dlp, `Music/YtDlp`, its sound decoded as it downloads by `Music/StreamPlayer`), the Docker image with yt-dlp and Deno. |
| Tests | `Bot/Bot.Core.Tests`, `Bot/Bot.Localization.Tests` | xUnit tests of `Bot.Core` and of `Bot.Localization` (the language files themselves). |

## Rules

- Settings go through `appsettings.json` and typed options validated at start; a new setting gets a key there, not a raw environment variable.
- The bot keeps its device and key in `Storage:Directory` (a volume in Docker), never in the repository or the image. The login code stays out of `appsettings.json` in the repository: user secrets locally, the environment in Docker.
- Chat events are raised on the socket thread: a handler starts its work and returns, and the started task catches and logs its own exceptions.
- The bot ships as the Docker image and as the self-contained Linux archive (not AOT) of `publish.sh`; the assembly and the executable are `FlowRateBot`. `data/` of a local run never goes into a build output.
- The version is `<Version>` of `Bot.Worker.csproj` (semantic, `0.1.1`): the FlowRate client reports it to the server, and the bot logs it at start. Raise it with each release.
- When the client stops, the bot exits; restarting is the job of the container.
- Moderation decides in `Bot.Core` (`ModerationPolicy`, time passed in) and acts in `Bot.Worker`. It covers server channels only. Its state is in memory; anything to keep across restarts needs storage first.
- yt-dlp runs as a process with the link as one argument after `--`, never through a shell. It does all the network work of a link (the page and the sound, through `Music:YtDlp:Proxy`); GStreamer only decodes what it hands over.
- The forbidden words come from the file of `Moderation:WordsFile` only, and the word is never repeated in a warning.

## Validation

```sh
src/Scripts/bash/build.sh
src/Scripts/bash/test.sh
```
