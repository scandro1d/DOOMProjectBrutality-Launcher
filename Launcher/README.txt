DOOM: Project Brutality Builder
===============================

Turns Project Brutality plus your Doom WADs into a single DOOMProjectBrutality.exe
(GZDoom engine included) that opens a game selection screen and boots straight into
the chosen game.

1. Put your WAD files in the WADs folder next to Builder.exe (subfolders are fine), or
   anywhere you like.
2. Run Builder.exe. WADs next to it (or in the WADs folder) are found automatically;
   otherwise click "Scan folder..." or double-click a row to choose a single file.
   You need the WADs for at least one game; the others can be added later.
3. The Project Brutality .pk3 is found automatically when it sits next to Builder.exe.
4. DOOMProjectBrutality.exe is saved next to Builder.exe by default; click Browse to put
   it anywhere else. Click "Build DOOMProjectBrutality.exe".

Games and the files they use:
  DOOM (1993)                                doom.wad
  DOOM II (1994)                             doom2.wad + nerve.wad (optional)
  Master Levels for DOOM II (1995)           doom2.wad + masterlevels.wad
  Final DOOM: The Plutonia Experiment (1996) plutonia.wad
  Final DOOM: TNT: Evilution (1996)          tnt.wad
  Sigil (2019)                               doom.wad + sigil.wad
  DOOM II: Legacy of Rust (2024)             doom2.wad + id24res, extras, iddm1, id1-mus,
                                             id1-tex, id1-res, id1-weap, id1 (.wad)
  Sigil II (2025)                            doom.wad + sigil2.wad

Games whose WADs were not included show in black & white with INSTALL over them.
Click one (artwork or title, or select it and press Enter / (A)) to open the install
window: it finds the needed WADs next to the exe or in a folder you pick, checks them,
and copies them to %LOCALAPPDATA%\DOOMProjectBrutality\installed. Installing never
touches saves (each game keeps its own saves\<game> folder) or settings, and installed
WADs stay installed when you rebuild the exe.

DOOM II: the builder rewrites nerve.wad so its maps load as a second episode
("No Rest for the Living") instead of replacing DOOM II's first nine maps.

Look and sound: the launcher and the F2 menu use DOOM's menu font (GZDoom's doom.id
BigUpper glyphs, red); both show logo.png (from the project folder) and the F2 menu has DOOM's skull cursor; the launcher
plays Project Brutality's menu sounds (cursor move / select).

Replaced Project Brutality art (in pbmenu, loaded after the PB .pk3, so the .pk3 is untouched):
STARTUP.png / STARTUP1.png (startup screen, 854x480), NOTCH.png (loading bar notch, red),
graphics/MISC/Textures/TM_BACK.png/.jpg (menu background). The engine is patched
(src/common/startscreen/startscreen_hexen.cpp) to accept startup images wider than 640x480;
the bar keeps the 640 layout, centered. A widescreen startup image fills the screen at its own
aspect ratio, without the title strip (src/common/startscreen/startscreen.cpp).
gameinfo.txt in pbmenu repeats PB's GAMEINFO with red startup title colors.
Game menus: fonts/bigupper in pbmenu replaces PB's menu font with DOOM's (same as the launcher).
PB's main menu is replaced (MENUDEF.txt, PBL_MainMenu) to show the game's own logo
(assets\logos\<game id>.png, packed as mods\logo_<id>.pk3 and loaded for that game only) with
the items centered under it. The main menu and the F2 menu size themselves to fit any screen.
Title menu: PBL_TitleBackground (ZSCRIPT.txt, registered in MAPINFO.txt) draws the whole
TM_BACK image fitted to the screen on PB's title map, instead of the cropped 3D wall view.

Launcher: opens fullscreen (F11 or Alt+Enter toggles a window). F2 or L3+R3 opens a small
menu (Exit Game / Back), shown as "Menu: F2 or L3+R3" at the bottom. Click the artwork or
the title, or use arrows / D-pad / left stick + Enter / (A) / Cross / Start.
In game: F2, or L3+R3 on a controller, opens a menu with
"Return to Game Selection" and "Exit Game". (The launcher watches the controller
while you play, Xbox/XInput and DirectInput pads alike, and presses F2 for you.)
Games always start fullscreen, like the launcher (Alt+Enter toggles a window while playing).
Sound uses OpenAL Soft (openal32.dll) and libsndfile-1.dll (decodes the OGG/FLAC/WAV
sound effects); both sit in the engine folder and are packed into the exe.
The engine is patched (src/common/menu/menu.cpp) so F2 opens the launcher menu even
on top of the pause menu or any other menu.

First launch unpacks the game to %LOCALAPPDATA%\DOOMProjectBrutality (about 1.5 GB).
Settings (gzdoom.ini) and per-game saves are kept there too.

Rebuilding Builder.exe: run build.ps1 (needs GZDoom compiled in
..\gzdoom-master\build\Release).

Credits
-------
Project Brutality (PB-0_3_1-alpha.pk3, included unmodified): by the Project Brutality team,
originally created by Pillowblaster, built on Brutal Doom by Sergeant_Mark_IV.
https://github.com/pa1nki113r/Project_Brutality  -  https://www.moddb.com/mods/project-brutality
Full per-asset credits: ProjectBrutality-DetailedCredits.txt (shipped inside the pk3).
GZDoom (engine, GPL-3.0): https://github.com/ZDoom/gzdoom - patched as described in
engine/README.md of https://github.com/scandro1d/DOOMProjectBrutality-Launcher
DOOM games: id Software. Sigil / Sigil II: John Romero. No game data (WADs) is included.
