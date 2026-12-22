"""rig_humanoid: build a Unity-Humanoid skeleton for a game-ready unit and bind its parts.
  body      skinned with automatic weights
  rigid     armour / weapons: every vertex follows one bone (weight 1)
  chain     tails and the like: `count` extra bones laid along the part's long axis, starting at the end nearest `bone`,
            weights blended along the chain -> driven in Unity by SpringChain
  cloth     follows one bone; vertex colour 'Cloth' red channel = how free the vertex is (0 pinned at the top edge, 1 fully free)
            -> read in Unity to fill Cloth.coefficients
args: <unit>_GR.blend(open) -- rig_<Unit>.json out.blend [out.fbx]"""
import bpy,sys,os,json,math,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import fit_parts
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; C=json.load(open(a[0],encoding='utf8')); outb=a[1]; fbx=a[2] if len(a)>2 else None; J={k:Vector(v) for k,v in C['joints'].items()}
fit_parts.apply(C)
mir=lambda v: Vector((-v.x,v.y,v.z))
ad=bpy.data.armatures.new('Armature'); ar=bpy.data.objects.new(C['unit']+'_Rig',ad); bpy.context.scene.collection.objects.link(ar); bpy.context.view_layer.objects.active=ar; bpy.ops.object.mode_set(mode='EDIT')
def bone(n,par,h,t,con=False):
    b=ad.edit_bones.new(n); b.head=h; b.tail=t; b.parent=ad.edit_bones[par] if par else None; b.use_connect=con; return b
bone('Hips',None,J['Hips'],J['Spine']); bone('Spine','Hips',J['Spine'],J['Chest'],True); bone('Chest','Spine',J['Chest'],J['UpperChest'],True); bone('UpperChest','Chest',J['UpperChest'],J['Neck'],True)
bone('Neck','UpperChest',J['Neck'],J['Head'],True); bone('Head','Neck',J['Head'],J['HeadTop'],True)
for s,f in (('.L',lambda v:v),('.R',mir)):
    bone('Shoulder'+s,'UpperChest',f(J['Shoulder']),f(J['UpperArm'])); bone('UpperArm'+s,'Shoulder'+s,f(J['UpperArm']),f(J['LowerArm']),True); bone('LowerArm'+s,'UpperArm'+s,f(J['LowerArm']),f(J['Hand']),True); bone('Hand'+s,'LowerArm'+s,f(J['Hand']),f(J['HandTip']),True)
    bone('UpperLeg'+s,'Hips',f(J['UpperLeg']),f(J['LowerLeg'])); bone('LowerLeg'+s,'UpperLeg'+s,f(J['LowerLeg']),f(J['Foot']),True); bone('Foot'+s,'LowerLeg'+s,f(J['Foot']),f(J['Toes']),True); bone('Toes'+s,'Foot'+s,f(J['Toes']),f(J['ToesTip']),True)
chains={}
for name,p in C['parts'].items():       # chain bones follow the part's centre line
    if p['mode']!='chain': continue
    o=bpy.data.objects[name]; P=np.array([o.matrix_world@v.co for v in o.data.vertices]); c=P.mean(0); ax=np.linalg.svd(P-c,full_matrices=False)[2][0]; t=(P-c)@ax
    par=np.array(ad.edit_bones[p['bone']].head)
    if np.linalg.norm(P[t.argmin()]-par)>np.linalg.norm(P[t.argmax()]-par): t=-t
    t=(t-t.min())/(t.max()-t.min()); n=p.get('count',3); pre=p.get('prefix',name.split('_')[-1])
    js=[P[np.abs(t-k/n)<=.06].mean(0) for k in range(n+1)]
    for k in range(n): bone(f'{pre}{k+1}',p['bone'] if k==0 else f'{pre}{k}',Vector(js[k]),Vector(js[k+1]),k>0).use_deform=False
    chains[name]=(pre,n,t)
