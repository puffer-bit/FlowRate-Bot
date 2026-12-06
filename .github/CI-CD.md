# CI/CD conventions

The client, server and bot use the same workflow structure and access policy. Keep their common sections and
`.github/scripts/test-dotnet.sh` aligned when updating CI. Platform-specific build and publication steps
remain in their respective repositories.

| Workflow | Triggers | Purpose |
|---|---|---|
| Tests | Every push and pull request, manual, reusable call | Validate the code; also required before Release builds |
| CodeQL | Push and pull request to `main` or `*/main`, weekly, manual | Scan sources and workflows without building |
| Build | Manual, reusable call from Release | Package the application and upload artifacts |
| Release | Manual | Run Tests, build, then publish a release; defaults to pre-release |

Tests and CodeQL cancel superseded runs for the same workflow and ref. Build queues runs for that workflow
and ref; Release serializes publication across branches. Including the caller workflow in reusable workflow
concurrency groups keeps a manual run separate from a Release run.

Workflows default to `contents: read`. Publication jobs request write access only where needed. Bash is the
default run shell; Windows packaging explicitly uses PowerShell. The shared .NET test runner uses Release
configuration, writes TRX results and a run summary, continues through project failures, and returns failure
if any test command fails. Failed jobs upload available test results.

## Repository settings

These settings are managed in GitHub, separately from workflow YAML:

- Actions enabled, all actions allowed, mandatory action SHA pinning disabled.
- Default workflow token permissions: read; Actions cannot approve pull request reviews.
- Fork pull request approval: **all external contributors** require approval by someone with write access.
- Manual runs require write access, which collaborators have. Release therefore runs its Tag job in the
  environment `release`: deployment branches `main` and `*/main`, approval by `puffer-bit` required.
- Ruleset `main` covers the default branch and every `*/main`: no deletion or force push; a pull request with one
  approval, dismissed by a new push, the last push approved by someone else, conversations resolved; required checks
  `Tests`, `Docker image` and `CLA`. Admins can bypass; required check names follow each repository's actual jobs.
- Ruleset `release tags` covers `v*`: only admins move or delete them. Creation stays open, as a personal
  repository cannot let the release workflow bypass a ruleset; publishing is held by the environment instead.
- `.github/CODEOWNERS` requests the review of `puffer-bit`; merged branches are deleted; private vulnerability
  reporting is on.

## Bot-specific behavior

Tests validate the .NET solution with .NET SDK 10.0.x and build the Docker image from `docker-compose.yml`.
CodeQL scans C# and the workflows. The version is `<Version>` of `src/Bot/Bot.Worker/Bot.Worker.csproj`.

Build publishes `FlowRateBot-<version>-linux-{x64,arm64}.tar.gz` with `src/Scripts/bash/publish.sh`
(self-contained, not AOT, started with `./FlowRateBot`) and builds the Docker image for linux/amd64 and
linux/arm64 on an x64 runner: the Dockerfile publishes across architectures, so only package installation in the
runtime stage runs under QEMU. Release validates the version, pushes the image to
`ghcr.io/puffer-bit/flowrate-bot:<version>` (and `latest` for a stable release), and attaches the archives to the
GitHub release.
