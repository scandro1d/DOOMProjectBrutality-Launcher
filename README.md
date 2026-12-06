# DOOM: Project Brutality Launcher

A one-file way to play [Project Brutality](https://github.com/pa1nki113r/Project_Brutality) across the classic DOOM games.
`Builder.exe` packs a patched GZDoom engine, Project Brutality and your own WAD files into a single
`DOOMProjectBrutality.exe`. That exe opens a fullscreen game selection screen and boots straight into the game you pick.

![Launcher](docs/launcher.jpg)

> **Project Brutality is not my work.** It is made by the Project Brutality team. See [Credits](#credits).
> This project only adds a launcher, a small in-game menu and some presentation changes around it.

## Download and play

1. Download `DOOMProjectBrutality-v1.0.zip` from the [v1.0 release](../../releases/tag/v1.0) and unzip it anywhere.
2. Copy your DOOM WAD files into the `WADs` folder. **WADs are not included**; you need your own copies
   (for example from Steam or GOG). You only need the WADs for one game; the others can be added later.
3. Run `Builder.exe`. It finds the WADs and the Project Brutality `.pk3` next to it, then builds
   `DOOMProjectBrutality.exe` in the same folder (or click **Browse** to save it anywhere).
4. Run `DOOMProjectBrutality.exe`. The first launch unpacks the game to
   `%LOCALAPPDATA%\DOOMProjectBrutality` (about 1.5 GB).

| Game | Files |
| --- | --- |
| DOOM (1993) | `doom.wad` |
| DOOM II (1994) | `doom2.wad` + `nerve.wad` (optional, adds *No Rest for the Living*) |
| Master Levels for DOOM II (1995) | `doom2.wad` + `masterlevels.wad` |
| Final DOOM: The Plutonia Experiment (1996) | `plutonia.wad` |
| Final DOOM: TNT: Evilution (1996) | `tnt.wad` |
| Sigil (2019) | `doom.wad` + `sigil.wad` |
| DOOM II: Legacy of Rust (2024) | `doom2.wad` + `id24res`, `extras`, `iddm1`, `id1-mus`, `id1-tex`, `id1-res`, `id1-weap`, `id1` (`.wad`) |
| Sigil II (2025) | `doom.wad` + `sigil2.wad` |

## Features

- **Game selection screen**: fullscreen, works with mouse, keyboard and controllers (Xbox/XInput and DirectInput).
  F11 or Alt+Enter switches to a window.
- **INSTALL for missing games**: games whose WADs were not included show in black and white with *INSTALL*.
  Clicking one opens an install window that finds and checks the WADs and copies them to
  `%LOCALAPPDATA%\DOOMProjectBrutality\installed`. Installing never touches saves, which each game keeps in its own folder.
- **In-game menu**: F2, or L3+R3 on a controller, opens *Return to Game Selection* / *Exit Game* from anywhere,
  even on top of other menus.
- **Per-game presentation**: each game's own logo above Project Brutality's main menu, DOOM's menu font,
  a widescreen startup screen with a red loading bar, and the full menu background.
- Games always start fullscreen. Each game has its own save folder.

## Repository layout

| Path | Contents |
| --- | --- |
| `Launcher/src/` | C# sources: `Builder.cs` (builder window), `Stub.cs` (launcher), `InstallForm.cs`, `WadTools.cs` |
| `Launcher/pbmenu/` | `pbmenu.pk3` contents: in-game menu, main menu with per-game logos, startup/menu art, fonts (MENUDEF, ZScript, MAPINFO, GAMEINFO) |
| `Launcher/assets/` | Launcher artwork, icons, sounds, launcher font, per-game logos |
| `Launcher/build.ps1` | Builds `Launcher/dist/Builder.exe` |
| `Launcher/extract_images.py` | Tool that pulls title/menu/intermission images out of WAD files |
| `engine/gzdoom.patch` | The changes made to GZDoom (see [engine/README.md](engine/README.md)) |

## Building from source

Requirements: Windows, .NET Framework 4.x (its `csc.exe` compiler ships with Windows),
and a GZDoom build with `engine/gzdoom.patch` applied.

1. Build GZDoom as described in [engine/README.md](engine/README.md).
2. Run `Launcher\build.ps1` (it expects the engine in `..\gzdoom-master\build\Release` next to `Launcher`;
   pass `-EngineDir <folder>` to use another location).
3. The result is `Launcher\dist\Builder.exe`. Put it next to the Project Brutality `.pk3` and a `WADs` folder.

## Credits

- **Project Brutality**: by the Project Brutality team, originally created by **Pillowblaster** and now developed by
  its community of contributors: <https://github.com/pa1nki113r/Project_Brutality>,
  [ModDB](https://www.moddb.com/mods/project-brutality). It is built on **Brutal Doom** by **Sergeant_Mark_IV**.
  The release zip includes the unmodified `PB-0_3_1-alpha.pk3`. The full per-asset credits that ship inside the pk3 are
  copied in [docs/ProjectBrutality-DetailedCredits.txt](docs/ProjectBrutality-DetailedCredits.txt).
  The launcher's menu sounds and the in-game menu background and logos come from Project Brutality.
  Please support the original project; bug reports about gameplay belong there, not here.
- **GZDoom**: by Christoph Oelckers (Graf Zahl), Rachael Alexanderson and contributors, <https://github.com/ZDoom/gzdoom>.
  Licensed under GPL-3.0. The menu font used by the launcher and the game menus comes from GZDoom's DOOM font set.
- **DOOM, DOOM II, Final DOOM, Master Levels, Legacy of Rust**: id Software. **Sigil and Sigil II**: John Romero / Romero Games.
  None of their game data is included here.

## License

The launcher code, build scripts and the GZDoom patch are released under the [GNU GPL v3](LICENSE),
the same license as GZDoom. Project Brutality and the DOOM games remain the property of their respective authors.
