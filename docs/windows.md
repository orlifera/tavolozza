# Tavolozza for Windows

The Windows version, in beta. It needs Windows 11.

**What has been tested:** GitHub's Windows machine (Windows Server 2025, one display at 100%) builds it on every change and tries it on the desktop. It clicks a wallpaper and a plain colour and compares the pixels of the desktop with them, checks that `palette.json` has the Mac's colours, reads the files it writes for each program, sees an open Windows Terminal take the background at once, and undoes everything: the old picture, a plain background, a slide show, and Windows Terminal's settings, byte by byte. More than 200 sets of colours give exactly the theme that the Mac's own code gives.

**What hasn't:** nobody has used it on a real PC. Of the programs, only Windows Terminal was there: nobody has seen WezTerm, Alacritty, Warp, fzf, VS Code or Cursor take the colours. Several displays, scaling above 100%, several virtual desktops, HEIC and AVIF pictures, and the Arm build are untested.

## Install

1. Download [x64 or Arm64](https://github.com/orlifera/tavolozza/releases), from the newest release named *Tavolozza for Windows*, and unzip it where you want to keep it.
2. Open `Tavolozza.exe`. It isn't signed, so Windows may warn: **More info**, then **Run anyway**.
3. The palette is next to the clock, perhaps behind the **^**. Drag it out to keep it in sight.

To remove it, click *Put my wallpaper back*, switch off the programs and *Open when I sign in*, quit it, and delete its folder and `%APPDATA%\Tavolozza`.

## Programs

Switch one on in the window. Windows Terminal needs nothing else. For the others, add the line to the program's own settings, once.

| Program | Setup | What Tavolozza writes |
|---|---|---|
| Windows Terminal | none | A colour scheme in its `settings.json`, chosen for all profiles |
| WezTerm | `config.color_scheme = "tavolozza"` | `%USERPROFILE%\.config\wezterm\colors\tavolozza.toml` |
| Alacritty | `general.import = ["~/AppData/Roaming/alacritty/tavolozza.toml"]` | `%APPDATA%\alacritty\tavolozza.toml` |
| Warp | Settings > Appearance > Themes > Tavolozza | `%APPDATA%\warp\Warp\data\themes\tavolozza.yaml` |
| fzf | `. "$HOME\.config\tavolozza\fzf.ps1"` in your PowerShell profile | `%USERPROFILE%\.config\tavolozza\fzf.ps1` |
| VS Code, Cursor | Click *Copy settings* and paste into `settings.json`, in `%APPDATA%\Code\User` or `%APPDATA%\Cursor\User` | Nothing. These do not update by themselves |

A file with one of these names that Tavolozza did not write is left alone, and switching a program off removes the file.

**Windows Terminal** is the only program whose own settings are edited, because it has no other way to choose a scheme. Only the scheme and the choice change: comments and layout stay. Windows Terminal itself may drop comments when it rewrites the file, for instance to add a profile. The file from before is kept in `%APPDATA%\Tavolozza\Before`, and switching off puts it back. If you changed the settings in the meantime, only Tavolozza's part is taken out. If you choose another scheme there, your choice stays. A profile with a colour scheme of its own keeps it. The versions from the Store, the Preview and the one without the Store all work the same way.

## The wallpaper

How a picture fits the screen is never changed. With several displays you can choose which one gets the wallpaper and gives the colours.

*Put my wallpaper back* returns what you had before you chose one in Tavolozza: the picture of each display, a plain background, or a slide show. A copy of the picture is kept in `%APPDATA%\Tavolozza\Before`, in case the original disappears. From Windows Spotlight, you get the picture back, but have to choose Spotlight again in Settings.

Programs that draw their own wallpaper over the one of Windows, such as Wallpaper Engine, are not seen.

## How it differs from the Mac app

| Mac | Windows |
|---|---|
| Menu bar icon with a menu | Icon next to the clock: click for the window, right-click for the menu |
| Changes the wallpaper on every Space | Uses Windows' own call. Whether other virtual desktops change too is untested |
| Without a folder of your own, an empty gallery | The pictures that come with Windows |
| The list of wallpapers from before is kept as a file | The same, with a button to put it back |
| Matches the accent colour of macOS | Left out: Windows has no documented way to set its accent colour |
| Ghostty, kitty and btop | Left out: Ghostty and kitty have no Windows version, and btop's keeps its themes next to the program, wherever that is |
| | Windows Terminal and WezTerm |

HEIC and AVIF pictures need their extensions from the Microsoft Store.

## For your own scripts and apps

    Tavolozza.exe palette picture.jpg | Out-String    # prints the theme as JSON
    Tavolozza.exe set picture.jpg                     # changes the wallpaper
    Tavolozza.exe set '#173b3f'                       # a plain colour

The current theme is always in `%APPDATA%\Tavolozza\palette.json`: see [the palette file](palette-file.md).

Settings are in `%APPDATA%\Tavolozza\state.json`, and problems are written to `log.txt` next to it. No network, no account.

## Build it

Needs the .NET 10 SDK, on Windows, macOS or Linux.

    dotnet test windows/tests/Core.Tests
    scripts/build-windows.sh            # or: scripts/build-windows.sh win-arm64

`windows/src/Core` has the logic, `windows/src/App` the app, and `windows/src/Kit` what it shares with my other apps for Windows. `windows/tests/live/live.ps1` is the test on a real desktop. The files named `mac-` in `windows/tests/Core.Tests/fixtures` were written by the code in `Sources/Core`: if the colours change there, they have to change here too. A tag like `windows-v0.1.0` makes a pre-release.

Set `TAVOLOZZA_DATA=C:\some\folder` to run with other settings than your own. That copy writes the programs' files inside that folder and leaves your wallpaper alone, except for the `set` command.
