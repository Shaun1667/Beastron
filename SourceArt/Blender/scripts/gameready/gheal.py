"""gheal: close openings that show the inside of a part. Wall faces (their nearest source surface faces the other way) near a hint
are removed, the rim left behind is filled with a slightly domed cap, and the cap is textured from a clean patch of the atlas nearby.
With bad=hisat / bad=lowsat, leftover faces near the hint whose baked colour is strongly / weakly saturated are re-textured the same way.
args: gr.blend(open) -- source.blend object color_2k.png out.blend "x,y,z,r;..."|list [bad=none|hisat|lowsat] [min_patch_cm2=2]
'list' only prints the wall patches so hints can be chosen."""
import bpy,bmesh,sys,math,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]; src,oname,cpng,outb=a[:4]; LIST=a[4]=='list'; hints=[] if LIST else [tuple(float(v) for v in h.split(',')) for h in a[4].split(';')]; BAD=a[5].split('=')[1] if len(a)>5 else 'none'; MINA=float(a[6]) if len(a)>6 else 2.0
o=bpy.data.objects[oname]; me=o.data; mw=o.matrix_world
with bpy.data.libraries.load(src) as (s,d): d.objects=[oname]
so=d.objects[0]; bpy.context.scene.collection.objects.link(so); bpy.context.view_layer.update()
sm=so.data; smw=so.matrix_world; nm=smw.inverted().transposed().to_3x3(); sbv=BVHTree.FromPolygons([smw@v.co for v in sm.vertices],[tuple(p.vertices) for p in sm.polygons]); sn=[(nm@p.normal).normalized() for p in sm.polygons]
bpy.data.objects.remove(so)
bm=bmesh.new(); bm.from_mesh(me); bm.transform(mw); bmesh.ops.triangulate(bm,faces=bm.faces); bm.faces.ensure_lookup_table(); bm.normal_update(); uvl=bm.loops.layers.uv.active
cand=set()
for f in bm.faces:
    loc,_,idx,dist=sbv.find_nearest(f.calc_center_median())
    if idx is not None and dist<.03 and f.normal.dot(sn[idx])<-.3: cand.add(f.index)
for _ in range(2): cand|={f.index for f in bm.faces if f.index not in cand and sum(1 for e in f.edges for g in e.link_faces if g.index in cand)>=2}
seen=set(); P=[]
for i in cand:
    if i in seen: continue
    st=[i]; seen.add(i); c=[]
    while st:
        x=st.pop(); c.append(x)
        for e in bm.faces[x].edges:
            for g in e.link_faces:
                if g.index in cand and g.index not in seen: seen.add(g.index); st.append(g.index)
    ar=sum(bm.faces[x].calc_area() for x in c); cen=sum((bm.faces[x].calc_center_median()*bm.faces[x].calc_area() for x in c),Vector())/max(ar,1e-12); P.append((ar*1e4,cen,c))
P.sort(key=lambda p:-p[0])
if LIST:
    print('HEAL',oname,'wall patches',len(P),'total cm2 %.0f'%sum(p[0] for p in P))
    for ar,cen,c in P[:25]: print('   %.1f cm2 at %.3f,%.3f,%.3f faces %d'%(ar,*cen,len(c)))
    raise SystemExit
