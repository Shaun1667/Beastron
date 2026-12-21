"""bake: <unit>.blend + low_<unit>_<k>.blend -> bk_<unit>_<k>_<j>.npz (downsampled color/orm/normal/mask sums)
args: low.blend out.npz res sel(j/n or name)"""
import bpy,sys,time,numpy as np,os
a=sys.argv[sys.argv.index('--')+1:]; low,out,res,sel=a[0],a[1],int(a[2]),a[3]
sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.render.threads_mode='FIXED'; sc.render.threads=int(a[4]) if len(a)>4 else 12
sc.cycles.samples=1; sc.cycles.use_denoising=False; sc.view_settings.view_transform='Raw' if 'Raw' in [i.identifier for i in sc.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Standard'
with bpy.data.libraries.load(low) as (s,d): d.objects=list(s.objects)
L=sorted(d.objects,key=lambda o:o.name)
if '/' in sel: j,n=map(int,sel.split('/')); L=L[j::n]
else: L=[o for o in L if sel in o.name]
SS=1 if res>=4096 else 2; S=res*SS
imgs={}
for k in ('color','orm','normal'):
    im=bpy.data.images.new('B_'+k,S,S,alpha=True,float_buffer=True); im.colorspace_settings.name='Non-Color'; imgs[k]=im
bm=bpy.data.materials.new('bake'); bm.use_nodes=True; tn=bm.node_tree.nodes.new('ShaderNodeTexImage'); bm.node_tree.nodes.active=tn
GEO=[]
acc={k:np.zeros((res,res,3),np.float32) for k in imgs}; cov=np.zeros((res,res),np.float32); over=0
for o in bpy.data.objects: o.hide_render=True; 
for lo in L:
    t=time.time(); hi=bpy.data.objects[lo.name[4:]]; mat=hi.data.materials[0]; nt=mat.node_tree
    bpy.context.collection.objects.link(lo); lo.data.materials.clear(); lo.data.materials.append(bm); lo.hide_render=hi.hide_render=False
    bs=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED'); outn=next(n for n in nt.nodes if n.type=='OUTPUT_MATERIAL')
    em=nt.nodes.new('ShaderNodeEmission'); cc=nt.nodes.new('ShaderNodeCombineColor')
    def src(sock,to):
        if sock.links: nt.links.new(sock.links[0].from_socket,to)
        else: to.default_value=sock.default_value
    occ=next((n for n in nt.nodes if n.type=='GROUP' and 'Occlusion' in n.inputs),None)
    if occ: src(occ.inputs['Occlusion'],cc.inputs[0])
    else: cc.inputs[0].default_value=1
    src(bs.inputs['Roughness'],cc.inputs[1]); src(bs.inputs['Metallic'],cc.inputs[2])
    bl=bs.inputs['Base Color'].links; base=bl[0].from_socket if bl else None
    bpy.ops.object.select_all(action='DESELECT'); hi.hide_set(False); hi.select_set(True); lo.select_set(True); bpy.context.view_layer.objects.active=lo
    Lm=max(hi.dimensions); m=None
    # ray start distance = how far the original really sticks out of the reduced mesh
    from mathutils.bvhtree import BVHTree
    bv=BVHTree.FromPolygons([v.co.copy() for v in lo.data.vertices],[tuple(p.vertices) for p in lo.data.polygons]); mw=lo.matrix_world.inverted()@hi.matrix_world; vs=hi.data.vertices; dd=[]
    for i in range(0,len(vs),max(1,len(vs)//40000)):
        p=mw@vs[i].co; q,n,_,d=bv.find_nearest(p)
        if (p-q).dot(n)>0: dd.append(d)
    AD=[bv.find_nearest(mw@vs[i].co)[3] for i in range(0,len(vs),max(1,len(vs)//8000))]; GEO.extend(AD)
    ext=float(np.clip(np.percentile(dd,99.5)*1.15,.0015*Lm,.025*Lm))
    for k,im in imgs.items():
        tn.image=im; im.pixels.foreach_set(np.zeros(S*S*4,np.float32)); im.update()
        if k!='normal':
            (nt.links.new(base,em.inputs[0]) if base else em.inputs[0].__setattr__('default_value',bs.inputs['Base Color'].default_value)) if k=='color' else nt.links.new(cc.outputs[0],em.inputs[0]); nt.links.new(em.outputs[0],outn.inputs['Surface'])
        else: nt.links.new(bs.outputs[0],outn.inputs['Surface'])
        bpy.ops.object.bake(type='NORMAL' if k=='normal' else 'EMIT',use_selected_to_active=True,use_cage=True,cage_extrusion=ext,max_ray_distance=0,margin=0,use_clear=False)
        px=np.empty(S*S*4,np.float32); im.pixels.foreach_get(px); px=px.reshape(S,S,4); 
        if m is None: m=(px[...,3]>.5).astype(np.float32); c4=m.reshape(res,SS,res,SS).sum((1,3)); over+=((c4>0)&(cov>0)).sum(); cov+=c4
        acc[k]+=(px[...,:3]*m[...,None]).reshape(res,SS,res,SS,3).sum((1,3))
    hi.hide_render=lo.hide_render=True
    print('CHK',lo.name,'covered %.4f'%m.mean(),'ray %.4f of size'%(ext/Lm),round(time.time()-t,1),flush=True)
g=np.array(GEO)*1000; print('CHK GEO mean %.2f p95 %.2f p99 %.2f mm'%(g.mean(),*np.percentile(g,[95,99]))); print('CHK overlap px',over); np.savez(out,cov=cov,**acc)
