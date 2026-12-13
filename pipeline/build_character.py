"""Turnaround sheet to rigged, painted, animated character. Free and local: Hunyuan3D-2mv + Blender.

Run with the Hunyuan venv Python (HY3DGEN_MODELS set, HF_HUB_OFFLINE=1):
  python -I build_character.py SHEET.png WORK_DIR OUT.glb --height 1.75 [--name N] [--side-faces left|right]
      [--no-mesh] [--tris 14500] [--paint ARG ...] [--rig ARG ...] [--blender PATH]

Steps: make_mesh.py (cut the sheet into views, Hunyuan mesh), fill_views.py, cleanup_mesh.py
(scale to --height, decimate), paint_from_sheet.py (project the views), autorig.py (20-bone
Mixamo-style rig with idle, walk, talk and sit clips). --side-faces must match the way the
sheet's profile faces. --no-mesh reuses WORK_DIR/NAME_raw_mv.glb from an earlier run.
--paint and --rig pass extra flags through, such as --occluded-torso, --child, --long-coat.
"""
import argparse
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent


def build(sheet, work, out, height, side_faces="left", no_mesh=False, tris=14500,
          paint=(), rig=(), blender=None, name=None):
    work, out = Path(work).resolve(), Path(out).resolve()
    name = name or out.stem.replace("_rigged_v1", "")
    work.mkdir(parents=True, exist_ok=True)
    out.parent.mkdir(parents=True, exist_ok=True)
    blender = str(blender or Path.home() / "Tools/blender-5.3.1-windows-x64/blender.exe")
    subprocess.run([sys.executable, "-I", str(HERE / "make_mesh.py"), str(sheet), str(work), name,
                    "--side-faces", side_faces, *(["--no-mesh"] if no_mesh else [])], check=True)
    views = [work / f"sheet_{side}.png" for side in ("front", "side", "back")]
    # make_mesh.py turns every profile to face image-left, so the side view needs no flip here.
    subprocess.run([sys.executable, "-I", str(HERE / "fill_views.py"), *map(str, views)], check=True)
    front, side, back = [v.with_name(v.stem + "_fill.png") for v in views]

    def stage(script, target, *args):
        subprocess.run([blender, "-b", "--factory-startup", "-t", "4", "--python-exit-code", "1",
                        "-P", str(HERE / f"{script}.py"), "--", *map(str, args)], check=True)
        if not Path(target).is_file():
            raise RuntimeError(f"{script} did not produce {target}")

    mesh, painted = work / f"{name}_clean.glb", work / f"{name}_paint.glb"
    stage("cleanup_mesh", mesh, work / f"{name}_raw_mv.glb", mesh, work, tris, height)
    stage("paint_from_sheet", painted, mesh, front, side, side, back, painted, work, "1024", *paint)
    stage("autorig", out, painted, out, work, "--sit", *rig)
    return out


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("sheet"); p.add_argument("work"); p.add_argument("out")
    p.add_argument("--height", type=float, required=True)
    p.add_argument("--side-faces", default="left", choices=["left", "right"])
    p.add_argument("--no-mesh", action="store_true")
    p.add_argument("--tris", type=int, default=14500)
    p.add_argument("--paint", nargs="*", default=[])
    p.add_argument("--rig", nargs="*", default=[])
    p.add_argument("--blender")
    p.add_argument("--name", help="file prefix in WORK_DIR; default from OUT")
    a = p.parse_args()
    print("BUILT", build(a.sheet, a.work, a.out, a.height, a.side_faces, a.no_mesh, a.tris, a.paint, a.rig, a.blender, a.name))
