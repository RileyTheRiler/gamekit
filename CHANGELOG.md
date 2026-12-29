# Changelog

Versions are in `VERSION`. "Experimental" parts may change format between minor versions; everything
else keeps working story files, saves and scenes across minor versions.

## Unreleased (2026-12-29 UTC): save contract

- `SaveSlot` says what a load found (`Status`: Empty, Good, Recovered, Unreadable, TooNew), including a
  lost second file. `Save(body, overwrite)` returns a `SaveResult`; `SaveText` still returns true or false.
- **Behavior change:** saving is refused, unless the game passes `overwrite`, when no file can be read,
  the newest save is from a newer game version, or another `SaveSlot` saved since this one loaded. A
  locked file always refuses. Games should ask the player, as `StarterController` does.
- Set `SaveSlot.Check = runner.CheckSave` so a save with a right checksum but broken contents falls back
  to the previous one. Without `Check`, only checksums are looked at.
- `SocialMemory`, `ActivityPicker` and `NpcSim` `Restore` throw `FormatException` on missing or wrong
  top-level parts and leave the running game unchanged. Existing save files load as before.

## Unreleased (2026-12-24 UTC): audit fixes

- `WalkArea.ClearLine` no longer passes through the exact corners or along the blocked edges of an
  obstacle, which left actors walking on the spot. New `TryFindOpenNear`.
- `CastDirector.SummonAll` always finishes. Members step onto seats inside an obstacle (within
  `SeatReach`, 1 m) and off them again. Members with no route stay put and raise `SeatUnreachable`;
  `AllMembersSeated` now means everyone who can get there has.
- `NpcSim.MaxActionsPerChain` (3; 0 for no limit) stops NPCs answering each other forever. At the
  limit an NPC's visible actions are blocked with the reason `chain limit`. Older saves still load.
- `ActivityPicker` has `Snapshot` and `Restore`.
- Story files, `add` and `floor` keep decimals instead of cutting them off, and `push` onto something
  that is not a list is reported in `Errors` instead of crashing. Whole-number stories play the same.
- 3 new core suites and 2 new EditMode tests.

## Unreleased (2026-12-22 UTC): Unity only

- Removed the Godot kit: `staging/`, `starter/`, `testing/`, `ui/`, `visuals/`, the `.gd` files in
  `story/` and `tests/`, `new_game.sh`, `tests/run_all.sh`, `tests/verify_lab.sh`, `tests/fixtures/`
  and the Godot CI job. Last present at `e640d07`. Entries below describe that code.
- Kept `story/example_story.json` and `tests/cast_scene.json`: the C# core tests play them.
- No Unity version yet: reach, kneel and hold-prop poses; the graybox set builder; the mechanics
  lab; WASD wall sliding; dialogue portraits and fade; pause menu overwrite and load prompts,
  return to title and keyboard focus; ORM maps on `metal`; and in the model check, facing,
  looping and empty clips, the command line and CSV log.
- CI now runs the C# core tests with .NET 9, the templates check and the new
  `tests/unity_only_test.sh`, which fails if a Godot file is tracked.

## Unreleased (2026-12-18 UTC): AI-team templates

- New `templates/`: a game-neutral starter `AGENTS.md` (Builder A logic / Builder B visuals /
  Overseer / Human lanes, zero-trust verification, measure-don't-guess, logic-presentation wall,
  scrap-after-2-3-patches, asset order, human-owned audio and merge gates, a Lessons list), a
  `NOW.md` skeleton (under 60 lines) and `CLIP_DECONSTRUCTION.md` (6-step reference clip checklist).
- `tests/templates_test.sh` (shell only, also run by `tests/run_all.sh`) checks the sections,
  lanes and 6 steps are present, both template and repo `NOW.md` stay under 60 lines, and no
  template names a game, person or machine. It proves itself on 9 deliberately broken copies, and
  fails on the old tree (no templates).

## Unreleased (2026-12-22 UTC): NPC personalities (experimental)

- New in `GameKit.Core`: `NpcLibrary` loads NPC traits, goals, beliefs and behavior rules from JSON and
  lists every mistake; `NpcRelationships` keeps one-way feelings on 14 axes; `NpcSim` turns events an
  NPC can perceive into an appraisal, feelings and a seeded, weighted choice, reported as `NpcEvent`s,
  with save and restore; `NpcScenarioLab` plays written situations over many seeds.
