# Tavolozza: design

**Goal:** the theme engine of [Cornice](https://github.com/orlifera/cornice) as an app of its own, for any picture and not only for five known ones.

**Constraints:** macOS 26 or later, Swift only, no network, nothing written until someone switches it on.

**Approaches considered:** adding this to Cornice (ties it to the bar), a command-line tool only (nobody sees the colours), a separate menu bar app that is also a command (chosen).

**Decisions**
- Colours are grouped in OKLab, where distance matches what people see. No chance is involved: a picture always gives the same theme.
- The picture gives hue and strength. Lightness is ours, so the theme can always be read. Tests pin the contrast.
- Terminal colours lean at most 16 degrees towards the picture, so red stays red.
- Every file has Tavolozza's own name and a mark in its first line. A file without the mark is never replaced or removed. Cornice keeps its own files, so the two can run together.
- Other apps read `palette.json`: see [the palette file](palette-file.md).
- There is no public way to set the accent colour, so that switch writes the setting itself and keeps the old value.
- Choosing a wallpaper (1.1) sets it with the public call, which only reaches the Space in view. The others are changed in the system's wallpaper store, as Cornice does. Nothing is written until macOS has recorded the new picture, the lock screen entry is not touched, and the store from before is kept.
- macOS only takes pictures, so a plain colour is a small PNG in the data folder, named after the colour.
- The wallpaper stays the single source of the colours. *Take only the colours* is the exception, and the window says so.
