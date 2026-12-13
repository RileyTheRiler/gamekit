"""Paint a character mesh from its turnaround sheet by orthographic projection, then bake one texture.

Usage:
  blender -b --factory-startup -P addons/gamekit/pipeline/paint_from_sheet.py -- MESH.glb FRONT.png SIDE.png SIDE_MIRROR.png BACK.png OUT.glb RENDER_DIR [TEX_SIZE]

FRONT/SIDE/BACK are the sheet views with transparent backgrounds (alpha marks the silhouette;
colour may bleed past it). SIDE shows the character's left side, facing image-left.
The mesh faces -Y with feet at z=0 (as addons/gamekit/pipeline/cleanup_mesh.py leaves it).
Each view is fitted to the mesh by matching the silhouette's bounding box, projected along its axis,
blended by vertex normal, and baked with Cycles into one texture on a fresh smart-UV layout.
SIDE_MIRROR is the side view with one-sided details (the elbow patch) painted out; it is mirrored
onto the -X side. The side views are not used on the arms (past ARM_X0/ARM_X1),
so the left-elbow patch only comes from the front and back views.
"""
import sys, os, math
import bpy
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
mesh_in, f_png, s_png, sm_png, b_png, out_glb, rdir = argv[:7]
tex_size = int(argv[7]) if len(argv) > 7 else 2048
os.makedirs(rdir, exist_ok=True)
HEAD_Z = 0.86            # fraction of height above which the head blend is sharpened
HAND_X0, HAND_X1 = 0.40, 0.415
HAND_MIX = 0.7         # keep some of the projected detail (knuckles, nails) under the flat skin tone  # metres from the centre line where the hands fade to one skin tone

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=mesh_in)
ob = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
bpy.context.view_layer.objects.active = ob
ob.select_set(True)
me = ob.data
KEEP_UV = "--keep-uv" in argv  # repaint onto the mesh's existing UVMap (so a rigged copy can take the new albedo)
for m in list(me.materials):
    me.materials.clear()
for uv in list(me.uv_layers):
    if not (KEEP_UV and uv.name == "UVMap"):
        me.uv_layers.remove(uv)

def load(p):
    im = bpy.data.images.load(p)
    im.alpha_mode = "CHANNEL_PACKED"  # use the bled colour outside the silhouette, not colour x alpha
    w, h = im.size
    px = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)  # rows bottom-up
    ys, xs = np.nonzero(px[..., 3] > 0.5)
    # bbox in UV space (0..1, v up)
    return im, (xs.min() / w, (xs.max() + 1) / w, ys.min() / h, (ys.max() + 1) / h)

imf, bbf = load(f_png)
ims, bbs = load(s_png)
imb, bbb = load(b_png)
imsm, _ = load(sm_png)

co = np.array([v.co[:] for v in me.vertices])
mn, mx = co.min(0), co.max(0)

def fit(val, lo, hi, a, b):
    return a + (val - lo) / (hi - lo) * (b - a)

def make_uv(name, fn):
    uv = me.uv_layers.new(name=name)
    data = np.zeros((len(me.loops), 2))
    vidx = np.array([l.vertex_index for l in me.loops])
    p = co[vidx]
    data[:, 0], data[:, 1] = fn(p)
    uv.data.foreach_set("uv", data.ravel())
    return uv

zv = lambda p, bb: fit(p[:, 2], mn[2], mx[2], bb[2], bb[3])
# front camera at -Y: image right = +X
make_uv("p_front", lambda p: (fit(p[:, 0], mn[0], mx[0], bbf[0], bbf[1]), zv(p, bbf)))
# back camera at +Y: image right = -X
make_uv("p_back", lambda p: (fit(-p[:, 0], -mx[0], -mn[0], bbb[0], bbb[1]), zv(p, bbb)))
# The whole-body side fit is set by the toes, hands and hair, so it can slide the profile's face a few
# centimetres off the mesh's (a ghost face beside the real one). Above the shoulders, refit the side
# view on the head alone: the mesh's head depth against the sheet's head depth, blended in over the neck.
NECK0, NECK1 = 0.80, 0.84
H0 = mx[2] - mn[2]
head = co[:, 2] > mn[2] + NECK1 * H0
hy0, hy1 = co[head, 1].min(), co[head, 1].max()
_w, _h = ims.size
_px = np.array(ims.pixels[:], dtype=np.float32).reshape(_h, _w, 4)
_v = fit(mn[2] + NECK1 * H0, mn[2], mx[2], bbs[2], bbs[3])
_ys, _xs = np.nonzero(_px[int(_v * _h):, :, 3] > 0.5)
hb0, hb1 = _xs.min() / _w, (_xs.max() + 1) / _w
print("side head fit: mesh y", round(hy0, 3), round(hy1, 3), "image u", round(hb0, 3), round(hb1, 3), flush=True)

