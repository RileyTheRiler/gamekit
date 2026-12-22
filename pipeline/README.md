# Character pipeline

Turnaround sheet to a rigged, painted, animated `.glb`. All free and local: Hunyuan3D-2mv for the mesh, Blender 5.3 for the rest. No paid APIs. Godot ignores this folder (`.gdignore`).

## Needs

- Hunyuan3D-2 source and the `tencent/Hunyuan3D-2mv` weights. Set `HY3DGEN_SRC` to the source folder and `HY3DGEN_MODELS` to the weights folder, and `HF_HUB_OFFLINE=1`.
- A Python venv with Hunyuan's requirements, Pillow and numpy (run it with `-I`).
- Blender 5.3 (pass `--blender PATH`, or keep it at `~/Tools/blender-5.3.1-windows-x64/blender.exe`).
- An 8 GB GPU is enough. Run one Hunyuan job at a time.

## The sheet

One row of full-body views on a plain light ground: front, side, back (a fourth three-quarter view is ignored). Same scale, feet on one line. Say which way the side view faces with `--side-faces left|right`.

## One command

    python -I build_character.py SHEET.png WORK_DIR OUT.glb --height 1.75

Use `--no-mesh` to reuse the raw mesh from an earlier run (fast; only Blender steps). Pass extra stage flags with `--paint ...` and `--rig ...`.

## Stages

| Script | Runs in | Does |
| --- | --- | --- |
| `make_mesh.py` | Python | Finds the views on the sheet, removes the ground, makes `NAME_raw_mv.glb` with Hunyuan3D-2mv |
| `fill_views.py` | Python | Fills holes in the cut views so the paint has no gaps |
| `cleanup_mesh.py` | Blender | Scales to the height, decimates (default 14,500 triangles), shades smooth |
| `paint_from_sheet.py` | Blender | Projects the front, side and back views onto the mesh and bakes one albedo. `--occluded-torso` for crossed arms |
| `autorig.py` | Blender | 20-bone humanoid rig (Hips, Spine, Chest, Neck, Head, LeftUpperArm/LeftLowerArm/LeftHand, LeftUpperLeg/LeftLowerLeg/LeftFoot and the right side), weights, and idle, walk, talk and sit clips. `--child` for child proportions, `--long-coat` for coats past the knee |

## Extras

| Script | Does |
| --- | --- |
| `make_variant.py` | Repaints cloth and hair on a rig and keeps skin, skeleton and clips. Quick crowd members |
| `make_sleeper.py`, `render_sleeper.py` | Lays a rig on its back under a cloth-simulated quilt and renders a check image |
| `merge_mixamo.py`, `mixamo_sit.py` | Merges free Mixamo FBX clips (downloaded by the person, by hand) onto one model |
| `glb_to_fbx.py` | Converts a glb for upload to Mixamo |
| `generate_shape.py`, `lowmem_load.py` | Lower-level Hunyuan helpers used by `make_mesh.py` |

## Check the result

Run `GameKit.Editor.AssetCheck` in Unity (or legacy `testing/check_assets.gd` in Godot), then verify idle/walk/talk/sit playback on the imported `.glb`. Review renders land in `WORK_DIR`.

## Style lock & proportion rules

- **One-paragraph style lock (per game):** Each game keeps one short style paragraph (palette, framing, surface treatment, lighting mood) in its own `Assets/Art/STYLE_GUIDE.md` and reuses it verbatim on every asset brief so rooms and cast never drift visually.
- **Scale & rig lock (enforced by `AssetCheck.cs`):**
  - Standing adult height `1.70–1.80 m` (validator range `0.5–2.3 m`), child (`--child`) `1.15–1.35 m`, interior ceiling `3.0–3.6 m` (or ~1/5th frame height in cutaway/top-down views).
  - Feet grounded within `0.08 m` of `y = 0.0`, triangle budget `<= 20,000` (`cleanup_mesh.py` default `14,500`), texture budget `<= 2048 px`.
  - 20-bone `autorig.py` / Mixamo humanoid skeleton with `idle`, `walk` (clear, readable stride so characters never appear to glide), `talk`, and `sit` clips, plus a `.asset.json` provenance + license sidecar.

## Layered scene build order

Build every room or exterior in three passes (never drop cast into a static empty box):
1. **Empty architecture & walkmask:** Build floor, walls, static props, and `WalkArea` obstacles. Inspect the green/red walkmask (`GameKit -> Export Walkmask PNG` or press `G` in PlayMode) before adding life or cast.
2. **Ambient life pass:** Add 2–3 subtle living cues so the space breathes instead of reading as a static painting (e.g., `GameKit/FoliageSway` wind, flickering warm lamp/firelight, drifting dust/rain/snow particles, puddle shimmer, or subtle ambient hum).
3. **Cast & staging:** Place `AssetCheck`-passing `.glb` actors, wire `CharacterRigPlayer`, `CastDirector` (player awareness, daily check-ins, group summons), and story hooks last.
