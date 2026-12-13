# Changelog

Versions are in `VERSION`. "Experimental" parts may change format between minor versions; everything
else keeps working story files, saves and scenes across minor versions.

## 0.2.0 (2026-12-13), iteration 1: audit and stabilization

**Repository:** RileyTheRiler/gamekit, branch `kit-audit-1`, baseline `a92a23e` (GitHub main, Dec 12
17:01 MST). Riley's PC was offline; its local kit and Common Dream are about a day ahead of GitHub,
so this baseline is GitHub's. GitHub common-dream-3d (`348ab24`, Dec 11) predates the kit and runs
Night Eleven v0.2 on its own runner, so no Common Dream integration could be run from here.

**Baseline tests (Godot 4.8 stable, Linux headless, in a starter made by new_game.sh):**
story_runner PASS, dialogue box PASS. No other automated checks existed.

### Audit: confirmed defects (each reproduced, then fixed)
1. `walk_area.gd` used a fixed grid (`Rect2i(-20, -25, 32, 53)` cells = x -4..2.4 m). In the starter,
   clicking the right or far side of the floor gave an engine error and a straight-line walk through
   the blocks. 3 of 4 test goals failed on `a92a23e`. Now the grid covers `limits` unless a game sets
   `region`; a goal outside a set region gives no path.
2. Story errors were silent: a choice to a missing node, an out-of-range choice index, `add`/`push`
   on a missing state key or an unknown effect macro raised a script error, left `errors` empty and
   returned `{}`, which then crashed StoryWalk. Now each goes to `errors` with its node, and StoryWalk
   lists the seed as stuck.
3. The starter's `main.gd` bypassed `enter`/`choose`, so `enter` effects, `with`, endings, the
   transcript and every game hook ran in tests but not in the starter game. It now uses them (shorter).
4. `reach.gd`, `hold_prop.gd`, `kneel_pose.gd` used `assert` to catch rigs without Mixamo names;
   asserts vanish in exported builds and the next frame crashed. They now report and switch off.
5. Docs named paths from Common Dream (`tools/kit/new_game.sh`, `--path godot`, `harness.js`).
6. `pipeline/autorig.py` names the armature `IsaRig`, a Common Dream name in the kit. Not changed:
   Common Dream may look the node up by name, and it cannot be checked from here.

### Audit: improvements, not defects
- Two sources of truth: AGENTS.md says "improve the kit in Common Dream's repo and copy it again",
  but this repo is where new kit work lands. A sync from Common Dream would undo this version.
- No asset check for pipeline output (bone names, `walk`/`idle` clips, triangle count). Next task.
- `build_character.py` defaults to a Windows Blender path; `--blender` covers other machines.
- Hunyuan3D-2 is under the Tencent Hunyuan 3D 2.0 Community License: not licensed in the EU, UK or
  South Korea, and needs a separate licence above 1 million monthly users. Mixamo needs a free Adobe
  account. Neither is a problem for Riley today; note it before any store release.
- Not run here (needs Tardis's GPU and Blender 5.3): the whole pipeline. Read from code only; it is
  seeded (12345) and every stage checks its output file exists.
- Security: saves are player-editable, so they load with `JSON.to_native` (no objects). Nothing else
  reads outside `res://`/`user://`.
- Dialogue: numbered buttons, focus and keyboard shortcuts work; no text size or contrast settings
  (accessibility, later).

### Added
- `check_refs()`: static story check (missing nodes, macros, tables, cast names, unparseable
  expressions). Night Eleven v0.4: 0 problems in 3 ms; finds both of two faults planted in a copy.
- Saves: `to_save`/`from_save`/`save_file`/`load_file`, `save_version`, `_migrate`. Ints, floats and
  nulls survive. A save after two choices, loaded into a fresh runner, finishes with a transcript
  identical to the run that never stopped.
- Cast (experimental): per-character knowledge, directed feelings, memory, obligations and state in
  `st.cast`, with authored reaction rules run by one `cast` effect op. See story/README.md.
  Why it exists: the Dec 13 reconcile found Night Eleven's story state covers goals, promises,
  secrets and memory as global flags but has no directed character-to-character relationships, no
  way to keep one character's knowledge from another's, and no way for characters to act on their
  own. It is one effect op plus six read helpers inside the runner, not a second narrative system.
  The op is namespaced because Night Eleven already uses the `tell` and `settle` effects and a
  `people` key; the first draft used those names and would have broken it.
- `tests/cast_scene.json` + `tests/cast_test.gd`: the validation scene (two characters, one player,
  one storeroom, one flask of oil, competing obligations, a wrong belief, a remembered slight,
  four endings). `tests/walk_area_test.gd`. `tests/run_all.sh` (all checks plus a 120-frame starter
  boot, about 5 s). `VERSION`.

### Tests actually run (this branch, Godot 4.8 Linux headless)
`sh tests/run_all.sh`: cast PASS, dialogue box PASS, story_runner PASS, walk_area PASS, starter boot
PASS (exit 0, 5.1 s). The cast check covers: 400 seeded walks reach all 4 endings with no errors;
seed 7 twice gives identical transcripts; 40 seeds give 3+ endings; refusal; help remembered beats
an obligation; a wrong belief stops action; the same fact leads to opposite actions under different
feelings; knowledge stays with whoever was told; one event read two ways from different memories;
save/load continuity; migration; refusal of newer, foreign and junk saves; broken references reported
with seeds. walk_area_test against the old `walk_area.gd`: FAIL as expected.

### Compatibility
- Story files, effects and subclasses written for 0.1 behave the same, except that the errors above
  are now reported instead of crashing. New reserved names: the `cast` effect op, the `cast` data
  and state keys, and runner methods `knows`, `belief`, `feels`, `recalls`, `owes`, `state_of`,
  `new_cast`, `check_refs`, `to_save`, `from_save`, `save_file`, `load_file`, `_migrate`. A game
  method with one of those names overrides the kit's (Night Eleven v0.4 on GitHub uses none).
- `walk_area.region` now defaults to empty (cover `limits`). A game that relied on the old default
  grid gets the same paths inside it and working paths outside it.
- On Tardis, Godot 4.8 matched 27,000/27,000 Night Eleven v0.5 runs at 2f47064 with zero engine errors.

### Tardis follow-up (December 12, Mountain Time)
- Fixed false success in tests/run_all.sh. Simulated import exit 19 and boot exit 17 each
  produced status 0 before the fix and status 1 afterward. Tests reject script errors
  and explicit FAIL lines while allowing expected diagnostics from invalid inputs.
- Shell syntax passed. The real fresh starter passed cast, dialogue box, story_runner,
  walk_area and 120 frames of boot. No runtime code changed in this follow-up.
- Corrected AGENTS.md to identify this repository as the master.

### Decisions made without creative direction
- The cast is opt-in and experimental; Night Eleven is not migrated to it (no demonstrated need yet).
- Rules are ordered and authored; no personality numbers decide behaviour.
- `IsaRig` left as is (see defect 6).

### Coordination notes
GameKit is the master. Tardis had no unported local kit changes. Never sync a game's copy back here.

### Next task
Pipeline output check: a headless Godot script that loads a character `.glb` and reports Mixamo bone
names, `idle`/`walk` clips, triangle count against a budget, and texture size. Accept when it passes
every built Common Dream character on Tardis and fails a glb with a renamed bone.

## 0.1.0 (2026-12-12)
First standalone copy from Common Dream (`5eaac65` to `a92a23e`): story runner, Mulberry32, StoryWalk,
staging, dialogue box, starter, character pipeline.
