# Infinity/Creating handoff (2026-11-23)

> New session: read `IC-AGENTS.md`, then this document. Continue the custom gimmick restoration from the current working tree.

## Workspace and safety

- Project: `E:\infinity-creating` (Unity `6000.3.28f1`)
- Unity editor: `D:\unities\editors\63LTS\Editor\Unity.exe`
- Branch: `main`; HEAD at handoff creation: `275b197be86aa145e5a59b3b173946a9d2f309de`
- The working tree has extensive uncommitted changes and untracked implementation/assets. Preserve them. Never run `git reset --hard`, `git checkout -- .`, or `git clean -fd`.
- Do not touch `WorkSpaceBackup/`.
- Read root `IC-AGENTS.md` and follow its project-specific build, test artifact, scope, and source-of-truth instructions.
- Continue using the `create-vml-vsml-mods` skill when applicable. Before source/mod behavior research, read its `references/pitfalls.md`; for registered chart gimmick requirements, also read `references/gimmick-registration.md`.

## Latest completed work

The referenced chat completed `fx_hue_hue` and `fx_hue_saturation`:

- Added `Assets/Scripts/Play/GimmickHue.cs` and connected the frame state and full-surface fallback through `ProxyPostProcessSettings`, `ProxyCompositeView`, and `ProxyPostProcess.shader`.
- Behavior follows the original Xor YIQ hue rotation and saturation matrix. Hue is a full-turn fraction multiplied by TAU; saturation is intentionally not clamped.
- Effect order: `colorise (-2400) → FX_red (-2300/-2200...) → FX_hue (-1900) → FX_glow`.
- Targeted diagnostics passed (identity, grayscale, negative and >1 saturation, defaults, shader and full-surface path). The previous chat reported the full regression at zero failures and visually checked a 90-degree hue shift in game.
- Latest reported `Assembly-CSharp.dll`: 298,496 bytes; SHA-256 `EB48EC639FB39E8D3144699E7242F50E6949A3AFFABC727A84BBE959C3909F07`.
- Test chart edits were reverted. No release zip was created. Temporary screenshots/logs were moved out of the workspace to `C:\Users\Administrator\AppData\Local\Temp\ic-hue-cleanup-20261119`.

The root `docs/HANDOFF-2026-11-17.md` remains useful historical context for earlier gimmicks and implementation constraints, but this handoff updates the immediate next step.

## Next task

Continue restoring these `obj_custom_gimmick` effects, in order:

1. `wflash`
2. `cover1`, `cover2`, `cover3`
3. `static`

Before implementing, inspect the current source and working tree, then compare against the original GML and the authoritative gimmick description at:

```text
E:\plain-vivid-launcher\dist\mods\Custom Gimmicks v1.14.2\documents\Custom Gimmick说明.md
```

Verify sprite IDs against original code and asset mappings. In particular, `cover1` uses `sp_cover4_0`; do not infer sprite mappings from names. Check actual chart corpus parameter ranges before choosing behavior. Preserve the already tuned FX glow and existing post-processing order.

After implementation, build to `E:\infinity-creating\Build`, validate behavior, and capture an in-game screenshot if useful. Test screenshots/reports/logs go under `TestArtifacts`, never `Build`; clean test artifacts at the end. Do not create a release zip unless explicitly requested. Prefer the computer-use skill for interactive testing; the previous session reported game-window capture timeouts and used the game's `-captureAt` option as a fallback.

## Explicitly deferred by the user

Do not resume these unless the user changes direction:

- `set_resolution`
- `chorus_greenleft_overlay`
- Remaining VSP/VSV work

## Important implementation guardrails

- Do not change `fx_glow` back to linear raw intensity or `max` composition; retain the tuned non-linear response and screen composition described in `docs/HANDOFF-2026-11-17.md`.
- Masked stars must keep per-fragment jacket sampling.
- Do not set `SpriteRenderer.sharedMaterial = null`.
- Scope effort to `obj_custom_gimmick` gimmicks unless another object is required.
- The test chart at `D:\Steam\steamapps\common\vividstasis\Custom Songs\Self\ENCORE.vsm` may be edited for testing, but first inspect its current state and restore temporary edits afterward.
- Do not assume old build/test output still exists; check current files before relying on it.

## Suggested opening prompt for the continuation

```text
Read IC-AGENTS.md, docs/HANDOFF-2026-11-23-WFLASH-COVER.md, and the relevant create-vml-vsml-mods skill references. Preserve the current uncommitted working tree. Continue implementing wflash, cover1/2/3, and static, starting with original GML, official gimmick documentation, sprite mappings, and chart corpus parameter ranges. Build to Build/, validate and visually inspect, and keep all test artifacts out of Build. Do not make a release zip.
```