- `story/example_npcs.json` (Mara Venn and an invented contrast NPC) and
  `story/example_npc_scenarios.json` (8 situations). 7 new core suites and 2 EditMode tests.
- `SocialMemory` is unchanged; its -3 to 3 affinity is separate from the new relationship axes.

## Unreleased (2026-12-16 UTC): walk turn facing

- `staging/walk_area.gd` `move()` turns the actor before stepping and scales the step by how far
  it still faces off its way: full speed under 6 degrees, slowing evenly to a stop at 12
  (`turn_gate`), so sharp corners turn on the spot instead of walking sideways. New optional
  vars `turn` (9.0, the old rate) and `turn_gate` (12.0); existing APIs unchanged.
- `tests/walk_area_test.gd` walks 45, 90 and 180 degree corners, a zigzag and a planned route
  round a block at 60 Hz: every moving tick within 15 degrees of facing, never in a block,
  arrives, and two runs match exactly. Fixes the `mechanics_lab_test.gd` tick-30 facing failure.
- `plan_to()` pulls the grid route straight with `clear_line()` (farthest visible point from
  `from`, then from each kept point), so open floor gives one straight leg instead of a grid
  staircase that made the actor stop at every kink. Routes still bend at blocks, and every kept
  leg passes `clear_line()`. `_pace()` returns full speed when `turn_gate` is 0 or less.
- `tests/walk_area_test.gd` also walks a 4.14 m open diagonal: no kinks over `turn_gate`, done
  in 2.07 s at 60 Hz (old code: 21 kinked points, 4.18 s). The far-side route check now only
  requires a path ending on the goal, since straight routes have fewer points.
- Checked in the cloud with Godot 4.8 Linux headless: `tests/run_all.sh` 13/13 PASS
  (`mechanics_lab` fixture max heading 11.91 degrees). The new tests fail on the old code.

## Unreleased (2026-12-14 UTC), iteration 3: mechanics laboratory draft

**Repository:** RileyTheRiler/gamekit; branch `kit-mechanics-3`, baseline PR 2 head
`ab6c664e26f0c4cc0e822fdb8562ae10d7fcb6a7` (version 0.3.0). PR 2 is still draft;
this work is stacked on that branch to keep its asset validator and fixture available.

### Changes / files
- Added `testing/mechanics_lab.gd` and `testing/mechanics_lab.tscn`: a separate fixed-step
  course using existing WalkArea, CameraMoves, KneelPose, Reach, DialogueBox and AssetCheck.
- Added `tests/mechanics_lab_test.gd`, auto-discovered by run_all.sh: fixture and optional
  local second model, strict heading, path, arrival, disk restore, phases and replay trace checks.
- Updated testing/README.md, README.md, AGENTS.md and this checkpoint. No starter, runtime,
  version, Common Dream, game assets or existing tests changed.

### Checks actually run
- Read PR 2 metadata and the relevant source at its pinned head; reviewed existing APIs.
- Local Python calculation of WalkArea's 60 Hz turn interpolation: a sudden 45 degree
  direction change leaves 38.25 degrees error on the first frame; a 90 degree change leaves
  76.5 degrees. This reproduces the mathematical limitation, not actual Godot movement.
- No Godot binary or GDScript linter in the execution environment; direct Git network access
  is unavailable. No headless, import, windowed or replay test was executed in this iteration.
  Prior checkpoint results are historical. All new tests are unverified.

### Performance / known limitations
- No Tardis measurements or screenshots/clips. The windowed lab reports frame timing and
  camera translation when not recording; capture and actual visual review remain mandatory.
- Strict 15 degree facing may fail on turns (see calculation). Do not weaken the gate.
- Position and yaw round trip is a lab-only JSON fixture, not a production save migration.
- Path clearance is grid/actor-centre based, not physics body collision. The fixture's simple
  clips do not establish foot placement or realistic seating. Pose modifier rendering needs
  windowed review. The lab tests do not measure production scene-transition hitches.
