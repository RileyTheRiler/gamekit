"""No-login fallback rig: fit a humanoid armature to an A-posed character, skin it, and add simple clips.

Usage:
  blender -b --factory-startup -P pipeline/autorig.py -- IN.glb OUT.glb RENDER_DIR [--sit]

The mesh must face -Y with feet at z=0 (as cleanup_mesh.py / paint_from_sheet.py leave it).
Joints are placed at centroids of thin slices of the mesh at standard height ratios; the arm line is
fitted to the vertices outside the torso. Skinning uses Blender's automatic (heat) weights.
Clips (looping, 30 fps): idle (breathing, weight shift), walk (one stride cycle), talk (head and
hand gestures). Bone names match Unity's HumanBodyBones so Humanoid retargeting can map them.
This is a stand-in until a Mixamo rig is available; it is not production quality.
"""
import sys, os, math
import bpy
import numpy as np
from mathutils import Vector, Euler

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst, rdir = argv[:3]
os.makedirs(rdir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
ob = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
V = np.array([ob.matrix_world @ v.co for v in ob.data.vertices])
H = V[:, 2].max()
child = "--child" in argv
coat = "--long-coat" in argv
shoulder_z = (0.775 if child else 0.815) * H


def slab(z, side=0, half=0.012, xmin=None, xmax=None):
    m = np.abs(V[:, 2] - z) < half
    if side > 0:
        m &= V[:, 0] > 0
    if side < 0:
        m &= V[:, 0] < 0
    if xmin is not None:
        m &= np.abs(V[:, 0]) >= xmin
    if xmax is not None:
        m &= np.abs(V[:, 0]) <= xmax
    p = V[m]
    return Vector(p.mean(0)) if len(p) else None


def mid(z):  # torso/head centre line at height z (exclude arms)
    c = slab(z, xmax=0.16)
    return Vector((0.0, c.y, z))


# Torso and head
hips = mid(0.53 * H)
spine = mid(0.60 * H)
chest = mid(0.70 * H)
upper_chest = mid(0.78 * H)
neck = mid(0.845 * H)
head = mid(0.885 * H)
head_top = Vector((0.0, head.y, H))

# Legs (left = +X; the character faces -Y)
joints = {}
for side, tag in ((1, "Left"), (-1, "Right")):
    knee = slab(0.285 * H, side)
    ankle = slab(0.055 * H, side)
    thigh = slab(0.47 * H, side, xmax=0.2)
    up_leg = Vector((thigh.x, hips.y, 0.50 * H))
    foot_pts = V[(V[:, 2] < 0.04) & (np.sign(V[:, 0]) == side)]
    toe = Vector((ankle.x, foot_pts[:, 1].min() + 0.02, 0.02))
    joints[tag] = dict(UpperLeg=up_leg, LowerLeg=Vector((knee.x, knee.y, 0.285 * H)),
                       Foot=Vector((ankle.x, ankle.y, 0.055 * H)), Toes=toe)

    # Arm: fit a line to vertices clearly outside the torso on this side, above the hips.
    arm = V[(side * V[:, 0] > (0.175 * H if child else 0.24)) & (V[:, 2] > (0.395 if child else 0.45) * H)]
    shoulder = Vector((side * (0.104 * H if child else 0.17), upper_chest.y, shoulder_z))
    tip = Vector(arm[np.argmax(side * arm[:, 0] - arm[:, 2])])  # outermost-lowest point = fingertip
    d = (tip - shoulder)
    L = d.length
    d.normalize()
    def on_arm(t):
        p = shoulder + d * (L * t)
        near = V[np.linalg.norm(V - np.array(p), axis=1) < 0.05]
        return Vector(near.mean(0)) if len(near) else p
    joints[tag].update(Shoulder=Vector((side * 0.05, upper_chest.y, shoulder_z)), UpperArm=shoulder,
                       LowerArm=on_arm(0.44), Hand=on_arm(0.80), HandTip=tip)

arm_data = bpy.data.armatures.new("IsaRig")
rig = bpy.data.objects.new("IsaRig", arm_data)
bpy.context.scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
eb = arm_data.edit_bones


def bone(name, head_p, tail_p, parent=None, connect=False):
    b = eb.new(name)
    b.head, b.tail = head_p, tail_p
    if parent:
        b.parent = eb[parent]
        b.use_connect = connect
    return b


bone("Hips", hips, spine)
bone("Spine", spine, chest, "Hips", True)
bone("Chest", chest, upper_chest, "Spine", True)
bone("UpperChest", upper_chest, neck, "Chest", True)
bone("Neck", neck, head, "UpperChest", True)
bone("Head", head, head_top, "Neck", True)
for tag in ("Left", "Right"):
    j = joints[tag]
    bone(f"{tag}Shoulder", j["Shoulder"], j["UpperArm"], "UpperChest")
    bone(f"{tag}UpperArm", j["UpperArm"], j["LowerArm"], f"{tag}Shoulder", True)
    bone(f"{tag}LowerArm", j["LowerArm"], j["Hand"], f"{tag}UpperArm", True)
    bone(f"{tag}Hand", j["Hand"], j["HandTip"], f"{tag}LowerArm", True)
    bone(f"{tag}UpperLeg", j["UpperLeg"], j["LowerLeg"], "Hips")
    bone(f"{tag}LowerLeg", j["LowerLeg"], j["Foot"], f"{tag}UpperLeg", True)
    bone(f"{tag}Foot", j["Foot"], j["Toes"], f"{tag}LowerLeg", True)
# Point bone rolls consistently (Z axis forward-ish) so rotations below mean the same on both sides.
for b in eb:
    b.align_roll(Vector((0, -1, 0)) if abs(b.vector.normalized().z) > 0.5 else Vector((0, 0, 1)))
bpy.ops.object.mode_set(mode="OBJECT")

# Skin by distance to bone segments. (Blender's heat weighting found no solution on this generated mesh,
# even on a voxel-remeshed proxy.) Bones are limited to their body region so arms don't pull the torso
# and legs don't pull each other.
names = [b.name for b in arm_data.bones]
heads = np.array([rig.matrix_world @ b.head_local for b in arm_data.bones])
tails = np.array([rig.matrix_world @ b.tail_local for b in arm_data.bones])
for b in arm_data.bones:
    print("B", b.name, tuple(round(c, 3) for c in b.head_local), tuple(round(c, 3) for c in b.tail_local))
seg = tails - heads
t_ = np.clip(((V[:, None, :] - heads[None]) * seg[None]).sum(-1) / (seg ** 2).sum(-1)[None], 0, 1)
dist = np.linalg.norm(V[:, None, :] - (heads[None] + t_[..., None] * seg[None]), axis=-1)
allow = np.ones_like(dist, dtype=bool)
hip_z = hips.z + 0.04
for i, n in enumerate(names):
    side = 1 if n.startswith("Left") else -1 if n.startswith("Right") else 0
    if side:
        allow[:, i] &= side * V[:, 0] > -0.01
    if any(k in n for k in ("Shoulder", "Arm", "Hand")):
        allow[:, i] &= (side * V[:, 0] > 0.10) & ((V[:, 2] > 0.55 * H) | (side * V[:, 0] > 0.24))
    if any(k in n for k in ("Leg", "Foot")):
        allow[:, i] &= (V[:, 2] < hip_z) & (np.abs(V[:, 0]) < 0.24)
    # Wide boots can extend beyond the hand/leg cutoff. Below the knees
    # only the matching shin and foot can influence the mesh.
    below_knee = V[:, 2] < 0.26 * H
    allow[below_knee, i] = (side * V[below_knee, 0] >= 0) & n.endswith(("LowerLeg", "Foot"))
    if n in ("Neck", "Head"):
        allow[:, i] &= V[:, 2] > 0.80 * H
if child:
    # Below the armpits each hand and sleeve is a separate connected region.
    # Trace inward from both fingertips without crossing the shoulder bridge.
    z = V[:, 2] / H
    _, index = np.unique(np.round(V, 5), axis=0, return_inverse=True)
    index = index.reshape(-1)
    edges = index[np.array([list(edge.vertices) for edge in ob.data.edges])]
    a, b = np.unique(np.vstack((edges, edges[:, ::-1])), axis=0).T
    links = [[] for _ in range(index.max() + 1)]
    for u, v in zip(a, b):
        links[u].append(v)
    free = np.zeros(len(links), dtype=bool)
    free[index[z < (0.57 if coat else 0.55)]] = True
    sleeves = np.zeros_like(free)
    pending = [index[np.argmax(side * V[:, 0] - V[:, 2] * 0.05)] for side in (-1, 1)]
    while pending:
        u = pending.pop()
        if free[u] and not sleeves[u]:
            sleeves[u] = True
            pending.extend(links[u])
    outside = sleeves[index]
    assert outside.any() and z[outside].min() > 0.30, "check the gap below the armpits"
    for i, n in enumerate(names):
        if n.endswith(("Arm", "Hand")):
            allow[outside, i] = (V[outside, 0] > 0) == n.startswith("Left")
            allow[(~outside) & (z < (0.57 if coat else 0.55)), i] = False
        else:
            allow[outside, i] = False
w = np.where(allow, 1.0 / (dist + 0.01) ** 5, 0.0)
if coat:
    # Blend the two thighs across the hem. In a sit both legs lift the cloth,
    # while opposite strides share the middle of the panel.
    panel = (z > 0.335) & (z < 0.54) & ~outside
    lift = np.clip((0.515 - z[panel]) / 0.095, 0, 1)
    left = np.clip(0.5 + V[panel, 0] / (0.16 * H), 0.0, 1.0)
    w[panel] = 0
    w[panel, names.index("LeftUpperLeg")] = lift * left
    w[panel, names.index("RightUpperLeg")] = lift * (1 - left)
    w[panel, names.index("Hips")] = 1 - lift
if child:
    # Smooth the cuff and hip transitions across connected faces. Weld duplicate
    # UV seam positions for weighting only, leaving the painted mesh intact.
    weights = np.zeros((index.max() + 1, w.shape[1]))
    np.add.at(weights, index, w / w.sum(1, keepdims=True))
    weights /= np.bincount(index)[:, None]
    degree = np.bincount(a, minlength=len(weights))[:, None]
    for _ in range(10):
        neighbors = np.zeros_like(weights)
        np.add.at(neighbors, a, weights[b])
        weights = (weights * 4 + neighbors) / (degree + 4)
    w = weights[index]
top = np.argsort(-w, axis=1)[:, :3]
mask = np.zeros_like(w, dtype=bool)
np.put_along_axis(mask, top, True, axis=1)
w = np.where(mask, w, 0.0)
assert np.all(w.sum(1) > 0), "unbound rig vertex"
w /= w.sum(1, keepdims=True)
for i, n in enumerate(names):
    vg = ob.vertex_groups.new(name=n)
    for vi in np.nonzero(w[:, i] > 0.01)[0]:
        vg.add([int(vi)], float(w[vi, i]), "REPLACE")
am = ob.modifiers.new("Armature", "ARMATURE")
am.object = rig
ob.parent = rig
unweighted =sum(1 for v in ob.data.vertices if not v.groups)
print("bones", len(arm_data.bones), "unweighted verts", unweighted)

# ---- Clips -------------------------------------------------------------------------------
sc = bpy.context.scene
sc.render.fps = 30
pb = rig.pose.bones
for p in pb:
    p.rotation_mode = "XYZ"


def world_axis_rot(pbone, axis, deg):
    """Euler (in the bone's local space) that rotates the bone by deg about a world axis."""
    m = (rig.matrix_world @ pbone.bone.matrix_local).to_3x3().inverted()
    from mathutils import Matrix
    r = Matrix.Rotation(math.radians(deg), 3, m @ Vector(axis))
    return r.to_euler("XYZ")


def key(action_name, frames, fn):
    act = bpy.data.actions.new(action_name)
    rig.animation_data_create()
    rig.animation_data.action = act
    for f in range(frames + 1):
        t = f / frames
        for p in pb:
            p.rotation_euler = (0, 0, 0)
            p.location = (0, 0, 0)
        fn(t)
        for p in pb:
            p.keyframe_insert("rotation_euler", frame=f)
            p.keyframe_insert("location", frame=f)
    act.use_fake_user = True
    # Name suffix "-loop" marks a looping clip; CharacterRigPlayer and AssetCheck match names without it.
    track = rig.animation_data.nla_tracks.new()
    track.name = action_name
    track.strips.new(action_name, 0, act)
    rig.animation_data.action = None
    return act


def rot(name, axis, deg):
    pb[name].rotation_euler.rotate(world_axis_rot(pb[name], axis, deg))


X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
S = lambda t, k=1, ph=0: math.sin(2 * math.pi * (k * t + ph))


def arms_down(amount=1.0):
    if coat:
        amount *= 0.62
    # Lower the A-pose arms toward the sides (relaxed pose for the clips).
    rot("LeftUpperArm", Y, 15 * amount)
    rot("RightUpperArm", Y, -15 * amount)
    rot("LeftLowerArm", X, -8 * amount)
    rot("RightLowerArm", X, -8 * amount)


def idle(t):
    arms_down()
    rot("Chest", X, 1.2 * S(t))
    rot("UpperChest", X, 1.0 * S(t, ph=0.1))
    rot("Hips", Y, 1.5 * S(t))
    rot("Head", Z, 3 * S(t, ph=0.25))
    rot("LeftUpperArm", X, 2 * S(t, ph=0.2))
    rot("RightUpperArm", X, -2 * S(t, ph=0.2))


def walk(t):
    arms_down()
    sw = S(t)
    rot("LeftUpperLeg", X, 24 * sw)
    rot("RightUpperLeg", X, -24 * sw)
    rot("LeftLowerLeg", X, -30 * max(0.0, -S(t, ph=0.1)) - 5)
    rot("RightLowerLeg", X, -30 * max(0.0, S(t, ph=0.1)) - 5)
    rot("LeftFoot", X, 10 * sw)
    rot("RightFoot", X, -10 * sw)
    rot("LeftUpperArm", X, -18 * sw)
    rot("RightUpperArm", X, 18 * sw)
    rot("Hips", Z, 4 * sw)
    rot("UpperChest", Z, -5 * sw)
    pb["Hips"].location = (0, 0.012 * abs(S(t, 2)), 0)  # bob (bone-local Y is up the spine)


def talk(t):
    arms_down()
    rot("Head", X, 4 * S(t, 2))
    rot("Head", Z, 5 * S(t, 1, 0.3))
    rot("Neck", X, 2 * S(t, 2, 0.1))
    g = max(0.0, S(t, 1))
    rot("RightUpperArm", X, -25 * g)
    rot("RightLowerArm", X, -45 * g)
    rot("RightHand", Z, 15 * g)
    rot("Chest", Z, 3 * S(t, 1))


def sit(t):
    arms_down(1.05)
    rot("Chest", X, 6 + S(t))
    rot("Head", Z, 3 * S(t, ph=0.25))
    for side, phase in (("Left", 0), ("Right", 0.5)):
        rot(side + "UpperLeg", X, -84)
        rot(side + "LowerLeg", X, 88 + 8 * S(t, 2, phase))
        rot(side + "UpperArm", X, -10)
        rot(side + "LowerArm", X, -36)


def conduct(t):
    arms_down()
    beat = S(t, 3)
    rot("Chest", X, 4 + 2 * beat)
    rot("Head", Z, 9 * S(t))
    rot("RightUpperArm", X, -39 + 12 * beat)
    rot("RightLowerArm", X, -35 + 18 * S(t, 3, 0.1))
    rot("RightHand", Z, 10 * S(t, 3, 0.2))
    rot("LeftLowerArm", X, -32 + 9 * S(t))


if "--conduct" in argv:
    key("conduct-loop", 78, conduct)
if "--sit" in argv:
    key("sit-loop", 108, sit)
key("idle-loop", 90, idle)
key("walk-loop", 30, walk)
key("talk-loop", 60, talk)

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", export_animations=True,
                          export_animation_mode="NLA_TRACKS", export_force_sampling=True)
