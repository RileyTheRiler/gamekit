"""Pose a rigged islander asleep on a bedroll and drape a cloth-simulated quilt over them.

Run in Blender background mode from the repo root:
  blender -b --factory-startup -P addons/gamekit/pipeline/make_sleeper.py -- RIG.glb OUT.glb QUILT_HEX [--scale S] [--seed N] [--hands chest|sides]

The output holds two meshes: Body (posed, static, original texture) and Quilt
(painted patchwork with a turned-down linen hem). The quilt origin sits on the
mattress top so Godot can scale it on Y for breathing. Blender +Y becomes
Godot -Z, so the head lies toward Godot's pillow at negative Z.
"""
import argparse
import math
import random
import sys

import bpy
from mathutils import Matrix, Vector

MATTRESS = (0.75, 1.95, 0.09)  # matches shore.gd _sleeper box


def args():
    p = argparse.ArgumentParser()
    p.add_argument("rig")
    p.add_argument("out")
    p.add_argument("quilt")
    p.add_argument("--scale", type=float, default=1.0)
    p.add_argument("--seed", type=int, default=11)
    p.add_argument("--hands", default="chest", choices=["chest", "sides"])
    p.add_argument("--hem", default="C1B8A3")
    p.add_argument("--bed", type=float, nargs=2, default=None, metavar=("HEIGHT", "LENGTH"))
    p.add_argument("--tint", default=None, help="hex multiplied into the body texture")
    return p.parse_args(sys.argv[sys.argv.index("--") + 1:])


def colour(hexstr):
    h = hexstr.lstrip("#")
    srgb = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return srgb  # byte image pixels are stored in sRGB


def find(arm, *suffixes):
    for s in suffixes:
        for b in arm.pose.bones:
            if b.name.endswith(s):
                return b
    raise KeyError(suffixes)


def aim(arm, pb, direction, child=None):
    """Rotate a pose bone so the limb toward its child (or its Y axis) points along direction.

    glTF has no bone tails, so imported tails can point anywhere; the head of the
    next bone in the chain gives the real limb direction.
    """
    bpy.context.view_layer.update()
    world = arm.matrix_world @ pb.matrix
    if child is not None:
        current = ((arm.matrix_world @ child.head) - world.to_translation()).normalized()
    else:
        current = world.to_3x3().col[1].normalized()
    turn = current.rotation_difference(direction.normalized()).to_matrix().to_4x4()
    head = world.to_translation()
    new = Matrix.Translation(head) @ turn @ Matrix.Translation(-head) @ world
    pb.matrix = arm.matrix_world.inverted() @ new
    bpy.context.view_layer.update()


def pose_asleep(arm, hands):
    bpy.context.view_layer.update()
    hips = arm.matrix_world @ find(arm, "Hips").head
    neck = arm.matrix_world @ find(arm, "Neck").head
    chest_head = hips.lerp(neck, 0.5)
    for side, s in (("Left", 1), ("Right", -1)):
        upper = find(arm, side + "Arm", side + "UpperArm")
        fore = find(arm, side + "ForeArm", side + "LowerArm")
        hand_bone = find(arm, side + "Hand")
        shoulder = arm.matrix_world @ upper.head
        # Which world X side is this arm on? Use the actual bone, not the name.
        sx = 1 if shoulder.x > chest_head.x else -1
        if hands == "sides":
            aim(arm, upper, Vector((sx * 0.14, -0.05, -1)), fore)
            aim(arm, fore, Vector((sx * 0.02, -0.12, -1)), hand_bone)
            continue
        aim(arm, upper, Vector((sx * 0.1, -0.28, -1)), fore)
        elbow = arm.matrix_world @ fore.head
        torso_front = min((arm.matrix_world @ b.head).y for b in (find(arm, "Hips"), find(arm, "Neck")))
        hand = Vector((chest_head.x + sx * 0.07, torso_front - 0.11, hips.lerp(neck, 0.45).z))
        aim(arm, fore, hand - elbow, hand_bone)
        # Lay the hand flat across the body, fingers inward and a little toward the feet.
        kids = hand_bone.children
        aim(arm, hand_bone, Vector((-sx, 0.05, -0.45)), kids[0] if kids else None)


ARM_PARTS = ("Arm", "ForeArm", "UpperArm", "LowerArm", "Hand", "Shoulder")


