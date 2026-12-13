"""Quick review render of a sleeper glb: blender -b -P render_sleeper.py -- IN.glb OUT.png"""
import bpy, sys, math
from mathutils import Vector
src, out = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
sc = bpy.context.scene
sc.render.engine = "BLENDER_EEVEE"
sc.render.resolution_x, sc.render.resolution_y = 900, 700
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 0.045)); bpy.context.active_object.scale = (0.75, 2.2, 0.09)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.location = (1.6, -1.4, 2.0)
d = Vector((0, 0.15, 0.2)) - cam.location
cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
cam.data.lens = 35
for loc, e in (((-1, 1.5, 2.5), 300), ((2, -2, 1.5), 120)):
    l = bpy.data.objects.new("l", bpy.data.lights.new("l", "POINT")); l.data.energy = e; l.location = loc; sc.collection.objects.link(l)
w = bpy.data.worlds.new("w"); sc.world = w; w.color = (0.05, 0.08, 0.1)
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
