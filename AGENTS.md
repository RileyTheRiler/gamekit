# gamekit: instructions for an AI starting a new game

You are building one of Riley's games on gamekit, a reusable layer for Godot 4.8 (GDScript).
Read this file first, then README.md for the module list. Common Dream 3D is the reference game
built on the kit: https://github.com/RileyTheRiler/common-dream-3d (local copy:
C:\Users\riley\Documents\common-dream-3d).

## Start a new game
1. Run `sh new_game.sh <new folder>` in the gamekit repo (https://github.com/RileyTheRiler/gamekit,
   private), or `sh tools/kit/new_game.sh <new folder>` in Common Dream's repo. It copies the starter
   project (`starter/`) and this kit into `<new folder>/addons/gamekit`. The starter opens in
   Godot 4.8 to a floor, a walking stand-in (WASD or click) and a story box (number keys).
2. Put game content outside `addons/`: story data in `data/`, scripts in `scripts/`, art in `assets/`.
   Make shared changes in RileyTheRiler/gamekit, the master repository. Never copy a game's bundled kit back over the master.
3. Use the kit's modules (README.md) instead of writing new versions of them.
4. Check every step the way Common Dream does: seeded replays for story logic, windowed captures
   for anything visual, and a commit per finished step with how it was checked. The kit's own
   checks: `sh tests/run_all.sh <godot binary>` in the gamekit repo (about 5 s). Run
   `runner.check_refs()` on a new story file before walking it.

## Rules
- Spend nothing: free local tools only (Godot, Blender, local Hunyuan3D, free Mixamo), unless
  Riley records a budget.
- Nothing in `addons/gamekit/` may name a specific game's characters, places or rules.
- Rigs use Mixamo names (Hips, Spine, Neck, Head, LeftArm/LeftForeArm/LeftHand, LeftUpLeg/LeftLeg ...)
  or the kit autorig's names (LeftUpperArm/LeftLowerArm, LeftUpperLeg/LeftLowerLeg). The staging
  scripts accept both. Check every new model with `testing/check_assets.gd` (testing/README.md).
- Render movies windowed, never headless.

## Status (2026-12-14)
Version 0.3.0: see CHANGELOG.md for what changed, the audit and the next task. Phase 2 draft is stacked on PR 2. Use the separate mechanics laboratory in testing/README.md; it requires a locally supplied second rig for acceptance. Do not merge, change production movement or advance to Phase 3 until the gate is met.

## Status (2026-12-12)
The kit is being split out of Common Dream one module at a time. Present now: the story runner core
(`story/story_runner.gd`, format in `story/README.md`, check in `tests/story_runner_test.gd`),
Mulberry32, `testing/story_walk.gd` (seeded coverage runs), in `staging/` the pose modifiers, `set_builder.gd`, `walk_area.gd` and `camera_moves.gd`, `ui/dialogue_box.gd`, and the character pipeline in `pipeline/` (sheet to rigged glb with `build_character.py`). Scene flow (`enter`, `choose`) is in the runner. Only the UI route
runner is still in Common Dream; write a small windowed test per game until it arrives.
