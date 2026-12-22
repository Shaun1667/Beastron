"""gdark: darken the baked colour of cavity walls. Where the source skin has an open hole, the reduced mesh keeps the inner wall,
and the bake gives it the bright paint of the far side; in the source the same spot reads as a dark recess.
A wall face is one whose nearest source surface faces the other way.
args: gr.blend(open) -- source.blend tex_dir unit name[,name...] [factor=0.42] [min_cm2=1]   (names are substrings of object names)
Rewrites T_<unit>_color(.png/_2k.png) and T_<unit>_orm(.png/_2k.png) in tex_dir."""
import bpy,bmesh,sys,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]; src,td,unit,names=a[0],a[1],a[2],a[3].split(','); FAC=float(a[4]) if len(a)>4 else .42; MINA=float(a[5]) if len(a)>5 else 1
GR=[o for o in bpy.data.objects if o.type=='MESH']; T=[o for o in GR if any(k in o.name for k in names)]
with bpy.data.libraries.load(src) as (s,d): want=[n for n in s.objects if n in {o.name for o in T}]; d.objects=list(want)
SRC=dict(zip(want,d.objects)); N=4096
for so in d.objects: bpy.context.scene.collection.objects.link(so)   # world matrices are only valid once the objects are in the scene
bpy.context.view_layer.update()
def raster(tris,mask):
    for p in tris:
        x0,y0=np.floor(p.min(0)).astype(int)-1; x1,y1=np.ceil(p.max(0)).astype(int)+1; x0=max(x0,0); y0=max(y0,0); x1=min(x1,N-1); y1=min(y1,N-1)
        if x1<x0 or y1<y0: continue
        dd=(p[1,1]-p[2,1])*(p[0,0]-p[2,0])+(p[2,0]-p[1,0])*(p[0,1]-p[2,1])
        if abs(dd)<1e-12: continue
        gx,gy=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5)
        w0=((p[1,1]-p[2,1])*(gx-p[2,0])+(p[2,0]-p[1,0])*(gy-p[2,1]))/dd; w1=((p[2,1]-p[0,1])*(gx-p[2,0])+(p[0,0]-p[2,0])*(gy-p[2,1]))/dd; w2=1-w0-w1
        mask[y0:y1+1,x0:x1+1]|=(w0>=0)&(w1>=0)&(w2>=0)
wall=np.zeros((N,N),bool); skin=np.zeros((N,N),bool); done=set()
for o in GR:
    me=o.data; uv=me.uv_layers.active.data; mw=o.matrix_world; flip=set()
    if o in T and o.name in SRC:
        so=SRC[o.name]; sm=so.data; smw=so.matrix_world; nm=smw.inverted().transposed().to_3x3()
        bv=BVHTree.FromPolygons([smw@v.co for v in sm.vertices],[tuple(p.vertices) for p in sm.polygons]); sn=[(nm@p.normal).normalized() for p in sm.polygons]; gn=mw.inverted().transposed().to_3x3()
        bm=bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); cand=set()
        for f in bm.faces:
            loc,_,idx,dist=bv.find_nearest(mw@f.calc_center_median())
            if idx is not None and dist<.03 and (gn@f.normal).normalized().dot(sn[idx])<-.3: cand.add(f.index)
        seen=set(); kept=0
        for i in cand:      # keep patches of at least MINA cm2
            if i in seen: continue
            st=[i]; seen.add(i); c=[]
            while st:
                x=st.pop(); c.append(x)
                for e in bm.faces[x].edges:
                    for g in e.link_faces:
                        if g.index in cand and g.index not in seen: seen.add(g.index); st.append(g.index)
            ar=sum(bm.faces[x].calc_area() for x in c)*1e4
            if ar>=MINA: flip|=set(c); kept+=1
        for _ in range(2):      # stragglers enclosed by wall faces belong to the wall too
            flip|={f.index for f in bm.faces if f.index not in flip and sum(1 for e in f.edges for g in e.link_faces if g.index in flip)>=2}
        print('DARK',o.name,'wall faces',len(flip),'of',len(bm.faces),'patches',kept,'area cm2 %.0f'%(sum(bm.faces[x].calc_area() for x in flip)*1e4),flush=True); bm.free()
    key=(me.name.split('.')[0],len(me.polygons),round(uv[0].uv.x,5),round(uv[0].uv.y,5),tuple(sorted(flip))[:5])
    if key in done: continue          # mirrored twins share the same atlas area
    done.add(key)
    P=np.array([uv[l].uv[:] for p in me.polygons for l in p.loop_indices][:len(me.polygons)*3]).reshape(-1,3,2)*N if all(len(p.loop_indices)==3 for p in me.polygons) else None
    if P is None: raise SystemExit('non-triangle mesh '+o.name)
    F=np.zeros(len(P),bool); F[list(flip)]=True
    raster(P[F],wall); raster(P[~F],skin)
m=wall&~skin
for _ in range(3):      # spread into the gutter, never onto skin texels
    d=m.copy(); d[1:]|=m[:-1]; d[:-1]|=m[1:]; d[:,1:]|=m[:,:-1]; d[:,:-1]|=m[:,1:]; m=d&~skin
m|=wall
print('DARK texels',int(m.sum()),'of',N*N,flush=True)
def load(p):
    im=bpy.data.images.load(p,check_existing=False); h=im.size[1]; v=np.empty(h*h*4,np.float32); im.pixels.foreach_get(v); bpy.data.images.remove(im); return v.reshape(h,h,4)
def save(v,p,cs):
    h=v.shape[0]; im=bpy.data.images.new('o',h,h); im.colorspace_settings.name=cs; im.pixels.foreach_set(v.ravel()); im.filepath_raw=p; im.file_format='PNG'; im.save(); bpy.data.images.remove(im)
for k,cs in (('color','sRGB'),('orm','Non-Color')):
    v=load(f'{td}/T_{unit}_{k}.png')
    if k=='color': g=v[...,:3].mean(2,keepdims=True); new=(v[...,:3]*.6+g*.4)*FAC
    else: new=np.stack([v[...,0]*.6,np.maximum(v[...,1],.7),v[...,2]*.5],2)
    v[...,:3]=np.where(m[...,None],new,v[...,:3]); save(v,f'{td}/T_{unit}_{k}.png',cs)
    v2=v[...,:3].reshape(N//2,2,N//2,2,3).mean((1,3)); m2=m.reshape(N//2,2,N//2,2).any((1,3)); o2=load(f'{td}/T_{unit}_{k}_2k.png'); o2[...,:3]=np.where(m2[...,None],v2,o2[...,:3]); save(o2,f'{td}/T_{unit}_{k}_2k.png',cs)
print('DARK done',flush=True)
