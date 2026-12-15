## Currently Playable

- Verified on Tardis: 2026-12-15; `main` at `7ca3a68` (VERSION 0.3.0).
- Only main scene: `starter/main.tscn`. A 10 m floor, two blocks,
  capsule stand-in, fixed camera and three-node example story.
- From the repo root, with Godot 4.8 and a fresh destination:
  ```sh
  sh new_game.sh ../gamekit-demo
  godot --path ../gamekit-demo res://main.tscn
  ```
- WASD/arrows or click floor; numbered dialogue choices. Headless
  import and 120-frame boot verified on Godot 4.8; windowed launch not
  checked today. Common Dream is a separate repository.

## Verified Systems

- PR #2 (`kit-assets-2`, `33eb321`), PR #3 (`kit-mechanics-3`, `3358314`),
  and `.github/workflows/pr-check.yml` (`7ca3a68`) are merged on `main`.
- Godot 4.8 on `7ca3a68` (`tests/run_all.sh`, 18 s): **12/13 PASS, 1 FAIL**:
  - Passing: starter import, `activity`, `asset_check`, `cast`,
    `dialogue_box`, `journal`, `pause`, `save`, `social_memory`,
    `story_runner`, `walk_area`, `check_assets` CLI (good 0, broken 1),
    and `starter boot (120 frames)`.
  - Failing: `mechanics_lab_test.gd` (see Blockers).
- `tests/verify_lab_test.sh` on Tardis Git Bash: **12/12 PASS** (exit 0,
  14 s; shell mocks only).
- `.tscn` check (`starter/main.tscn`, `testing/mechanics_lab.tscn`):
  clean script refs, no broken `uid://`, Godot 4.8 `--import` exit 0.

## Broken / Blockers

- `mechanics_lab_test.gd` fails on `main` (`figure_ok.glb`: facing
  exceeded `15.0°` at tick 30, max `34.99°`), reproducing `walk_area.gd`
  turn-interpolation lag. Blocks `pr-check.yml` `godot-tests` on PRs.
- Phase 2 remains open: no two-rig `verify_lab.sh` run with a locally
  approved character GLB, no 1080p windowed review or Tardis timings.
- `walk_area.gd` appends a destination even if A* returns no route;
  planned motion bypasses clearance checks (static risk, not reproduced).
- No unified spatial save, streaming, scheduled NPCs or asset catalog.

## Parked / Archive Candidates

- Experimental: pose/IK helpers and Blender/Hunyuan pipeline lack
  current runtime/visual checks (cast logic test passes).
- `kit-audit-1` (PR #1, PR #5) is merged into `main`; safe to ignore.
- Identical starter/story example JSON files serve different test paths.
  Keep both. `tests/fixtures/*.glb` are CC0 test fixtures, not game art.
- No file proved safe to move to `_archive/`.

## Recommended Single Next Step

- Open a `mechanics/` PR (Claude) fixing `staging/walk_area.gd` turn
  facing without relaxing `mechanics_lab_test.gd`, then verify on Tardis
  with Godot 4.8 (`tests/run_all.sh`, `verify_lab.sh` with a local
  approved character GLB, and Night Eleven replay check).
