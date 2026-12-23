"""track_belt: gives a tank whose tracks are one solid piece real, running belts ("tracks" section of rig_parts.py).
One clean stretch of the modelled belt is unrolled, cut out and laid around the whole loop; the old belt is removed from the part. Written for the left (+x), mirrored for the right.
  {"part":object with the tracks, "belt":new name ending in .L, "bone":bone prefix, "parent":bone, "outline":[[y,z],...] outer line of the belt, going up at the front (-y) and back over the top,
   "unit":[[y,z],[y,z]] start and end of the stretch to repeat, "x":[lo,hi] belt width, "depth":thickness, "widen":m, "remove":depth to which the old belt goes, "keep":[y0,y1,z0] zone left alone (belt under a mudguard)}
Every vertex follows the two nearest of the belt's bones, so the belt bends smoothly; Unity moves the bones along the loop (TrackDrive)."""
import bpy,bmesh,numpy as np
from mathutils import Vector
class Loop:
    def __init__(s,pts,n=720):
        P=np.array(pts,float); L=np.r_[0,np.cumsum(np.linalg.norm(np.roll(P,-1,0)-P,axis=1))]; Q=np.vstack([P,P[:1]]); t=np.linspace(0,L[-1],n,endpoint=False)
        C=np.stack([np.interp(t,L,Q[:,k]) for k in (0,1)],1)
        for _ in range(60): C=.5*C+.25*(np.roll(C,1,0)+np.roll(C,-1,0))      # rounds the corners
        s.P=C; d=np.roll(C,-1,0)-C; s.s=np.r_[0,np.cumsum(np.linalg.norm(d,axis=1))]; s.len=s.s[-1]
        T=np.roll(C,-1,0)-np.roll(C,1,0); s.T=T/np.linalg.norm(T,axis=1)[:,None]
    def at(s,u):
        u=np.mod(u,s.len); f=lambda A:np.stack([np.interp(u,s.s,np.r_[A[:,k],A[:1,k]]) for k in (0,1)],-1); p,t=f(s.P),f(s.T); t/=np.linalg.norm(t,axis=-1,keepdims=True); return p,t,np.stack([-t[...,1],t[...,0]],-1)
    def unroll(s,Y):
        i=np.concatenate([((Y[k:k+2000,None]-s.P[None])**2).sum(2).argmin(1) for k in range(0,len(Y),2000)]); d=Y-s.P[i]; t=s.T[i]; nrm=np.stack([-t[:,1],t[:,0]],1); return s.s[i]+(d*t).sum(1),(d*nrm).sum(1)
