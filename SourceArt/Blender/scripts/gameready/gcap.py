"""gcap: close holes on a reduced mesh with a domed cap textured from nearby atlas area.
args: gr.blend object color.png out.blend debug_prefix hint;hint...   hint = x,z,radius  (viewed from +Y, i.e. the back)"""
import bpy,bmesh,sys,math,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]; oname,cpng,outb,dbg=a[0],a[1],a[2],a[3]; hints=[tuple(float(v) for v in h.split(',')) for h in a[4].split(';')]
o=bpy.data.objects[oname]; me=o.data
bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm,faces=bm.faces); bm.faces.ensure_lookup_table(); bm.verts.ensure_lookup_table()
uvl=bm.loops.layers.uv.active
bvh=BVHTree.FromBMesh(bm)
ST=0.005; PT=float(a[5]) if len(a)>5 else 0.05
# colour atlas (2k copy is enough for choosing)
img=bpy.data.images.load(cpng); W,H=img.size; px=np.array(img.pixels[:],dtype=np.float32).reshape(H,W,4)[:,:,:3]
# coverage of this object's UVs, rasterised at image size
cov=np.zeros((H,W),bool)
for f in bm.faces:
    p=np.array([[l[uvl].uv.x*W,l[uvl].uv.y*H] for l in f.loops])
    x0,y0=np.floor(p.min(0)).astype(int); x1,y1=np.ceil(p.max(0)).astype(int)
    x0=max(x0,0);y0=max(y0,0);x1=min(x1,W-1);y1=min(y1,H-1)
    if x1<x0 or y1<y0: continue
    gx,gy=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5)
    d=(p[1,1]-p[2,1])*(p[0,0]-p[2,0])+(p[2,0]-p[1,0])*(p[0,1]-p[2,1])
    if abs(d)<1e-9: continue
    w0=((p[1,1]-p[2,1])*(gx-p[2,0])+(p[2,0]-p[1,0])*(gy-p[2,1]))/d; w1=((p[2,1]-p[0,1])*(gx-p[2,0])+(p[0,0]-p[2,0])*(gy-p[2,1]))/d; w2=1-w0-w1
    cov[y0:y1+1,x0:x1+1]|=(w0>=0)&(w1>=0)&(w2>=0)
