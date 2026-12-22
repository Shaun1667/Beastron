"""build2: vox_<unit>_*.blend -> low_<unit>_<k>.blend (per-part budget, chart UVs, one shared atlas)"""
import bpy,sys,math,heapq,json,time,bmesh,glob,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; pat,out,tris=a[0],a[1],int(a[2]); mult={k[4:]:len(v) for k,v in json.load(open(a[3])).items()}
bz=lambda n: 2.0 if 'Body' in n else 1.4 if 'Head' in n else 1.3 if 'Hand' in n else 1.0
# GR_BOOST="Reactor=3,Grill=2" gives named parts a larger share of the triangle budget (fine wire work needs it)
import os; BOOST=[kv.split('=') for kv in os.environ.get('GR_BOOST','').split(',') if '=' in kv]; bz0=bz
bz=lambda n: bz0(n)*next((float(v) for k,v in BOOST if k in n),1.0)
bpy.ops.wm.read_factory_settings(use_empty=True); t=time.time(); P=[]
for f in glob.glob(pat):
    with bpy.data.libraries.load(f) as (s,d): d.objects=list(s.objects)
    P+=d.objects
P.sort(key=lambda o:o.name)
for o in P: bpy.context.collection.objects.link(o)
nm=lambda o:o.name[4:]
w={nm(o):sum(p.area for p in o.data.polygons)**.6*bz(nm(o)) for o in P}
W=sum(w[n]*mult.get(n,1) for n in w)
def axis(ns,n_,lim=.2):
    n_=n_.copy()
    if not ns: return n_
    for _i in range(12):
        n_.normalize(); wn=min(ns,key=lambda n:n.dot(n_))
        if wn.dot(n_)>lim: return n_
        n_=n_+wn*.25
    return None
def charts(bm,maxdeg=62,only=None,absorb=True):
    """grow charts of similar facing from flat seeds, then absorb tiny ones"""
    F=bm.faces; F.ensure_lookup_table(); N=[f.normal.copy() for f in F]; A=[f.calc_area() for f in F]
    # smoothed normals keep noise from splitting charts
    S=N
    for _ in range(2):
        S=[(S[i]*A[i]+sum((S[g.index]*A[g.index] for e in F[i].edges for g in e.link_faces if g.index!=i),Vector())).normalized() for i in range(len(F))]
    lab=[-1]*len(F) if only is None else [-1 if i in only else -2 for i in range(len(F))]; cos=math.cos(math.radians(maxdeg)); k=0
    order=sorted(range(len(F)),key=lambda i:-A[i])
    for s in order:
        if lab[s]!=-1: continue
        avg=S[s]*A[s]; h=[(0,s)]
        while h:
            c,i=heapq.heappop(h)
            if lab[i]!=-1 or i!=s and (S[i].dot(avg.normalized())<cos or N[i].dot(avg.normalized())<.12): continue
            lab[i]=k; avg=avg+S[i]*A[i]
            for e in F[i].edges:
                for g in e.link_faces:
                    if lab[g.index]==-1: heapq.heappush(h,(1-S[g.index].dot(avg.normalized())+e.calc_length()*0,g.index))
        k+=1
    if not absorb: return lab
    for _ in range(12):
        size=np.bincount(lab,minlength=k); ar=np.bincount(lab,weights=A,minlength=k); tot=ar.sum(); ch=0
        nav=[Vector() for _ in range(k)]
        for i in range(len(F)): nav[lab[i]]+=N[i]*A[i]
        adj={}
        for e in bm.edges:
            if len(e.link_faces)==2:
                x,y=lab[e.link_faces[0].index],lab[e.link_faces[1].index]
                if x!=y:
                    l=e.calc_length(); adj.setdefault(x,{}); adj.setdefault(y,{}); adj[x][y]=adj[x].get(y,0)+l; adj[y][x]=adj[y].get(x,0)+l
        mp=list(range(k)); used=set(); mem=[[] for _ in range(k)]
        ga=sum(A)/len(A)*.004
        for i,l in enumerate(lab):
            if A[i]>ga: mem[l].append(i)
        for c in np.argsort(ar):
            if size[c]==0 or c in used or not(size[c]<12 or ar[c]<tot*.012) or c not in adj: continue
            b=None
            for q in sorted(adj[c],key=lambda q:-adj[c][q]*(1.2+nav[c].normalized().dot(nav[q].normalized()))):
                if q in used: continue
                ax=axis([N[i] for i in mem[c]]+[N[i] for i in mem[q]],nav[c]+nav[q])
                if ax: b=q; break
            if b is None: continue
            mp[c]=b; used|={c,b}; ch+=1
        lab=[mp[l] for l in lab]
        if not ch: break
    return lab
