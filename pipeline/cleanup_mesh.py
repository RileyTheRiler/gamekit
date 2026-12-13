"""Blender background cleanup for a generated character mesh.

Usage:
  blender -b --factory-startup -P addons/gamekit/pipeline/cleanup_mesh.py -- IN.glb OUT.glb RENDER_DIR [TARGET_TRIS] [HEIGHT_M]

Joins the mesh, removes loose bits, faces it down -Y (Blender front) with feet at the origin,
scales it to HEIGHT_M, decimates to about TARGET_TRIS triangles, shades smooth, exports glTF,
and renders front/side/back/three-quarter workbench views for comparison against the concept sheet.
"""
import sys, math, os
import bpy, bmesh
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst, rdir = argv[0], argv[1], argv[2]
target = int(argv[3]) if len(argv) > 3 else 15000
height = float(argv[4]) if len(argv) > 4 else 1.68
os.makedirs(rdir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
ob = bpy.context.view_layer.objects.active
# Unparent and apply transforms so the vertex data is in world space.
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for o in list(bpy.context.scene.objects):
    if o.type != "MESH":
        bpy.data.objects.remove(o)

# Remove small disconnected islands (floaters) and merge duplicate verts.
bm = bmesh.new()
bm.from_mesh(ob.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
bm.verts.ensure_lookup_table()
seen, islands = set(), []
for v in bm.verts:
    if v.index in seen:
        continue
    stack, isl = [v], []
    seen.add(v.index)
    while stack:
        cur = stack.pop()
        isl.append(cur)
        for e in cur.link_edges:
            w = e.other_vert(cur)
            if w.index not in seen:
                seen.add(w.index)
                stack.append(w)
    islands.append(isl)
islands.sort(key=len, reverse=True)
keep = len(islands[0])
drop = [v for isl in islands if len(isl) < keep * 0.02 for v in isl]
bmesh.ops.delete(bm, geom=drop, context="VERTS")
bm.to_mesh(ob.data)
bm.free()
print("islands", len(islands), "dropped verts", len(drop))

# Orient: the generator's up axis is +Y in glTF, which the importer already maps to Blender +Z.
# Put feet on the ground, centre on X/Y, scale to height.
co = [ob.matrix_world @ v.co for v in ob.data.vertices]
mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
s = height / (mx.z - mn.z)
for v in ob.data.vertices:
    v.co = Vector(((v.co.x - (mn.x + mx.x) / 2) * s, (v.co.y - (mn.y + mx.y) / 2) * s, (v.co.z - mn.z) * s))
ob.data.update()

tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
if tris > target:
    mod = ob.modifiers.new("dec", "DECIMATE")
    mod.ratio = target / tris
    bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.ops.object.shade_smooth()
tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
ob.name = ob.data.name = "Character"
dims = ob.dimensions
print(f"final tris {tris} dims {dims.x:.3f} x {dims.y:.3f} x {dims.z:.3f} m")

bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=False, export_apply=True)

# Renders
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sc.display.shading.light = "STUDIO"
sc.display.shading.color_type = "SINGLE"
sc.display.shading.single_color = (0.72, 0.72, 0.74)
sc.display.shading.show_cavity = True
sc.render.resolution_x, sc.render.resolution_y = 600, 1024
sc.render.film_transparent = False
world = bpy.data.worlds.new("w"); sc.world = world
cam_data = bpy.data.cameras.new("cam"); cam_data.type = "ORTHO"; cam_data.ortho_scale = height * 1.12
cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam
views = {"front": 0, "side_left": 90, "back": 180, "three_quarter": 35}
for name, deg in views.items():
    a = math.radians(deg)
    cam.location = (6 * math.sin(a),-6 * math.cos(a), height / 2)
    cam.rotation_euler = (math.radians(90), 0, a)
    sc.render.filepath = os.path.join(rdir, f"clean_{name}.png")
    bpy.ops.render.render(write_still=True)
print("rendered", list(views))
