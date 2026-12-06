# Academia Mods (MelonLoader)

Three standalone mods for *Academia: School Simulator* (v1.0.42, Unity Mono, MelonLoader 0.7.x).
Every DLL works on its own. If several are installed they share **one** round button in the game.

| DLL | Mod | What it does |
|---|---|---|
| `AcademiaFastForward.dll` | Fast Forward | Game speed up to 100x, plus fixes so lessons, walking and AI keep working at high speed |
| `AcademiaQOL.dll` | QOL | Repair everything in one click (costs money), auto events, faster loading, skip intro/calendar, hide the welcome popup |
| `AcademiaCheats.dll` | Cheats | Money (any amount, freeze, keep a minimum), set prestige, complete all research |

`AcademiaToolkit-1.0.0.zip` contains all three.

## Installation
Extract a ZIP from `release\` into the game folder. Delete any old `AcademiaMegaMod.dll` / `AcademiaSpeedMod.dll`
(and the earlier test DLLs `AcademiaSpeed`, `AcademiaAutoEvents`, `AcademiaFastLoading`, `AcademiaMoney`, `AcademiaRepairAll`)
from `Mods\`. While the two big old ones are present the new mods stay off.

## Use
- Round button: click = open/close, drag = move. **F8** does the same, **F9** opens the Cheats page.
- Slider icon at the bottom of the menu: size, language (English, Deutsch, Español, Français, Português, Русский, Italiano, Polski, Türkçe, 中文), button and short messages.
- Speed: 1–9, 0 = normal, +/− = finer, Pause key = pause.
- Cheats: type an amount (`250000`, `1.5m`, `20k`) and press Add / Remove / Set. "Complete all research" needs a second click to confirm.
- Settings live in `UserData\MelonPreferences.cfg` (`AcademiaModMenu`, `AcademiaSpeedMod`, `AcademiaMegaMod_Fixes`,
  `AcademiaMegaMod_Events`, `AcademiaMegaMod_Transitions`, `AcademiaQOL`, `AcademiaMegaMod_Cheats`).

## Build
The build needs reference DLLs from your own game folder (not included in this repository):
```
.\setup-lib.ps1 -GameDir "<path to the game folder>"
```
```
.\build.ps1            # DLLs into bin\
.\build.ps1 -Package   # ZIPs and logos into release\
.\build.ps1 -Install   # into the game's Mods folder (the game must be closed)
```
Uses `csc.exe` from .NET Framework 4 (C# 5), no SDK needed.

## Layout
- `src\Core` is compiled into every DLL: `Core.cs` (game access, keys), `Ui.cs` (controls), `Menu.cs` (button and window),
  `Lang.cs` (10 languages; English text is the key). `Funds.cs` only in QOL and Cheats.
- **Shared button:** each mod registers in a list (`AppDomain` data, key `AcademiaModMenu.v1`). The DLL with the highest
  `MenuVersion` draws button and window, the others only provide their page. Do not change the list format,
  otherwise old and new DLLs stop understanding each other.
- `src\FastForward`, `src\QOL`, `src\Cheats`: one folder per mod. Every fix is explained at the top of its file.
- `logos\index.html`: all logos (SVG in `logos.js`) with PNG/SVG download. `logos\png` is embedded into the DLLs.
- `archive\`: the old combined mod 2.0 with its settings, and a backup of the saves from 2026-12-06.
