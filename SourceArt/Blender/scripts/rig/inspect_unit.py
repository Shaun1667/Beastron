"""inspect_unit: list a game-ready unit's parts and render gridded front/side orthographic views for placing joints.
args: <unit>_GR.blend(open) -- outdir tag [body_object]"""
import bpy,sys,os,math
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; out,tag=a[0],a[1]; os.makedirs(out,exist_ok=True)
ms=[o for o in bpy.context.scene.objects if o.type=='MESH']; lo=Vector((1e9,)*3); hi=Vector((-1e9,)*3)
for o in ms:
    ws=[o.matrix_world@v.co for v in o.data.vertices]; l=Vector([min(p[i] for p in ws) for i in range(3)]); h=Vector([max(p[i] for p in ws) for i in range(3)])
    print('PART %-28s tris %6d  x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f'%(o.name,sum(len(p.vertices)-2 for p in o.data.polygons),l.x,h.x,l.y,h.y,l.z,h.z),flush=True)
    lo=Vector([min(lo[i],l[i]) for i in range(3)]); hi=Vector([max(hi[i],h[i]) for i in range(3)])
if len(a)>2:
    b=bpy.data.objects[a[2]]; ws=[b.matrix_world@v.co for v in b.data.vertices]; z0=min(p.z for p in ws); z1=max(p.z for p in ws); n=24
    for k in range(n):
        za=z0+(z1-z0)*k/n; zb=z0+(z1-z0)*(k+1)/n; s=[p for p in ws if za<=p.z<zb]
        if s: print('SLICE z %.2f-%.2f  x %.2f..%.2f  y %.2f..%.2f  |x|min %.2f n %d'%(za,zb,min(p.x for p in s),max(p.x for p in s),min(p.y for p in s),max(p.y for p in s),min(abs(p.x) for p in s),len(s)),flush=True)
sc=bpy.context.scene; sc.render.engine='BLENDER_WORKBENCH'; sc.display.shading.light='STUDIO'; sc.display.shading.color_type='TEXTURE'; sc.render.film_transparent=False
c=(lo+hi)/2; half=max(hi.x-lo.x,hi.y-lo.y,hi.z-lo.z)/2*1.08; R=1400; sc.render.resolution_x=sc.render.resolution_y=R
cd=bpy.data.cameras.new('c'); cd.type='ORTHO'; cd.ortho_scale=half*2; cam=bpy.data.objects.new('c',cd); sc.collection.objects.link(cam); sc.camera=cam
import json
for nm,d,rot in (('front',Vector((0,-1,0)),(math.pi/2,0,0)),('side',Vector((1,0,0)),(math.pi/2,0,math.pi/2)),('back',Vector((0,1,0)),(math.pi/2,0,math.pi))):
    cam.location=c+d*10; cam.rotation_euler=rot; sc.render.filepath=os.path.join(out,f'{tag}_{nm}.png'); bpy.ops.render.render(write_still=True)
json.dump({'c':list(c),'half':half,'R':R},open(os.path.join(out,f'{tag}_view.json'),'w'))