added=0; kill=set()
for hi,(hx,hz,hr) in enumerate(hints):
    bm.faces.ensure_lookup_table(); R=hr*1.8; n=int(2*R/ST)+1; xs=hx-R+np.arange(n)*ST; zs=hz-R+np.arange(n)*ST
    hgt=np.full((n,n),-9.0); fid=np.full((n,n),-1)
    for j in range(n):
        for i in range(n):
            loc,nr,idx,dist=bvh.ray_cast(Vector((xs[i],5,zs[j])),Vector((0,-1,0)))
            if loc is not None: hgt[j,i]=loc.y; fid[j,i]=idx
    gx,gz=np.meshgrid(xs,zs); disc=(gx-hx)**2+(gz-hz)**2<hr*hr
    L=np.percentile(hgt[disc&(hgt>-8)],90); closed=np.full((n,n),L)
    pit=(closed-hgt>PT)&(hgt>-8)&disc
    if dbg!='x':
        im=bpy.data.images.new('d',n,n); A=np.zeros((n,n,4),np.float32); A[:,:,3]=1
        v=np.clip((hgt-(hgt[hgt>-8].min()))/(np.ptp(hgt[hgt>-8])+1e-9),0,1); A[:,:,0]=np.where(pit,1,v); A[:,:,1]=np.where(pit,0,v); A[:,:,2]=np.where(hgt>-8,np.where(pit,0,v),.6)
        im.pixels[:]=A[:,::-1].ravel(); im.filepath_raw=f'{dbg}_{hi}.png'; im.file_format='PNG'; im.save()
    # connected components of pit touching the hint disc
    M=np.zeros((n,n),bool); pj,pi=np.nonzero(pit); kk=np.argmin((gx[pj,pi]-hx)**2+(gz[pj,pi]-hz)**2); st=[(pj[kk],pi[kk])]; M[st[0]]=True
    while st:
        j,i=st.pop()
        for dj,di in ((1,0),(-1,0),(0,1),(0,-1)):
            y,x=j+dj,i+di
            if 0<=y<n and 0<=x<n and pit[y,x] and not M[y,x]: M[y,x]=True; st.append((y,x))
    def dil(A):
        B=A.copy(); B[1:]|=A[:-1]; B[:-1]|=A[1:]; B[:,1:]|=A[:,:-1]; B[:,:-1]|=A[:,1:]; return B
    M=dil(dil(M))
    col=np.zeros((n,n,3),np.float32)
    for j in range(n):
        for i in range(n):
            if fid[j,i]>=0:
                f=bm.faces[fid[j,i]]; u=sum((l[uvl].uv for l in f.loops),Vector((0,0)))/3; col[j,i]=px[min(int(u.y*H),H-1),min(int(u.x*W),W-1)]
    sat=(col.max(2)-col.min(2))/(col.max(2)+1e-6); nonfur=(sat<0.28)&(fid>=0)
    for it in range(10): M|=dil(M)&nonfur
    M=dil(dil(dil(M)))
    ring=dil(M)&~M
    print('CAP hint',hi,'pit px',int(M.sum()),'size x %.3f z %.3f'%(np.ptp(gx[M])+ST,np.ptp(gz[M])+ST),'rim y %.3f..%.3f'%(hgt[ring].min(),hgt[ring].max()),'pit depth max %.3f'%(closed-hgt)[M&(hgt>-8)].max() if (M&(hgt>-8)).any() else '',flush=True)
    # harmonic dome: fixed on ring, Poisson source inside
    h=np.where(M,np.median(hgt[ring]),hgt); src=0.9*ST*ST/ (hr)  # gentle bulge
    for it in range(4000):
        avg=(np.roll(h,1,0)+np.roll(h,-1,0)+np.roll(h,1,1)+np.roll(h,-1,1))/4+src
        h=np.where(M,avg,h)
    h=np.where(M&(hgt>-8),np.maximum(h,hgt+0.004),h)
    print('CAP bulge above rim %.3f'%(h[M].max()-np.median(hgt[ring])),flush=True)
    # faces now hidden behind the cap: first hits inside the mask
    inner=M.copy()
    for f in np.unique(fid[inner&(hgt>-8)&(closed-hgt>0.02)]): kill.add(int(f))
    # ---- choose atlas square
    c3=Vector((hx,np.median(hgt[ring]),hz)); cand=[]; dens=[]
    for f in bm.faces:
        cc=f.calc_center_median(); dd=(cc-c3).length
        if hr*1.3<dd<hr*3.5 and f.normal.y>0.3 and f.index not in kill:
            uv=[l[uvl].uv for l in f.loops]; ua=abs((uv[1]-uv[0]).cross(uv[2]-uv[0]))/2; a3=f.calc_area()
            if a3>1e-9 and ua>0: dens.append(math.sqrt(ua/a3)); cand.append(((uv[0]+uv[1]+uv[2])/3,dd))
    D=float(np.median(dens)); span=max(np.ptp(gx[M]),np.ptp(gz[M]))+3*ST
    samp=np.array([px[min(int(u.y*H),H-1),min(int(u.x*W),W-1)] for u,_ in cand]); ref=np.median(samp,0)
    good=cov&(np.abs(px-ref).sum(2)<0.30)
    I=np.zeros((H+1,W+1)); I[1:,1:]=good.cumsum(0).cumsum(1)
    best=None; cells=int(round(span/ST))+1
    for per in [cells]+[c for c in (cells*3//4,cells//2,cells//3,cells//4,cells//6,cells//8) if c>=3]:
        s=int(per*ST*D*W)
        if s<6: continue
        sc_=[]
        for u,dd in cand:
            x0=int(u.x*W-s/2); y0=int(u.y*H-s/2)
            if x0<0 or y0<0 or x0+s>=W or y0+s>=H: continue
            fr=(I[y0+s,x0+s]-I[y0,x0+s]-I[y0+s,x0]+I[y0,x0])/(s*s); sc_.append((fr,-dd,x0,y0))
        if sc_:
            fr,_,x0,y0=max(sc_)
            if fr>0.995 or best is None or fr>best[0]+0.02: 
                if best is None or fr>best[0]: best=(fr,per,s,x0,y0)
            if fr>0.995: break
    fr,per,s,x0,y0=best
    print('CAP texture square %dpx at (%d,%d) fur fraction %.4f period %d cells of %d, ref colour %s'%(s,x0,y0,fr,per,cells,np.round(ref,3)),flush=True)
    # dark cut-face leftovers around the hole take the fur square too
    xo,zo=xs[0],zs[0]; rec=0
    for f in bm.faces:
        cc=f.calc_center_median()
        if (cc-c3).length<hr*1.7 and f.index not in kill:
            u=sum((l[uvl].uv for l in f.loops),Vector((0,0)))/3; cl=px[min(int(u.y*H),H-1),min(int(u.x*W),W-1)]
            if (cl.max()-cl.min())/(cl.max()+1e-6)<0.28 or ((cc-c3).length<hr*1.3 and (cl.sum()<0.78*ref.sum() or (cl.max()-cl.min())/(cl.max()+1e-6)<0.38)):
                for l in f.loops:
                    q=[]
                    for val,cen,org in ((l.vert.co.x,cc.x,xo),(l.vert.co.z,cc.z,zo)):
                        t=(val-org)/ST; tc=(cen-org)/ST; kq=math.floor(tc/per); r=min(max(t-kq*per,0),per); q.append(r if kq%2==0 else per-r)
                    l[uvl].uv=((x0+1+q[0]/per*(s-2))/W,(y0+1+q[1]/per*(s-2))/H)
                rec+=1
    print('CAP recoloured cut faces',rec,flush=True)
    # ---- build cap grid (mask + ring), ring sunk a little
    M=dil(M)[::2,::2]; h=h[::2,::2]; hgt=hgt[::2,::2]; xs=xs[::2]; zs=zs[::2]; n=len(xs); rl=np.median(hgt[ring[::2,::2]|dil(ring)[::2,::2]]) ; ring=dil(M)&~M
    G=M|ring; vid={}
    js,is_=np.nonzero(G); j0,i0=js.min(),is_.min()
    def tri(t,per):
        t=t%(2*per); return t if t<=per else 2*per-t
    def V(j,i):
        if (j,i) not in vid:
            y=h[j,i] if M[j,i] else (hgt[j,i]-0.006 if hgt[j,i]>-8 else rl-0.006)
            vid[(j,i)]=bm.verts.new((xs[i],y,zs[j]))
        return vid[(j,i)]
    for j in range(n-1):
        for i in range(n-1):
            q=[(j,i),(j,i+1),(j+1,i+1),(j+1,i)]
            if all(G[c] for c in q) and any(M[c] for c in q):
                # seen from +Y: counter-clockwise when x runs to the viewer's left
                f=bm.faces.new([V(*q[0]),V(*q[1]),V(*q[2]),V(*q[3])])
                if f.normal.length==0: f.normal_update()
                f.normal_update()
                if f.normal.y<0: f.normal_flip()
                f.smooth=True
                for l,c in zip(f.loops,q if True else q):
                    pass
                for l in f.loops:
                    jj,ii=[kk for kk,vv in vid.items() if vv is l.vert][0] if False else l.vert.index if False else (0,0)
                added+=2
    bm.verts.index_update()
    inv={v:k for k,v in vid.items()}
    for v in vid.values():
        for l in v.link_loops:
            jj,ii=inv[v]
            l[uvl].uv=((x0+1+tri((ii-i0)*2,per)/per*(s-2))/W,(y0+1+tri((jj-j0)*2,per)/per*(s-2))/H)
kf=[f for f in bm.faces if f.index in kill and f.is_valid and not any(v in () for v in f.verts)]
bm.faces.ensure_lookup_table()
print('CAP added tris',added,'removed hidden tris',len(kf),flush=True)
bmesh.ops.delete(bm,geom=kf,context='FACES')
bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3])
bm.to_mesh(me); bm.free(); me.update()
print('CAP total tris',sum(len(q.data.polygons) for q in bpy.data.objects if q.type=='MESH'),flush=True)
bpy.data.images.remove(img)
bpy.ops.wm.save_as_mainfile(filepath=outb)
