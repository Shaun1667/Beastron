"""arena_build: one Varco arena part (GLB, 1M tris) -> game mesh (FBX) + baked 4096 colour / normal / mask textures, in real size.
args: part_name glb_dir out_dir [res] [threads]
Blender axes of the result: length along X, up Z. Unity gets it through the FBX export below (Blender -Y -> Unity +Z)."""
import bpy, sys, math, time, numpy as np, mathutils
from mathutils.bvhtree import BVHTree

a = sys.argv[sys.argv.index('--') + 1:]
part, src, out = a[0], a[1], a[2]
res = int(a[3]) if len(a) > 3 else 4096
threads = int(a[4]) if len(a) > 4 else 4

# fit: 'xy' = stretch the footprint to exactly (x, y) metres; number = length along X in metres, same scale on all axes
# zero: where y = 0 of the game sits: 'top' = the flat walking surface, 'min', 'max', or a percentile of the height
# turn: degrees about Z applied first; 'auto' = straighten the footprint
SPEC = {
    'RB_Arena_01_FloorPanel':    dict(tris=1500,  fit=(2.0, 2.0, 0.5), zero='top', nobottom=True),      # a tray with a tall rim as generated: pressed flat to a 3.6 cm rim
    'RB_Arena_02_FloorVent':     dict(tris=6000,  fit=(2.0, 2.0, None), zero='top', nobottom=True),
    'RB_Arena_03_Curb':          dict(tris=5000,  fit=2.0, zero='min', nobottom=True),
    'BS_Arena_01_FloorSlab':     dict(tris=4000,  fit=(2.0, 2.0, None), zero='top', nobottom=True),
    'BS_Arena_02_FloorCarved':   dict(tris=10000, fit=(2.0, 2.0, None), zero='top', nobottom=True),
    'BS_Arena_03_Wall':          dict(tris=12000, fit=2.1, zero='min', nobottom=True),
    'RV_Arena_01_BridgeDeck':    dict(tris=5000,  fit=(4.0, 4.8, 2.2), zero='top', turn='auto', flatten=0.012),
    'RV_Arena_02_BridgeRailing': dict(tris=6000,  fit=4.8, zero='min'),
    'RV_Arena_03_BridgePier':    dict(tris=3000,  fit=None, height=1.3, zero='max'),
    'RV_Arena_04_MetalWall':     dict(tris=6000,  fit=2.0, zero='max'),
    'RV_Arena_05_RockBank':      dict(tris=15000, fit=4.0, zero=85),
    'RB_Arena_04_HighWall':      dict(tris=8000,  fit=(8.0, 0.78, 8.18), zero='min', nobottom=True, vmax=.009),
    'RB_Arena_05_WallPillar':    dict(tris=8000,  fit=None, height=5.0, zero='min', nobottom=True, vmax=.006),
    'RB_Arena_06_Grandstand':    dict(tris=14000, fit=8.0, zero='min', nobottom=True, vox=400, vmax=.02),
    'BS_Arena_04_HighWall':      dict(tris=15000, fit=5.33, zero='min', nobottom=True, vmax=.007),
    'BS_Arena_05_WallPillar':    dict(tris=12000, fit=None, height=5.0, zero='min', nobottom=True, vmax=.006),
    'BS_Arena_06_Grandstand':    dict(tris=18000, fit=8.0, zero='min', nobottom=True, vox=400, vmax=.02),
}
sp = SPEC[part]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=f'{src}/BST_{part}.glb')
hi = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
bpy.context.view_layer.objects.active = hi; hi.select_set(True)
bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = hi.data
n = len(me.vertices)
co = np.empty(n * 3, np.float64); me.vertices.foreach_get('co', co); co = co.reshape(n, 3)

def turn(c, deg):
    r = math.radians(deg); cs, sn = math.cos(r), math.sin(r)
    x = c[:, 0] * cs - c[:, 1] * sn; y = c[:, 0] * sn + c[:, 1] * cs
    c[:, 0] = x; c[:, 1] = y

if sp.get('turn') == 'auto':        # the angle at which the footprint's box is smallest
    sub = co[::50, :2]; best = (1e9, 0)
    for d in np.arange(-45, 45, 0.25):
        r = math.radians(d); x = sub[:, 0] * math.cos(r) - sub[:, 1] * math.sin(r); y = sub[:, 0] * math.sin(r) + sub[:, 1] * math.cos(r)
        best = min(best, (np.ptp(x) * np.ptp(y), d))
    turn(co, best[1]); print('CHK turn', best[1])
    if len(a) > 5: turn(co, float(a[5]))
