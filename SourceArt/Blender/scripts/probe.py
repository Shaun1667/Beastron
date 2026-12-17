"""Probe Varco GLB parts: import each, report size/tris, render front+side thumbnails.
Usage: blender -b --factory-startup -P probe.py -- <glb_dir> <out_dir>
"""
import bpy, sys, os, json, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
os.makedirs(out, exist_ok=True)

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def setup_render():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading
    sh.light = 'STUDIO'
    sh.color_type = 'TEXTURE'
    sc.render.resolution_x = 320
    sc.render.resolution_y = 320
    sc.render.film_transparent = False
    sc.world = bpy.data.worlds.new("W") if not sc.world else sc.world

def bounds(objs):
    mn = Vector((1e9,) * 3); mx = Vector((-1e9,) * 3)
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            mn = Vector(map(min, mn, w)); mx = Vector(map(max, mx, w))
    return mn, mx

def cam_shot(center, size, direction, path):
    sc = bpy.context.scene
    cam_data = bpy.data.cameras.new("C"); cam_data.type = 'ORTHO'
    cam_data.ortho_scale = size * 1.15
    cam = bpy.data.objects.new("C", cam_data); sc.collection.objects.link(cam)
    d = Vector(direction).normalized()
    cam.location = center + d * size * 3
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    cam_data.clip_end = size * 10
    sc.camera = cam
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)

report = {}
for f in sorted(os.listdir(src)):
    if not f.lower().endswith('.glb'):
        continue
    clear(); setup_render()
    bpy.ops.import_scene.gltf(filepath=os.path.join(src, f))
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes)
    mn, mx = bounds(meshes)
    dim = mx - mn; center = (mn + mx) / 2
    size = max(dim)
    name = os.path.splitext(f)[0]
    report[name] = {
        "objects": len(meshes), "tris": tris,
        "dim": [round(v, 3) for v in dim], "center": [round(v, 3) for v in center],
        "materials": len(bpy.data.materials), "images": [i.size[:] for i in bpy.data.images],
    }
    # front = looking from -Y toward +Y ; side = from +X
    cam_shot(center, size, (0, -1, 0), os.path.join(out, name + "_front.png"))
    cam_shot(center, size, (1, 0, 0), os.path.join(out, name + "_side.png"))
    print("PROBE", name, report[name], flush=True)

json.dump(report, open(os.path.join(out, "report.json"), "w"), indent=1)
print("DONE")
