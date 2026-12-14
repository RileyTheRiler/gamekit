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
