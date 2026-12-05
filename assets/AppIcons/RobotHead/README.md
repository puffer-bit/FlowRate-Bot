# Selected FlowRate Bot identity assets

The selected bot identity: the robot head from the client's bot account icon (`Icons/Users/BotIcon.svg`: rounded square head, two round eyes, two antennae) wearing the FlowRate headphones, with accent color `#6C63FF`. The ear cups take the place of the side ears. The antennae keep the client icon's proportions: base at 30% and 70% of the head width, leaning 2 out for 3 up, and their weight relative to the head. They are a little longer than the client's so their tips clear the headband. The icon has no lettering or caption.

This kit matches the server rounded cube kit's 68-file inventory: 12 SVGs (including the preview), 48 PNGs (including Android launchers and the preview), two ICOs, four Android XML files, this README and the builder. It is saved for future integration; the bot avatar, the Docker image and packaging have not been connected to it.

## Files and uses

| Asset | Use |
| --- | --- |
| `svg/app-icon.svg` | White robot head and antennae with purple eyes and lavender headphones on a rounded purple tile |
| `svg/app-icon-square.svg` | Full square tile for consumers that apply their own mask |
| `svg/mark-purple.svg` | Transparent purple robot in headphones with white eyes |
| `svg/mark-white.svg`, `svg/mark-dark.svg` | Transparent monochrome versions with an outlined head for dark and light backgrounds |
| `svg/tray-purple.svg`, `svg/tray-white.svg`, `svg/tray-dark.svg` | The same robot with wider gaps and heavier lines for small sizes |
| `svg/favicon.svg` | White tray robot on a purple browser tile |
| `svg/wordmark-on-light.svg`, `svg/wordmark-on-dark.svg` | Horizontal logo with outlined FlowRate lettering and BOT below the name |
| `flowrate.ico` | Windows icon with 16, 24, 32, 48, 64, 128 and 256 px frames |
| `favicon.ico` | Browser favicon with 16, 32 and 48 px frames |
| `png/` | Raster exports matching the SVG artwork |
| `Android/` | Native launcher resources, supplied for parity with the client kit |
| `preview.svg`, `preview.png` | Comparison sheet on light and dark backgrounds |
| `build.py` | Self-contained local builder |

App PNG sizes: 16, 24, 32, 48, 64, 128, 256, 512 and 1024 px. Square app icon: 1024 px. Transparent marks: 64, 128, 256 and 512 px. Tray: 16, 20, 24, 32 and 48 px. Favicon: 16, 32 and 48 px. Horizontal logos: 1700 × 512 px.

Android resources include legacy launcher PNGs for mdpi through xxxhdpi, native adaptive foreground and background, and an inline monochrome vector for themed icons. They are not linked to any project. The square app SVG is an ordinary square export, not an Android adaptive resource.

All SVGs use explicit colors and self-contained paths. Lettering is outlined. Every SVG is exported as absolute paths with explicit styles, without nested transforms or inherited colors. They require no installed fonts, linked images, scripts, masks or clipping paths. Preview backgrounds belong to the comparison sheet only.

## Rebuild

From the bot repository root:

```sh
python3 -m venv /tmp/flowrate-icons
/tmp/flowrate-icons/bin/pip install resvg-py fonttools pillow
/tmp/flowrate-icons/bin/python assets/AppIcons/RobotHead/build.py
```

Requires resvg-py, fontTools and Pillow, and Noto Sans Bold for outlining the wordmark. The font is taken from `FLOWRATE_WORDMARK_FONT`, from a client checkout next to this repository (`../FlowRate-Client`), or from the usual system font folders. The builder contains all artwork and depends on no other client files.

Validation: SVG and Android XML parsing, rendering every SVG with resvg, PNG decoding and sizes, ICO frame sizes, and visual inspection of the preview. File paths were compared with the server kit and match exactly. Appearance in a running operating-system tray or Android launcher has not been checked.
