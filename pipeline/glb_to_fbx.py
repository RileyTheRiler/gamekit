"""Textured glb -> FBX with the texture embedded, for upload to the Mixamo auto-rigger.

Usage: blender -b --factory-startup -P addons/gamekit/pipeline/glb_to_fbx.py -- IN.glb OUT.fbx
"""
import sys, bpy
src, dst = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
bpy.ops.export_scene.fbx(filepath=dst, use_selection=False, path_mode="COPY", embed_textures=True,
                         object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL")
print("exported", dst)
