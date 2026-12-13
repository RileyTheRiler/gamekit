"""Generate a raw character mesh from a turnaround sheet with Hunyuan3D-2 (free, local, no API).

Usage (from the hy3d venv; HY3DGEN_MODELS points at the folder holding tencent/Hunyuan3D-2mv):
  python -I addons/gamekit/pipeline/generate_shape.py SHEET.png OUT_DIR mv|mini

Crops the front and back views from the 1536x1024 sheet, removes the background, and runs the
multiview model (mv) or the single-image mini model (front only). Seed 12345, 30 steps, octree 256.
Peak VRAM on the RTX 5050 Laptop (8 GB) was 5.7 GB.
"""
import sys, time, os
sys.path.insert(0, os.environ.get("HY3DGEN_SRC", os.path.join(os.path.expanduser("~"), "Tools", "Hunyuan3D-2")))
from PIL import Image
import torch
from hy3dgen.rembg import BackgroundRemover
from hy3dgen.shapegen import Hunyuan3DDiTFlowMatchingPipeline, FloaterRemover, DegenerateFaceRemover, FaceReducer

sheet, outdir, mode = sys.argv[1], sys.argv[2], sys.argv[3]
os.makedirs(outdir, exist_ok=True)
img = Image.open(sheet).convert("RGB")
boxes = {"front": (30, 0, 650, 1024), "back": (920, 0, 1520, 1024)}
rm = BackgroundRemover()
views = {}
for k, b in boxes.items():
    c = img.crop(b)
    w, h = c.size
    sq = Image.new("RGB", (h, h), (210, 212, 216))
    sq.paste(c, ((h - w) // 2, 0))
    v = rm(sq)
    v.save(os.path.join(outdir, f"view_{k}.png"))
    views[k] = v

t = time.time()
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from lowmem_load import load_pipeline
if mode == "mv":
    pipe = load_pipeline("tencent/Hunyuan3D-2mv", "hunyuan3d-dit-v2-mv")
    image = views
else:
    pipe = load_pipeline("tencent/Hunyuan3D-2mini", "hunyuan3d-dit-v2-mini")
    image = views["front"]
print("VRAM after load GB", round(torch.cuda.memory_allocated() / 1e9, 2), flush=True)
print("loaded", round(time.time() - t, 1), "s", flush=True)
t = time.time()
mesh = pipe(image=image, num_inference_steps=30, octree_resolution=256,
            num_chunks=8000, generator=torch.manual_seed(12345), output_type="trimesh")[0]
print("generated", round(time.time() - t, 1), "s, peak VRAM GB",
      round(torch.cuda.max_memory_allocated() / 1e9, 2), flush=True)
mesh = FloaterRemover()(mesh)
mesh = DegenerateFaceRemover()(mesh)
mesh.export(os.path.join(outdir, f"raw_{mode}.glb"))
print("raw faces", len(mesh.faces), flush=True)
