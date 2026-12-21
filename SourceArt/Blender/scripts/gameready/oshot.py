"""oshot: render the original unit with the same views as gfinal. args: unit shots_dir"""
import bpy,sys,math
from mathutils import Vector
unit,sd=sys.argv[-2:]; sc=bpy.context.scene
O=[o for o in bpy.data.objects if o.type=='MESH']
P=[q.matrix_world@Vector(c) for q in O for c in q.bound_box]; mn=Vector([min(p[i] for p in P) for i in range(3)]); mx=Vector([max(p[i] for p in P) for i in range(3)]); c=(mn+mx)/2; size=max(mx-mn)
for o in list(bpy.data.objects):
    if o.type in ('LIGHT','CAMERA'): bpy.data.objects.remove(o)
sc.render.engine='BLENDER_EEVEE' if 'BLENDER_EEVEE' in [i.identifier for i in sc.render.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'
sc.eevee.taa_render_samples=32; sc.view_settings.view_transform='AgX'; sc.view_settings.exposure=.4; sc.view_settings.look='None'
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.42,.46,.52,1); w.node_tree.nodes['Background'].inputs[1].default_value=.9
for e,rx,rz,cl in ((4,50,-35,(1,.96,.9)),(1.6,60,60,(.7,.8,1)),(2,-55,10,(1,1,1))):
    l=bpy.data.lights.new('s','SUN'); l.energy=e; l.color=cl; lo=bpy.data.objects.new('s',l); lo.rotation_euler=(math.radians(rx),0,math.radians(rz)); sc.collection.objects.link(lo)
def shot(tag,dv,ortho):
    cd=bpy.data.cameras.new('c'); cam=bpy.data.objects.new('c',cd); sc.collection.objects.link(cam); dv=Vector(dv).normalized()
    if ortho: cd.type='ORTHO'; cd.ortho_scale=size*1.1; cam.location=c+dv*size*3
    else: cd.lens=50; cam.location=c+dv*size*2.2
    cd.clip_end=size*20; cam.rotation_euler=(-dv).to_track_quat('-Z','Y').to_euler(); sc.camera=cam; sc.render.resolution_x=sc.render.resolution_y=900; sc.render.film_transparent=False; sc.render.filepath=f'{sd}/{unit}_orig_{tag}.png'; bpy.ops.render.render(write_still=True)
shot('34',(.7,-1,.35),False); shot('back',(-.6,1,.3),False); shot('front',(0,-1,0),True)
