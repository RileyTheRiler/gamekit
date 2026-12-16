## Currently Playable

- Verified on Tardis: 2026-12-16; `main` at `ae56179` (VERSION 0.3.0).
- Only main scene: `starter/main.tscn`. A 10 m floor, two blocks,
  capsule stand-in, fixed camera and three-node example story.
- From the repo root, with Godot 4.8 and a fresh destination:
  ```sh
  sh new_game.sh ../gamekit-demo
  godot --path ../gamekit-demo res://main.tscn
  ```
- WASD/arrows or click floor; numbered dialogue choices. Common Dream
  is a separate repository.

## Verified Systems

- Merged on `main`: PR #2 (`33eb321`), PR #3 (`3358314`), `pr-check.yml`
  (`7ca3a68`), PR #6 (`a34f397`), PR #7 (`a26873c`, `walk_area.gd` turn
  facing + `clear_line()` path string-pull), and `visuals/atmosphere-and-shaders`
  (`ae56179`, Forward+ `mood_presets.gd`, `material_library.gd`, 3 shaders).
- Godot 4.8 on `ae56179` (`tests/run_all.sh` with `GAMEKIT_LAB_REQUIRE_MODEL=1`
  + `delphine_rigged_v1.glb`, 17 s): **13/13 PASS**.
- Phase 2 two-rig `tests/verify_lab.sh` on Tardis (RTX 5050, 1080p Forward+,
  `figure_ok.glb` + `delphine_rigged_v1.glb`): all steps exit 0; max heading
  `11.88°`; 162.8–163.0 FPS (`p50 6.06 ms`, `p99 6.09–6.29 ms`); clips reviewed.
- `visuals/` 1080p Forward+ check (4 moods, wet stone, triplanar, 300 instanced
  foliage, SSAO/SSIL/glow/fog): **165.0 FPS** (`p50/p99 6.06 ms`, 42 draws),
  including `volumetric_fog=true`; Godot 4.8 `--import` exit 0, clean `uid://`.
- Common Dream Night Eleven replay: **27,000/27,000 identical**, 0 errors.

## Broken / Blockers

- No failing tests on `main`.
- Minor visual notes: `mood_presets.gd` keeps `fog_sky_affect=1.0` (flattens
  sky zenith); Delphine's procedural `idle` doesn't reset `sit` leg tracks in
  lab `stand`/`reach`.
- Common Dream sync note: `shore.gd:107` (`path.size() > 1`) will need `>= 1`
  once Common Dream pulls the string-pulled `walk_area.gd`.
- No unified spatial save, streaming, scheduled NPCs or asset catalog.

## Parked / Archive Candidates

- Experimental: pose/IK helpers and Blender/Hunyuan pipeline lack current
  runtime/visual checks (cast logic test passes).
- Identical starter/story example JSON files serve different test paths.
  Keep both. `tests/fixtures/*.glb` are CC0 test fixtures, not game art.
- No file proved safe to move to `_archive/`.

## Recommended Single Next Step

- Polish `visuals/mood_presets.gd` (`fog_sky_affect = 0.25`) and wire
  `mood_presets.gd` + `material_library.gd` into `starter/scripts/main.gd`,
  then verify the upgraded starter windowed at 1080p on Tardis.
