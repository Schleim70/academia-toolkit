# Academia Toolkit

Three small mods for **Academia: School Simulator** (tested with version 1.0.42), built on [MelonLoader](https://melonwiki.xyz) 0.7.x.
Each mod is a single DLL and works on its own. If you install several, they share **one** round button in the game.

| Mod | What it does |
|---|---|
| **Fast Forward** | Game speed up to 100x, plus fixes so lessons, walking and AI keep working at high speed |
| **QOL** | Repair everything in one click (costs money), accept and decide events automatically, faster loading, skip the intro and day animation, hide the welcome popup, frame rate options |
| **Cheats** | Add, remove or set money (any amount), freeze money, keep a minimum, set prestige, complete all research, clean all dirt |

The menu is available in English, Deutsch, Español, Français, Português, Русский, Italiano, Polski, Türkçe and 中文.
The translations are not checked by native speakers. Corrections are welcome.

This is an unofficial fan project. It is not made by or affiliated with the developers of the game.

## Requirements
- Academia: School Simulator on PC
- MelonLoader 0.7.x installed in the game folder (see the MelonLoader wiki)

## Installation
1. Download a ZIP from the [Releases](../../releases) page. `AcademiaToolkit` contains all three mods, the others contain one each.
2. Extract it into the game folder. The DLLs end up in `Mods\`.
3. Start the game. At the main menu you will see "3 mods loaded" at the bottom.

To remove a mod, delete its DLL from `Mods\`. You can also switch a mod off in the mod list (see below).

## Using the mods
- **Round button** in the corner: click to open or close the menu, drag to move it. **F8** does the same, **F9** opens the Cheats page.
- **Left side of the menu:** the Academia mods at the top, each with its own tabs (for example QOL: Repair, Events, Loading, Frame rate). Below them:
  - **Mods** lists all installed MelonLoader mods and lets you switch the Academia mods on or off.
  - **Hotkeys** changes the menu key, the Cheats key and the pause key.
  - **Settings** holds language, size, animations, short messages, the round button and the project links.
- **Speed:** keys 1–9, 0 = normal, +/− = finer, Pause key = pause. The keys 1–9 and 0 are fixed, the others can be changed in the Hotkeys tab.
- **Cheats:** type an amount (`250000`, `1.5m`, `20k`) and press Add, Remove or Set. "Complete all research" needs a second click to confirm.
- Settings are stored in `UserData\MelonPreferences.cfg`.

## Good to know
- Back up your saves before using any mod.
- "Lighter AI at high speed" in Fast Forward is **experimental**. It is off by default. Students may arrive late or learn less while it is on.
- Switching a mod off takes effect at once. Switching it back on needs a game restart.
- The mods only change the game while it is running. Nothing in the game files is modified.

## Building from source
You need Windows and the .NET Framework 4 compiler (`csc.exe`, already part of Windows). No SDK is required.

```
.\setup-lib.ps1 -GameDir "<path to the game folder>"   # copies reference DLLs from your own game into lib\
.\build.ps1                                            # DLLs into bin\
.\build.ps1 -Package                                   # ZIPs and logos into release\
.\build.ps1 -Install                                   # into the game's Mods folder (the game must be closed)
```

## Project layout
- `src\Core`: compiled into every DLL. Game access, menu, controls, languages and the mod list.
- `src\FastForward`, `src\QOL`, `src\Cheats`: one folder per mod.
- `logos`: the logos (SVG source in `logos.js`, PNGs in `logos\png`, which are embedded into the DLLs).

The menu is shared between the DLLs through a small list in the application domain (key `AcademiaModMenu.v1`).
The DLL with the highest menu version draws the button and window, the others only provide their page. Do not change the format of that list, otherwise DLLs from different versions stop understanding each other.

## License
You may use and change these mods privately as you like.
If you share or publish them, or something based on them, you must name the author (Louis / Schleim70) and link this project.
Publishing a changed version needs my permission first: open an issue or contact me on GitHub.
Full text: [LICENSE](LICENSE).