def shrink(o,tgt):
    """decimate to the budget; meshes full of pin-sized tunnels stall, so weld them shut step by step until it gets there"""
    bpy.context.view_layer.update(); L=max(o.dimensions)
    for wd in (0,):
        if wd:
            bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=L*wd); bmesh.ops.dissolve_degenerate(bm,edges=bm.edges,dist=1e-5)
            bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bmesh.ops.triangulate(bm,faces=bm.faces); bm.to_mesh(o.data); bm.free()
        if len(o.data.polygons)<=tgt*1.06: me=o.data.copy()
        else:
            md=o.modifiers.new('d','DECIMATE'); md.ratio=tgt/len(o.data.polygons); md.use_collapse_triangulate=True
            me=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear()
        if len(me.polygons)<=tgt*1.06: break
    if len(me.polygons)>tgt*1.06: print('CHK   STALL',o.name,len(me.polygons),'target',int(tgt),flush=True)
    return me
tot=0; rep={}; nch=0
for o in P:
    n=nm(o); tgt=max(150,tris*w[n]/W); me=shrink(o,tgt); o.data=me; me.name=o.name; me.shade_smooth()
    bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.dissolve_degenerate(bm,edges=bm.edges,dist=1e-4); bmesh.ops.triangulate(bm,faces=bm.faces); bm.normal_update(); lab=charts(bm); bm.edges.index_update()
    for e in bm.edges: e.seam=len(e.link_faces)!=2 or lab[e.link_faces[0].index]!=lab[e.link_faces[1].index]
    for e in bm.edges: e.smooth=not(e.seam and len(e.link_faces)==2 and e.calc_face_angle(0)>math.radians(50))
    bm.to_mesh(me); bm.free(); me.uv_layers.new(name='UVMap'); nch+=len(set(lab)); rep[n]=len(me.polygons); tot+=rep[n]*mult.get(n,1); o.select_set(True)
LAB={}
def uvs(o):
    me=o.data; u=np.empty(len(me.loops)*2); me.uv_layers.active.data.foreach_get('uv',u); u=u.reshape(-1,3,2); x=u[:,1]-u[:,0]; y=u[:,2]-u[:,0]
    return u,(x[:,0]*y[:,1]-x[:,1]*y[:,0])/2
def unwrap(sel):
    bpy.ops.object.select_all(action='DESELECT')
    for o in sel: o.select_set(True)
    bpy.context.view_layer.objects.active=sel[0]
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED',margin=0.001); bpy.ops.object.mode_set(mode='OBJECT')

