# Bot development

Requirements: .NET SDK 10, Docker for the image.

```sh
src/Scripts/bash/build.sh     # the solution
src/Scripts/bash/test.sh      # every test project
src/Scripts/bash/run.sh       # the bot, configured by appsettings.json (see README.md)
src/Scripts/bash/publish.sh   # dist/FlowRateBot-<version>-linux-{x64,arm64}.tar.gz
```

The version is `<Version>` in `src/Bot/Bot.Worker/Bot.Worker.csproj`; raise it before a release. Releases are made
by the Release workflow (see [.github/CI-CD.md](.github/CI-CD.md)).

PowerShell versions of the scripts live in `src/Scripts/powershell`.

A local run against a test server: set `Server` in `src/Bot/Bot.Worker/appsettings.json`, keep the login code in
user secrets, out of the repository, then run:

```sh
cd src/Bot/Bot.Worker && dotnet user-secrets set Bot:LoginCode <login code>
src/Scripts/bash/run.sh
```

The device is saved in `src/Bot/Bot.Worker/data/`, ignored by git and kept out of builds, archives and images: it
holds the device and its key. In development (`DOTNET_ENVIRONMENT=Development`, set by `run.sh` and the IDE)
relative paths start from the project folder; published, from the folder of the executable.

Layout:

- `src/Bot/Bot.Localization` — the texts in each language (`Languages/*.arb`), as in the client, tested by `Bot.Localization.Tests`.
- `src/Bot/Bot.Core` — the commands and their replies, whether to set the avatar, the moderation decisions, free of the FlowRate client, tested by `Bot.Core.Tests`.
- `src/Bot/Bot.Ai` — the connection to the AI model of the moderation (OpenAI-compatible HTTP, the verdict of a guard model, the pause of a failing model), tested by `Bot.Ai.Tests` without a model.
- `src/Bot/Bot.Worker` — the host: connects with `FlowRate.Client.Hosting`, routes chat messages to `Bot.Core`;
  its `Dockerfile` makes the image.

## FlowRate packages

The bot takes the `FlowRate.*` packages from nuget.org, at the version in `Bot.Worker.csproj`. To build against
unpublished changes of the client, pack them in FlowRate-Client (see its DEVELOPMENT.md) and add the output
folder as a local feed:

```sh
dotnet nuget add source <folder> --name flowrate-local
```
