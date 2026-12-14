# gamekit

Version 0.3.0 (see `VERSION` and `CHANGELOG.md`). Godot 4.8. Supported: everything below except
what is marked experimental (the story cast), whose format may still change.

The reusable layer under Common Dream: systems any of Riley's Godot games can start from.
Nothing in this folder names a Common Dream character, place or rule. Game content lives
outside `addons/` and uses the kit.

| Folder | What it holds | Status |
| --- | --- | --- |
| `story/` | `story_runner.gd` (story file, expressions, templates, effects, choices, `check_refs()`, saves; cast is experimental; see story/README.md), Mulberry32 seeded random numbers | moved |
| `starter/` | Minimal starter project; `new_game.sh` copies it and the kit into a new folder | new |
| `testing/` | `story_walk.gd`: seeded random playthroughs of any story runner; reports endings, unreached nodes, errors and stuck runs; a game passes a small player for its dice checks. `asset_check.gd` + `check_assets.gd`: model check (rig, clips, budgets, scale, facing, materials, provenance, import). See [testing](testing/README.md) | new |
| `ui/` | `dialogue_box.gd` provides speaker portraits, numbered actions and a fade. See [dialogue usage](ui/README.md). | moved |
| `pipeline/` | Turnaround sheet to rigged, painted, animated glb with free local tools (Hunyuan3D-2mv, Blender). See [pipeline](pipeline/README.md). | moved |
| `tests/` | `run_all.sh` makes a fresh starter game and runs every check plus a 120-frame boot. `story_runner_test.gd`, `cast_test.gd` (cast, saves, errors), `walk_area_test.gd`, `dialogue_box_test.gd`, `asset_check_test.gd` (on `tests/fixtures`). | new |
| `staging/` | Pose modifiers on Mixamo-style rigs: `reach.gd` (two-bone IK to a point), `kneel_pose.gd`, `hold_prop.gd`; `set_builder.gd` (box, post, rod, round piece, light, cached materials); `walk_area.gd` (walkable floor, grid path around blocks, walk or WASD with walk/idle clips); `camera_moves.gd` (cut to a shot, ease-follow) | moved |

Phase 2 draft: the separate [mechanics laboratory](testing/README.md#mechanics-laboratory-phase-2-draft) exercises the existing staging modules. It is not yet runtime-verified; the starter remains unchanged.

Planned moves, each kept only if the 27,000-run replay and the windowed checks still pass:
the UI route runner (a windowed check that clicks through a game's screens). See Common Dream's `docs/foundation.md`.
