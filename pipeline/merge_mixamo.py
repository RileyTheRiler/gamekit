"""Merge Mixamo downloads (each 'FBX Binary, With Skin') into one glTF with idle/walk/talk loops.

Usage:
  blender -b --factory-startup -P addons/gamekit/pipeline/merge_mixamo.py -- IDLE.fbx WALK.fbx TALK.fbx ALBEDO.png OUT.glb RENDER_DIR

The first file supplies the mesh and skeleton; the other two only their actions (Mixamo uses the same
bone names for every download of one character). Mixamo drops the texture, so the baked albedo is
reapplied on the mesh's own UVs. Root motion is not kept: Walking must be downloaded with In Place.
"""
import sys, os, math
import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
idle_fbx, walk_fbx, talk_fbx, albedo, out_glb, rdir = argv[:6]
os.makedirs(rdir, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)


def import_fbx(p):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=p, automatic_bone_orientation=False)
    return [o for o in bpy.data.objects if o not in before]


objs = import_fbx(idle_fbx)
rig = [o for o in objs if o.type == "ARMATURE"][0]
meshes = [o for o in objs if o.type == "MESH"]
clips = {"idle-loop": rig.animation_data.action}
for name, path in (("walk-loop", walk_fbx), ("talk-loop", talk_fbx)):
    extra = import_fbx(path)
    arm = [o for o in extra if o.type == "ARMATURE"][0]
    clips[name] = arm.animation_data.action
    for o in extra:
        bpy.data.objects.remove(o, do_unlink=True)

character = os.path.basename(out_glb).split("_")[0]
rig.name = character.title() + "Rig"
rig.animation_data.action = None
for name, act in clips.items():
    act.name = name
    act.use_fake_user = True
    tr = rig.animation_data.nla_tracks.new()
    tr.name = name
    st = tr.strips.new(name, int(act.frame_range[0]), act)
    print("clip", name, tuple(act.frame_range))

mat = bpy.data.materials.new(character)
mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]
bsdf.inputs["Roughness"].default_value = 0.85
tx = mat.node_tree.nodes.new("ShaderNodeTexImage")
tx.image = bpy.data.images.load(albedo)
mat.node_tree.links.new(tx.outputs["Color"], bsdf.inputs["Base Color"])
for m in meshes:
    m.data.materials.clear()
    m.data.materials.append(mat)
    m.name = character.title()
print("mesh uv layers", [uv.name for uv in meshes[0].data.uv_layers], "bones", len(rig.data.bones))

bpy.ops.export_scene.gltf(filepath=out_glb, export_format="GLB", export_animations=True,
                          export_animation_mode="NLA_TRACKS", export_force_sampling=True)
print("exported", out_glb)

# Pose renders: idle, walk mid-stride (side), talk
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sc.display.shading.light = "FLAT"
sc.display.shading.color_type = "TEXTURE"
sc.render.resolution_x, sc.render.resolution_y = 600, 1024
sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.8, 0.8, 0.82)
H = 1.75
cd = bpy.data.cameras.new("cam"); cd.type = "ORTHO"; cd.ortho_scale = H * 1.15
cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam
for clip, frame, deg in (("idle-loop", 30, 0), ("walk-loop", 8, 90), ("walk-loop", 8, 35), ("talk-loop", 60, 20)):
    for tr in rig.animation_data.nla_tracks:
        tr.mute = tr.name != clip
    sc.frame_set(frame)
    a = math.radians(deg)
    cam.location = (6 * math.sin(a), -6 * math.cos(a), H / 2)
    cam.rotation_euler = (math.radians(90), 0, a)
    sc.render.filepath = os.path.join(rdir, f"mx_{clip}_{frame}_{deg}.png")
    bpy.ops.render.render(write_still=True)
print("rendered")