def arm_proxy(mesh, reach):
    """Copy of the body without arm vertices, so the quilt drapes under the hands."""
    proxy = mesh.copy()
    proxy.data = mesh.data.copy()
    bpy.context.scene.collection.objects.link(proxy)
    names = {g.index: g.name for g in proxy.vertex_groups}
    def is_arm(n):
        n = n.split(":")[-1]
        return any(p in n for p in ARM_PARTS) and "Shoulder" not in n
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(proxy.data)
    layer = bm.verts.layers.deform.verify()
    doomed = []
    for v in bm.verts:
        w = v[layer]
        if w:
            g, best = max(w.items(), key=lambda kv: kv[1])
            # Hip cloth is often weighted to the hanging hands; keep anything near the torso.
            if is_arm(names.get(g, "")) and abs((mesh.matrix_world @ v.co).x) > reach:
                doomed.append(v)
    bmesh.ops.delete(bm, geom=doomed, context="VERTS")
    bm.to_mesh(proxy.data)
    bm.free()
    return proxy


def bake_body(arm, mesh):
    bpy.context.view_layer.objects.active = mesh
    for o in bpy.context.selected_objects:
        o.select_set(False)
    mesh.select_set(True)
    if mesh.data.shape_keys:
        bpy.ops.object.shape_key_remove(all=True)
    for m in list(mesh.modifiers):
        if m.type == "ARMATURE":
            bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    mesh.vertex_groups.clear()


def quilt_image(name, cloth, hem, seed):
    rnd = random.Random(seed)
    w, h = 256, 512
    img = bpy.data.images.new(name, w, h)
    base = colour(cloth)
    linen = colour(hem)
    cols, rows = 4, 8
    shade = [[rnd.uniform(0.78, 1.12) for _ in range(cols)] for _ in range(rows)]
    px = [0.0] * (w * h * 4)
    hem_rows = int(h * 0.1)
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            grain = 1 + 0.06 * math.sin(x * 0.31 + y * 0.07) * math.sin(y * 0.19)
            if y >= h - hem_rows:
                c = [v * grain * (0.82 if y == h - hem_rows else 1) for v in linen]
            else:
                cx, cy = x * cols // w, y * rows // (h - hem_rows)
                k = shade[min(cy, rows - 1)][cx] * grain
                seam = x % (w // cols) < 2 or y % ((h - hem_rows) // rows) < 2
                c = [v * k * (0.55 if seam else 1) for v in base]
            px[i:i + 4] = [min(c[0], 1), min(c[1], 1), min(c[2], 1), 1]
    img.pixels = px
    img.pack()
    return img


def make_quilt(body, proxy, top_y, cloth, hem, seed):
    lo = Vector([min(v[i] for v in body.bound_box) for i in range(3)])
    hi = Vector([max(v[i] for v in body.bound_box) for i in range(3)])
    foot = -MATTRESS[1] / 2 - 0.04
    length = top_y - foot
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=30, y_subdivisions=56, size=1,
                                    location=(0, foot + length / 2, hi.z + 0.025))
    quilt = bpy.context.active_object
    quilt.name = "Quilt"
    quilt.scale = (0.98, length, 1)
    bpy.ops.object.transform_apply(scale=True)
    bpy.ops.object.modifier_add(type="CLOTH")
    cl = quilt.modifiers["Cloth"].settings
    cl.quality = 8
    cl.mass = 0.4
    cl.tension_stiffness = cl.compression_stiffness = 20
    cl.bending_stiffness = 8
    quilt.modifiers["Cloth"].collision_settings.distance_min = 0.008
    quilt.modifiers["Cloth"].collision_settings.use_self_collision = False
    for o in (proxy,):
        o.modifiers.new("Collision", "COLLISION")
        o.collision.thickness_outer = 0.012
        o.collision.cloth_friction = 60
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, MATTRESS[2] / 2))
    bed = bpy.context.active_object
    bed.scale = MATTRESS
    bed.modifiers.new("Collision", "COLLISION")
    bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0))
    floor = bpy.context.active_object
    floor.modifiers.new("Collision", "COLLISION")
    scene = bpy.context.scene
    scene.frame_start, scene.frame_end = 1, 70
    quilt.modifiers["Cloth"].point_cache.frame_end = 70
    for f in range(1, 41):
        scene.frame_set(f)
    bpy.context.view_layer.objects.active = quilt
    for o in bpy.context.selected_objects:
        o.select_set(False)
    quilt.select_set(True)
    bpy.ops.object.modifier_apply(modifier="Cloth")
    for o in (bed, floor):
        bpy.data.objects.remove(o)
    bpy.data.objects.remove(proxy)
    sol = quilt.modifiers.new("Solidify", "SOLIDIFY")
    sol.thickness = 0.014
    sol.offset = 1
    bpy.ops.object.modifier_apply(modifier="Solidify")
    bpy.ops.object.shade_smooth()
    mat = bpy.data.materials.new("QuiltPaint")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.95
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = quilt_image("quilt_" + cloth, cloth, hem, seed)
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    quilt.data.materials.append(mat)
    # Breathing pivot on the mattress top.
    scene.cursor.location = (0, 0, MATTRESS[2])
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return quilt


