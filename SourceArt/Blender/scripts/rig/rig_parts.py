"""rig_parts: skeleton for a machine that is not built like a person (legs like a spider's, tracks, turrets), made of separate hard parts.
Every part follows one bone (weight 1). Such units have no Mixamo clips; Unity moves them with scripts (LegWalker, RepairArms ...).
Config: unit, fit {part: [ops]} (see fit_parts.py),
  bones  {name: {"parent": name or null, "head": [x,y,z], "tail": [x,y,z]}}  a name ending in .L is mirrored to .R as well (its parent too)
  parts  {object: bone}  an object ending in .L also binds its .R counterpart; {object: [bones from the top down]} = a hanging strip that bends along them
  tracks [ ... ]   optional running belts, see track_belt.py
  cull [parts], poses, movers [parts]   optional: delete faces that can never be seen, see track_belt.cull
Coordinates are those after the fit. In the FBX "Thigh.L" is called "LeftThigh".
args: <unit>_GR.blend(open) -- rig_<Unit>.json out.blend [out.fbx]"""
import bpy,sys,os,json
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import fit_parts,track_belt
from mathutils import Matrix
a=sys.argv[sys.argv.index('--')+1:]; C=json.load(open(a[0],encoding='utf8')); outb=a[1]; fbx=a[2] if len(a)>2 else None
fit_parts.apply(C)
def sided(n): return n[:-2]+'.R' if n and n.endswith('.L') else n
bones=[]; parts={}
for n,b in C['bones'].items():
    bones.append((n,b['parent'],b['head'],b['tail']))
    if n.endswith('.L'): m=lambda v:[-v[0],v[1],v[2]]; bones.append((sided(n),sided(b['parent']),m(b['head']),m(b['tail'])))
for o,b in C['parts'].items():
    parts[o]=b
    if o.endswith('.L') and isinstance(b,str): parts[sided(o)]=sided(b)
belts=[]
for c in C.get('tracks',[]): b,p=track_belt.build(c); bones+=b; belts+=p
if 'cull' in C: track_belt.cull(C['cull'],C.get('movers',[]),C.get('poses',[]))
ad=bpy.data.armatures.new('Armature'); ar=bpy.data.objects.new(C['unit']+'_Rig',ad); bpy.context.scene.collection.objects.link(ar); bpy.context.view_layer.objects.active=ar; bpy.ops.object.mode_set(mode='EDIT')
for n,p,h,t in bones: e=ad.edit_bones.new(n); e.head=h; e.tail=t; e.roll=0
for n,p,h,t in bones:
    if p: ad.edit_bones[n].parent=ad.edit_bones[p]
bpy.ops.object.mode_set(mode='OBJECT')
for n,b in parts.items():
    o=bpy.data.objects[n]
    if isinstance(b,list):      # a hanging strip (banner): bones from the top down, each takes over from the one above around its head
        o.data.transform(o.matrix_world); o.parent=None; o.matrix_world=Matrix(); o.parent=ar
        for g in list(o.vertex_groups): o.vertex_groups.remove(g)
        G=[o.vertex_groups.new(name=x) for x in b]; H=[ad.bones[x].head_local.z for x in b]
        for v in o.data.vertices:
            w=[1.0]+[min(1.0,max(0.0,(H[i]-v.co.z)/(0.5*(H[i-1]-H[i]))+0.5)) for i in range(1,len(b))]
            for i in range(len(b)):
                x=w[i]*(1-w[i+1]) if i+1<len(b) else w[i]
                if x>0: G[i].add([v.index],x,'REPLACE')
        m=o.modifiers.new('Armature','ARMATURE'); m.object=ar; continue
    assert b in ad.bones,b
    o.data.transform(o.matrix_world); o.parent=None; o.matrix_world=Matrix(); o.parent=ar
    for g in list(o.vertex_groups): o.vertex_groups.remove(g)
    o.vertex_groups.new(name=b).add(list(range(len(o.data.vertices))),1.0,'REPLACE'); m=o.modifiers.new('Armature','ARMATURE'); m.object=ar
for o,W in belts:
    o.parent=ar; parts[o.name]=None
    for b,i,w in W:
        g=o.vertex_groups.get(b) or o.vertex_groups.new(name=b)
        for k,x in zip(i.tolist(),w.tolist()): g.add([k],x,'REPLACE')
    m=o.modifiers.new('Armature','ARMATURE'); m.object=ar
print('RIG faces',sum(len(o.data.polygons) for o in bpy.data.objects if o.type=='MESH'),'bones',len(bones),'parts',len(parts),'unbound objects',[o.name for o in bpy.data.objects if o.type=='MESH' and o.parent!=ar],flush=True)
bpy.ops.wm.save_as_mainfile(filepath=outb)
if fbx:
    for b in list(ad.bones):
        if b.name.endswith(('.L','.R')): b.name=('Left' if b.name.endswith('.L') else 'Right')+b.name[:-2]
    bpy.ops.object.select_all(action='DESELECT')
    for o in [ar]+[bpy.data.objects[n] for n in parts]: o.select_set(True)
    bpy.context.view_layer.objects.active=ar
    bpy.ops.export_scene.fbx(filepath=fbx,use_selection=True,apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,mesh_smooth_type='OFF',use_tspace=False,add_leaf_bones=False,use_armature_deform_only=False,bake_anim=False,colors_type='LINEAR',object_types={'ARMATURE','MESH'})
    print('RIG fbx written',flush=True)