elif sp.get('turn'): turn(co, sp['turn'])

nor = np.empty(n * 3, np.float64); me.vertices.foreach_get('normal', nor); nor = nor.reshape(n, 3)
def top_plane():
    # the highest level that holds a good share of the upward faces (a hollow piece has a second floor inside, a slab has earth around it)
    z = co[nor[:, 2] > 0.9, 2]; h, e = np.histogram(z, bins=120); i = max(k for k in range(len(h)) if h[k] >= 0.2 * h.max()); return (e[i] + e[i + 1]) / 2
if sp.get('flatten'):               # lumps that stick out above the walking surface are pressed down into it
    t = top_plane(); up = co[:, 2] > t + sp['flatten']; print('CHK flatten verts', int(up.sum()), 'max above', float((co[:, 2] - t).max()))
    co[up, 2] = t
lo3, hi3 = co.min(0), co.max(0); size = hi3 - lo3
fit = sp['fit']
if isinstance(fit, tuple):
    sx, sy = fit[0] / size[0], fit[1] / size[1]; sz = fit[2] if fit[2] else (sx + sy) / 2
elif fit: sx = sy = sz = fit / size[0]
else: sx = sy = sz = sp['height'] / size[2]
z0 = {'top': None, 'min': lo3[2], 'max': hi3[2]}.get(sp['zero'], None)
if sp['zero'] == 'top': z0 = top_plane()
elif z0 is None: z0 = np.percentile(co[:, 2], sp['zero'])
co[:, 0] = (co[:, 0] - (lo3[0] + hi3[0]) / 2) * sx; co[:, 1] = (co[:, 1] - (lo3[1] + hi3[1]) / 2) * sy; co[:, 2] = (co[:, 2] - z0) * sz
me.vertices.foreach_set('co', co.ravel()); me.update()
if sp.get('flatten'):       # the stored normals still describe the lumps
    bpy.ops.mesh.customdata_custom_splitnormals_clear(); me.shade_smooth()
print('CHK size', part, [round(float(v), 3) for v in co.max(0) - co.min(0)], 'z', round(float(co[:, 2].min()), 3), round(float(co[:, 2].max()), 3), 'scale', round(sx, 3), round(sy, 3), round(sz, 3))

# the game mesh
bpy.ops.object.duplicate(); low = bpy.context.view_layer.objects.active; low.name = 'BST_' + part; low.data.name = low.name
# the original is an open skin full of pin-sized tunnels, which stalls the reduction (same as the units: scripts/gameready/gvox.py).
# walls inward, a voxel skin of that, inner shells thrown away, then only what can be seen from outside is kept
import bmesh
bm = bmesh.new(); bm.from_mesh(low.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6); bm.to_mesh(low.data); bm.free()
while low.data.uv_layers: low.data.uv_layers.remove(low.data.uv_layers[0])
Lm = float(max(co.max(0) - co.min(0))); vx = min(Lm / sp.get('vox', 480), sp.get('vmax', .004))      # metres
sm = low.modifiers.new('s', 'SOLIDIFY'); sm.thickness = 3 * vx; sm.offset = -1; sm.use_even_offset = False; sm.use_rim = True
vm = low.modifiers.new('r', 'REMESH'); vm.mode = 'VOXEL'; vm.voxel_size = vx; vm.use_smooth_shade = True
new = bpy.data.meshes.new_from_object(low.evaluated_get(bpy.context.evaluated_depsgraph_get())); low.modifiers.clear()
bm = bmesh.new(); bm.from_mesh(new); bmesh.ops.triangulate(bm, faces=bm.faces); seen = set(); kill = []; ni = nc = 0
for v in bm.verts:
    if v.index in seen: continue
    st = [v]; seen.add(v.index); c = []
    while st:
        x = st.pop(); c.append(x)
        for e in x.link_edges:
            y = e.other_vert(x)
            if y.index not in seen: seen.add(y.index); st.append(y)
    fs = {f for x in c for f in x.link_faces}; vol = sum(f.verts[0].co.dot(f.verts[1].co.cross(f.verts[2].co)) for f in fs) / 6
    if vol < 0: kill += c; nc += 1
    elif len(c) < 40: kill += c
    else: ni += 1
