"""gfinal: reduced meshes + atlas -> game-ready blend with every instance as a real mesh, then preview renders.
args: low.blend inst.json out_dir file_stem unit shots_dir"""
import bpy,sys,json,os,math
from mathutils import Matrix,Vector
low,ij,od,stem,unit,sd=sys.argv[-6:]
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
with bpy.data.libraries.load(low) as (s,d): d.objects=list(s.objects)
INST=json.load(open(ij)); col=bpy.data.collections.new(unit); sc.collection.children.link(col)
m=bpy.data.materials.new('M_'+unit); m.use_nodes=True; nt=m.node_tree; b=nt.nodes['Principled BSDF']
def tex(k,cs):
    n=nt.nodes.new('ShaderNodeTexImage'); n.image=bpy.data.images.load(f'{od}/T_{unit}_{k}.png'); n.image.colorspace_settings.name=cs; n.image.filepath='//'+f'T_{unit}_{k}.png'; return n
nt.links.new(tex('color','sRGB').outputs[0],b.inputs['Base Color'])
sp=nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(tex('orm','Non-Color').outputs[0],sp.inputs[0]); nt.links.new(sp.outputs[1],b.inputs['Roughness']); nt.links.new(sp.outputs[2],b.inputs['Metallic'])
nm=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(tex('normal','Non-Color').outputs[0],nm.inputs['Color']); nt.links.new(nm.outputs[0],b.inputs['Normal'])
tot=0; O=[]
for o in d.objects:
    o.data.materials.clear(); o.data.materials.append(m)
    for name,rel in INST[o.name]:
        M=Matrix(rel); me=o.data.copy(); me.name=name
        if (M-Matrix.Identity(4)).median_scale>1e-9 or any(abs(M[i][j]-(i==j))>1e-7 for i in range(4) for j in range(4)):
            me.transform(M)
            if M.determinant()<0: me.flip_normals()
        q=bpy.data.objects.new(name,me); col.objects.link(q); O.append(q); tot+=len(me.polygons)
    bpy.data.objects.remove(o)
bpy.ops.wm.save_as_mainfile(filepath=f'{od}/{stem}.blend')
P=[q.matrix_world@Vector(c) for q in O for c in q.bound_box]; mn=Vector([min(p[i] for p in P) for i in range(3)]); mx=Vector([max(p[i] for p in P) for i in range(3)]); c=(mn+mx)/2; size=max(mx-mn)
print('CHK final',unit,'tris',tot,'objects',len(O),'bounds',[round(v,2) for v in mn],[round(v,2) for v in mx],flush=True)
sc.render.engine='BLENDER_EEVEE' if 'BLENDER_EEVEE' in [i.identifier for i in sc.render.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'
sc.eevee.taa_render_samples=32; sc.view_settings.view_transform='AgX'; sc.view_settings.exposure=.4
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.42,.46,.52,1); w.node_tree.nodes['Background'].inputs[1].default_value=.9
for e,rx,rz,cl in ((4,50,-35,(1,.96,.9)),(1.6,60,60,(.7,.8,1)),(2,-55,10,(1,1,1))):
    l=bpy.data.lights.new('s','SUN'); l.energy=e; l.color=cl; lo=bpy.data.objects.new('s',l); lo.rotation_euler=(math.radians(rx),0,math.radians(rz)); sc.collection.objects.link(lo)
def shot(tag,dv,ortho):
    cd=bpy.data.cameras.new('c'); cam=bpy.data.objects.new('c',cd); sc.collection.objects.link(cam); dv=Vector(dv).normalized()
    if ortho: cd.type='ORTHO'; cd.ortho_scale=size*1.1; cam.location=c+dv*size*3
    else: cd.lens=50; cam.location=c+dv*size*2.2
    cd.clip_end=size*20; cam.rotation_euler=(-dv).to_track_quat('-Z','Y').to_euler(); sc.camera=cam; sc.render.resolution_x=sc.render.resolution_y=900; sc.render.filepath=f'{sd}/{unit}_{tag}.png'; bpy.ops.render.render(write_still=True)
shot('34',(.7,-1,.35),False); shot('back',(-.6,1,.3),False); shot('front',(0,-1,0),True)
