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

Run the model check first (`testing/check_assets.gd`, see testing/README.md). Then open the `.glb` in Godot and play each clip. The staging scripts in `../staging` (`reach.gd`, `kneel_pose.gd`, `hold_prop.gd`) expect these bone names. Review renders land in WORK_DIR.
