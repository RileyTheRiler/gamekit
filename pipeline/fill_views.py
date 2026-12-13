"""Bleed each view's colours outward past its silhouette so projections never sample empty background.

Usage: python -I addons/gamekit/pipeline/fill_views.py VIEW.png [VIEW.png ...] [--hole x,y,r --hole-out OUT.png]

Writes VIEW_fill.png next to each input (RGB filled everywhere, alpha = original silhouette).
With --hole, the first view also gets a copy with a disc repainted from its surroundings
(used to take the left-elbow patch out of the side view before it is mirrored onto the right side).
"""
import sys
import numpy as np
from PIL import Image, ImageFilter


def blur(a, r):
    return np.asarray(Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(r))).astype(np.float32) / 255.0


def fill(rgb, known):
    col = rgb * known[..., None]
    w = known.astype(np.float32)
    done = known.copy()
    r = 2
    while not done.all():
        c = blur(col, r)
        ww = blur(w, r)
        m = (~done) & (ww > 0.01)
        col[m] = c[m] / ww[m][:, None]
        w[m] = 1.0
        done |= m
        r = min(r * 2, 64)
    return col


args = sys.argv[1:]
hole = None
if "--hole" in args:
    i = args.index("--hole")
    hole = [int(v) for v in args[i + 1].split(",")]
    hole_out = args[args.index("--hole-out") + 1]
    args = [a for j, a in enumerate(args) if j not in (i, i + 1, args.index("--hole-out"), args.index("--hole-out") + 1)]
for n, p in enumerate(args):
    a = np.asarray(Image.open(p).convert("RGBA")).astype(np.float32) / 255.0
    known = a[..., 3] > 0.5
    out = fill(a[..., :3], known)
    alpha = known.astype(np.float32)[..., None]
    Image.fromarray((np.concatenate([out, alpha], -1) * 255).astype(np.uint8), "RGBA").save(p.replace(".png", "_fill.png"))
    print("filled", p)
    if hole and n == 0:
        x, y, r = hole
        yy, xx = np.mgrid[: a.shape[0], : a.shape[1]]
        disc = (xx - x) ** 2 + (yy - y) ** 2 <= r * r
        out2 = fill(out, ~disc)
        Image.fromarray((np.concatenate([out2, alpha], -1) * 255).astype(np.uint8), "RGBA").save(hole_out)
        print("hole filled", hole_out)
