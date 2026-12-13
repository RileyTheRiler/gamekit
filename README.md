# gamekit

The reusable layer under Common Dream: systems any of Riley's Godot games can start from.
Nothing in this folder names a Common Dream character, place or rule. Game content lives
outside `addons/` and uses the kit.

| Folder | What it holds | Status |
| --- | --- | --- |
| `story/` | `story_runner.gd` (story file, expressions, templates, effects, choices; see story/README.md), Mulberry32 seeded random numbers | moved |
| `starter/` | Minimal starter project; `tools/kit/new_game.sh` copies it and the kit into a new folder | new |
| `testing/` | `story_walk.gd`: seeded random playthroughs of any story runner; reports endings, unreached nodes, errors and stuck runs; a game passes a small player for its dice checks | new |
| `ui/` | `dialogue_box.gd` provides speaker portraits, numbered actions and a fade. See [dialogue usage](ui/README.md). | moved |
| `pipeline/` | Turnaround sheet to rigged, painted, animated glb with free local tools (Hunyuan3D-2mv, Blender). See [pipeline](pipeline/README.md). | moved |
| `tests/` | `story_runner_test.gd` checks `story/example_story.json`. `dialogue_box_test.gd` checks speakers, focus, shortcuts and fades. | new |
| `staging/` | Pose modifiers on Mixamo-style rigs: `reach.gd` (two-bone IK to a point), `kneel_pose.gd`, `hold_prop.gd`; `set_builder.gd` (box, post, rod, round piece, light, cached materials); `walk_area.gd` (walkable floor, grid path around blocks, walk or WASD with walk/idle clips); `camera_moves.gd` (cut to a shot, ease-follow) | moved |

Planned moves, each kept only if the 27,000-run replay and the windowed checks still pass:
the UI route runner (a windowed check that clicks through a game's screens). See Common Dream's `docs/foundation.md`.