- A real game rig is supplied locally via GAMEKIT_LAB_MODEL; strict acceptance uses
  GAMEKIT_LAB_REQUIRE_MODEL=1. No game-specific asset or path is embedded in shared code.

### Compatibility / decisions / coordination
- Version stays 0.3.0 until Phase 2 is accepted. No new runtime APIs or game-specific behavior.
- Proposed course: one block, 0.4 m clearance margin, 0.075 m arrival tolerance, fixed 60 Hz.
  These are test choices, not approved game design. Root/camera/clip/bone trace equality is
  not pixel equivalence. The strict heading limit is not waived at turns.
- No merge, main push, deployment or paid services. Keep the lab PR stacked on PR 2;
  after PR 2 merges retarget the lab PR to main and verify the diff. Do not overwrite the kit
  from a game or modify Tardis without applicable approval.

### Follow-up (December 14 UTC): evidence collection
- Baseline PR 3 head `463e78d`; same draft branch, still stacked on PR 2.
- Added `tests/verify_lab.sh`: one local command for strict two-rig tests, preserved diagnostic
  logs, 1080p windowed videos and separate real-time performance logs. Fresh evidence directory
  outside the kit; rejects an identical copy of the fixture as the second rig. No runtime
  or existing test modifications. Updated testing/README.md with command and limitations.
- Added `tests/verify_lab_test.sh`. Actually executed shell syntax checks for both scripts
  and the mock suite locally: 12/12 cases passed (success, failed suite/import/capture,
  absent video/timing, script error with zero exit, duplicate fixture, overwrite, missing model,
  unavailable engine, evidence inside repo). Failure evidence preserved; import failure stops
  capture. GitHub readback blob hashes matched locally tested files:
  verifier 74466a36cc30bb3858bf42c868a5b4ff27baada2,
  mock test 51c978b7a48f17eb2e01c0190e7b0a21f1b05c8e.
- Confirmed by local filesystem/command checks that Godot and a GDScript linter are absent.
  Direct GitHub Git access failed DNS resolution; Tardis remains inaccessible. No Godot
  tests, visual results, or performance results in this follow-up. Mock timings and movies
  were disposable test data, never actual evidence. Windows/Git Bash execution unverified.
- Decision: collect captures even after suite failure for diagnosis, but exit nonzero.
  Evidence collection is not acceptance: human visual review and evaluation of actual
  timing values remain mandatory. Do not weaken the heading gate or move to later phases.

### Next task / acceptance
On a machine with Godot 4.8, run the full suite with GAMEKIT_LAB_REQUIRE_MODEL=1 and a locally
approved real character. Reproduce failures, fix only demonstrated problems, then rerun all
existing tests and capture both figures windowed at 1080p. Record actual commands, exits,
visual review (no sliding/clipping), p50/p99 and FPS. Confirm Night Eleven replay after any
shared runtime change. Phase 2 is not accepted; Phases 3–5 remain on hold.

## 0.3.0 (2026-12-14), iteration 2: reconcile and model check

**Repository:** RileyTheRiler/gamekit, branch `kit-assets-2`, baseline `2a139ec` (main after PR 1).
Common Dream was read from GitHub branch `backup/tardis-2026-12-12` at `0ada1b6` (Dec 12 20:22 MST).
Tardis may hold later work. The device was offline, so nothing was read from it.

### Reconcile (Phase 0)
- Master: gamekit `main` `2a139ec` = PR 1 (`2f47064`) + `6acce4c` (run_all.sh failure detection,
  AGENTS.md names this repo as master). No other branches hold unmerged work.
- Common Dream's bundled copy (`godot/addons/gamekit` at `0ada1b6`) matches `2f47064` file for file. It
  differs from master only in AGENTS.md, CHANGELOG.md and tests/run_all.sh (`6acce4c`, docs and test
  tooling, no runtime code). `tools/kit/sync_kit.sh` refuses to copy a game's copy over the master.
- The 27,000-run Night Eleven v0.5 replay with the 0.2.0 runner passed on Tardis (`0ada1b6`,
  27,000 identical, zero engine errors), so the open step from 0.2.0 is closed.
