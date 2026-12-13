# HotBar

**Download:** [railroadermods.com/mod/hotbar](https://railroadermods.com/mod/hotbar) (virus-scanned releases), or install and keep it updated with the [Switchyard mod manager](https://github.com/jamesplotts/switchyard).

A Railroader mod for the 0.6 built-in mod loader. Download it from the [Releases](https://github.com/jamesplotts/hotbar/releases) page.

HotBar keeps a list of shortcuts to your cars and engines. Click one and the camera jumps to that car and follows it.

## Using it

- **Add a shortcut:** select a car/loco (click it) and on the **Car** tab press **Add Shortcut**. The Add Shortcut window suggests the car's name, such as "D&RGW 251"; keep it or type something easier to remember (up to 20 characters), then press **Add** (or Enter). **Cancel** closes the window without adding anything. Adding a car that's already on the list renames its shortcut.
- **Jump to a car:** the HotBar button is the leftmost of the game's buttons at the top right. Click it for the list, and click a shortcut to jump the camera to that car and follow it. Click the button again, or anywhere else, to close the list. A car sent off the railroad through an interchange stays on the list greyed out until it comes back, then works again; one that's been sold or scrapped stays greyed out until you delete it.
- **Edit List**, at the bottom of the list, opens a window where you can move shortcuts **Up** and **Down** and **Delete** them.

Each save has its own list, kept in the save itself, so save the game to keep your shortcuts. In multiplayer only the host's list is kept in the save; guests keep their own in `HotBar.json` in the mod's folder.

## Install

1. In Railroader, turn on **Preferences > Features > Experimental > Allow Unsafe DLL Mods**, then restart the game.
2. Unzip `HotBar_<version>.zip` into `Documents\Railroader\Mods\`. You should end up with `Mods\HotBar\` holding `Info.json`, `HotBar.dll` and `0Harmony.dll`.
3. On the main menu, open **Mods** and enable HotBar.

## Building

Copy `Paths.user.example` to `Paths.user` and set `GameDir` (and `ModDevDir` for test builds). Then:

- `dotnet build HotBar/HotBar.csproj` builds and copies the mod into `Documents/Railroader/ModDev/HotBar`.
- `dotnet build HotBar/HotBar.csproj -c Release` writes `bin/HotBar_<version>.zip`.

MIT licensed. Includes Harmony by Andreas Pardeike (MIT).

## Changelog

### 0.1.4 (2026-12-13)
- Outline the HotBar top-bar icon and its shortcut dropdown as one continuous framed shape matching Railroader's window borders while the list is open; the outline disappears when the list closes.

### 0.1.2 (2026-11-29)
- Softened the HotBar button icon in the top-right bar to match the thin outline weight and tone of the game's own bar icons.
