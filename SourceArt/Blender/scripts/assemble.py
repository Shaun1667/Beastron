"""Assemble Varco parts into one unit from a JSON layout spec.
Usage: blender -b --factory-startup -P assemble.py -- <spec.json> <glb_dir> <out_blend> <render_prefix>

spec = {"unit": "HeavyBot", "height": 2.4,
        "parts": [{"file": "...glb", "name": "Head", "scale": 0.3,
                   "rot": [0,0,0], "loc": [0,0,2.1], "mirror": false, "group": "Body"}]}
- every Varco GLB is normalized to a 1m box at the origin, so 'scale' = size of its longest side in m
- coordinates: +Z up, front faces -Y, character's RIGHT side is -X (viewer's left in front view)
- copies: optional list of {"loc", "rot"?, "scale"?} for extra linked duplicates
- mirror: also place a copy reflected across the YZ plane (character's other side), sharing mesh data
"""
import bpy, sys, os, json, math
from mathutils import Matrix, Vector, Euler

argv = sys.argv[sys.argv.index("--") + 1:]
spec_path, glb_dir, out_blend, rprefix = argv[:4]
only_render = len(argv) > 4 and argv[4] == "render"
spec = json.load(open(spec_path, encoding="utf-8"))
unit = spec["unit"]

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.unit_settings.system = 'METRIC'

root = bpy.data.collections.new(unit)
sc.collection.children.link(root)
groups = {}

def group(name):
    if name not in groups:
        c = bpy.data.collections.new(f"{unit}_{name}")
        root.children.link(c)
        groups[name] = c
    return groups[name]

MIRROR_X = Matrix.Scale(-1, 4, Vector((1, 0, 0)))

for p in spec["parts"]:
    path = os.path.join(glb_dir, p["file"])
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    # drop importer empties, keep the mesh(es) with their world transform baked in
    for o in meshes:
        mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
    for o in new:
        if o.type != 'MESH':
            bpy.data.objects.remove(o)
    col = group(p.get("group", "Parts"))
    s = p["scale"]
    rot = Euler([math.radians(a) for a in p.get("rot", [0, 0, 0])], 'XYZ').to_matrix().to_4x4()
    # scale: number (uniform) or [sx, sy, sz] in the part's own axes (applied before rot)
    S = Matrix.Diagonal(Vector(list(s) + [1])) if isinstance(s, list) else Matrix.Scale(s, 4)
    M = Matrix.Translation(Vector(p.get("loc", [0, 0, 0]))) @ rot @ S
    side = "R" if p.get("mirror") else ""
    for i, o in enumerate(meshes):
        for c in o.users_collection:
            c.objects.unlink(o)
        col.objects.link(o)
        base = o.matrix_world.copy()
        o.matrix_world = M @ base
        # copies: extra linked duplicates of this part, each with its own loc/rot (and optional scale)
        for k, cp in enumerate(p.get("copies", [])):
            cs = cp.get("scale", s)
            CS = Matrix.Diagonal(Vector(list(cs) + [1])) if isinstance(cs, list) else Matrix.Scale(cs, 4)
            CR = Euler([math.radians(a) for a in cp.get("rot", p.get("rot", [0, 0, 0]))], 'XYZ').to_matrix().to_4x4()
            c = o.copy(); col.objects.link(c)
            c.matrix_world = Matrix.Translation(Vector(cp["loc"])) @ CR @ CS @ base
            c.name = f"{unit}_{p['name']}.{k + 2:02d}"
        o.name = f"{unit}_{p['name']}" + (f".{side}" if side else "") + (f"_{i}" if len(meshes) > 1 else "")
        if p.get("mirror"):
            m = o.copy()  # linked duplicate (shares mesh + textures)
            col.objects.link(m)
            m.matrix_world = MIRROR_X @ o.matrix_world
            m.name = o.name.replace(".R", ".L")
    print("PLACED", p["name"], flush=True)

# ---- preview renders ----
sc.render.engine = 'BLENDER_WORKBENCH'
sh = sc.display.shading
sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'
sh.show_cavity = True
sc.render.resolution_x = 900; sc.render.resolution_y = 900

objs = [o for o in sc.objects if o.type == 'MESH']
def world_bounds():
    mn = Vector((1e9,) * 3); mx = Vector((-1e9,) * 3)
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            mn = Vector(map(min, mn, w)); mx = Vector(map(max, mx, w))
    return mn, mx
mn, mx = world_bounds()
# ground the unit: lowest point at Z=0 (pivot = floor under the feet)
if spec.get("ground", True) and abs(mn.z) > 1e-4:
    for o in objs:
        o.matrix_world = Matrix.Translation((0, 0, -mn.z)) @ o.matrix_world
    mn, mx = world_bounds()
center = (mn + mx) / 2; size = max(mx - mn)
print("BOUNDS", [round(v, 3) for v in mn], [round(v, 3) for v in mx], flush=True)

def shot(direction, path, ortho=True):
    cd = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    d = Vector(direction).normalized()
    if ortho:
        cd.type = 'ORTHO'; cd.ortho_scale = size * 1.1
        cam.location = center + d * size * 3
    else:
        cd.lens = 50; cam.location = center + d * size * 2.2
    cd.clip_end = size * 20
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    sc.camera = cam; sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)

shot((0, -1, 0), rprefix + "_front.png")
shot((1, 0, 0), rprefix + "_side.png")
shot((0.7, -1, 0.35), rprefix + "_34.png", ortho=False)

if not only_render:
    bpy.ops.file.pack_all() if spec.get("pack") else None
    bpy.ops.wm.save_as_mainfile(filepath=out_blend, compress=True)
    print("SAVED", out_blend)
print("DONE")
