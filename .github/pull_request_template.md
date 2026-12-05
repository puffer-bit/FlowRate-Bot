## What

<!-- What the change does, and the issue it closes: Closes #123 -->

## Why

<!-- The problem it solves, or the reason for the approach -->

## How it was checked

<!-- Tests added, and what you ran by hand against a server -->

## Checklist

- [ ] The pull request goes into `<version>/main`, from a `<version>/<name>` branch
- [ ] `src/Scripts/bash/build.sh` and `src/Scripts/bash/test.sh` pass
- [ ] Tests cover the change
- [ ] README.md and the other documents match the new behavior
- [ ] New chat texts are in every language of `Bot.Localization/Languages`
- [ ] Moderation and AI moderation stay off in the committed settings
- [ ] No login code, `data/`, `.env` or other secret in the diff
