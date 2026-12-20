"""Generate a separate low detail GLB with Blender's decimate modifier."""
import bpy
import sys
src, dst = sys.argv[-2:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
count = 0
for obj in bpy.context.scene.objects:
    if obj.type != "MESH":
        continue
    faces = len(obj.data.polygons)
    if faces > 6000:
        mod = obj.modifiers.new("Distance", 'DECIMATE')
        mod.ratio = 0.46
        mod.use_collapse_triangulate = True
        count += 1
if count:
    bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', export_apply=True,
                              export_animations=False, export_cameras=False)
