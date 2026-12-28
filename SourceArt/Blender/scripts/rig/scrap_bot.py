"""scrap_bot: a small two-legged bot put together from the parts of a wrecked Titan (its card: "two small bots reassemble from the wreck").
The shoulder armour, open side down, is the body; an arm hung from it is a leg (upper arm = thigh, forearm = shin, fist = foot, the claws to the front), copied
and mirrored for the other side. The "head" bot carries the Titan's head under the front rim, the "cannon" bot its shoulder cannon on top.
Writes the parts as a .blend and the matching config for rig_parts.py (bones at the joints the arm already had).
args: BST_RB_UNIT_Titan_RIG.blend(open) -- head|cannon out_parts.blend out_rig.json"""
import bpy,sys,math,json
from mathutils import Vector,Matrix
kind,outb,outj=sys.argv[sys.argv.index('--')+1:]
unit='TitanScrap'+kind.capitalize(); SIZE=0.6; DOWN=0.19      # the arm is longer than the bot is to be tall; DOWN puts the claws on the ground
src={o.name:o for o in bpy.data.objects if o.type=='MESH'}
T=Matrix.Translation; R=lambda deg,ax:Matrix.Rotation(math.radians(deg),4,ax)
def about(p,M): return T(p)@M@T(-Vector(p))
G=Matrix.Scale(SIZE,4)@T((0,0,-DOWN))
made={}
def put(name,new,M):
    o=src[name]; d=o.data.copy(); d.transform(G@M@o.matrix_world)
    if M.determinant()<0: d.flip_normals()
    if new in made:      # several Titan parts that move as one
        bpy.context.view_layer.objects.active=made[new]; n=bpy.data.objects.new('tmp',d); bpy.context.scene.collection.objects.link(n)
        bpy.ops.object.select_all(action='DESELECT'); n.select_set(True); made[new].select_set(True); bpy.ops.object.join()
    else:
        n=bpy.data.objects.new(new,d); bpy.context.scene.collection.objects.link(n); made[new]=n
hip=Vector((0.34,0.02,1.42)); sh=Vector((0.78,0,2.80)); elbow=Vector((1.24,0,2.80)); wrist=Vector((1.81,0,2.74)); claw=Vector((2.08,0,2.45))
base=T(hip-sh)@about(sh,R(22,'X'))@about(sh,R(90,'Z'))@about(sh,R(90,'Y'))      # hangs down, claws forward (-y), the thigh leaning forward
knee=base@elbow; low=about(knee,R(-40,'X'))@base                                  # the shin back again
for side,s in ((1,'L'),(-1,'R')):
    Mi=Matrix.Diagonal((side,1,1,1))
    put('Titan_UpperArm.L',f'{unit}_Thigh.{s}',Mi@base)
    for n in ('Titan_Forearm.L','Titan_Cuff.L'): put(n,f'{unit}_Shin.{s}',Mi@low)
    for n in ('Titan_Fist.L','Titan_Fingers.L','Titan_FingerTips.L'): put(n,f'{unit}_Foot.{s}',Mi@low)
put('Titan_Shoulder.L',f'{unit}_Body',T((0,0.05,1.62))@R(90,'Z')@T(-Vector((0.80,0,3.06))))
P=lambda v:[round(x,4) for x in (G@Vector(v))]
bones={'Body':{'parent':None,'head':P((0,0,1.42)),'tail':P((0,0,1.75))},
       'Thigh.L':{'parent':'Body','head':P(hip),'tail':P(knee)},
       'Shin.L':{'parent':'Thigh.L','head':P(knee),'tail':P(low@wrist)},
       'Foot.L':{'parent':'Shin.L','head':P(low@wrist),'tail':P(low@claw)}}
parts={f'{unit}_Body':'Body',f'{unit}_Thigh.L':'Thigh.L',f'{unit}_Shin.L':'Shin.L',f'{unit}_Foot.L':'Foot.L'}
if kind=='head':
    at=Vector((0,-0.50,1.55)); put('Titan_Head',f'{unit}_Head',T(at)@T(-Vector((0,-0.12,3.08))))
    bones['Head']={'parent':'Body','head':P(at+Vector((0,0.12,0))),'tail':P(at+Vector((0,0.12,0.3)))}; parts[f'{unit}_Head']='Head'
else:
    c=Vector((-0.73,0.05,3.62)); at=Vector((0,0,2.25)); M=T(at)@T(-c)
    put('Titan_CannonMount',f'{unit}_Body',M); put('Titan_Cannon',f'{unit}_Cannon',M); put('Titan_CannonBarrel',f'{unit}_CannonBarrel',M)
    bones['Cannon']={'parent':'Body','head':P(M@Vector((-0.73,0.19,3.62))),'tail':P(M@Vector((-0.73,-0.1,3.62)))}
    bones['CannonBarrel']={'parent':'Cannon','head':P(M@Vector((-0.73,-0.1,3.70))),'tail':P(M@Vector((-0.73,-0.4,3.70)))}
    parts[f'{unit}_Cannon']='Cannon'; parts[f'{unit}_CannonBarrel']='CannonBarrel'
for o in list(bpy.data.objects):
    if o not in made.values(): bpy.data.objects.remove(o,do_unlink=True)
fit={n:[{'type':'decimate','ratio':0.5}] for n in sorted(o.name for o in made.values())}
json.dump({'unit':unit,'stem':'BST_RB_UNIT_'+unit,'fit':fit,'bones':bones,'parts':parts},open(outj,'w',encoding='utf8',newline=''),indent=1,ensure_ascii=False)
lowest=min((o.matrix_world@v.co).z for o in made.values() for v in o.data.vertices); top=max((o.matrix_world@v.co).z for o in made.values() for v in o.data.vertices)
print('SCRAP',unit,'parts',sorted(o.name for o in made.values()),'tris',sum(len(o.data.polygons) for o in made.values()),'z',round(lowest,3),round(top,3),flush=True)
bpy.ops.wm.save_as_mainfile(filepath=outb)