bmesh.ops.delete(bm, geom=kill, context='VERTS'); bm.to_mesh(new); bm.free()
low.data = new; new.name = low.name
print('CHK voxel %.1f mm tris %d islands %d cavities %d' % (vx * 1000, len(new.polygons), ni, nc), flush=True)
def dec(k):
    if len(low.data.polygons) > k:
        md = low.modifiers.new('d', 'DECIMATE'); md.ratio = k / len(low.data.polygons); md.use_collapse_triangulate = True
        low.data = bpy.data.meshes.new_from_object(low.evaluated_get(bpy.context.evaluated_depsgraph_get())); low.modifiers.clear()
dec(sp['tris'] * 6)
DIRS = []
for i in range(40):
    z = 1 - 2 * (i + .5) / 40; r = (1 - z * z) ** .5; ph = i * 2.399963; DIRS.append(mathutils.Vector((r * math.cos(ph), r * math.sin(ph), z)))
bvv = BVHTree.FromPolygons([v.co.copy() for v in low.data.vertices], [tuple(p.vertices) for p in low.data.polygons])
bm = bmesh.new(); bm.from_mesh(low.data); bm.faces.ensure_lookup_table(); vis = set()
for f in bm.faces:
    c = f.calc_center_median(); nn = f.normal
    for dr in DIRS:
        if dr.dot(nn) > .05 and bvv.ray_cast(c + nn * Lm * 2e-4, dr)[0] is None: vis.add(f.index); break
keep = set(vis)
for _ in range(3): keep |= {g.index for i in list(keep) for v in bm.faces[i].verts for g in v.link_faces}
print('CHK visible %.3f' % (len(keep) / max(1, len(bm.faces))))
if len(keep) < .97 * len(bm.faces): bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context='FACES'); bm.to_mesh(low.data)
bm.free()
if sp.get('nobottom'):       # the underside rests on the ground and is never seen
    bm = bmesh.new(); bm.from_mesh(low.data); zs = [f.calc_center_median().z for f in bm.faces]; zmin = min(zs); zr = max(zs) - zmin
    bmesh.ops.delete(bm, geom=[f for f, z in zip(bm.faces, zs) if f.normal.z < -0.7 and z < zmin + 0.06 * zr], context='FACES'); bm.to_mesh(low.data); bm.free()
t = time.time()
dec(sp['tris'])
for p in low.data.polygons: p.use_smooth = True
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.006, area_weight=0.0)
bpy.ops.object.mode_set(mode='OBJECT')
while len(low.data.uv_layers) > 1: low.data.uv_layers.remove(low.data.uv_layers[0])
print('CHK low tris', len(low.data.polygons), 'in', round(time.time() - t, 1), flush=True)