print("exported", dst)

# Contact-sheet renders: rest, walk at quarter cycle, talk mid-gesture
sc.render.engine = "BLENDER_WORKBENCH"
sc.display.shading.light = "FLAT"
sc.display.shading.color_type = "TEXTURE"
sc.render.resolution_x, sc.render.resolution_y = 600, 1024
sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.8, 0.8, 0.82)
cd = bpy.data.cameras.new("cam"); cd.type = "ORTHO"; cd.ortho_scale = H * 1.12
cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam
poses = [("idle-loop", 0, 0), ("walk-loop", 8, 90), ("walk-loop", 8, 35), ("talk-loop", 15, 20)]
if "--sit" in argv:
    poses.extend([("sit-loop", 10, 70), ("sit-loop", 30, 15)])
for clip, frame, deg in poses:
    for tr in rig.animation_data.nla_tracks:
        tr.mute = tr.name != clip
    sc.frame_set(frame)
    a = math.radians(deg)
    cam.location = (6 * math.sin(a), -6 * math.cos(a), H / 2)
    cam.rotation_euler = (math.radians(90), 0, a)
    sc.render.filepath = os.path.join(rdir, f"rig_{clip}_{frame}_{deg}.png")
    bpy.ops.render.render(write_still=True)
print("rendered")
