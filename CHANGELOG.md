# Changelog

## 1.2.0
- New menu: wide window in the game's navy with named navigation and tabs per mod, so no page is a long list anymore. All pages were rearranged
- Animations for opening and closing, pages, tabs, switches, buttons, speed selection, dropdowns, scrolling and messages. They can be switched off under Settings
- Frame rate and language are now dropdown lists
- Typing an amount under Cheats no longer triggers the speed keys
- F8 and F9 now always work in the main menu (a hidden text field of the game could block them)
- Changing a hotkey reliably picks up the pressed key
- Fast Forward: "Use spare frame time" (on by default). While the game reaches its target frame rate, characters get more AI planning (up to 3x), seat assignment (up to 3x) and path searches (as many as are waiting, up to 48 per frame instead of 1) at every speed, including 1x. It backs off within half a second when frames get slower, so slow PCs run exactly as before. Paths and plans are computed by the game itself, only sooner
- QOL: frame rate options (game default, VSync, 30, 60, 120, 144, unlimited) and a lower frame rate while the game is in the background (off by default, never while fast-forwarding)
- QOL: the frame limit lifted for loading screens is now always restored as soon as the school runs (before, VSync could stay off for up to 10 minutes after loading a save, which made characters and the camera jump)
- Fast Forward: long frames are written to the log (at most once every 10 seconds) to help find stutter
- Fast Forward: much lighter at high speed. Path searches per frame are capped at 16x the normal amount (was up to 100x) and fall back to the game's own maximum when the frame rate drops below 40 FPS. Walkers catch up at most 12 tiles per frame (4 when the frame rate is low, was 32). Extra AI planning is capped lower and backs off below 30 FPS. This should fix stutter of the camera and of staff at high speed
- Fast Forward: the high-speed walking/AI fixes now switch themselves off as soon as the speed check stops running (they could stay on at normal speed before), and they are reset when the mod is switched off
- Fast Forward: clicking the game's own speed buttons while "Only the mod changes speed" is on now shows which speed the mod keeps
- License added: credit required, ask before publishing changed versions, private use is free
- Cheats: new "Clean all dirt" button (free, uses the game's own clean-all signal; not tested in a running school)
- New button in the menu settings: "Copy info for bug reports" (mod versions, game, Unity and MelonLoader versions, language)

## 1.1.1
- Long texts (for example in German or Russian) now shrink and end with "…" instead of running into switches or buttons
- Menu settings page reorganised (Language, Display, About) with icons, plus links to the project page and the issue tracker
- Whole rows of switches are clickable, also with an icon in front
- Speed toasts ("Normal", "Pause") are translated
- Hotkey list no longer fails if a mod is switched off

## 1.1.0
- Hotkeys tab: change the menu key, the Cheats key and the pause key in the game
- Mod list in the menu: all installed MelonLoader mods, with on/off switches for the Academia mods
- "N mods loaded" notice in the main menu
- New icons and a cleaner menu layout
- Smoother menu: pages are prepared at startup, the repair count no longer stalls the game
- Quieter log: nothing is written during normal use, only warnings and errors

## 1.0.0
- First release: Fast Forward, QOL and Cheats as three standalone mods
