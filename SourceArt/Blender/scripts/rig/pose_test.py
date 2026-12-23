"""pose_test: put a rigged unit in a few poses and render them. args: rig.blend(open) -- outdir tag"""
import bpy,sys,math,os
from mathutils import Vector,Euler
od,tag=sys.argv[-2:]; sc=bpy.context.scene; ar=next(o for o in sc.objects if o.type=='ARMATURE'); pb=ar.pose.bones
for o in list(sc.objects):
    if o.type not in('MESH','ARMATURE'): bpy.data.objects.remove(o)
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.6,.65,.72,1); w.node_tree.nodes['Background'].inputs[1].default_value=1.1
sc.render.engine='BLENDER_EEVEE'; sc.eevee.taa_render_samples=8; sc.render.resolution_x=sc.render.resolution_y=560; sc.view_settings.view_transform='Standard'
cd=bpy.data.cameras.new('c'); cd.type='ORTHO'; cd.clip_end=100; cd.ortho_scale=float(os.environ.get("POSE_SCALE",3.0)); cam=bpy.data.objects.new('c',cd); sc.collection.objects.link(cam); sc.camera=cam
l=bpy.data.lights.new('s','SUN'); l.energy=2.5; lo=bpy.data.objects.new('s',l); sc.collection.objects.link(lo)
def rot(n,x=0,y=0,z=0):      # rotation in world axes about the bone head
    b=pb[n]; b.rotation_mode='QUATERNION'; q=Euler((math.radians(x),math.radians(y),math.radians(z))).to_quaternion(); m=(ar.matrix_world@b.matrix).to_quaternion(); b.rotation_quaternion=b.rotation_quaternion@(m.inverted()@q@m); bpy.context.view_layer.update()
def reset():
    for b in pb: b.rotation_mode='QUATERNION'; b.rotation_quaternion=(1,0,0,0); b.location=(0,0,0)
    bpy.context.view_layer.update()
P={'tpose':lambda:None,
   'armsdown':lambda:(rot('UpperArm.L',y=65),rot('UpperArm.R',y=-65),rot('LowerArm.L',z=35),rot('LowerArm.R',z=-35)),
   'walk':lambda:(rot('UpperLeg.L',x=-35),rot('LowerLeg.L',x=45),rot('UpperLeg.R',x=25),rot('LowerLeg.R',x=20),rot('UpperArm.L',y=65),rot('UpperArm.R',y=-65),rot('UpperArm.L',x=25),rot('UpperArm.R',x=-25),rot('Spine',x=-8)),
   'swing':lambda:(rot('UpperArm.R',y=40),rot('UpperArm.R',z=-60),rot('LowerArm.R',z=-50),rot('UpperArm.L',y=60),rot('Chest',z=-25),rot('Spine',x=-15),rot('UpperLeg.L',x=-20),rot('LowerLeg.L',x=25),rot('Head',z=15))}
for n,f in P.items():
    reset(); f()
    for i,(az,el) in enumerate(((25,10),(155,15))):
        A,E=math.radians(az),math.radians(el); d=Vector((math.sin(A)*math.cos(E),-math.cos(A)*math.cos(E),math.sin(E))); cam.location=Vector((0,0,float(os.environ.get("POSE_Z",1.25))))+d*12; cam.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler(); lo.rotation_euler=(cam.rotation_euler.x-.3,0,cam.rotation_euler.z+.4)
        sc.render.filepath=f'{od}/{tag}_{n}_{i}.png'; bpy.ops.render.render(write_still=True)
print('POSE done')