- GitHub `main` of common-dream-3d (`348ab24`, Dec 11) is far behind the backup branch (107 commits).
- Stable: story runner, StoryWalk, Mulberry32, dialogue box, staging, starter, saves, check_refs,
  model check. Experimental: cast. Not yet built: UI route runner (still in Common Dream).

### Added
- `testing/asset_check.gd` and its command line `testing/check_assets.gd` (testing/README.md). Checks
  the skeleton (both Mixamo and autorig names), skinning, +Z facing, required clips and their tracks,
  triangle and texture budgets, height and floor (skinned meshes measured as the skeleton places
  them), materials in the file, provenance from a sidecar or CSV log, license, and Godot import.
- `tests/fixtures/`: original CC0 box figures from `make_fixtures.gd`. `figure_ok` and `crate_ok`
  pass. The broken ones have a missing bone, a missing clip, 100x scale, a -Z facing, a 0.6 m lift
  and a missing material. Budgets are tested by tightening the rules. About 280 KB, imported in every
  new game.
- `tests/asset_check_test.gd`. `run_all.sh` also checks the command's exit codes.

### Fixed
- AGENTS.md and pipeline/README.md said the autorig makes Mixamo names. It makes `LeftUpperArm`,
  `LeftUpperLeg` and so on (checked in all 31 rigged Common Dream files).

### Tests actually run (Godot 4.8 stable, Linux headless)
- `sh tests/run_all.sh`: asset_check, cast, dialogue box, story_runner and walk_area PASS. The
  check_assets command PASSES (exit 0 for good, 1 for broken). The starter boots for 120 frames.
  Exit 0, 6.9 s.
- Every broken fixture fails with exactly its own error, both through Godot's import and when read
  directly. While building the check, it first passed the 100x, -Z and lifted figures because
  Godot's glTF export drops the skeleton node's transform. The fixtures now bake those faults into the
  bones and vertices, and the check now fails each one.
- Common Dream characters (50 .glb files at `0ada1b6`, imported in 23 s, 36 rigged files checked in
  2.0 s, with `--log=godot/assets/asset_log.csv`):
  - 35 of 36 rigged or Mixamo files pass: 14,499 to 15,000 triangles, 0.98 to 1.87 m tall, feet on
    the floor.
  - `june/june_mixamo_v1.glb` fails because it has only a `sit` clip. It is an intermediate merge
    source, not a game model.
  - The first run also failed all 5 `*_mixamo_*` files. Godot renames `mixamorig:Hips` to
    `mixamorig_Hips`, and the Mixamo meshes are centimetre-scale under a 0.01 skeleton. Both were
    fixed in the check, not the assets.
  - All 36 warn "no license recorded": the asset log has tool, model and credits but no license.
  - The 5 sleepers, checked as props, sit 0.08 to 0.11 m above y = 0 (laid for a bed). They pass
    with `--floor=0.2`.
  - Not checked: the 13 mesh-only and texture-only intermediates.

### Known limits
- Rest pose only. It does not play clips or look for clipping or foot sliding: that needs windowed
  captures (Phase 2, mechanics laboratory).
- License is a warning by default because existing logs do not record one. Set `--license=error`
  once they do.
- Materials: BaseMaterial3D and ShaderMaterial textures only. It does not judge colour or style.

### Decisions made without creative direction
- Default budgets: 20,000 triangles and 2048 px textures. Current characters use about 15,000 and
  1024 to 2048, leaving headroom.
- The fixtures live in tests/ so the import check is real. That costs about 280 KB per new game.

### Coordination notes
- Common Dream: add a `license` column to `godot/assets/asset_log.csv`. Its pipeline output is
  original work from local tools, Mixamo clips are under Adobe's terms, and ChatGPT art needs
  recording. Then run `check_assets.gd` in `godot/` on `res://assets/characters` after each new
  character.
- Bring 0.3.0 into Common Dream's `godot/addons/gamekit` by copying the master in. Then run its
  replay.

### Next task
Phase 2, the mechanics laboratory: a test scene built from the starter in which a rigged figure walks
a planned path past blocks, turns, sits and stands. It should be checked headlessly (position,
facing, no block crossed) and by a windowed capture. Accept it when the headless checks pass for
`figure_ok` and for one Common Dream character, and a capture shows no sliding or clipping.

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
