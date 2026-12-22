"""rig_humanoid: build a Unity-Humanoid skeleton for a game-ready unit and bind its parts.
  body      skinned with automatic weights
  rigid     armour / weapons: every vertex follows one bone (weight 1)
  cloth     follows one bone; vertex colour 'Cloth' red channel = how free the vertex is (0 pinned at the top edge, 1 fully free)
            -> read in Unity to fill Cloth.coefficients
args: <unit>_GR.blend(open) -- rig_<Unit>.json out.blend [out.fbx]"""
import bpy,sys,json,math,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; C=json.load(open(a[0],encoding='utf8')); outb=a[1]; fbx=a[2] if len(a)>2 else None; J={k:Vector(v) for k,v in C['joints'].items()}
mir=lambda v: Vector((-v.x,v.y,v.z))
ad=bpy.data.armatures.new('Armature'); ar=bpy.data.objects.new(C['unit']+'_Rig',ad); bpy.context.scene.collection.objects.link(ar); bpy.context.view_layer.objects.active=ar; bpy.ops.object.mode_set(mode='EDIT')
def bone(n,par,h,t,con=False):
    b=ad.edit_bones.new(n); b.head=h; b.tail=t; b.parent=ad.edit_bones[par] if par else None; b.use_connect=con; return b
bone('Hips',None,J['Hips'],J['Spine']); bone('Spine','Hips',J['Spine'],J['Chest'],True); bone('Chest','Spine',J['Chest'],J['UpperChest'],True); bone('UpperChest','Chest',J['UpperChest'],J['Neck'],True)
bone('Neck','UpperChest',J['Neck'],J['Head'],True); bone('Head','Neck',J['Head'],J['HeadTop'],True)
for s,f in (('.L',lambda v:v),('.R',mir)):
    bone('Shoulder'+s,'UpperChest',f(J['Shoulder']),f(J['UpperArm'])); bone('UpperArm'+s,'Shoulder'+s,f(J['UpperArm']),f(J['LowerArm']),True); bone('LowerArm'+s,'UpperArm'+s,f(J['LowerArm']),f(J['Hand']),True); bone('Hand'+s,'LowerArm'+s,f(J['Hand']),f(J['HandTip']),True)
    bone('UpperLeg'+s,'Hips',f(J['UpperLeg']),f(J['LowerLeg'])); bone('LowerLeg'+s,'UpperLeg'+s,f(J['LowerLeg']),f(J['Foot']),True); bone('Foot'+s,'LowerLeg'+s,f(J['Foot']),f(J['Toes']),True); bone('Toes'+s,'Foot'+s,f(J['Toes']),f(J['ToesTip']),True)
for b in ad.edit_bones: b.roll=0
bpy.ops.object.mode_set(mode='OBJECT')
def sel(objs,act):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active=act
body=bpy.data.objects[C['body']]; sel([body,ar],ar); bpy.ops.object.parent_set(type='ARMATURE_AUTO')
W=np.zeros(len(body.data.vertices))
for v in body.data.vertices: W[v.index]=sum(g.weight for g in v.groups)
print('RIG body verts',len(W),'unweighted',int((W<1e-4).sum()),'groups',len(body.vertex_groups),flush=True)
if (W<1e-4).any():      # automatic weights can miss loose pieces: give them the nearest bone
    hb={b.name:(ar.matrix_world@b.head_local,ar.matrix_world@b.tail_local) for b in ad.bones}
    for i in np.nonzero(W<1e-4)[0]:
        p=body.matrix_world@body.data.vertices[i].co; best=min(hb,key=lambda n:((p-hb[n][0]).length+(p-hb[n][1]).length)); body.vertex_groups[best].add([int(i)],1.0,'REPLACE')
bpy.ops.object.select_all(action='DESELECT')
for name,p in C['parts'].items():
    o=bpy.data.objects[name]; mw=o.matrix_world.copy(); o.parent=ar; o.matrix_world=mw
    for g in list(o.vertex_groups): o.vertex_groups.remove(g)
    o.vertex_groups.new(name=p['bone']).add(list(range(len(o.data.vertices))),1.0,'REPLACE'); m=o.modifiers.new('Armature','ARMATURE'); m.object=ar
    o['rig_mode']=p['mode']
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
