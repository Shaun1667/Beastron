"""Report loose-part islands of a GLB mesh. Usage: blender -b -P islands.py -- <glb>"""
import bpy, sys, bmesh
from mathutils import Vector
glb = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=glb)
ob = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
me = ob.data
bm = bmesh.new(); bm.from_mesh(me)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.verts.ensure_lookup_table()
mw = ob.matrix_world
seen = set(); isl = []
for v in bm.verts:
    if v.index in seen: continue
    stack = [v]; seen.add(v.index); ids = []
    while stack:
        a = stack.pop(); ids.append(a.index)
        for e in a.link_edges:
            b = e.other_vert(a)
            if b.index not in seen: seen.add(b.index); stack.append(b)
    pts = [mw @ bm.verts[i].co for i in ids]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    isl.append((len(ids), mn, mx))
isl.sort(key=lambda t: -t[0])
tot = sum(i[0] for i in isl)
allmn = Vector((min(i[1].x for i in isl), min(i[1].y for i in isl), min(i[1].z for i in isl)))
allmx = Vector((max(i[2].x for i in isl), max(i[2].y for i in isl), max(i[2].z for i in isl)))
print("RESULT islands", len(isl), "verts", tot, "bbox", tuple(round(c, 3) for c in allmn), tuple(round(c, 3) for c in allmx))
for n, mn, mx in isl[:40]:
    c = (mn + mx) / 2
    print("RESULT", n, "center", tuple(round(x, 3) for x in c), "size", tuple(round(x, 3) for x in (mx - mn)))
small = [i for i in isl[1:]]
print("RESULT small islands total verts", sum(i[0] for i in small))