def side_u(p, sign):
    body = fit(sign * p[:, 1], *( (mn[1], mx[1]) if sign > 0 else (-mx[1], -mn[1]) ), bbs[0], bbs[1])
    hd = fit(sign * p[:, 1], *( (hy0, hy1) if sign > 0 else (-hy1, -hy0) ), hb0, hb1)
    t = np.clip((p[:, 2] - mn[2] - NECK0 * H0) / ((NECK1 - NECK0) * H0), 0, 1)
    return body * (1 - t) + hd * t

# left side camera at +X: image right = +Y (character faces image-left)
make_uv("p_side_pos", lambda p: (side_u(p, 1), zv(p, bbs)))
# right side: same image mirrored, image right = -Y  -> u mirrored about the bbox
make_uv("p_side_neg", lambda p: (side_u(p, -1), zv(p, bbs)))

# Per-corner blend weights from vertex normals, stored as a colour attribute (front, back, +x, -x).
nrm = np.array([v.normal[:] for v in me.vertices])
vidx = np.array([l.vertex_index for l in me.loops])
n = nrm[vidx]
pz = co[vidx][:, 2]
H = mx[2] - mn[2]
# Sharper view transitions on the head, so the face isn't a blur of front and profile.
P = np.where(pz > HEAD_Z * H, 10.0, 4.0)
ARM_X0, ARM_X1 = 0.15, 0.22  # metres from the centre line where the side views stop applying
w = np.stack([np.clip(-n[:, 1], 0, None) ** P, np.clip(n[:, 1], 0, None) ** P,
              np.clip(n[:, 0], 0, None) ** P, np.clip(-n[:, 0], 0, None) ** P], 1)
# In the side view the arms hang against the body, so on the A-posed arms and hands the side
# projection would sample trousers. Past the shoulders, hand the side weight to front/back instead.
ax = np.abs(co[vidx][:, 0])
keep = np.clip(1.0 - (ax - ARM_X0) / (ARM_X1 - ARM_X0), 0.0, 1.0)
# A lowered sleeve can obscure the entire side seam in a turnaround.
# Keep the profile for the head, collar and shoes, but use front/back
# cloth below the shoulder so a hand or elbow patch cannot land on the ribs.
if "--occluded-torso" in argv:
    height = (pz - mn[2]) / H0
    keep *= np.clip(np.maximum((height - 0.76) / 0.06, (0.46 - height) / 0.07), 0.0, 1.0)
lost = (w[:, 2] + w[:, 3]) * (1.0 - keep)
w[:, 2] *= keep
w[:, 3] *= keep
w[:, 0] += lost * (0.5 - 0.5 * n[:, 1])
w[:, 1] += lost * (0.5 + 0.5 * n[:, 1])
# The profile's eye and mouth land on the cheek wherever the mesh's face is broader than the drawn
# profile, which reads as a second face. On the front of the head, give the side weight to the front view.
fy = (co[vidx][:, 1] - hy0) / (hy1 - hy0)
face = (pz > mn[2] + NECK1 * H0) & (fy < 0.5)
fk = np.where(face, np.clip((fy - 0.32) / 0.18, 0.0, 1.0), 1.0)
lost = (w[:, 2] + w[:, 3]) * (1.0 - fk)
w[:, 2] *= fk
w[:, 3] *= fk
w[:, 0] += lost
w += 1e-4  # top/bottom faces fall back to an even mix
w /= w.sum(1, keepdims=True)
ca = me.color_attributes.new("blend", "FLOAT_COLOR", "CORNER")
ca.data.foreach_set("color", w.astype(np.float32).ravel())

# Hands: the projections smear across the small, angled fingers, so paint them one skin tone,
# sampled from the front view where the backs of the hands face the camera.
hx = np.abs(co[:, 0])
hand_v = hx > HAND_X1
fpx = np.array(imf.pixels[:], dtype=np.float32).reshape(imf.size[1], imf.size[0], 4)
sel = hand_v & (nrm[:, 1] < -0.4)
u = fit(co[sel, 0], mn[0], mx[0], bbf[0], bbf[1])
v = fit(co[sel, 2], mn[2], mx[2], bbf[2], bbf[3])
samp = fpx[np.clip((v * imf.size[1]).astype(int), 0, imf.size[1] - 1), np.clip((u * imf.size[0]).astype(int), 0, imf.size[0] - 1)]
samp = samp[samp[:, 3] > 0.5][:, :3]
skin = np.median(samp, axis=0) if len(samp) else np.array([0.6, 0.42, 0.32])
print("hand skin (linear)", skin.round(3), "from", len(samp), "samples")
hw = np.clip((np.abs(co[vidx][:, 0]) - HAND_X0) / (HAND_X1 - HAND_X0), 0, 1)
hw = np.where(co[vidx][:, 2] < HEAD_Z * H, hw, 0.0) * HAND_MIX
ha = me.color_attributes.new("hand", "FLOAT_COLOR", "CORNER")
ha.data.foreach_set("color", np.repeat(hw[:, None], 4, 1).astype(np.float32).ravel())

# Bake target UV
if KEEP_UV:
    bake_uv = me.uv_layers["UVMap"]
    me.uv_layers.active = bake_uv
    bake_uv.active_render = True
