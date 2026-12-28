# Avalon Clock

A sun and moon dial for Tainted Grail: The Fall of Avalon. It shows the time of day at a glance and warns you before Wyrdnight.

![The dial by day, at dusk and at night](mod/art/preview.png)

## What it does

- The sun crosses the dial by day and the moon by night, with the time in numbers underneath
- The horizon starts to glow as Wyrdnight gets close, burns through the night, and pulses while you are out in the Wyrdness
- Slides clear of quest and unspent point notices in the same corner
- Put it in any corner or drag it wherever you like, at any size

## Install it

[Download AvalonClock.zip](https://github.com/Kuldren-source/Tainted-Avalon---TOD/releases/latest/download/AvalonClock.zip). The mod loader is included.

1. Close the game.
2. In Steam, right-click the game, then Manage, then Browse local files.
3. Copy everything from the zip into that folder, so that `winhttp.dll` sits next to `Fall of Avalon.exe`.
4. Start the game. The first start takes several minutes and needs an internet connection while the mod loader sets itself up. Later starts are normal.

Windows and the Steam version only. A game update can break it until the mod is updated.

## Keys

| Key | What it does |
| --- | --- |
| F7 | Show or hide the dial |
| Shift+F7 | Change when it shows: always, exploring only, with the compass, or on key press |
| Ctrl+F7 | Move it. Drag it with the mouse, or use the arrow keys. Page Up and Page Down change the size, Home jumps between set positions. Ctrl+F7 again saves. |

Everything else, such as 12-hour time and how early the glow starts, is in `BepInEx/config/avalonclock.cfg` after the first start. Changes apply within a couple of seconds.

## Take it off

Delete `BepInEx/plugins/AvalonClock`. To remove the mod loader too, delete `winhttp.dll`.

## Build it

With the game and loader installed, run `dotnet build -c Release` in `mod`. Pass `-p:GameDir="..."` if your game is somewhere else. [About the loader](loader/README.md).

This is a fan mod. It isn't made or endorsed by the game's developers.
