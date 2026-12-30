# The palette file

Tavolozza keeps the current theme in `~/Library/Application Support/Tavolozza/palette.json`. Other apps may read it. They should not write it.

After each change it posts the distributed notification `app.tavolozza.palette`, which carries no data. Read the file again when it arrives.

On Windows the file is `%APPDATA%\Tavolozza\palette.json`, and the message is a broadcast window message: register the name `app.tavolozza.palette` with `RegisterWindowMessage`.

| Key | Holds |
|---|---|
| `version` | `1`. A change that breaks readers raises it. |
| `name` | The name of the picture, without its extension, or a plain colour such as `#173b3f`. For showing, not for file names |
| `dark`, `light` | One theme for each appearance |

Each theme has `background`, `surface`, `border`, `muted`, `subtext`, `text`, `accent`, `onAccent` (text on the accent) and `ansi`, the sixteen terminal colours: eight normal, eight bright. Every colour is a string such as `"#0f1c2d"`.

Contrast with `background` is at least 7 for `text`, 4.5 for `subtext`, `accent` and the six hues of `ansi` in both sets, and 3 for `muted`.

`Tavolozza palette <picture>` prints the same JSON for any picture and changes nothing.
