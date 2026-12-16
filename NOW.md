## Currently Playable

- Verified on Tardis: 2026-12-16; `main` (VERSION 0.3.0).
- Only main scene: `starter/main.tscn`. Forward+ golden-hour sky and
  shadows (`mood_presets.gd`), wet-stone floor, stone/wood blocks
  (`material_library.gd`), walking stand-in and three-node story box.
- From the repo root, with Godot 4.8 and a fresh destination:
  ```sh
  sh new_game.sh ../gamekit-demo
  godot --path ../gamekit-demo res://main.tscn
  ```
- WASD/arrows or click floor; numbered dialogue choices. 1080p windowed
  starter verified on Tardis: **164.94 FPS** (`p50 6.08 ms`, `p99 6.68 ms`).

## Verified Systems

- Merged on `main`: PR #2 (`33eb321`), PR #3 (`3358314`), `pr-check.yml`
  (`7ca3a68`), PR #6 (`a34f397`), PR #7 (`a26873c`, `walk_area.gd` turn
  facing + `clear_line()` path string-pull), `visuals/atmosphere-and-shaders`
  (`ae56179`), plus `fog_sky_affect=0.25` and starter Forward+ wiring.
- Godot 4.8 strict two-rig `tests/run_all.sh` (`delphine_rigged_v1.glb`,
  17 s): **13/13 PASS**.
- Post-string-pull `tests/verify_lab.sh` on Tardis (RTX 5050, 1080p Forward+,
  `figure_ok.glb` + `delphine_rigged_v1.glb`): all steps exit 0; 534 frames,
  max heading `11.91°`, 162.95 / 161.91 FPS (`p50 6.06 ms`, `p99 6.25/7.50 ms`).
- `visuals/` 1080p Forward+ check (4 moods, wet stone, triplanar, 300 instanced
  foliage, SSAO/SSIL/glow/fog + `volumetric_fog=true`): **165.0 FPS**
  (`p50/p99 6.06 ms`, 42 draws); Godot 4.8 `--import` exit 0, clean `uid://`.
- Common Dream checks on Tardis: Night Eleven replay **27,000/27,000
  identical** (0 errors); `shore.gd` **14/14 PASS** with `walk_area.gd`
  (once `shore.gd:107` allows `path.size() >= 1`).

## Broken / Blockers

- No failing tests on `main`.
- Minor visual note: Delphine's procedural `idle` doesn't reset `sit` leg
  tracks in lab `stand`/`reach`.
- Common Dream sync note: update `shore.gd:107` (`path.size() > 1` → `>= 1`)
  when Common Dream pulls the string-pulled `walk_area.gd`.
- No unified spatial save, streaming, scheduled NPCs or asset catalog.

## Parked / Archive Candidates

- Experimental: pose/IK helpers and Blender/Hunyuan pipeline lack current
  runtime/visual checks (cast logic test passes).
- Identical starter/story example JSON files serve different test paths.
  Keep both. `tests/fixtures/*.glb` are CC0 test fixtures, not game art.
- No file proved safe to move to `_archive/`.

## Recommended Single Next Step

- Pick Phase 3's next GameKit module (unified spatial save, asset catalog,
  or concept-sheet UI theme pass on `ui/`).
