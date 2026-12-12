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
   Do not edit the kit copy for one game; improve the kit in Common Dream's repo and copy it again.
3. Use the kit's modules (README.md) instead of writing new versions of them.
4. Check every step the way Common Dream does: seeded replays for story logic, windowed captures
   for anything visual, and a commit per finished step with how it was checked. The kit's own
   check: `godot --headless --path <project> -s res://addons/gamekit/tests/story_runner_test.gd`.

## Rules
- Spend nothing: free local tools only (Godot, Blender, local Hunyuan3D, free Mixamo), unless
  Riley records a budget.
- Nothing in `addons/gamekit/` may name a specific game's characters, places or rules.
- Rigs are Mixamo-style (Hips, Spine, Neck, Head, LeftArm/LeftForeArm/LeftHand ...). The
  character pipeline in Common Dream's `tools/chars` and `tools/isa` makes rigs with these names.
- Render movies windowed, never headless.

## Status (2026-12-12)
The kit is being split out of Common Dream one module at a time. Present now: the story runner core
(`story/story_runner.gd`, format in `story/README.md`, check in `tests/story_runner_test.gd`),
Mulberry32, `testing/story_walk.gd` (seeded coverage runs), and in `staging/` the pose modifiers, `set_builder.gd`, `walk_area.gd` and `camera_moves.gd`. Scene flow (`enter`, `choose`) is in the runner. The dialogue box
and the UI route runner are still in Common Dream's `godot/scripts/` and move here next
(order in Common Dream's docs/foundation.md). Until they arrive, copy them from Common Dream and
keep game-specific names out.
