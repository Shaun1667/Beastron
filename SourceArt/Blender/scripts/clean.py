"""Clean a Varco GLB: merge seam doubles, drop small loose parts, optionally cut above a Z plane.
Usage: blender -b -P clean.py -- <in.glb> <out.glb> [--keep-largest] [--cut-above Z]
Z is in the GLB's own coordinates (bbox roughly -0.5..0.5)."""
import bpy, sys, bmesh
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]
src, dst = a[0], a[1]
keep_largest = "--keep-largest" in a
cut = float(a[a.index("--cut-above") + 1]) if "--cut-above" in a else None

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
ob = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
mw = ob.matrix_world.copy(); inv = mw.inverted()
bm = bmesh.new(); bm.from_mesh(ob.data)
n0 = len(bm.faces)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)

if "--del-box" in a:
    i = a.index("--del-box"); b = [float(x) for x in a[i + 1:i + 7]]
    dead = []
    for f in bm.faces:
        w = mw @ f.calc_center_median()
        if b[0] <= w.x <= b[1] and b[2] <= w.y <= b[3] and b[4] <= w.z <= b[5]: dead.append(f)
    print("RESULT del-box faces", len(dead))
    bmesh.ops.delete(bm, geom=dead, context='FACES')

if keep_largest:
    bm.verts.ensure_lookup_table()
    seen = set(); islands = []
    for v in bm.verts:
        if v in seen: continue
        stack = [v]; seen.add(v); comp = []
        while stack:
            x = stack.pop(); comp.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y not in seen: seen.add(y); stack.append(y)
        islands.append(comp)
    islands.sort(key=len, reverse=True)
    drop = [v for comp in islands[1:] for v in comp]
    print("RESULT islands", len(islands), "dropping verts", len(drop))
    bmesh.ops.delete(bm, geom=drop, context='VERTS')

if cut is not None:
    co = inv @ Vector((0, 0, cut)); no = (inv.to_3x3() @ Vector((0, 0, 1))).normalized()
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, clear_outer=True)
    # drop any fragments left floating after the cut
    bm.verts.ensure_lookup_table()
    seen = set(); islands = []
    for v in bm.verts:
        if v in seen: continue
        stack = [v]; seen.add(v); comp = []
        while stack:
            x = stack.pop(); comp.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y not in seen: seen.add(y); stack.append(y)
        islands.append(comp)
    islands.sort(key=len, reverse=True)
    bmesh.ops.delete(bm, geom=[v for c in islands[1:] for v in c], context='VERTS')
    print("RESULT cut at z", cut, "islands after cut", len(islands))

bm.to_mesh(ob.data); bm.free()
ob.data.update()
print("RESULT faces", n0, "->", len(ob.data.polygons))
bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', use_selection=True)
print("RESULT exported", dst)
