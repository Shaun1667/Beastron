"""Assemble Varco parts into one unit from a JSON layout spec.
Usage: blender -b --factory-startup -P assemble.py -- <spec.json> <glb_dir> <out_blend> <render_prefix>

spec = {"unit": "HeavyBot", "height": 2.4,
        "parts": [{"file": "...glb", "name": "Head", "scale": 0.3,
                   "rot": [0,0,0], "loc": [0,0,2.1], "mirror": false, "group": "Body"}]}
- every Varco GLB is normalized to a 1m box at the origin, so 'scale' = size of its longest side in m
- coordinates: +Z up, front faces -Y, character's RIGHT side is -X (viewer's left in front view)
- cut: optional {"line": [[z,|x|],...]} removes both sleeves outside that armhole line, keeping the largest piece
- bend: optional {"x","z","angle","blend","zmin","straighten"} raises (+) or lowers (-) both sleeves/arms around a shoulder pivot; straighten unrolls the sleeve so its top edge is a straight horizontal line
- trim: optional list of {"axis": "x|y|z", "min"/"max", "box"?: {"z": [lo, hi], ...}} deletes everything beyond a plane (normalized space, optionally only inside box)
- side: "L" when a mirrored part is authored on the character's left (+X), so the two copies get the right names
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
    side = p.get("side", "R") if p.get("mirror") else ""
    for i, o in enumerate(meshes):
        for c in o.users_collection:
            c.objects.unlink(o)
        col.objects.link(o)
        base = o.matrix_world.copy()
        for t in p.get("trim", []):
            import bmesh, numpy as np
            me = o.data; n = len(me.vertices)
            co = np.empty(n * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
            B = np.array(base); w = co @ B[:3, :3].T + B[:3, 3]
            v = w[:, "xyz".index(t["axis"])]
            dead = (v > t["max"]) if "max" in t else (v < t["min"])
            for ax, (lo, hi) in t.get("box", {}).items():
                q = w[:, "xyz".index(ax)]; dead &= (q > lo) & (q < hi)
            bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
            bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.nonzero(dead)[0].tolist()], context='VERTS')
            bm.to_mesh(me); bm.free(); me.update()
        # cut: remove both sleeves in the part's normalized space. "line" is the armhole as [[z, |x|], ...]
        # (ascending z): everything outside it and above "zmin" is deleted. Of the pieces left, the largest
        # is kept and so is any piece near the centre line; loose sleeve ends further out go too.
        if p.get("cut"):
            import bmesh, numpy as np
            lz, lx = zip(*p["cut"]["line"]); cz = p["cut"].get("zmin", lz[0])
            me = o.data; n = len(me.vertices)
            co = np.empty(n * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
            B = np.array(base); w = co @ B[:3, :3].T + B[:3, 3]
            dead = (w[:, 2] > cz) & (np.abs(w[:, 0]) > np.interp(w[:, 2], lz, lx))
            # Varco meshes are split along UV seams, so connect vertices by position, not by index
            _, pid = np.unique(np.round(w, 5), axis=0, return_inverse=True); pid = pid.ravel()
            ed = np.empty(len(me.edges) * 2, dtype=np.int64); me.edges.foreach_get("vertices", ed); ed = ed.reshape(-1, 2)
            ed = ed[~dead[ed[:, 0]] & ~dead[ed[:, 1]]]
            pe = np.unique(np.sort(pid[ed], axis=1), axis=0)
            par = list(range(pid.max() + 1))
            def find(i):
                while par[i] != i:
                    par[i] = par[par[i]]; i = par[i]
                return i
            for i, j in pe.tolist():
                ri, rj = find(i), find(j)
                if ri != rj:
                    par[ri] = rj
            rt = np.array([find(i) for i in range(len(par))])[pid]
            live = ~dead
            roots, cnt = np.unique(rt[live], return_counts=True)
            big = roots[np.argmax(cnt)]
            mx = np.zeros(len(par)); np.add.at(mx, rt[live], np.abs(w[live, 0]))
            keep = {r for r, c in zip(roots.tolist(), cnt.tolist()) if r == big or mx[r] / c < p["cut"].get("keep_x", 0.12)}
            dead |= ~np.isin(rt, list(keep))
            bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
            bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.nonzero(dead)[0].tolist()], context='VERTS')
            bm.to_mesh(o.data); bm.free(); o.data.update()
        # bend: raise (+) or lower (-) both sleeves/arms around a shoulder pivot, in the part's normalized
        # space: {"x": pivot |x|, "z": pivot z, "angle": deg, "blend": falloff width along x}
        if p.get("bend"):
            import numpy as np
            b = p["bend"]
            n = len(o.data.vertices)
            co = np.empty(n * 3); o.data.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
            B = np.array(base); Bi = np.linalg.inv(B)
            w = co @ B[:3, :3].T + B[:3, 3]
            sgn = np.where(w[:, 0] >= 0, 1.0, -1.0)
            t = np.clip((np.abs(w[:, 0]) - b["x"]) / b.get("blend", 0.05), 0, 1)
            a = math.radians(b["angle"]) * t * t * (3 - 2 * t)
            dx = np.abs(w[:, 0]) - b["x"]; dz = w[:, 2] - b["z"]
            m = (t > 0) & (w[:, 2] > b.get("zmin", -1e9))  # zmin keeps a flared skirt out of the bend
            nx = dx * np.cos(a) - dz * np.sin(a); nz = dx * np.sin(a) + dz * np.cos(a)
            if b.get("straighten"):
                # unroll the sleeve along its own top edge so that edge becomes one straight horizontal line
                ax = np.abs(w[:, 0]); step = 0.008
                xs, zs = [], []
                for lo in np.arange(b["x"], ax[m].max(), step):
                    s = m & (ax >= lo) & (ax < lo + step)
                    if s.sum() > 50:
                        xs.append(lo + step / 2); zs.append(np.percentile(w[s, 2], 99.5))
                xs = np.array(xs); zs = np.convolve(np.pad(zs, 2, mode="edge"), np.ones(5) / 5, mode="valid")
                P = np.stack([xs, zs], 1)
                seg = np.diff(P, axis=0); arc = np.concatenate([[0], np.cumsum(np.linalg.norm(seg, axis=1))])
                tan = np.gradient(P, axis=0); tan /= np.linalg.norm(tan, axis=1)[:, None]
                nor = np.stack([-tan[:, 1], tan[:, 0]], 1)
                q = np.stack([ax[m], w[m, 2]], 1)
                i = np.argmin(((q[:, None, :] - P[None, :, :]) ** 2).sum(2), axis=1)
                d = q - P[i]
                sx = (xs[0] - b["x"]) + arc[i] + (d * tan[i]).sum(1); sz = (d * nor[i]).sum(1)
                k = (t * t * (3 - 2 * t))[m]
                nx[m] = dx[m] * (1 - k) + sx * k; nz[m] = dz[m] * (1 - k) + (zs[0] - b["z"] + sz) * k
            w[m, 0] = sgn[m] * (b["x"] + nx[m]); w[m, 2] = b["z"] + nz[m]
            co = w @ Bi[:3, :3].T + Bi[:3, 3]
            o.data.vertices.foreach_set("co", co.ravel()); o.data.update()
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
            m.name = o.name.replace("." + side, ".L" if side == "R" else ".R")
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
