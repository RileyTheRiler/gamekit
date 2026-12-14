## Currently Playable

- Verified on Tardis: 2026-12-14; `main` at `443d6c4` (VERSION 0.2.0).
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

- Godot 4.8 baseline on `443d6c4` (`tests/run_all.sh`): **10/10 PASS**
  (exit 0, 13 s) in a fresh `new_game.sh` starter project:
  - 9 GDScript suites: `activity`, `cast`, `dialogue_box`, `journal`,
    `pause`, `save` (rotation/corruption recovery), `social_memory`,
    `story_runner`, `walk_area`.
  - Starter import + `starter boot (120 frames)`.
- Prior audit checks: `new_game.sh` copy/overwrite rejection passed;
  PR #3 `verify_lab_test.sh` passed 12 shell mock cases (tooling only).

## Broken / Blockers

- No GitHub Actions CI; verification runs locally on Tardis.
- PR #2 `kit-assets-2` (`ab6c664`, 0.3.0): draft, unmerged asset validator.
- PR #3 `kit-mechanics-3` (`bd3c808`): draft, stacked on #2;
  mechanics scene and capture tooling lack engine/visual verification.
- `walk_area.gd` appends a destination even if A* returns no route;
  planned motion bypasses clearance checks (static risk, not reproduced).
- No unified spatial save, streaming, scheduled NPCs or asset catalog.

## Parked / Archive Candidates

- Experimental: pose/IK helpers and Blender/Hunyuan pipeline lack
  current runtime/visual checks (cast logic test passes).
- `kit-audit-1` (PR #1, PR #5) is merged into `main`; safe to ignore.
- Identical starter/story example JSON files serve different test paths.
  Keep both. PR #2 GLBs are test fixtures, not disposable game art.
- No file proved safe to move to `_archive/`. Preserve pending PRs.

## Recommended Single Next Step

- Review and verify PR #2 (`kit-assets-2`) locally on Tardis with
  Godot 4.8 (`tests/run_all.sh` and import check) before PR #3.
