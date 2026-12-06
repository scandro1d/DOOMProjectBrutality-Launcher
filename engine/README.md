# Engine: patched GZDoom

`Builder.exe` embeds a GZDoom build with the small changes in `gzdoom.patch`.

**Base version:** GZDoom `master` at commit
[`092b9c0515c2861270cde175cd8eaa30a253c8b1`](https://github.com/ZDoom/gzdoom/commit/092b9c0515c2861270cde175cd8eaa30a253c8b1)
(17 Nov 2025).

| File | Change |
| --- | --- |
| `src/common/menu/menu.cpp` | F2 opens the `PBL_Menu` menu (Return to Game Selection / Exit Game) from anywhere, even on top of other menus. Only active when `pbmenu.pk3` defines that menu. |
| `src/common/startscreen/startscreen_hexen.cpp` | Accepts startup images wider than 640x480 (e.g. 854x480) and keeps the loading bar centered. |
| `src/common/startscreen/startscreen.cpp` | A widescreen startup image fills the screen at its own aspect ratio, without the title strip. |

## Building

```powershell
git clone https://github.com/ZDoom/gzdoom.git gzdoom-master
cd gzdoom-master
git checkout 092b9c0515c2861270cde175cd8eaa30a253c8b1
git apply ..\engine\gzdoom.patch
cmake -B build -G "Visual Studio 17 2022" -A x64
cmake --build build --config Release -- -maxCpuCount
```

Follow GZDoom's own build instructions for dependencies (Visual Studio 2022 with the C++ workload; vcpkg is used
automatically). Then put `openal32.dll` ([OpenAL Soft](https://openal-soft.org/)) and `libsndfile-1.dll`
([libsndfile](https://libsndfile.github.io/libsndfile/)) into `build\Release`. `Launcher\build.ps1` packs everything
in that folder into the Builder.
