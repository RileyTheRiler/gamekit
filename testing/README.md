# testing

## StoryWalk (`story_walk.gd`)
Seeded random playthroughs of any story runner. Usage is in the file header.

## Model check (`asset_check.gd`, `check_assets.gd`)
Checks a `.glb`/`.gltf` (or any imported scene) before it goes into a game. Run it on every new or
regenerated character:

    godot --headless --path <project> -s res://addons/gamekit/testing/check_assets.gd -- \
        res://assets/characters --log=res://assets/asset_log.csv --json=user://models.json

It prints PASS/FAIL per model with its errors and warnings, and exits 0 only if all pass.
`res://` files go through Godot's own import, the same one the game uses. Other paths are read directly.

| Check | Default (option) |
| --- | --- |
| Skeleton has hips, spine, neck, head, both arms (upper, fore, hand) and legs (thigh, shin, foot). Mixamo names (`LeftArm`, `LeftUpLeg`, any `mixamorig:` prefix) and the kit's autorig names (`LeftUpperArm`, `LeftUpperLeg`) both count | always for characters |
| A mesh is skinned to it | always for characters |
| Faces +Z (the character's left side is +X) and stands upright | always for characters |
| Clips exist, are not empty, and every track hits a real node or bone. `-loop` endings are ignored | `idle,walk` (`--clips=`) |
| Triangles in all meshes | 20,000 (`--max-tris=`) |
| Largest texture side | 2048 px (`--max-texture=`) |
| Height from lowest to highest point, in metres. Skinned meshes are measured as their skeleton places them | 0.5 to 2.3 (`--height=min:max`) |
| Lowest point within this distance of y = 0 | 0.08 m (`--floor=`) |
| Every mesh part has a material in the file, not just a blank one filled in by Godot's importer | always |
| Provenance: `FILE.asset.json` beside it (`{"source", "license", ...}`), or its row in a CSV log with a `file` column | error (`--provenance=error\|warn\|off`) |
| License in that record | warning (`--license=error\|warn\|off`) |

`--profile=prop` skips the skeleton, clip and facing checks and the height range.
From code: `AssetCheck.check(AssetCheck.load_model(path), AssetCheck.rules({...}), record, path)`.

The fixtures in `tests/fixtures` are original box figures under CC0, made by `make_fixtures.gd`.
`figure_ok` passes. Each other figure breaks one rule.

## Mechanics laboratory (Phase 2 draft)

The separate scene at `testing/mechanics_lab.tscn` exercises the existing WalkArea, CameraMoves,
KneelPose, Reach and DialogueBox with an imported rig. It does not change the starter scene or
any production runtime. A fixed 60 Hz sequence walks around a block, writes and restores the actor's
position and facing in a temporary JSON file, requests sit/idle, kneel and reach, then finishes.
The block is visual geometry; this checks grid path and actor-centre clearance, not physics-body
collision, foot contact, or a calibrated chair seat. The box figure's clips are deliberately simple
asset fixtures, not production-quality animation.

### Run headless

    sh tests/run_all.sh /path/to/godot
    GAMEKIT_LAB_REQUIRE_MODEL=1 GAMEKIT_LAB_MODEL=/absolute/path/to/approved-character.glb sh tests/run_all.sh /path/to/godot

Use a locally approved character with idle, walk and sit clips (and a supported rig). On Windows
with Git Bash, use an absolute path understood by Godot, or set the environment variables before
launching the script. No game assets are copied into or committed to GameKit. External GLB files
are loaded through AssetCheck's direct glTF loader; the fixture uses Godot's normal import.
The normal suite checks the fixture; acceptance requires the second command, which fails if the
second model is absent. No dummy model may substitute for the real character.

The test checks path points and each travelled position, goal tolerance (0.075 m), direction of
travel (15 degrees on every moving frame, including turns), disk round-trip, phase completion,
and identical fixed-step root, camera, animation and sampled bone pose traces across two runs.
Headless pose requests are not proof that asynchronous skeleton modifiers or rendered pixels match.
The current WalkArea's turning interpolation is expected to exceed the strict facing limit on
some turns; this must be reproduced in Godot before changing runtime behavior. Do not relax the test.

### Windowed capture (both figures)

Create a fresh starter outside the repository, import it, then launch the separate lab scene:

    sh new_game.sh /absolute/path/to/lab-project
    godot --headless --path /absolute/path/to/lab-project --import
    godot --path /absolute/path/to/lab-project --resolution 1920x1080 --write-movie /absolute/path/to/fixture.avi --fixed-fps 60 res://addons/gamekit/testing/mechanics_lab.tscn -- --quit-on-finish
    godot --path /absolute/path/to/lab-project --resolution 1920x1080 --write-movie /absolute/path/to/character.avi --fixed-fps 60 res://addons/gamekit/testing/mechanics_lab.tscn -- --model=/absolute/path/to/approved-character.glb --quit-on-finish

Create the output directory first. For stills, use the same commands with an output filename ending
in .png (Godot writes numbered frames), or select frames from the recorded video. Never use
--headless for captures. Keep evidence locally or in the approved shared review folder, not in the
kit. Inspect foot contact, sliding, clipping, turns, sit/stand, kneel/reach and camera motion for both
models. A capture can exist even when the strict headless test fails; it does not override failures.

### Performance

Run the same scene at 1920x1080 without --write-movie or --fixed-fps, on Tardis. With
--quit-on-finish it prints measured render-frame intervals (mean FPS, p50, p99, maximum) and
maximum camera translation per simulation step. Movie Maker timings are not performance evidence.
Record renderer, hardware, model, resolution and whether VSync is enabled. Targets: 60 FPS,
p50 <=16.7 ms, p99 <33.3 ms during the course. Production scene-transition hitches must be profiled
separately; this scene does not exercise Common Dream's transitions.

**Status:** implementation draft, not executed on Godot. Phase 2 remains open until both rigs pass
strict headless tests, windowed clips/stills are reviewed and Tardis timings are recorded.
