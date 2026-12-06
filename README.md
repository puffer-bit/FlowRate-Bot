> [!WARNING]
> FlowRate Bot is still under development. Bugs, incomplete features, and breaking changes may occur.

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/AppIcons/RobotHead/svg/wordmark-on-dark.svg">
    <source media="(prefers-color-scheme: light)" srcset="assets/AppIcons/RobotHead/svg/wordmark-on-light.svg">
    <img src="assets/AppIcons/RobotHead/svg/wordmark-on-light.svg" alt="FlowRate Bot" width="720">
  </picture>
</p>

# FlowRate Bot

A bot for a self-hosted FlowRate server. It logs in as a bot account, answers commands in any chat it can see
and moderates the server channels. It is built on the [FlowRate client libraries](https://www.nuget.org/packages/FlowRate.Client.Hosting)
(`FlowRate.Client.Hosting`).

## Commands

| Command | Reply |
|---|---|
| `/help` | The list of commands |
| `/ping` | `pong` |
| `/version` | `FlowRate Bot <version>` |
| `/rules` | What the moderation does: deletion and the freeze ladder of `Moderation`; in a chat it does not watch (a direct chat, a group, a channel outside `Moderation:Chats`), that the chat is not moderated; or that it is off |
| `/play <file\|link>` | Joins the voice channel of whoever asked and plays a file of `Music:Directory` (by its name there) or, with `Music:AllowLinks`, an http(s) link; a link of YouTube or VK goes through yt-dlp with `Music:YtDlp:Enabled`. Leaves when it ends. Another `/play` replaces the track. Alone, lists the files |
| `/stop` | Stops the music and leaves the voice channel |

The replies and the warnings of the moderation are in the language of `Bot:Language`, one for the whole bot. The
languages are the ARB files of `src/Bot/Bot.Localization/Languages`, as in the client: English and Russian.

## Links of YouTube and VK

A link of YouTube or of a VK video is a page, not a sound, so GStreamer cannot play it as it is. With
`Music:YtDlp:Enabled`, `/play` asks [yt-dlp](https://github.com/yt-dlp/yt-dlp) first what the link is (its title and
length; a live stream or a video longer than `Music:YtDlp:MaxDurationMinutes` is refused before the bot joins the
channel), then has yt-dlp download its sound and plays it as it comes. Nothing is written to the disk. One video per
`/play`: the playlist of a link is ignored. VK music (`vk.com/audio`) is not supported by yt-dlp.

yt-dlp does both the reading of the page and the download, through `Music:YtDlp:Proxy` when set: the sites tie the
address of the sound to the address that asked for it, so both go the same way.

The Docker image holds yt-dlp and [Deno](https://deno.com), which yt-dlp needs for YouTube. For the archive of
`publish.sh`, install both on the machine and put them in `PATH`. The sites change often and yt-dlp follows them: when
links that played stop playing, a newer image (or `yt-dlp -U`) is the fix.

## Moderation

When a message in a server channel holds a word of the list, the bot:

1. deletes the message (`Moderation:DeleteMessage`);
2. freezes the author: they can read but not write. The freeze grows with each violation within the window: by
   default 10 minutes for the first one in 24 hours, 60 for the second, 1440 for the third and each one after;
3. warns them in the chat and in a direct message, each turned on and off on its own.

Edited messages are checked too. Messages sent while the author is frozen for an earlier one are deleted but not
counted, so a burst of messages is one freeze. A freeze lifted early by hand, or one the bot could not apply, does
not hold back the count: the next violation takes the next step. A longer freeze already in place is not shortened.
The violations are counted in memory: a restart forgets them.

Direct chats and groups are never moderated. The bot needs a role with **Manage messages** and **Ban members**
placed above the roles of the users it moderates; without a permission, that step is skipped and logged. At start
the bot logs each server channel with its id and whether it is moderated, for `Moderation:Chats`.

### The list of words

`Moderation:WordsFile`, UTF-8, one word a line; empty lines and lines starting with `#` are skipped. The file is
read at start: restart the bot after a change.

```text
# whole words: stupid, STUPID, stuuupid, s t u p i d, s.t.u.p.i.d; not stupidity
stupid
# a word ending with * matches every word starting with it: idiots, idiotic
idiot*
```

Case and ё/е do not matter, nor do Latin letters and digits that look like Cyrillic ones (`a`, `o`, `p`, `0`,
`3`...), repeated letters and letters spaced out one by one.

## Running

1. Add a bot account in the control panel of the server and take its login code.
2. Give the bot a role with permission to write in the chats it should answer in, and for moderation **Manage
   messages** and **Ban members**, placed above the roles of the users it moderates.
3. Run it in Docker or from the Linux archive. Both are on the
   [releases page](https://github.com/puffer-bit/FlowRate-Bot/releases), for x64 and arm64.

The login code is needed on the first start only. The device it adds is saved (the `bot-data` volume, the `data`
folder of the archive) and used from then on, so the code can then be removed. Whoever reads the saved device may
log in as the bot.

### Docker

`.env` holds the settings usually changed for a deployment, and `docker-compose.yml` maps them onto the keys of
`appsettings.json` built into the image; every other key keeps its value from there (see [Configuration](#configuration)).
The login code stays in `.env`, out of the repository and the image.

Copy `.env.example` to `.env` next to `docker-compose.yml`, set `SERVER_HOST` and `BOT_LOGIN_CODE`, then:

```sh
docker compose up -d                # the image of ghcr.io/puffer-bit/flowrate-bot (BOT_VERSION in .env)
docker compose up -d --build        # or built from the sources
```

### Linux

`FlowRateBot-<version>-linux-<arch>.tar.gz` holds a `FlowRateBot` folder: the executable, self-contained (no .NET
needed), with `appsettings.json` and `moderation-words.txt` next to it. The avatar needs fontconfig and FreeType
(`libfontconfig1`, `libfreetype6` on Debian and Ubuntu).

```sh
tar -xzf FlowRateBot-0.1.1-linux-x64.tar.gz
cd FlowRateBot
# set Server:Host in appsettings.json, then once with the login code:
./FlowRateBot --Bot:LoginCode=<login code>
./FlowRateBot
```

Relative paths in the settings (`data`, the avatar, the words) are taken from the folder of the executable, wherever
it is started from.

## Configuration

The settings are in `appsettings.json` (`src/Bot/Bot.Worker/appsettings.json` in the sources, next to the executable in the archive):

```json
{
  "Server": { "Host": "127.0.0.1", "Port": 26666 },
  "Bot": {
    "DeviceName": "FlowRate Bot",
    "Language": "ru",
    "LoginCode": null,
    "Avatar": { "Path": "avatar.png", "Force": false }
  },
  "Moderation": {
    "Enabled": true,
    "WordsFile": "moderation-words.txt",
    "Chats": { "Mode": "Exclude", "Ids": [12, 40] },
    "DeleteMessage": true,
    "FreezeMinutes": [10, 60, 1440],
    "StrikeWindowHours": 24,
    "ExemptUserIds": [],
    "Notify": {
      "Chat": true,
      "Direct": true,
      "ChatText": "",
      "DirectText": "",
      "TimeZone": "Europe/Moscow"
    }
  },
  "Storage": { "Directory": "data" }
}
```

| Key | Default | Meaning |
|---|---|---|
| `Server:Host` | `127.0.0.1` | The address of the server, without scheme or port. |
| `Server:Port` | `26666` | The port of the server. |
| `Bot:DeviceName` | `FlowRate Bot` | The name of the device the bot adds to its account. |
| `Bot:Language` | `en` (`ru` in `appsettings.json`) | The language of the replies and warnings: `en` or `ru`. Another one stops the bot at start. |
| `Bot:LoginCode` | — | The login code of the bot, for the first start. Keep it out of the repository: user secrets or the environment. |
| `Bot:Avatar:Path` | — | An image (PNG, JPEG, WebP, an animated GIF) put on the profile at login, relative to the folder of the bot or absolute. Empty leaves the avatar on the server as it is. |
| `Bot:Avatar:Force` | `false` | `false` sets the avatar only when the profile has none, so one changed in the client stays; `true` replaces any avatar on the server at every login. |
| `Moderation:Enabled` | `false` | Turns moderation on. |
| `Moderation:WordsFile` | — | The list of words, relative to the folder of the bot or absolute. Required with moderation on. |
| `Moderation:Chats:Mode` | `All` | `All` moderates every server channel, `Include` only the ones in `Ids`, `Exclude` all but them. |
| `Moderation:Chats:Ids` | — | Channel ids, as the bot logs them at start. Required with `Include`. |
| `Moderation:DeleteMessage` | `true` | Whether the message is deleted; the author is frozen either way. |
| `Moderation:FreezeMinutes` | — | The freeze for the 1st, 2nd, ... violation within the window; the last one repeats. Required with moderation on. |
| `Moderation:StrikeWindowHours` | `24` | Violations older than this are not counted. |
| `Moderation:ExemptUserIds` | — | Users never moderated. |
| `Moderation:Notify:Chat` | `true` | A warning in the chat of the violation. |
| `Moderation:Notify:Direct` | `true` | A warning in a direct message to the author. |
| `Moderation:Notify:ChatText`, `DirectText` | the ones of `Bot:Language` | Your own warnings, in place of the ones of the language, with `{user}`, `{chat}`, `{duration}`, `{until}` and `{strike}`. In `ChatText`, `{user}` is a mention of the author; in `DirectText`, their name. The word itself is never shown. |
| `Moderation:Notify:TimeZone` | the machine's | The zone of `{until}`, as `Europe/Moscow`; the container runs in UTC. |
| `Music:Enabled` | `false` | Turns `/play` and `/stop` on. The bot needs the right to join and speak in the voice channels. |
| `Music:Directory` | `songs` | The folder `/play` takes files from, relative to the folder of the bot or absolute; nothing outside it is played. Whatever GStreamer decodes: mp3, ogg, flac, wav, the sound of a video. |
| `Music:AllowLinks` | `false` | Whether `/play` also takes http and https links, such as a radio stream. |
| `Music:Volume` | `1` | The gain of the music, `0`–`2`. |
| `Music:UseInstalledGStreamer` | `false` | Decode with the GStreamer of the system instead of the runtime of the client the build puts next to the bot (linux-x64 and osx-arm64). |
| `Music:YtDlp:Enabled` | `false` | Plays links of the sites of `Music:YtDlp:Hosts` through yt-dlp: they are pages, not sounds. Needs `Music:AllowLinks`. See [Links of YouTube and VK](#links-of-youtube-and-vk). |
| `Music:YtDlp:Path` | `yt-dlp` | The yt-dlp program: a path, or a name looked up in `PATH`. |
| `Music:YtDlp:Hosts` | `youtube.com`, `youtu.be`, `vk.com`, `vk.ru`, `vkvideo.ru` | The sites whose links go through yt-dlp, each with its subdomains (`music.youtube.com`, `m.vk.com`). |
| `Music:YtDlp:TimeoutSeconds` | `20` | How long yt-dlp may take to tell what a link is, `1`–`300`. |
| `Music:YtDlp:MaxDurationMinutes` | `30` | Longer videos are refused; `0` takes any length. Live streams are always refused. |
| `Music:YtDlp:Proxy` | none | The proxy of yt-dlp, for both the page and the sound: `http://`, `https://` or `socks5://`, with `user:password@` when needed. Keep it out of `appsettings.json` in the repository: user secrets locally, `MUSIC_YTDLP_PROXY` in Docker. |
| `Music:YtDlp:CookiesFile` | none | A `cookies.txt` (Netscape format) of an account, for videos behind a login or when the site takes the server for a bot. |
| `Storage:Directory` | `data` (`/data` in the image) | Where the device and the trusted certificates are kept. Empty keeps them in memory, and each start adds a new device. |

A still image is cut square from its middle and sent as a 256 px WebP, as the client does; an animation goes as it
is, within the size the server takes. A missing or refused file is logged, and the bot goes on without it. In
Docker, mount the file (see the commented volume in `docker-compose.yml`) and set `BOT_AVATAR_PATH` in `.env`.

In Docker, moderation is turned on by `MODERATION_ENABLED=true` in `.env`; to use your own list, mount it (see the
commented volume in `docker-compose.yml`) and set `MODERATION_WORDS_FILE`.

Any key can be overridden by an environment variable, `Section__Key` (`Server__Host`), or a command-line argument,
`--Section:Key=value`; a list takes an index, `Moderation__Chats__Ids__0=12`. In Docker, `docker-compose.yml` maps the variables of `.env` onto them. Invalid values stop
the bot at start with the key that is wrong.

The certificate of the server is trusted on first use: a self-signed one is accepted the first time, and a
different one later is refused.

When the client gives up (the server is turned off, the bot is banned, its device is ended), the bot exits and
`restart: unless-stopped` starts it again.

For building and running from source, see [DEVELOPMENT.md](DEVELOPMENT.md).

## License

FlowRate Bot is licensed under the [GNU Affero General Public License v3.0](LICENSE). Contributions require the
[contributor license agreement](CLA.md); see [CONTRIBUTING.md](CONTRIBUTING.md) for how to make one, and
[SECURITY.md](SECURITY.md) to report a vulnerability.
