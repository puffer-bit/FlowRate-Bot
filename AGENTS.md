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
| Domain | `Bot/Bot.Core` | Commands and their replies (`/ai` included), the avatar policy, moderation decisions (`Moderation/`: word list and text normalization, chat scope, strikes, freeze ladder, warning text, violations and `IMessageClassifier`, the lines of the channel of the moderators). No reference to the FlowRate packages, so it is tested without a server. |
| AI | `Bot/Bot.Ai` | Reaching the model of `Moderation:Ai`, behind `IMessageClassifier`: the OpenAI-compatible HTTP client (`OpenAiCompatibleClassifier`, `AiConnection`), the verdict of a guard model (`GuardVerdict`), and `ResilientClassifier`: never throws, leaves a failing model alone for a pause (`CircuitBreaker`), counts its answers. References `Bot.Core` only: no FlowRate packages, no settings binding. |
| Localization | `Bot/Bot.Localization` | The texts the bot writes in chats: `Languages/*.arb`, one file per language, ICU messages, as in the client (`Texts`, `StringTable`). Referenced by `Bot.Core`. |
| Host | `Bot/Bot.Worker` | Generic Host worker: settings from `appsettings.json` (`ServerOptions`, `BotOptions`, `StorageOptions`), the FlowRate client, the avatar at login (`AvatarSetup`, `FlowRate.Client.Images`), routing chat messages to `Bot.Core`, moderation actions (`Moderation/ModerationService`: delete, freeze, warn, report; the queue of the model), `Moderation:Ai` mapped onto `Bot.Ai`, the Docker image. |
| Tests | `Bot/Bot.Core.Tests`, `Bot/Bot.Ai.Tests`, `Bot/Bot.Localization.Tests` | xUnit tests of `Bot.Core`, of `Bot.Ai` (HTTP through a fake handler, no model needed) and of `Bot.Localization` (the language files themselves). |

## Rules

- Settings go through `appsettings.json` and typed options validated at start; a new setting gets a key there, not a raw environment variable.
- The bot keeps its device and key in `Storage:Directory` (a volume in Docker), never in the repository or the image. The login code stays out of `appsettings.json` in the repository: user secrets locally, the environment in Docker.
- Chat events are raised on the socket thread: a handler starts its work and returns, and the started task catches and logs its own exceptions.
- The bot ships as the Docker image and as the self-contained Linux archive (not AOT) of `publish.sh`; the assembly and the executable are `FlowRateBot`. `data/` of a local run never goes into a build output.
- The version is `<Version>` of `Bot.Worker.csproj` (semantic, `0.1.1`): the FlowRate client reports it to the server, and the bot logs it at start. Raise it with each release.
- When the client stops, the bot exits; restarting is the job of the container.
- Moderation decides in `Bot.Core` (`ModerationPolicy`, time passed in) on a `Violation`, whatever found it, and acts in `Bot.Worker`. It covers server channels only. Its state is in memory; anything to keep across restarts needs storage first.
- The forbidden words come from the file of `Moderation:WordsFile` only, and the word is never repeated in a warning or in the channel of the moderators: only its kind is.
- The AI model never runs in the bot: it is reached over HTTP (`Moderation:Ai`), by `Bot.Ai` only; a new provider is a new `IMessageClassifier` there. It only adds to the list of words: a model that fails, times out or answers in another format leaves the message to the list (fail-open), and the user's text never reaches anything but the verdict parser.

## Validation

```sh
src/Scripts/bash/build.sh
src/Scripts/bash/test.sh
```