def build(c):
    o=bpy.data.objects[c['part']]; o.data.transform(o.matrix_world); o.parent=None; o.matrix_world.identity(); lo=Loop(c['outline']); lo0,hi0=c['x']; dep=c['depth']
    P=np.array([v.co for v in o.data.vertices]); u,n=lo.unroll(P[:,1:]); (a,b),_=lo.unroll(np.array(c['unit'],float)); pitch=b-a; N=round(lo.len/pitch); step=lo.len/N
    # the stretch, unrolled to (x, along, out)
    bm=bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); near=(P[:,0]>lo0-.06)&(P[:,0]<hi0+.06)&(n>-dep-.08)&(u>a-.12)&(u<b+.12)
    far=[f for f in bm.faces if not all(near[v.index] for v in f.verts)]
    for v in bm.verts: i=v.index; v.co=(P[i,0],u[i]-a,n[i])
    bmesh.ops.delete(bm,geom=far,context='FACES'); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    for q,m in (((0,0,0),(0,-1,0)),((0,pitch,0),(0,1,0)),((0,0,-dep),(0,0,-1)),((lo0,0,0),(-1,0,0)),((hi0,0,0),(1,0,0))):
        bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],dist=1e-5,plane_co=q,plane_no=m,clear_outer=True)
        e=[e for e in bm.edges if e.is_boundary and all(abs((v.co-Vector(q)).dot(Vector(m)))<1e-4 for v in e.verts)]; uv=bm.loops.layers.uv.active
        old=set(bm.faces); bmesh.ops.holes_fill(bm,edges=e,sides=0)
        for f in [f for f in bm.faces if f not in old]:
            t=next((k[uv].uv.copy() for l in f.loops for k in l.vert.link_loops if k.face in old),None)
            for l in f.loops: l[uv].uv=t or l[uv].uv
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3]); bm.faces.ensure_lookup_table(); bm.verts.index_update()
    parts=[]; g=bm.faces[:]; V=np.array([v.co for v in bm.verts]); F=[[v.index for v in f.verts] for f in g]; uv=bm.loops.layers.uv.active; UV=[l[uv].uv[:] for f in g for l in f.loops]; open_=sum(e.is_boundary for e in bm.edges); bm.free()
    # a plain lining inside the unit: the modelled belt has no inner side, and Unity does not draw faces from behind
    e,g,h=.004,.035,-dep*.35; q=len(V); B=[(lo0+e,0,-dep),(hi0-e,0,-dep),(hi0-e,pitch,-dep),(lo0+e,pitch,-dep),(lo0+g,0,h),(hi0-g,0,h),(hi0-g,pitch,h),(lo0+g,pitch,h),(lo0+g,0,-dep),(hi0-g,0,-dep),(hi0-g,pitch,-dep),(lo0+g,pitch,-dep)]
    dark=UV[int(np.argmin([V[i][2] for f in F for i in f]))]; V=np.vstack([V,B])
    for f in ((0,3,2),(0,2,1),(8,4,7),(8,7,11),(9,10,6),(9,6,5)): F.append([q+i for i in f]); UV+=[dark]*3
    mid=(lo0+hi0)/2; V[:,0]=mid+(V[:,0]-mid)*(1+2*c.get('widen',0)/(hi0-lo0)); V[:,1]=(V[:,1]/pitch-.5)*1.03*step
    X=[];S=[]
    for k in range(N): s=k*step+V[:,1]; p,t,m=lo.at(s); q=p+m*V[:,2:3]; X.append(np.c_[V[:,0],q]); S.append(s/step)
    X=np.vstack(X); S=np.concatenate(S); nv=len(V); bones=[]
    p,t,m=lo.at(np.arange(N)*step); p=p-m*dep/2
    for side,k in (('L',1),('R',-1)):
        name=c['belt'][:-1]+side; me=bpy.data.meshes.new(name); me.from_pydata((X*[k,1,1]).tolist(),[],[[i+j*nv for i in (f if k>0 else f[::-1])] for j in range(N) for f in F])
        U=[]; q=0
        for f in F: w=UV[q:q+len(f)]; q+=len(f); U+=w if k>0 else w[::-1]
        me.uv_layers.new(name=o.data.uv_layers.active.name).data.foreach_set('uv',np.tile(np.array(U,np.float32),(N,1)).ravel()); me.materials.append(o.data.materials[0]); me.shade_smooth() if hasattr(me,'shade_smooth') else None
        ob=bpy.data.objects.new(name,me); o.users_collection[0].objects.link(ob); me.validate(); me.set_sharp_from_angle(angle=np.radians(40))
        w=np.mod(S,N); i0=np.floor(w).astype(int); fr=w-i0; bn=lambda i:'%s%02d.%s'%(c['bone'],i%N,side); W=[]
        for i in range(N):
            for idx,wt in ((np.nonzero(i0%N==i)[0],1-fr),(np.nonzero((i0+1)%N==i)[0],fr)): W.append((bn(i),idx,wt[idx]))
        parts.append((ob,W)); bones+=[(bn(i),c['parent'],[k*mid,*p[i]],[k*mid,*(p[i]+t[i]*.05)]) for i in range(N)]
    # the old belt goes; what is left of it hides inside the new one
    y0,y1,z0=c['keep']; A=np.abs(P[:,0]); gone=(A>lo0-.004)&(A<hi0+.004)&(n>-c['remove'])&~((P[:,1]>y0)&(P[:,1]<y1)&(P[:,2]>z0))
    bm=bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); m0=len(bm.faces); bmesh.ops.delete(bm,geom=[f for f in bm.faces if all(gone[v.index] for v in f.verts)],context='FACES'); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); m1=len(bm.faces); bm.to_mesh(o.data); bm.free()
    print('RIG belt loop %.3f m, unit %.3f, %d units of %d faces (open edges %d), old part %d -> %d faces, lowest %.4f'%(lo.len,pitch,N,len(F),open_,m0,m1,X[:,2].min()),flush=True)
    return bones,parts

