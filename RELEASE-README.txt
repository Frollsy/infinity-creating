Infinity/Creating Beta 0.1.0 (Windows x64)
==========================================

Infinity/Creating is a local Vivid Stasis custom-chart player.

This beta adds deterministic note motion, Hold lifecycle fixes, dynamic
background particles, `.vsp` image gimmicks, unified GMK layer priorities,
world-space gameplay HUD, legacy proxy cropping/transforms and full-surface
proxy masks with feathered clipping. Chart-local jacket sequences are preloaded
before playback to avoid stutter during rapid custom-jacket changes. Legacy
proxy composition now applies proxy-only animated hom trails and the uialpha
footer mask. A final 1280x720 composition surface now runs the Custom Gimmicks
custom_main and ram_main post-process shaders before the fixed gameplay HUD is
drawn. Per-proxy sine wave sampling is combined with clipping and feathered
masks in the same shader pass.
Custom trapezoidal projection uses a shader homography rather than an affine
approximation.
World-space HUD chrome joins the proxy capture, while Combo and judgement text
remain fixed on the Draw-GUI layer.
proxyMode00 objects retain their own footer UI. The non-original background mode
can be enabled by the chart with the global VSM mod `proxyblackbg` set to 0;
the default value 1 keeps the original opaque black proxy background.
Legacy VSM per-frame proxy callbacks for quake, spin3D, wiggle and swirl are
now applied after normal timeline sampling.
RAM plane/car overlays and the 00 blip/saturday Draw-GUI extras are supported
when their local artwork is present.
Custom Gimmicks chart text is supported in world space, so it follows proxy
crops and transforms while remaining outside the background-only capture.
Both `<difficulty>_text_<id>.txt` and legacy `<difficulty>_text.txt` files are
read, including all per-ID text transform, alpha, color, scale, spacing,
max-width and alignment mods. Public builds without Content use a system-font
fallback.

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
Legacy proxy rendering still lacks some native UI/particle objects. VSV scroll
warp, imgskew, alternate skins and several native gimmick effects are not
implemented yet.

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
