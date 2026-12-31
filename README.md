<div align="center">

<img src="docs/images/icon.png" width="112" alt="">

# Tavolozza

[![Tests](https://raw.githubusercontent.com/orlifera/tavolozza/badges/tests.svg)](https://github.com/orlifera/tavolozza/actions/workflows/tests.yml) [![Core coverage](https://raw.githubusercontent.com/orlifera/tavolozza/badges/coverage.svg)](#tests) [![Version](https://raw.githubusercontent.com/orlifera/tavolozza/badges/version.svg)](https://github.com/orlifera/tavolozza/releases/latest)

**Choose a wallpaper, and your terminal and editor take its colours.**

Native Swift, for macOS 26 and later on Apple silicon. There is a [version for Windows 11](docs/windows.md) too, in beta.

<img src="docs/images/app-great-wave.webp" width="720" alt="The window with The Great Wave: its colours, plain colours, a gallery of wallpapers and a switch for each program">

</div>

*Tavolozza* is Italian for a painter's *palette*. It sits in the menu bar, changes your wallpaper and makes a dark and a light theme from it. When the wallpaper changes, here or in System Settings, so do the programs you switched on.

## Wallpapers

The gallery shows the pictures in `~/Pictures/Wallpapers`, or in another folder you choose, each with the colours it would give. Click one to put it on your desktop. You can also add single pictures or drop them on the gallery.

**Plain colours** work the same way: pick one of the twelve or mix your own.

<img src="docs/images/app-plain.webp" width="720" alt="A plain dark teal as the wallpaper, with the theme it gives">

To use a picture's colours and keep your wallpaper, right-click it and choose *Take only the colours*.

The wallpaper changes on every Space. macOS has no public way to do that, so Tavolozza edits the system's list of wallpapers, and your desktop may blink once. The list from before the last change is kept as `wallpapers-before.plist` in its data folder. Switch off *Change the wallpaper on every Space* to change only the one in view. This was tested with one display. If you come from one of Apple's moving wallpapers, other Spaces may keep it: that case is untested.

## Programs

Switch one on in the window, then add its line to the program's own settings, once.

| Program | Setup |
|---|---|
| Ghostty | `theme = tavolozza` |
| kitty | `include tavolozza.conf` |
| Alacritty | `general.import = ["~/.config/alacritty/tavolozza.toml"]` |
| Warp | Settings > Appearance > Themes > Tavolozza |
| btop | `color_theme = "tavolozza"` |
| fzf | `source ~/.config/tavolozza/fzf.sh` in your shell's settings |
| VS Code, Cursor | Click *Copy settings* and paste into `settings.json`. These do not update by themselves. |

Ghostty reloads by itself. The others show new colours when they read their settings again.

Tavolozza only writes files with its own name. A file it did not write is left alone, and switching a program off removes the file.

*Match the macOS accent colour* is experimental. It picks the nearest of the accents that macOS offers, and brings yours back when you switch it off. Apps that are open may need a restart to show it.

## Readable by design

| | Contrast with the background |
|---|---|
| Text | at least 7 : 1 |
| Accent, secondary text and the terminal's hues | at least 4.5 : 1 |
| Comments and other muted text | at least 3 : 1 |

<img src="docs/images/app-red-fuji.webp" width="720" alt="The light theme that Red Fuji gives">

Moving wallpapers have no single set of colours. Choose a still picture or a plain colour instead.

## Install

    brew install xcodegen
    ./scripts/install.sh         # build, sign with your own certificate if you have one, install

For Windows, see [Tavolozza for Windows](docs/windows.md).

## For your own scripts and apps

    /Applications/Tavolozza.app/Contents/MacOS/Tavolozza palette picture.jpg    # prints the theme as JSON
    /Applications/Tavolozza.app/Contents/MacOS/Tavolozza set picture.jpg        # changes the wallpaper
    /Applications/Tavolozza.app/Contents/MacOS/Tavolozza set '#173b3f'          # a plain colour

The current theme is always in one JSON file: see [the palette file](docs/palette-file.md).

## Privacy

No network, no account. Settings are in `~/Library/Application Support/Tavolozza`.

## Work on it

    ./scripts/test.sh
    xcodegen && open Tavolozza.xcodeproj

Set `TAVOLOZZA_DATA=/some/folder` to run with other settings than your own. That copy writes the programs' files inside that folder and leaves your terminal and wallpaper alone, except for the `set` command.

`Sources/Core` holds the colours, themes and exports, without interface code and covered by `Tests`. To support another program, add a `Target` in `Sources/Core/Target.swift`. The reasons behind it all are in [docs/design.md](docs/design.md).

Push a tag like `v1.1.0` and GitHub builds a release. `scripts/deploy-site.sh` then publishes `site/` with it. A build from `install.sh` contains the name on your certificate, so don't share it.

## Tests

GitHub runs the tests on every push. Core coverage is the share of lines in `Sources/Core`, the app's logic, that they run. Windows and calls to macOS are left out of that number. The run fails if it drops below 100%.

GitHub also draws the main screens with invented data and compares them, pixel by pixel, with the pictures in `Tests/Screens`. After a change you want, let GitHub draw the new ones, take them with `swift -O scripts/screens.swift accept`, look at them and commit them.

## License

[MIT](LICENSE).
