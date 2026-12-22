"""gplug: plug small see-through holes in a thin sheet (wing membranes, cloth). For each hole a flat two-sided patch is placed
in the middle of the sheet's thickness, a little larger than the hole, so its edge is hidden inside the sheet.
args: gr.blend(open) -- holes.json color_2k.png out.blend [min_cm2=1.5] [key]
holes.json: list of {obj, cm2, best:[az,el], at:[x,y,z]} as written by the see-through scan."""
import bpy,bmesh,sys,math,json,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]; HJ=json.load(open(a[0])); cpng,outb=a[1],a[2]; MINA=float(a[3]) if len(a)>3 else 1.5; KEY=a[4] if len(a)>4 else ''
img=bpy.data.images.load(cpng); W,Hh=img.size; px=np.array(img.pixels[:],dtype=np.float32).reshape(Hh,W,4)[:,:,:3]; G=.003; tot=0
for o in [o for o in bpy.data.objects if o.type=='MESH' and KEY in o.name]:
    hs=[h for h in HJ if h['obj']==o.name and h['cm2']>=MINA]
    if not hs: continue
    me=o.data; mw=o.matrix_world; bm=bmesh.new(); bm.from_mesh(me); bm.transform(mw); bmesh.ops.triangulate(bm,faces=bm.faces); bm.faces.ensure_lookup_table(); uvl=bm.loops.layers.uv.active; bv=BVHTree.FromBMesh(bm); done=[]; nf0=len(bm.faces)
    for h in sorted(hs,key=lambda h:-h['cm2']):
        c=Vector(h['at'])
        if any((c-d).length<.03 for d in done): continue
        az,el=h['best']; A,E=math.radians(az),math.radians(el); d=Vector((math.sin(A)*math.cos(E),-math.cos(A)*math.cos(E),math.sin(E))); q=(-d).to_track_quat('-Z','Y'); X=q@Vector((1,0,0)); Y=q@Vector((0,1,0))
        R=math.sqrt(h['cm2']*1e-4/math.pi)*3+.02; n=int(R/G); D=np.full((2*n+1,2*n+1),np.nan); Fi=np.full((2*n+1,2*n+1),-1)
        for i in range(2*n+1):
            for j in range(2*n+1):
                loc,_,idx,dist=bv.ray_cast(c+X*(j-n)*G+Y*(i-n)*G+d*2,-d)
                if loc is not None: D[i,j]=2-dist; Fi[i,j]=idx
        near=np.nanmedian(D[~np.isnan(D)&(np.abs(D)<.05)]) if (np.abs(D)<.05).any() else 0; hole=np.isnan(D)|(D<near-.05)
        ys,xs=np.nonzero(hole)
        if not len(ys): print('PLUG',o.name,'no hole seen at',h['at']); continue
        k=np.argmin((ys-n)**2+(xs-n)**2); st=[(ys[k],xs[k])]; g=np.zeros_like(hole); g[st[0]]=True
        while st:
            y,x=st.pop()
            for y2,x2 in((y+1,x),(y-1,x),(y,x+1),(y,x-1)):
                if 0<=y2<=2*n and 0<=x2<=2*n and hole[y2,x2] and not g[y2,x2]: g[y2,x2]=True; st.append((y2,x2))
        if g[0].any() or g[-1].any() or g[:,0].any() or g[:,-1].any(): print('PLUG',o.name,'opening at',h['at'],'is not enclosed, skipped'); continue
        gd=g.copy()
        for _ in range(1): t=gd.copy(); t[1:]|=gd[:-1]; t[:-1]|=gd[1:]; t[:,1:]|=gd[:,:-1]; t[:,:-1]|=gd[:,1:]; gd=t
        g3=gd.copy()
        for _ in range(2): t=g3.copy(); t[1:]|=g3[:-1]; t[:-1]|=g3[1:]; t[:,1:]|=g3[:,:-1]; t[:,:-1]|=g3[:,1:]; g3=t
        rim=g3&~g&~np.isnan(D)&(D>near-.05); ry,rx=np.nonzero(rim)
        if len(ry)<6: continue
        # front and back surface of the sheet around the hole -> middle plane
        P=[];Bk=[]
        for y,x in zip(ry,rx):
            p=c+X*(x-n)*G+Y*(y-n)*G; P.append((x,y,D[y,x])); loc,_,idx,dist=bv.ray_cast(p-d*2,d)
            if loc is not None and abs((dist-2)-D[y,x])<.05: Bk.append((x,y,dist-2))
        P=np.array(P); Bk=np.array(Bk) if len(Bk)>3 else P; fit=lambda Q: np.linalg.lstsq(np.c_[Q[:,0],Q[:,1],np.ones(len(Q))],Q[:,2],rcond=None)[0]; cf=(fit(P)+fit(Bk))/2; thick=float(np.median(P[:,2])-np.median(Bk[:,2]))
        cols=np.array([px[min(int(u.y*Hh),Hh-1),min(int(u.x*W),W-1)] for u in [sum((l[uvl].uv for l in bm.faces[Fi[y,x]].loops),Vector((0,0)))/3 for y,x in zip(ry,rx)]]); lum=cols.sum(1); kk=np.argsort(lum)[len(lum)//2]; uv0=sum((l[uvl].uv for l in bm.faces[Fi[ry[kk],rx[kk]]].loops),Vector((0,0)))/3
        # patch outline: a 12-sided polygon around the hole; it must lie over solid sheet everywhere outside the hole
        yy,xx=np.nonzero(gd); pts=np.c_[xx-n,yy-n].astype(float); U=np.array([[math.cos(t),math.sin(t)] for t in np.arange(12)*math.pi/6]); S=(pts@U.T).max(0)+.7
        gy,gx=np.mgrid[-n:n+1,-n:n+1]; inside=((np.stack([gx,gy],-1)@U.T)<=S).all(-1); solid=~np.isnan(D)&(D>near-.05)
        pos=lambda x,y: c+X*x*G+Y*y*G+d*(cf[0]*(x+n)+cf[1]*(y+n)+cf[2])
        if (inside<=(g|solid)).all():
            poly=[np.linalg.solve(np.array([U[k],U[(k+1)%12]]),np.array([S[k],S[(k+1)%12]])) for k in range(12)]; f=bm.faces.new([bm.verts.new(pos(*q_)) for q_ in poly]); front=bmesh.ops.triangulate(bm,faces=[f])['faces']
        else:      # irregular surroundings: follow the hole's own outline
            vs={}
            def vert(x,y):
                if (x,y) not in vs: vs[(x,y)]=bm.verts.new(pos(x-n-.5,y-n-.5))
                return vs[(x,y)]
            nf=[bm.faces.new([vert(x,y),vert(x+1,y),vert(x+1,y+1),vert(x,y+1)]) for y,x in zip(yy,xx)]
            bmesh.ops.dissolve_limit(bm,angle_limit=.09,verts=list(vs.values()),edges=list({e for f in nf for e in f.edges}))
            front=bmesh.ops.triangulate(bm,faces=list({f for v in vs.values() if v.is_valid for f in v.link_faces}))['faces']
        tw={}      # the back side gets its own vertices
        for f in front:
            for v in f.verts:
                if v not in tw: tw[v]=bm.verts.new(v.co-d*.001)      # 1 mm apart so the two sides never fight
        back=[bm.faces.new([tw[v] for v in reversed(f.verts)]) for f in front]
        for f in front+back:
            f.smooth=False
            for l in f.loops: l[uvl].uv=uv0
        bm.normal_update(); done.append(c); print('PLUG %s hole %.1f cm2 at %.3f,%.3f,%.3f sheet %.0f mm colour %s tris %d'%(o.name,g.sum()*G*G*1e4,*c,thick*1e3,np.round(cols[kk],2),len(front)*2),flush=True)
        bv=BVHTree.FromBMesh(bm); bm.faces.ensure_lookup_table()
    tot+=len(bm.faces)-nf0; bm.transform(mw.inverted()); bm.normal_update(); bm.to_mesh(me); bm.free(); me.update()
print('PLUG added tris',tot,'total tris',sum(len(q.data.polygons) for q in bpy.data.objects if q.type=='MESH'),flush=True); bpy.data.images.remove(img); bpy.ops.wm.save_as_mainfile(filepath=outb)
