"""Turn one Mixamo seated download ('FBX Binary, With Skin') into a glTF with a looping sit clip.

Usage:
  blender -b --factory-startup -P addons/gamekit/pipeline/mixamo_sit.py -- SIT.fbx ALBEDO.png OUT.glb RENDER.png

Mixamo drops the texture, so the baked albedo is reapplied on the mesh's own UVs.
The clip is exported as 'sit-loop' (Godot imports it as a looping 'sit').
"""
import math
import sys

import bpy

fbx, albedo, out_glb, render = sys.argv[sys.argv.index("--") + 1:][:4]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx, automatic_bone_orientation=False)
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
act = rig.animation_data.action
act.name = "sit-loop"
character = out_glb.replace("\\", "/").split("/")[-1].split("_")[0]
rig.name = character.title() + "Rig"
mat = bpy.data.materials.new(character)
bsdf = mat.node_tree.nodes["Principled BSDF"]
bsdf.inputs["Roughness"].default_value = 0.85
tx = mat.node_tree.nodes.new("ShaderNodeTexImage")
tx.image = bpy.data.images.load(albedo)
mat.node_tree.links.new(tx.outputs["Color"], bsdf.inputs["Base Color"])
for m in meshes:
    m.data.materials.clear()
    m.data.materials.append(mat)
    m.name = character.title()
print("clip", act.name, tuple(act.frame_range), "bones", len(rig.data.bones))
bpy.ops.export_scene.gltf(filepath=out_glb, export_format="GLB", export_animations=True,
                          export_animation_mode="ACTIONS", export_force_sampling=True)

sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sc.display.shading.light = "FLAT"
sc.display.shading.color_type = "TEXTURE"
sc.render.resolution_x, sc.render.resolution_y = 900, 700
sc.world = bpy.data.worlds.new("w")
sc.world.color = (0.8, 0.8, 0.82)
cd = bpy.data.cameras.new("cam")
cd.type = "ORTHO"
cd.ortho_scale = 1.9
cam = bpy.data.objects.new("cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam
a = math.radians(35)
cam.location = (6 * math.sin(a), -6 * math.cos(a), 0.7)
cam.rotation_euler = (math.radians(90), 0, a)
sc.frame_set(40)
sc.render.filepath = render
bpy.ops.render.render(write_still=True)
print("exported", out_glb)