def split_overlaps(o):
    """cut charts that fold over themselves in UV space; returns (charts, overlapping faces found)"""
    me=o.data; bm=bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); uvl=bm.loops.layers.uv.active; F=bm.faces; found=0; work=None
    for it in range(12):
        lab=[-1]*len(F); comps=[]
        for f in F:
            if lab[f.index]>=0: continue
            q=[f]; lab[f.index]=len(comps); i=0
            while i<len(q):
                x=q[i]; i+=1
                for e in x.edges:
                    if e.seam: continue
                    for h in e.link_faces:
                        if lab[h.index]<0: lab[h.index]=len(comps); q.append(h)
            comps.append(q)
        nbad=0; again=set()
        for ci,c in enumerate(comps):
            if len(c)<2 or (work is not None and not any(f.index in work for f in c)): continue
            U=np.array([[l[uvl].uv[:] for l in f.loops] for f in c]); X=U[:,1]-U[:,0]; Y=U[:,2]-U[:,0]; A=np.abs(X[:,0]*Y[:,1]-X[:,1]*Y[:,0])/2
            tot=A.sum()
            if not tot>0: continue
            sc=math.sqrt(40*len(c)/tot); U=(U-U.reshape(-1,2).min(0))*sc
            wh=np.ceil(U.reshape(-1,2).max(0)).astype(int)+2
            if wh.prod()>6e7: k=math.sqrt(6e7/wh.prod()); U*=k; wh=np.ceil(U.reshape(-1,2).max(0)).astype(int)+2
            own=np.zeros((wh[1],wh[0]),bool); rej=[]
            for f,t in zip(c,U):      # breadth-first order: the chart grows from its seed, late-comers that land on taken texels leave
                x0,y0=np.floor(t.min(0)).astype(int); x1,y1=np.ceil(t.max(0)).astype(int)
                gx,gy=np.meshgrid(np.arange(x0,x1)+.5,np.arange(y0,y1)+.5); a,b,d=t
                den=(b[0]-a[0])*(d[1]-a[1])-(d[0]-a[0])*(b[1]-a[1])
                if abs(den)<1e-9: continue
                w1=((gx-a[0])*(d[1]-a[1])-(d[0]-a[0])*(gy-a[1]))/den; w2=((b[0]-a[0])*(gy-a[1])-(gx-a[0])*(b[1]-a[1]))/den
                m=(w1>1e-6)&(w2>1e-6)&(w1+w2<1-1e-6); n=m.sum()
                if n==0: continue
                r=own[y0:y1,x0:x1]
                if (r&m).sum()>max(1,.04*n): rej.append(f)
                else: r|=m
            if rej:
                nbad+=len(rej); R={f.index for f in rej}; again|=R
                for f in rej:
                    for l in f.loops: l[uvl].uv.x+=4.0*(it+1)      # packing groups by coordinates, so really move them
                    for e in f.edges:
                        if len(e.link_faces)==2 and any(g.index not in R for g in e.link_faces): e.seam=True
        found+=nbad if it==0 else 0
        if not nbad: break
        work=again
    for e in bm.edges:
        if e.seam and len(e.link_faces)==2: e.smooth=e.calc_face_angle(0)<=math.radians(50)
    bm.to_mesh(me); bm.free(); return len(comps),found,nbad
todo=list(P)
for rnd,deg in enumerate((48,38,30,24,0)):
    if rnd==0: unwrap(todo)
    nxt=[]; nb=0
    for o in todo:
        me=o.data; u,A=uvs(o); g=np.array([p.area for p in me.polygons]); bm=bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
        # connected components across non-seam edges are the charts
        lab=[-1]*len(bm.faces); k=0
        for f in bm.faces:
            if lab[f.index]>=0: continue
            st=[f]; lab[f.index]=k
            while st:
                x=st.pop()
                for e in x.edges:
                    if e.seam: continue
                    for h in e.link_faces:
                        if lab[h.index]<0: lab[h.index]=k; st.append(h)
            k+=1
        lab=np.array(lab); LAB[o.name]=k; bad=set(); pl=0
        for c in range(k):
            m=lab==c; r=A[m]/np.maximum(g[m],1e-12); md_=np.average(r,weights=g[m]) if g[m].sum()>0 else 0
            gm=g[m]; ok_=gm>g.mean()*.004   # ignore slivers, they cover no visible area
            def q(A_):
                if np.isnan(A_).any(): return True
                if not ok_.any(): return False
                r=A_[ok_]/gm[ok_]; return bool((r<np.average(r,weights=gm[ok_])*.12).any())
            if q(A[m]):
                ids=np.nonzero(m)[0]; fs=[bm.faces[i] for i in ids]
                n_=sum((f.normal*f.calc_area() for f in fs),Vector())
                for _i in range(12):   # push the view axis toward the worst face so nothing folds over
                    n_.normalize(); wf=min([f for f in fs if f.calc_area()>g.mean()*.004] or fs,key=lambda f:f.normal.dot(n_))
                    if wf.normal.dot(n_)>.2: break
                    n_=n_+wf.normal*.25
                n_.normalize(); ax=n_.orthogonal().normalized(); ay=n_.cross(ax)
                U=np.array([[(l.vert.co.dot(ax),l.vert.co.dot(ay)) for l in f.loops] for f in fs]); X=U[:,1]-U[:,0]; Y=U[:,2]-U[:,0]; A2=(X[:,0]*Y[:,1]-X[:,1]*Y[:,0])/2
                dt=np.array([f.normal.dot(n_) for f in fs]); lim_=.12; outl=(dt<lim_)&ok_ if q(A2) else np.zeros(len(fs),bool)
                if outl.mean()>.08: bad|=set(ids.tolist())
                else:
                    uvl=bm.loops.layers.uv.active
                    for f,o_ in zip(fs,outl):      # cut the few folded faces out as their own little charts
                        if not o_: continue
                        fx=(f.verts[1].co-f.verts[0].co).normalized(); fy=f.normal.cross(fx)
                        for e in f.edges: e.seam=True
                        for l in f.loops: l[uvl].uv=((l.vert.co-f.verts[0].co).dot(fx),(l.vert.co-f.verts[0].co).dot(fy))
                    for f,uu,o_ in zip(fs,U,outl):
                        if o_: continue
                        for l,xy in zip(f.loops,uu): l[uvl].uv=xy
                    pl+=1
        if bad and deg:
            nb+=len(bad); L2=charts(bm,deg,only=bad,absorb=False)
            for e in bm.edges:
                if len(e.link_faces)==2:
                    i,j=e.link_faces[0].index,e.link_faces[1].index
                    if i in bad and j in bad: e.seam=e.seam or L2[i]!=L2[j]
                    if e.seam: e.smooth=e.calc_face_angle(0)<=math.radians(50)
            bm.to_mesh(me); nxt.append(o)
        else:
            bm.to_mesh(me)
            if bad: print('CHK   left',o.name,len(bad))
        bm.free()
    print('CHK   round',rnd,'bad faces',nb); todo=nxt
    if not todo: break
