# Contributing to FlowRate Bot

Thank you for helping. Every change goes in through a pull request that the maintainer reviews and merges.

## Before you start

- For anything larger than a small fix, open an issue first, so the approach is agreed before the work.
- Read [DEVELOPMENT.md](DEVELOPMENT.md) to build and run the bot, and [AGENTS.md](AGENTS.md) for the architecture
  and the rules of the code.
- Contributions require the [contributor license agreement](CLA.md). You sign it once, by commenting on your pull
  request with:

  > I have read the CLA and I agree to it

  The `CLA` check of the pull request turns green when it is signed; `recheck` in a comment runs it again.

## Branches

| Branch | What it is |
|---|---|
| `main` | The released code. Only `<version>/main` branches are merged into it, by the maintainer. |
| `<version>/main` | The next release, such as `0.2.1/main`. Your pull request goes here. |
| `<version>/<name>` | Your work, from `<version>/main`: `0.2.1/word-list-reload`, `0.2.1/fix-avatar-gif`. |

Take the newest `<version>/main`; do not branch from `main` and do not name a branch `feature/...`.

```sh
git fetch origin
git switch -c 0.2.1/my-change origin/0.2.1/main
```

Collaborators push their branch to this repository; anyone else works in a fork and opens the pull request from it.
Keep the branch up to date by rebasing on `<version>/main` or merging it in; never force-push a branch someone else
works on.

## Making the change

- Keep it focused: one change per pull request, no unrelated reformatting.
- Follow the naming, formatting and patterns of the surrounding code. Documentation, comments and commit messages
  are in English.
- Add or update tests in the `*.Tests` project of the layer you change.
- Keep [README.md](README.md) and the other documents in line with what the code does.
- A text the bot writes in a chat goes in every language of `src/Bot/Bot.Localization/Languages`.

Run both before you push:

```sh
src/Scripts/bash/build.sh
src/Scripts/bash/test.sh
```

### Never commit

- **The login code, the `data/` folder, `.env`** or any other key or secret. The login code belongs in user secrets
  locally and in `.env` in Docker; the saved device lets anyone log in as the bot.
- **Moderation or AI moderation turned on** in `appsettings.json`, `appsettings.Development.json`, `.env.example` or
  `docker-compose.yml`. They stay off in the repository and are turned on in the configuration of a deployment. Turn
  them on locally for a test, then revert it before the commit.
- Mentions of AI assistants or code generators in commits, pull requests or code.

## Commits

- The subject says what the change does, in the imperative, up to about 72 characters: `Reload the word list on
  SIGHUP`, not `fixed stuff`.
- The body, when needed, says why, wrapped at 72 characters.
- One logical change per commit; fixups are squashed before the review.

## The pull request

1. Open it against `<version>/main` and fill in the template.
2. Sign the CLA if the check asks for it.
3. The required checks are `Tests`, `Docker image` and `CLA`. A first pull request from a fork waits until the
   maintainer starts its workflows.
4. The maintainer reviews it. Answer each comment and resolve the conversations; a new push asks for the review
   again.
5. The maintainer merges it, and the branch is deleted.

Releases are made by the maintainer only (see [.github/CI-CD.md](.github/CI-CD.md)).

## Security

Do not report a vulnerability in an issue: see [SECURITY.md](SECURITY.md).
