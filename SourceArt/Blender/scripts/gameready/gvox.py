"""gvox: close pinholes by voxel remesh; verify against the source and fall back when thin geometry is lost. args: prep.blend out.blend"""
import bpy,sys,time,numpy as np,bmesh
from mathutils.bvhtree import BVHTree
prep,out=sys.argv[-3:-1]; CAP=int(sys.argv[-1])
bpy.ops.wm.read_factory_settings(use_empty=True)
with bpy.data.libraries.load(prep) as (s,d): d.objects=sorted(n for n in s.objects if n.startswith('LOW_'))
def bvh(me): return BVHTree.FromPolygons([v.co.copy() for v in me.vertices],[tuple(p.vertices) for p in me.polygons])
def dist(vs,bv,n=12000):
    st=max(1,len(vs)//n); return np.array([bv.find_nearest(vs[i].co)[3] for i in range(0,len(vs),st)])
from mathutils import Vector
def outside(bv,p,dr):
    n=0; o=p.copy()
    while n<200:
        h=bv.ray_cast(o,dr)
        if h[0] is None: break
        n+=1; o=h[0]+dr*1e-5
    return n%2==0
def out_frac(vs,bv,tol,n=12000):
    st=max(1,len(vs)//n); k=0; m=0
    for i in range(0,len(vs),st):
        p=vs[i].co; dd=bv.find_nearest(p)[3]; m+=1
        # really lost = far from the new surface AND outside the new solid (buried inner faces are inside it)
        if dd>tol and outside(bv,p,Vector((.267,.534,.802))) and outside(bv,p,Vector((-.577,.577,-.577))): k+=1
    return k/m
DIRS=[]
for i in range(40):
    z=1-2*(i+.5)/40; r=(1-z*z)**.5; ph=i*2.399963; DIRS.append(Vector((r*np.cos(ph),r*np.sin(ph),z)))
def dec(o,me,n):
    o.data=me
    if len(me.polygons)>n:
        md=o.modifiers.new('d','DECIMATE'); md.ratio=n/len(me.polygons); md.use_collapse_triangulate=True
        o.data=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear()
    return o.data
def cull(me,L):
    """drop faces that cannot be seen from anywhere outside (inner structure reached through gaps), so the budget goes to the visible skin"""
    bv=bvh(me); bm=bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); vis=set(); eps=L*2e-4
    for f in bm.faces:
        c=f.calc_center_median(); n=f.normal
        for dr in DIRS:
            if dr.dot(n)>.05 and bv.ray_cast(c+n*eps,dr)[0] is None: vis.add(f.index); break
    keep=set(vis)
    for _ in range(3): keep|={g.index for i in list(keep) for v in bm.faces[i].verts for g in v.link_faces}
    fr=len(keep)/max(1,len(bm.faces))
    if fr<.97: bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.index not in keep],context='FACES'); bm.to_mesh(me)
    bm.free(); return fr
def reduce(o,me,voxed=True):
    fr=1
    if voxed: me=dec(o,me,CAP*4); fr=cull(me,max(o.dimensions))
    dec(o,me,CAP); o.data.name=o.name; return fr
for o in d.objects:
    t=time.time(); bpy.context.collection.objects.link(o); me=o.data; me.materials.clear()
    while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])
    neg=o.matrix_basis.determinant()<0; me.transform(o.matrix_basis); o.matrix_basis.identity()
    if neg: me.flip_normals()
    bpy.context.view_layer.update(); L=max(o.dimensions); rb=bvh(me); res='plain'; tol=min(.01*L,.008)
    def vox(vx):
        # the source is often a paper-thin or open skin, which a voxel grid cannot hold: give it walls first (inward, so the outside stays put).
        # thick walls also plug pinholes, so the hollow inside ends up as a separate inner shell that is thrown away below.
        o.data=me; sm=o.modifiers.new('s','SOLIDIFY'); sm.thickness=3*vx; sm.offset=-1; sm.use_even_offset=False; sm.use_rim=True
        md=o.modifiers.new('r','REMESH'); md.mode='VOXEL'; md.voxel_size=vx; md.use_smooth_shade=True
        new=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear()
        if len(new.polygons)<100: return None
        bm=bmesh.new(); bm.from_mesh(new); bmesh.ops.triangulate(bm,faces=bm.faces); tag=set(); kill=[]; ni=0; nc=0
        for v in bm.verts:
            if v.index in tag: continue
            st=[v]; tag.add(v.index); c=[]
            while st:
                x=st.pop(); c.append(x)
                for e in x.link_edges:
                    y=e.other_vert(x)
                    if y.index not in tag: tag.add(y.index); st.append(y)
            fs={f for x in c for f in x.link_faces}; vol=sum(f.verts[0].co.dot(f.verts[1].co.cross(f.verts[2].co)) for f in fs)/6
            if vol<0: kill+=c; nc+=1
            elif len(c)<40: kill+=c
            else: ni+=1
        bmesh.ops.delete(bm,geom=kill,context='VERTS'); bm.to_mesh(new); bm.free()
        return new,ni,nc
    cand=[]
    for vx in (min(L/480,.004),min(L/480,.004)*.6):
        x=vox(vx)
        if not x: continue
        new,ni,nc=x; f=out_frac(me.vertices,bvh(new),tol); r=(dist(new.vertices,rb)>max(tol,4*vx)).mean()
        print('CHK   try',o.name,'%.1fmm'%(vx*1000),'isl %d cavities %d faces %d lost %.4f added %.4f'%(ni,nc,len(new.polygons),f,r),flush=True)
        cand.append((f,vx,ni,new))
        if f<.01: break
    cand.sort(key=lambda c:c[0])
    if cand and cand[0][0]<.05: f,vx,ni,new=cand[0]; res='vox %.1fmm isl %d lost %.4f visible %.2f'%(vx*1000,ni,f,reduce(o,new))
    else: reduce(o,me,False)
    print('CHK vox',o.name,res,len(o.data.polygons),round(time.time()-t,1),flush=True)
bpy.data.libraries.write(out,set(d.objects))