ov=[split_overlaps(o) for o in P]; nch=sum(x[0] for x in ov); print('CHK   self-overlapping faces cut',sum(x[1] for x in ov),'left',sum(x[2] for x in ov))
for o in P: o.select_set(True)
bpy.context.view_layer.objects.active=P[0]; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.select_all(action='SELECT')
bpy.ops.uv.minimize_stretch(iterations=30) if False else None
bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
for o in P:
    if 'Head' in o.name:      # more texture resolution where the player looks
        d=o.data.uv_layers.active.data; u=np.empty(len(d)*2); d.foreach_get('uv',u); d.foreach_set('uv',u*1.6)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
bpy.ops.uv.pack_islands(rotate=True,rotate_method='ANY',scale=True,margin_method='FRACTION',margin=0.0022,shape_method='CONCAVE')
bpy.ops.object.mode_set(mode='OBJECT')
atl=np.zeros((4096,4096),np.uint8); dbl=0
for o in P:
    U,_=uvs(o); U=U*4096
    for tr_ in U:
        x0,y0=np.floor(tr_.min(0)).astype(int); x1,y1=np.ceil(tr_.max(0)).astype(int); a,b,d=tr_; den=(b[0]-a[0])*(d[1]-a[1])-(d[0]-a[0])*(b[1]-a[1])
        if abs(den)<1e-9: continue
        gx,gy=np.meshgrid(np.arange(x0,x1)+.5,np.arange(y0,y1)+.5); w1=((gx-a[0])*(d[1]-a[1])-(d[0]-a[0])*(gy-a[1]))/den; w2=((b[0]-a[0])*(gy-a[1])-(gx-a[0])*(b[1]-a[1]))/den
        atl[y0:y1,x0:x1]+=((w1>1e-4)&(w2>1e-4)&(w1+w2<1-1e-4)).astype(np.uint8)
print('CHK   atlas texels used twice %.4f%% of used'%(100*(atl>1).sum()/(atl>0).sum()))
ua=0; gv=0; flip=0; st=[]
for o in P:
    me=o.data; u=np.empty(len(me.loops)*2); me.uv_layers.active.data.foreach_get('uv',u); u=u.reshape(-1,3,2); vi=np.empty(len(me.loops),int); me.loops.foreach_get('vertex_index',vi)
    x=u[:,1]-u[:,0]; y=u[:,2]-u[:,0]; A=(x[:,0]*y[:,1]-x[:,1]*y[:,0])/2; g=np.array([p.area for p in me.polygons]); ua+=np.abs(A).sum(); flip+=(A<=0).sum(); st+=list(np.abs(A)/g)
    gv+=len(np.unique(np.c_[vi,np.round(u.reshape(-1,2),5)],axis=0))
st=np.array(st); st/=np.median(st)
print('CHK',out.split('/')[-1],'total',tot,'charts',nch,'uvfill %.2f'%ua,'atlas gpu verts(unique)',gv,'of',sum(len(o.data.vertices) for o in P),'flipped',flip,'density p5/p95 %.2f %.2f'%tuple(np.percentile(st,[5,95])),round(time.time()-t,1)); print('CHK  ',rep)
bpy.data.libraries.write(out,set(P))