def retint(body, hexstr):
    """Recolour cloth and hair in the body texture toward a new tint, keeping skin."""
    import numpy as np
    for slot in body.material_slots:
        mat = slot.material.copy()
        slot.material = mat
        tex = next(n for n in mat.node_tree.nodes if n.type == "TEX_IMAGE")
        img = tex.image.copy()
        img.name = "retint_" + hexstr
        px = np.array(img.pixels[:]).reshape(-1, 4)
        rgb = px[:, :3]
        mx, mn = rgb.max(1), rgb.min(1)
        sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
        r, g, b = rgb.T
        hue = np.where(mx == r, ((g - b) / np.maximum(mx - mn, 1e-6)) % 6, 0) / 6
        skin = (hue < 0.11) & (sat > 0.22) & (sat < 0.7) & (mx > 0.38) & (r > g) & (g > b)
        # Vectorised: keep the original value pattern, take hue and saturation from the tint.
        base = np.array(colour(hexstr))
        lum = rgb.mean(1, keepdims=True)
        out = base * (0.35 + 1.3 * lum)
        rgb[~skin] = np.clip(out[~skin], 0, 1)
        px[:, :3] = rgb
        img.pixels = px.ravel().tolist()
        img.pack()
        tex.image = img


def main():
    a = args()
    global MATTRESS
    if a.bed:
        MATTRESS = (MATTRESS[0], a.bed[1], a.bed[0])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=a.rig)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = next(o for o in bpy.data.objects if o.type == "MESH" and o.parent == arm)
    for o in list(bpy.data.objects):
        if o not in (arm, mesh) and o.type in {"MESH", "EMPTY"} and o.parent != arm:
            bpy.data.objects.remove(o)
    arm.animation_data_clear()
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix()
    bpy.context.view_layer.update()
    reach = 1.3 * abs((arm.matrix_world @ find(arm, "LeftArm", "LeftUpperArm").head).x)
    proxy = arm_proxy(mesh, reach)
    pose_asleep(arm, a.hands)
    bake_body(arm, proxy)
    bake_body(arm, mesh)
    bpy.data.objects.remove(arm)
    body = mesh
    body.name = "Body"
    if a.tint:
        retint(body, a.tint)
    # Stand -> lie on the back, head toward +Y (Godot -Z), face up.
    body.data.transform(Matrix.Rotation(math.radians(-90), 4, "X") @ Matrix.Scale(a.scale, 4))
    body.data.update()
    proxy.data.transform(Matrix.Rotation(math.radians(-90), 4, "X") @ Matrix.Scale(a.scale, 4))
    lo = Vector([min(v.co[i] for v in body.data.vertices) for i in range(3)])
    hi = Vector([max(v.co[i] for v in body.data.vertices) for i in range(3)])
    head_end = MATTRESS[1] / 2 - 0.12
    shift = Matrix.Translation((-(lo.x + hi.x) / 2, head_end - hi.y, MATTRESS[2] + 0.02 - lo.z))
    body.data.transform(shift)
    proxy.data.transform(shift)
    # The quilt stops below the folded hands, or at the armpits for arms at the sides.
    height = hi.y - lo.y
    top_y = head_end - height * 0.34
    make_quilt(body, proxy, top_y, a.quilt, a.hem, a.seed)
    # Everything below the hem is hidden by the quilt: drop it so nothing pokes through.
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y < top_y - 0.07], context="VERTS")
    bm.to_mesh(body.data)
    bm.free()
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.gltf(filepath=a.out, export_format="GLB", use_selection=True,
                              export_apply=True, export_yup=True)
    print("SLEEPER", a.out, "tris", sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons))


main()