K=set()
for ar,cen,c in P:
    if ar>=MINA and any((bm.faces[x].calc_center_median()-Vector(h[:3])).length<h[3] for h in hints for x in c[::max(1,len(c)//200)]): K|=set(c)
print('HEAL',oname,'removing wall faces',len(K),'cm2 %.0f'%(sum(bm.faces[x].calc_area() for x in K)*1e4),flush=True)
img=bpy.data.images.load(cpng); W,H=img.size; px=np.array(img.pixels[:],dtype=np.float32).reshape(H,W,4)[:,:,:3]
cov=np.zeros((H,W),bool)
for f in bm.faces:
    if f.index in K: continue
    p=np.array([[l[uvl].uv.x*W,l[uvl].uv.y*H] for l in f.loops]); x0,y0=np.floor(p.min(0)).astype(int); x1,y1=np.ceil(p.max(0)).astype(int); x0=max(x0,0);y0=max(y0,0);x1=min(x1,W-1);y1=min(y1,H-1)
    dd=(p[1,1]-p[2,1])*(p[0,0]-p[2,0])+(p[2,0]-p[1,0])*(p[0,1]-p[2,1])
    if x1<x0 or y1<y0 or abs(dd)<1e-9: continue
    gx,gy=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5)
    w0=((p[1,1]-p[2,1])*(gx-p[2,0])+(p[2,0]-p[1,0])*(gy-p[2,1]))/dd; w1=((p[2,1]-p[0,1])*(gx-p[2,0])+(p[0,0]-p[2,0])*(gy-p[2,1]))/dd
    cov[y0:y1+1,x0:x1+1]|=(w0>=0)&(w1>=0)&(1-w0-w1>=0)
def colour(f): u=sum((l[uvl].uv for l in f.loops),Vector((0,0)))/3; return px[min(int(u.y*H),H-1),min(int(u.x*W),W-1)]
sat=lambda c:(c.max()-c.min())/(c.max()+1e-6)
isbad=lambda c: BAD=='hisat' and c.max()-c.min()>.18 or BAD=='lowsat' and sat(c)<.28
def square(c3,R,span,skip):
    """a clean atlas square near c3: returns (x0,y0,side px,world period)"""
    cand=[]; dens=[]
    for f in bm.faces:
        if not f.is_valid or f in skip or f.index in K: continue
        dd=(f.calc_center_median()-c3).length
        if R*1.05<dd<max(R*3.5,R+.12):
            uv=[l[uvl].uv for l in f.loops]; ua=abs((uv[1]-uv[0]).cross(uv[2]-uv[0]))/2; a3=f.calc_area(); cl=colour(f)
            if a3>1e-9 and ua>0 and not isbad(cl): dens.append(math.sqrt(ua/a3)); cand.append(((uv[0]+uv[1]+uv[2])/3,dd,cl))
    D=float(np.median(dens)); ref=np.median(np.array([c[2] for c in cand]),0); good=cov&(np.abs(px-ref).sum(2)<.30); I=np.zeros((H+1,W+1)); I[1:,1:]=good.cumsum(0).cumsum(1); best=None
    for Lw in [span*k for k in (1,.75,.5,.33,.25,.17,.125,.08)]:
        s=int(Lw*D*W)
        if s<6: continue
        sc=[]
        for u,dd,_ in cand:
            x0=int(u.x*W-s/2); y0=int(u.y*H-s/2)
            if x0<0 or y0<0 or x0+s>=W or y0+s>=H: continue
            sc.append(((I[y0+s,x0+s]-I[y0,x0+s]-I[y0+s,x0]+I[y0,x0])/(s*s),-dd,x0,y0))
        if sc:
            fr,_,x0,y0=max(sc)
            if best is None or fr>best[0]+.02 or fr>.995: best=(fr,x0,y0,s,Lw)
            if fr>.995: break
    if best is None:      # opening too small for a square: one clean texel block next to it
        u=min(cand,key=lambda c:c[1])[0]; best=(1.0,min(max(int(u.x*W)-2,0),W-5),min(max(int(u.y*H)-2,0),H-5),4,span)
    if span>.03: print('HEAL   texture square %dpx at (%d,%d) clean %.3f period %.3fm ref %s'%(best[3],best[1],best[2],best[0],best[4],np.round(ref,2)),flush=True)
    return best[1:]
def planar(faces,c3,n,sq):
    x0,y0,s,Lw=sq; e1=n.orthogonal().normalized(); e2=n.cross(e1)
    tri=lambda t:(t%(2*Lw)) if (t%(2*Lw))<=Lw else 2*Lw-(t%(2*Lw))
    for f in faces:
        for l in f.loops: q=l.vert.co-c3; l[uvl].uv=((x0+1+tri(q.dot(e1)+Lw/2)/Lw*(s-2))/W,(y0+1+tri(q.dot(e2)+Lw/2)/Lw*(s-2))/H)
kv={v for i in K for v in bm.faces[i].verts}; bmesh.ops.delete(bm,geom=[bm.faces[i] for i in K],context='FACES'); K=set()
rim=[e for e in bm.edges if e.is_valid and e.is_boundary and all(v in kv for v in e.verts)]
old=set(bm.faces); bmesh.ops.holes_fill(bm,edges=rim,sides=0); new=[f for f in bm.faces if f not in old]
r=bmesh.ops.triangulate(bm,faces=new,ngon_method='BEAUTY'); new=set(r['faces']); added=0
# one cap per connected group of new faces
todo=set(new); caps=[]
while todo:
    f=todo.pop(); st=[f]; c={f}
    while st:
        x=st.pop()
        for e in x.edges:
            for g in e.link_faces:
                if g in todo: todo.discard(g); c.add(g); st.append(g)
    caps.append(c)
for c in sorted(caps,key=lambda c:-sum(f.calc_area() for f in c)):
    ar=sum(f.calc_area() for f in c); R=math.sqrt(ar/math.pi); h=max(.006,min(.02,R/5)); cv={v for f in c for v in f.verts}
    faces=lambda: {f for v in cv for f in v.link_faces if f not in old}      # edge flips replace faces, verts stay
    for it in range(4 if ar>5e-4 else 0):       # refine: split long faces, relax
        big=[f for f in faces() if max(e.calc_length() for e in f.edges)>h]
        if not big: break
        r=bmesh.ops.poke(bm,faces=big); cv|=set(r['verts']); c=faces(); ie=list({e for f in c for e in f.edges if len(e.link_faces)==2 and all(g in c for g in e.link_faces)})
        bmesh.ops.beautify_fill(bm,faces=list(c),edges=ie); c=faces()
        iv=[v for v in cv if all(g in c for g in v.link_faces)]
        for _ in range(6): bmesh.ops.smooth_vert(bm,verts=iv,factor=.5,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    c=faces(); bm.normal_update(); n=sum((f.normal*f.calc_area() for f in c),Vector()).normalized(); iv=[v for v in cv if all(g in c for g in v.link_faces)]; bv=np.array([v.co[:] for v in cv if not all(g in c for g in v.link_faces)])
    for v in iv: v.co+=n*.25*float(np.sqrt(((bv-np.array(v.co[:]))**2).sum(1)).min())
    for _ in range(3): bmesh.ops.smooth_vert(bm,verts=iv,factor=.5,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    cs=[v.co for v in cv]; c3=sum(cs,Vector())/len(cs); span=2*max((p-c3).length for p in cs)
    print('HEAL cap %.1f cm2 at %.3f,%.3f,%.3f tris %d'%(ar*1e4,*c3,len(c)),flush=True)
    planar(c,c3,n,square(c3,span/2,span,c))
    for f in c: f.smooth=True
    added+=len(c)
new={f for f in bm.faces if f not in old}
if BAD!='none':
    for hx,hy,hz,hr in hints:
        c3=Vector((hx,hy,hz)); near=[f for f in bm.faces if f.is_valid and f not in new and (f.calc_center_median()-c3).length<hr]; bad=[f for f in near if isbad(colour(f)) or any(isbad(px[min(int(l[uvl].uv.y*H),H-1),min(int(l[uvl].uv.x*W),W-1)]) for l in f.loops)]
        if not bad: continue
        bad=set(bad)|{g for f in bad for e in f.edges for g in e.link_faces if g in set(near)}; print('HEAL re-texturing',len(bad),'faces near %.2f,%.2f,%.2f'%(hx,hy,hz),flush=True); todo=set(bad)
        while todo:      # each connected group gets its own projection
            f=todo.pop(); st=[f]; g_={f}
            while st:
                x=st.pop()
                for e in x.edges:
                    for g in e.link_faces:
                        if g in todo: todo.discard(g); g_.add(g); st.append(g)
            cs=[v.co for f in g_ for v in f.verts]; c3=sum(cs,Vector())/len(cs); R=max(.01,max((p-c3).length for p in cs)); n=sum((f.normal*f.calc_area() for f in g_),Vector()).normalized()
            planar(g_,c3,n,square(c3,R,2*R,bad))
bmesh.ops.transform(bm,matrix=mw.inverted(),verts=bm.verts); bm.normal_update(); bm.to_mesh(me); bm.free(); me.update()
print('HEAL added tris',added,'total tris',sum(len(q.data.polygons) for q in bpy.data.objects if q.type=='MESH'),flush=True)
bpy.data.images.remove(img); bpy.ops.wm.save_as_mainfile(filepath=outb)