def cull(names,movers,poses,rays=160,jobs=3):
    """Deletes the faces of `names` that nothing outside can ever see, neither at rest nor in any of `poses`: every ray from their corners and middle ends on another part.
    A pose is a list of {"parts":[...],"d":[x,y,z],"turn":degrees,"axis":"X"|"Y","center":[x,y,z]} applied in order. `movers` never count as cover.
    The faces are shared out over `jobs` Blender processes, which run this file as a script."""
    import pickle,subprocess,tempfile,os
    parts={o.name:([tuple(o.matrix_world@v.co) for v in o.data.vertices],[tuple(f.vertices) for f in o.data.polygons]) for o in bpy.data.objects if o.type=='MESH'}
    with tempfile.TemporaryDirectory() as tmp:
        f=os.path.join(tmp,'in.pkl'); pickle.dump((parts,names,movers,poses,rays,jobs),open(f,'wb'))
        P=[subprocess.Popen([bpy.app.binary_path,'-b','--factory-startup','--python-exit-code','1','--python',os.path.abspath(__file__),'--',f,str(k)],stdout=subprocess.DEVNULL) for k in range(jobs)]
        if any([p.wait() for p in P]): raise RuntimeError('cull worker failed')
        left={n:set() for n in names}
        for k in range(jobs):
            for n,s in pickle.load(open(f+str(k),'rb')).items(): left[n]|=s
    for n in names:
        o=bpy.data.objects[n]; bm=bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); m=len(bm.faces)
        bmesh.ops.delete(bm,geom=[bm.faces[i] for i in left[n]],context='FACES'); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bm.to_mesh(o.data); print('RIG cull',n,m,'->',len(bm.faces),flush=True); bm.free()

def hidden(file,job):
    """One worker of cull: the faces of its share that are hidden in every pose."""
    import pickle
    from mathutils import Matrix
    from mathutils.bvhtree import BVHTree
    parts,names,movers,poses,rays,jobs=pickle.load(open(file,'rb'))
    i=np.arange(rays)+.5; z=1-2*i/rays; a=np.pi*(1+5**.5)*i; r=np.sqrt(1-z*z); D=[Vector(d) for d in np.stack([r*np.cos(a),r*np.sin(a),z],1)]
    left={n:set(range(job,len(parts[n][1]),jobs)) for n in names}
    for pose in [[]]+poses:
        M={n:Matrix() for n in parts}; V=[];F=[];at={}
        for s in pose:
            c=Matrix.Translation(s.get('center',(0,0,0))); m=Matrix.Translation(s.get('d',(0,0,0)))@c@Matrix.Rotation(np.radians(s.get('turn',0)),4,s.get('axis','X'))@c.inverted()
            for n in s['parts']: M[n]=m@M[n]
        for n,(co,fs) in parts.items():
            at[n]=[M[n]@Vector(v) for v in co]
            if n in movers: continue
            k=len(V); V+=at[n]; F+=[tuple(k+i for i in f) for f in fs]
        T=BVHTree.FromPolygons(V,F)
        for n in names:
            keep=set(); W=at[n]
            for i in left[n]:
                q=[W[v] for v in parts[n][1][i]]; c=sum(q,Vector())/len(q); w=(q[1]-q[0]).cross(q[2]-q[0]).normalized(); E=[d for d in D if d.dot(w)>.02]
                if any(T.ray_cast(p+w*4e-4,d)[0] is None for p in [c]+[v.lerp(c,.15) for v in q] for d in E): keep.add(i)
            left[n]-=keep
    pickle.dump(left,open(file+str(job),'wb'))

if __name__=='__main__':
    import sys
    a=sys.argv[sys.argv.index('--')+1:]; hidden(a[0],int(a[1]))