# how far the reduced surface is from the original
bv = BVHTree.FromPolygons([v.co.copy() for v in low.data.vertices], [tuple(p.vertices) for p in low.data.polygons])
dd = []; AD = []
for i in range(0, n, max(1, n // 40000)):
    p = mathutils.Vector(co[i]); q, nn, _, d = bv.find_nearest(p); AD.append(d)
    if (p - q).dot(nn) > 0: dd.append(d)
L = float(max(co.max(0) - co.min(0))); ext = float(np.clip(np.percentile(dd, 99.5) * 1.15, .0015 * L, .03 * L))
g = np.array(AD) * 1000; print('CHK GEO mean %.2f p95 %.2f p99 %.2f mm, ray %.1f mm' % (g.mean(), *np.percentile(g, [95, 99]), ext * 1000))

# bake
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.render.threads_mode = 'FIXED'; sc.render.threads = threads
sc.cycles.samples = 1; sc.cycles.use_denoising = False
mat = hi.data.materials[0]; nt = mat.node_tree
bs = next(x for x in nt.nodes if x.type == 'BSDF_PRINCIPLED'); outn = next(x for x in nt.nodes if x.type == 'OUTPUT_MATERIAL')
em = nt.nodes.new('ShaderNodeEmission'); cc = nt.nodes.new('ShaderNodeCombineColor')
def feed(sock, to):
    if sock.links: nt.links.new(sock.links[0].from_socket, to)
    else: to.default_value = sock.default_value
occ = next((x for x in nt.nodes if x.type == 'GROUP' and 'Occlusion' in x.inputs), None)
if occ: feed(occ.inputs['Occlusion'], cc.inputs[0])
else: cc.inputs[0].default_value = 1
feed(bs.inputs['Roughness'], cc.inputs[1]); feed(bs.inputs['Metallic'], cc.inputs[2])
bl = bs.inputs['Base Color'].links; base = bl[0].from_socket if bl else None
bm = bpy.data.materials.new('M_' + part); bm.use_nodes = True; tn = bm.node_tree.nodes.new('ShaderNodeTexImage'); bm.node_tree.nodes.active = tn
low.data.materials.clear(); low.data.materials.append(bm)
bpy.ops.object.select_all(action='DESELECT'); hi.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = low
px = {}
for k in ('color', 'orm', 'normal'):
    t = time.time()
    im = bpy.data.images.new('B_' + k, res, res, alpha=True, float_buffer=True); im.colorspace_settings.name = 'Non-Color'; tn.image = im
    if k == 'color':
        if base: nt.links.new(base, em.inputs[0])
        else: em.inputs[0].default_value = bs.inputs['Base Color'].default_value
        nt.links.new(em.outputs[0], outn.inputs['Surface'])
    elif k == 'orm': nt.links.new(cc.outputs[0], em.inputs[0]); nt.links.new(em.outputs[0], outn.inputs['Surface'])
    else: nt.links.new(bs.outputs[0], outn.inputs['Surface'])
    bpy.ops.object.bake(type='NORMAL' if k == 'normal' else 'EMIT', use_selected_to_active=True, use_cage=True, cage_extrusion=ext, max_ray_distance=0, margin=24, use_clear=True)
    b = np.empty(res * res * 4, np.float32); im.pixels.foreach_get(b); px[k] = b.reshape(res, res, 4)
    print('CHK bake', k, 'covered %.3f' % (px[k][..., 3] > .5).mean(), round(time.time() - t, 1), flush=True)

def save(name, rgba, colorspace):
    im = bpy.data.images.new(name, res, res, alpha=True); im.colorspace_settings.name = colorspace
    im.pixels.foreach_set(np.clip(rgba, 0, 1).astype(np.float32).ravel()); im.filepath_raw = f'{out}/{name}.png'; im.file_format = 'PNG'; im.save()
    s = bpy.data.images.new(name + '_2k', res, res, alpha=True); s.colorspace_settings.name = colorspace
    s.pixels.foreach_set(np.clip(rgba, 0, 1).astype(np.float32).ravel()); s.scale(res // 2, res // 2); s.filepath_raw = f'{out}/{name}_2k.png'; s.file_format = 'PNG'; s.save()
c = px['color'][..., :3]; srgb = np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(np.maximum(c, 1e-8), 1 / 2.4) - 0.055)
one = np.ones((res, res, 1), np.float32); short = part.split('_', 2)[2][3:]
tag = part[:2] + '_Arena_' + short
save(f'T_{tag}_color', np.concatenate([srgb, one], 2), 'sRGB')
save(f'T_{tag}_normal', np.concatenate([px['normal'][..., :3], one], 2), 'Non-Color')
o = px['orm']       # Unity URP Lit mask: R metallic, G occlusion, A smoothness
save(f'T_{tag}_mask', np.stack([o[..., 2], o[..., 0], np.zeros((res, res), np.float32), 1 - o[..., 1]], 2), 'Non-Color')

# export
bpy.ops.object.select_all(action='DESELECT'); low.select_set(True); bpy.context.view_layer.objects.active = low
bpy.ops.export_scene.fbx(filepath=f'{out}/BST_{part}.fbx', use_selection=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=False, add_leaf_bones=False, bake_anim=False, object_types={'MESH'})
bpy.data.objects.remove(hi)
# check pictures of the result with its baked colour
cim = bpy.data.images.load(f'{out}/T_{tag}_color_2k.png'); tn.image = cim
b2 = next(x for x in bm.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'); bm.node_tree.links.new(tn.outputs[0], b2.inputs['Base Color'])
sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'; sc.render.resolution_x = sc.render.resolution_y = 512
r = max(low.dimensions) * 0.75
for tg, d in (('top', (0, 0, 1)), ('view', (0.6, -1, 0.7)), ('back', (-0.6, 1, 0.5))):
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); cam.data.type = 'ORTHO'; cam.data.ortho_scale = r * 2.2; cam.data.clip_end = 100
    dv = mathutils.Vector(d).normalized(); mid = mathutils.Vector((0, 0, (co[:, 2].min() + co[:, 2].max()) / 2))
    cam.location = mid + dv * r * 4; cam.rotation_euler = (-dv).to_track_quat('-Z', 'Y').to_euler(); sc.camera = cam
    sc.render.filepath = f'{out}/_check/{part}_{tg}.png'; bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
bpy.ops.wm.save_as_mainfile(filepath=f'{out}/BST_{part}_GR.blend')
print('CHK done', part)
