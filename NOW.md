## Currently Playable

- Audit: 2026-12-14 UTC; `main` at `2a139ec` (VERSION 0.2.0).
- Only main scene: `starter/main.tscn`. A 10 m floor, two blocks,
  capsule stand-in, fixed camera and three-node example story.
- From the repo root, with Godot 4.8 and a fresh destination:
  ```sh
  sh new_game.sh ../gamekit-demo
  godot --path ../gamekit-demo res://main.tscn
  ```
- WASD/arrows or click floor; numbered dialogue choices. Source-wired,
  but launch not verified today. Common Dream is a separate repository.

## Verified Systems

- `new_game.sh`: copy and overwrite rejection passed on a temporary
  partial tree using hash-matched main files; shell syntax also passed.
- PR #3: `sh tests/verify_lab_test.sh` passed all 12 shell mock cases
  on hash-matched files. This verifies tooling, NOT Godot gameplay.
- Main contains wired story runner, choices/effects, dialogue, grid
  movement, seeded StoryWalk and versioned story saves; four GDScript
  tests exist. Commit `6acce4c` reports a historical suite pass.
  No fresh engine pass or CI run exists in the audited evidence.

## Broken / Blockers

- No Godot/Blender executable here; direct Git clone failed DNS.
  Actual runner invocation on partial tree: import exit 127, suite exit 1
  (Godot missing). No GDScript test or scene actually ran.
- No GitHub Actions runs. Tardis/local-only changes are not audited.
- PR #2 `kit-assets-2` (`ab6c664`, 0.3.0): draft, unmerged asset validator.
- PR #3 `kit-mechanics-3` (`bd3c808`): draft, stacked on #2;
  mechanics scene and capture tooling lack engine/visual verification.
- `walk_area.gd` appends a destination even if A* returns no route;
  planned motion bypasses clearance checks. Static risk, not reproduced.
- No unified spatial save, streaming, scheduled NPCs or asset catalog.

## Parked / Archive Candidates

- Experimental: Cast reactions, pose/IK helpers and Blender/Hunyuan
  pipeline; code exists, but current runtime/visual checks are absent.
- `kit-audit-1` is merged and fully ancestral to main; safe to ignore.
- Identical starter/story example JSON files serve different test paths.
  Keep both. PR #2 GLBs are test fixtures, not disposable game art.
- No file proved safe to move to `_archive/`. Preserve pending PRs.

## Recommended Single Next Step

- On Tardis, check out `2a139ec` in a separate worktree and run
  `sh tests/run_all.sh /path/to/godot` with Godot 4.8.
  Record all four test results and 120-frame boot; require exit 0.
  Do not expand the kit until this baseline is confirmed.