for b in ad.edit_bones: b.roll=0
bpy.ops.object.mode_set(mode='OBJECT')
def sel(objs,act):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active=act
body=bpy.data.objects[C['body']]; sel([body,ar],ar); bpy.ops.object.parent_set(type='ARMATURE_AUTO')
W=np.zeros(len(body.data.vertices))
for v in body.data.vertices: W[v.index]=sum(g.weight for g in v.groups)
for pre,n,t in chains.values():
    for k in range(n): ad.bones[f'{pre}{k+1}'].use_deform=True
print('RIG body verts',len(W),'unweighted',int((W<1e-4).sum()),'groups',len(body.vertex_groups),flush=True)
if (W<1e-4).any():      # automatic weights can miss loose pieces: give them the nearest bone
    hb={b.name:(ar.matrix_world@b.head_local,ar.matrix_world@b.tail_local) for b in ad.bones}
    for i in np.nonzero(W<1e-4)[0]:
        p=body.matrix_world@body.data.vertices[i].co; best=min(hb,key=lambda n:((p-hb[n][0]).length+(p-hb[n][1]).length)); body.vertex_groups[best].add([int(i)],1.0,'REPLACE')
bpy.ops.object.select_all(action='DESELECT')
for name,p in C['parts'].items():
    o=bpy.data.objects[name]; mw=o.matrix_world.copy(); o.parent=ar; o.matrix_world=mw
    for g in list(o.vertex_groups): o.vertex_groups.remove(g)
    m=o.modifiers.new('Armature','ARMATURE'); m.object=ar; o['rig_mode']=p['mode']
    if p['mode']=='chain':
        pre,n,t=chains[name]; gs=[o.vertex_groups.new(name=f'{pre}{k+1}') for k in range(n)]
        for i,f in enumerate(t*n-.5):
            a0=int(np.clip(math.floor(f),0,n-1)); a1=int(np.clip(math.floor(f)+1,0,n-1)); w=float(np.clip(f-math.floor(f),0,1))
            if a0==a1: gs[a0].add([i],1.0,'REPLACE')
            else: gs[a0].add([i],1-w,'REPLACE'); gs[a1].add([i],w,'REPLACE')
        print('RIG chain',name,'->',p['bone'],n,'bones',flush=True); continue
    o.vertex_groups.new(name=p['bone']).add(list(range(len(o.data.vertices))),1.0,'REPLACE')
    if p['mode']=='cloth':
        z=np.array([(mw@v.co).z for v in o.data.vertices]); top=z.max(); h=top-z.min(); pin=p.get('pin',.1)*h; free=np.clip((top-pin-z)/(h-pin),0,1)**.8
        ca=o.data.color_attributes.new('Cloth','FLOAT_COLOR','POINT')
        for i,f in enumerate(free): ca.data[i].color=(f,0,0,1)
        print('RIG cloth',name,'verts',len(z),'pinned',int((free==0).sum()),'height %.2f'%h,flush=True)
    else: print('RIG rigid',name,'->',p['bone'],flush=True)
left=[o.name for o in bpy.data.objects if o.type=='MESH' and o.parent!=ar]; print('RIG unbound objects',left,flush=True)
bpy.ops.wm.save_as_mainfile(filepath=outb)
if fbx:
    # Unity's Humanoid auto-mapping wants its own bone names; the .blend keeps Blender's .L/.R names
    for b in list(ad.bones):
        if b.name.endswith(('.L','.R')): b.name=('Left' if b.name.endswith('.L') else 'Right')+b.name[:-2]
    sel([ar]+[o for o in bpy.data.objects if o.type=='MESH' and o.parent==ar],ar)
    bpy.ops.export_scene.fbx(filepath=fbx,use_selection=True,apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,mesh_smooth_type='OFF',use_tspace=False,add_leaf_bones=False,use_armature_deform_only=True,bake_anim=False,colors_type='LINEAR',object_types={'ARMATURE','MESH'})
    print('RIG fbx written',flush=True)