else:
    bake_uv = me.uv_layers.new(name="UVMap")
    me.uv_layers.active = bake_uv
    bake_uv.active_render = True
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(80), island_margin=0.006, area_weight=1.0)
    bpy.ops.object.mode_set(mode="OBJECT")

mat = bpy.data.materials.new("sheet_proj")
mat.use_nodes = True
nt = mat.node_tree
for nd in list(nt.nodes):
    nt.nodes.remove(nd)
out = nt.nodes.new("ShaderNodeOutputMaterial")
emit = nt.nodes.new("ShaderNodeEmission")
nt.links.new(emit.outputs[0], out.inputs["Surface"])
attr = nt.nodes.new("ShaderNodeVertexColor"); attr.layer_name = "blend"
sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(attr.outputs["Color"], sep.inputs[0])
wa = nt.nodes.new("ShaderNodeVertexColor"); wa.layer_name = "blend"
# alpha channel of the attribute holds the -X weight
acc = None
chans = [("p_front", imf, sep.outputs[0]), ("p_back", imb, sep.outputs[1]),
         ("p_side_pos", ims, sep.outputs[2]), ("p_side_neg", imsm, wa.outputs["Alpha"])]
for uvname, img, wsock in chans:
    uvn = nt.nodes.new("ShaderNodeUVMap"); uvn.uv_map = uvname
    tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = img; tx.extension = "EXTEND"
    nt.links.new(uvn.outputs[0], tx.inputs[0])
    mul = nt.nodes.new("ShaderNodeVectorMath"); mul.operation = "SCALE"
    nt.links.new(tx.outputs["Color"], mul.inputs[0]); nt.links.new(wsock, mul.inputs["Scale"])
    if acc is None:
        acc = mul.outputs[0]
    else:
        add = nt.nodes.new("ShaderNodeVectorMath"); add.operation = "ADD"
        nt.links.new(acc, add.inputs[0]); nt.links.new(mul.outputs[0], add.inputs[1])
        acc = add.outputs[0]
skin_lin = np.where(skin <= 0.04045, skin / 12.92, ((skin + 0.055) / 1.055) ** 2.4)  # pixels are sRGB
rgb = nt.nodes.new("ShaderNodeRGB"); rgb.outputs[0].default_value = (*skin_lin.tolist(), 1.0)
hattr = nt.nodes.new("ShaderNodeVertexColor"); hattr.layer_name = "hand"
mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"
nt.links.new(hattr.outputs["Alpha"], mix.inputs["Factor"])
nt.links.new(acc, mix.inputs[6]); nt.links.new(rgb.outputs[0], mix.inputs[7])
nt.links.new(mix.outputs[2], emit.inputs["Color"])
target = bpy.data.images.new("albedo", tex_size, tex_size, alpha=False)
tnode = nt.nodes.new("ShaderNodeTexImage"); tnode.image = target
nt.nodes.active = tnode
me.materials.append(mat)

sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.samples = 4
sc.cycles.device = "CPU"
sc.render.bake.margin = 16
bpy.ops.object.bake(type="EMIT")
tex_path = os.path.splitext(out_glb)[0] + "_albedo.png"
target.filepath_raw = tex_path
target.file_format = "PNG"
target.save()
print("baked", tex_path)

# Final material: the baked albedo only.
for name in ["p_front", "p_back", "p_side_pos", "p_side_neg"]:
    me.uv_layers.remove(me.uv_layers[name])
me.color_attributes.remove(me.color_attributes["blend"])
me.color_attributes.remove(me.color_attributes["hand"])
me.materials.clear()
fm = bpy.data.materials.new("body")
fm.use_nodes = True
bsdf = fm.node_tree.nodes["Principled BSDF"]
bsdf.inputs["Roughness"].default_value = 0.85
tx = fm.node_tree.nodes.new("ShaderNodeTexImage")
tx.image = bpy.data.images.load(tex_path)
fm.node_tree.links.new(tx.outputs["Color"], bsdf.inputs["Base Color"])
me.materials.append(fm)
bpy.ops.export_scene.gltf(filepath=out_glb, export_format="GLB", export_image_format="AUTO")
print("exported", out_glb)

# Renders for comparison with the sheet
sc.render.engine = "BLENDER_WORKBENCH"
sc.display.shading.light = "FLAT"
sc.display.shading.color_type = "TEXTURE"
sc.render.resolution_x, sc.render.resolution_y = 600, 1024
sc.world = bpy.data.worlds.new("w")
sc.world.color = (0.8, 0.8, 0.82)
h = mx[2] - mn[2]
cd = bpy.data.cameras.new("cam"); cd.type = "ORTHO"; cd.ortho_scale = h * 1.12
cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam
for name, deg in {"front": 0, "three_quarter": 35, "side_left": 90, "back": 180}.items():
    a = math.radians(deg)
    cam.location = (6 * math.sin(a), -6 * math.cos(a), h / 2)
    cam.rotation_euler = (math.radians(90), 0, a)
    sc.render.filepath = os.path.join(rdir, f"paint_{name}.png")
    bpy.ops.render.render(write_still=True)
print("rendered")
