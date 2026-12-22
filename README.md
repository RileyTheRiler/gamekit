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
| `templates/` | Starter `AGENTS.md` (team lanes, verification, architecture, human-owned gates), `NOW.md` (under 60 lines) and `CLIP_DECONSTRUCTION.md` for each new game to copy; checked by `tests/templates_test.sh` | new |
| `tests/` | `run_all.sh` makes a fresh starter game and runs every check plus a 120-frame boot. `story_runner_test.gd`, `cast_test.gd` (cast, saves, errors), `walk_area_test.gd`, `dialogue_box_test.gd`, `asset_check_test.gd` (on `tests/fixtures`). | new |
| `staging/` | Pose modifiers on Mixamo-style rigs: `reach.gd` (two-bone IK to a point), `kneel_pose.gd`, `hold_prop.gd`; `set_builder.gd` (box, post, rod, round piece, light, cached materials); `walk_area.gd` (walkable floor, grid path around blocks, walk or WASD with walk/idle clips); `camera_moves.gd` (cut to a shot, ease-follow) | moved |

Phase 2 draft: the separate [mechanics laboratory](testing/README.md#mechanics-laboratory-phase-2-draft) exercises the existing staging modules. It is not yet runtime-verified; the starter remains unchanged.

Planned moves, each kept only if the 27,000-run replay and the windowed checks still pass:
the UI route runner (a windowed check that clicks through a game's screens). See Common Dream's `docs/foundation.md`.

### Ambient activity

Use one `staging/activity_picker.gd` instance per simulation. Supply a seed for repeatable tests.
Advance it with elapsed seconds while active. Set `facts` to a snapshot of game state and
call `notify_event(key, lifetime_seconds)` for transient stimuli. A successful selection
consumes its event. Independent channels track their own last choice and cooldowns.

```gdscript
var picker = preload("res://addons/gamekit/staging/activity_picker.gd").new(42)
picker.facts = {"open":true}
picker.advance(0.5)
picker.notify_event("arrival", 3.0)
var action = picker.choose("host", [
    {"id":"greet", "event":"arrival", "when":{"open":true}, "priority":2, "cooldown":8},
    {"id":"tidy", "weight":2}, {"id":"rest"}
])
```

Each option needs a unique string id in its channel. Highest eligible priority wins,
then weighted random selection avoids an immediate repeat when possible. Pass only
currently feasible actions. The caller executes the returned dictionary, or waits
on an empty result. Extra fields can hold routes, animation names or lines.

### Social memory

Create one `staging/social_memory.gd` instance per campaign and call `enter(place_id)` once
per visit. Use stable IDs for people and events. `remember(person, event)` returns true once
per visit. `recall` gives the latest place, visit and count, or an empty dictionary.
`earlier` checks whether the latest occurrence predates this visit. Use `adjust(a,b,delta)`
to change how A feels about B from −3 to +3. Call it both ways for mutual changes.
Read `affinity(a,b)` when building activity options. Include `snapshot()` in a save and
call `restore(data)` with that trusted snapshot on load. A new instance starts empty.

### Durable story saves

Use `preload("res://addons/gamekit/story/save_slot.gd").new("user://campaign.")` once per slot.
Call `slot.save_text(runner.to_save(extra))` and check the boolean result. Put RNG state,
social memory snapshots and any pending actions in extra. On startup, `slot.load_text()`
returns the newest checksum-valid text or an empty string. Select the matching story runner
before calling `from_save(text)`. Check for a null result. Two generations rotate under
the supplied path prefix. `slot.recovered` indicates a damaged generation was detected.
Use a separate prefix for automated tests. The parent directory must already exist.

### Pause and manual saves

Add `ui/pause_menu.gd` as a child and enable `can_pause` during gameplay. Esc pauses
the tree. Set `count` for the number of manual slots (default five). Assign `describe`
a callable taking a slot index and returning a short description or an empty string.
Index zero is reserved for the autosave. Connect `save_requested(index)`,
`load_requested(index)` and `title_requested()` to the host. Use one SaveSlot prefix
per index. The host calls `home(message)` after saving, or `close(false)` after a
successful load. Set `note.text` to display a failure. Call `open(true)` to browse
from the title. The menu restores the previous pause state when closed.

### Journal

Create one `story/journal.gd` per campaign. Call `put(section, stable_key, title, body)`
for discovered information. Updating the same entry preserves its annotation. Supply
`pause_menu.journal_provider` with a callable returning the model to enable the Journal
button. The view shows sections in insertion order and reserves My Notes for the general
notebook. Notes are plain text, updated in the model while typing. Connect
`journal_closed` to your checkpoint handler. Include `journal.snapshot()` in each
save and use `journal.restore(data)` on load. Games can rebuild derived sections from
known story facts, keeping only notes and discovery records in the save.
