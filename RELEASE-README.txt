Infinity/Creating Beta 0.0.2 (Windows x64)
==========================================

Infinity/Creating is a local Vivid Stasis custom-chart player.

This beta adds deterministic note motion, Hold lifecycle fixes, dynamic
background particles, `.vsp` image gimmicks, unified GMK layer priorities,
and a world-space gameplay HUD that VSP layer 1001 can cover.

Running
-------
1. Extract the complete archive to a writable folder.
2. Put each song in Charts/<song-folder>/ with its .vsc and music.ogg files.
3. Run InfinityCreating.exe.
4. Press F5 or use "刷新曲库" after adding or editing charts.

Graphics
--------
This public beta does not include extracted Vivid Stasis artwork.
It starts with procedural placeholder graphics when Content is absent.

To use compatible original artwork locally, create Content/Play and Content/Fonts
beside InfinityCreating.exe and place the expected files there. When Content is
present, the game loads it automatically on the next launch. Use -placeholder
to force procedural graphics even when Content exists.

Known limitations
-----------------
This beta focuses on core chart playback, NoteMotion, VSP images, dynamic
background particles and gameplay HUD layering. Legacy proxy (pr*), VSV scroll
warp, imgskew, bloom, alternate skins and several native gimmick effects are
not implemented yet.

Save data
---------
Settings are stored in Save/InfinityCreating.json beside the executable.
No account, score upload, or network connection is used.

Controls
--------
Default note lanes: D F J K
Bumpers: adjacent lane combinations
Pause/resume: Space or Esc
Restart from pause: R
Exit to song select from pause: Q

Key bindings and gameplay settings are available from the Settings screens.

This is an unofficial compatibility project. Vivid Stasis and its assets belong
to their respective rights holders.
