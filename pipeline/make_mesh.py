"""Turnaround sheet -> raw character mesh with Hunyuan3D-2mv (free, local, no API).

Usage (hy3d venv; HY3DGEN_MODELS points at the folder holding tencent/Hunyuan3D-2mv):
  python -I addons/gamekit/pipeline/make_mesh.py SHEET.png OUT_DIR NAME [--side-faces right|left] [--no-mesh]

The sheet is a row of views on a plain light ground in the order front, side, back, (three-quarter),
as concept turnaround sheets usually come. Views are found by scanning columns for
anything that isn't background, so no crop boxes are needed. Writes, in OUT_DIR:
  sheet_front.png, sheet_side.png (always facing image-left, mirrored if needed), sheet_back.png:
      background removed, cropped to the sheet height; these feed fill_views.py and paint_from_sheet.py
  view_front.png, view_back.png: square-padded copies for the model
  NAME_raw_mv.glb: the raw mesh (seed 12345, 30 steps, octree 256), unless --no-mesh
"""
import sys, os, time
import numpy as np
from PIL import Image

sys.path.insert(0, os.environ.get("HY3DGEN_SRC", os.path.join(os.path.expanduser("~"), "Tools", "Hunyuan3D-2")))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

args = sys.argv[1:]
sheet, outdir, name = args[:3]
side_faces = args[args.index("--side-faces") + 1] if "--side-faces" in args else "left"
os.makedirs(outdir, exist_ok=True)

with open(os.path.join(outdir, "profile_mirrored.txt"), "w") as record:
    record.write(str(side_faces == "right"))

img = Image.open(sheet).convert("RGB")
a = np.asarray(img).astype(np.int16)
bg = np.median(np.concatenate([a[:8].reshape(-1, 3), a[-8:].reshape(-1, 3)]), 0)
ink = (np.abs(a - bg).sum(2) > 40)
cols = ink.sum(0) > 3
runs, start = [], None
for x, c in enumerate(list(cols) + [False]):
    if c and start is None:
        start = x
    elif not c and start is not None:
        if x - start > 40:
            runs.append([start, x])
        start = None
# merge runs split by small gaps (between the legs, arm and body)
merged = []
for r in runs:
    if merged and r[0] - merged[-1][1] < 25:
        merged[-1][1] = r[1]
    else:
        merged.append(r)
print("views at columns", merged, flush=True)
assert len(merged) >= 3, "expected at least front, side and back"
H = img.size[1]
pad = 20

from hy3dgen.rembg import BackgroundRemover
rm = BackgroundRemover()
views = {}
for key, (x0, x1) in zip(["front", "side", "back"], merged[:3]):
    c = img.crop((max(0, x0 - pad), 0, min(img.size[0], x1 + pad), H))
    w = c.size[0]
    sq = Image.new("RGB", (H, H), tuple(int(v) for v in bg))
    sq.paste(c, ((H - w) // 2, 0))
    v = rm(sq)
    cut = v.crop(((H - w) // 2, 0, (H - w) // 2 + w, H))
    if key == "side" and side_faces == "right":
        cut = cut.transpose(Image.FLIP_LEFT_RIGHT)
    cut.save(os.path.join(outdir, f"sheet_{key}.png"))
    if key != "side":
        v.save(os.path.join(outdir, f"view_{key}.png"))
        views[key] = v

if "--no-mesh" in args:
    sys.exit(0)

import torch
from hy3dgen.shapegen import FloaterRemover, DegenerateFaceRemover
from lowmem_load import load_pipeline
t = time.time()
pipe = load_pipeline("tencent/Hunyuan3D-2mv", "hunyuan3d-dit-v2-mv")
print("loaded", round(time.time() - t, 1), "s", flush=True)
t = time.time()
mesh = pipe(image=views, num_inference_steps=30, octree_resolution=256,
            num_chunks=8000, generator=torch.manual_seed(12345), output_type="trimesh")[0]
print("generated", round(time.time() - t, 1), "s, peak VRAM GB",
      round(torch.cuda.max_memory_allocated() / 1e9, 2), flush=True)
mesh = FloaterRemover()(mesh)
mesh = DegenerateFaceRemover()(mesh)
mesh.export(os.path.join(outdir, f"{name}_raw_mv.glb"))
print("raw faces", len(mesh.faces), flush=True)
