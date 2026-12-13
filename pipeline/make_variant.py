"""Make an anonymous background islander from a rigged cast member by repainting cloth and hair.

Run in Blender background mode from the repo root:
  blender -b --factory-startup -P addons/gamekit/pipeline/make_variant.py -- RIG.glb OUT.glb CLOTH_HEX HAIR_HEX [--scale S]

Skin is kept, mid and light non-skin texels take the cloth colour, dark texels the
hair colour, so the painted folds survive. Skeleton, skin weights and the
idle/walk/talk/sit clips pass through unchanged.
"""
import argparse
import sys

import bpy
import numpy as np


def colour(hexstr):
    h = hexstr.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def repaint(mesh, cloth, hair, tag):
    for slot in mesh.material_slots:
        mat = slot.material.copy()
        mat.name = tag
        slot.material = mat
        tex = next(n for n in mat.node_tree.nodes if n.type == "TEX_IMAGE")
        img = tex.image.copy()
        img.name = tag
        px = np.array(img.pixels[:]).reshape(-1, 4)
        rgb = px[:, :3]
        mx, mn = rgb.max(1), rgb.min(1)
        sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
        r, g, b = rgb.T
        hue = np.where(mx == r, ((g - b) / np.maximum(mx - mn, 1e-6)) % 6, 0) / 6
        skin = (hue < 0.11) & (sat > 0.22) & (sat < 0.7) & (mx > 0.38) & (r > g) & (g > b)
        lum = rgb.mean(1, keepdims=True)
        dark = lum[:, 0] < 0.2
        cloth_px = colour(cloth) * (0.4 + 1.2 * lum)
        hair_px = colour(hair) * (0.55 + 2.2 * lum)
        rgb[~skin & ~dark] = np.clip(cloth_px[~skin & ~dark], 0, 1)
        rgb[~skin & dark] = np.clip(hair_px[~skin & dark], 0, 1)
        px[:, :3] = rgb
        img.pixels = px.ravel().tolist()
        img.pack()
        tex.image = img


def main():
    p = argparse.ArgumentParser()
    p.add_argument("rig")
    p.add_argument("out")
    p.add_argument("cloth")
    p.add_argument("hair")
    p.add_argument("--scale", type=float, default=1.0)
    a = p.parse_args(sys.argv[sys.argv.index("--") + 1:])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=a.rig)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for o in list(bpy.data.objects):
        if o.type == "MESH" and o.parent != arm:
            bpy.data.objects.remove(o)
    mesh = next(o for o in bpy.data.objects if o.type == "MESH")
    repaint(mesh, a.cloth, a.hair, "crowd_" + a.cloth + "_" + a.hair)
    arm.scale = [s * a.scale for s in arm.scale]
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.gltf(filepath=a.out, export_format="GLB", use_selection=True,
                              export_animations=True, export_animation_mode="ACTIONS")
    print("VARIANT", a.out, [act.name for act in bpy.data.actions])


main()
