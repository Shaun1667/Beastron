"""fit_parts: small shape corrections applied to parts before rigging, from the "fit" section of rig_<Unit>.json (the game-ready .blend is not changed).
  {"type":"belt","body":..,"z":[lo,hi],"gap":m,"front_keep":f}   pull a loose ring onto the waist, angle by angle; front_keep = share of the front gap to keep (room for cloth)
  {"type":"move","d":[x,y,z],"scale":f,"center":[x,y,z]}   shift (and scale) a part
  {"type":"cut_inside","body":..,"depth":m,"z":[lo,hi],"x":max}   delete faces buried in the body (linings that would poke out when it bends); list it before any tuck of the body
  {"type":"tuck","under":cloth,"margin":m,"zones":[...]}   press this part inside `cloth` wherever it sticks out; a zone is
        {"axis":"z","at":[x,y],"z":[lo,hi],"x":max} | {"axis":"x","at":[y,z],"x":[lo,hi]} (both arms) | {"point":[x,y,z],"zmin":z}, with "max" = deepest press and
        "ymin" = skip directions facing further forward than this (-1 front .. 1 back; for open-fronted coats)
  {"type":"tail_root","to":[x,y,z],"angle":[root,rest],"bend":m,"taper":f}   seat a hanging tail's cut end at `to` inside the body and bend it back down over `bend` metres"""
import bpy,math,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
def world(o): return np.array([o.matrix_world@v.co for v in o.data.vertices])
def write(o,P):
    iv=np.array(o.matrix_world.inverted()); o.data.vertices.foreach_set('co',(P@iv[:3,:3].T+iv[:3,3]).astype(np.float32).ravel()); o.data.update()
def tree(o): return BVHTree.FromPolygons([Vector(p) for p in world(o)],[tuple(f.vertices) for f in o.data.polygons])
def outer(T,q,d):
    r=0.;o=q.copy()
    while True:
        h=T.ray_cast(q,d,3)
        if h[0] is None: return r
        r=(h[0]-o).length; q=h[0]+d*1e-4
def belt(o,c):
    B,K=tree(bpy.data.objects[c['body']]),tree(o); n=72; z0,z1=c['z']; P=world(o)
    def shifts(zs):      # how far the ring can move in at each angle, for one height band
        sh=np.full(n,np.nan)
        for k in range(n):
            a=2*math.pi*k/n; d=Vector((math.sin(a),-math.cos(a),0)); rb=max(outer(B,Vector((0,0,z)),d) for z in zs)
            ri=[h[3] for h in (K.ray_cast(Vector((0,0,z)),d,3) for z in np.linspace(z0,z1,7)) if h[0] is not None]
            if ri: sh[k]=np.median(ri)-rb-c.get('gap',.004)
        ok=~np.isnan(sh); sh=np.interp(np.arange(n),np.nonzero(ok)[0],sh[ok],period=n)
        lo=np.min([np.roll(sh,j) for j in (-1,0,1)],0); return np.mean([np.roll(lo,j) for j in (-2,-1,0,1,2)],0)     # never tighter than the neighbours allow
    m=(z0+z1)/2; deg=np.degrees(np.arctan2(P[:,0],-P[:,1])); at=lambda sh: np.interp(deg%360,np.arange(n)*360/n,sh,period=360)
    sl,su=at(shifts(np.linspace(z0,m,4))),at(shifts(np.linspace(m,z1,4))); u=np.clip((P[:,2]-z0)/(z1-z0),0,1); s=sl+(su-sl)*u
    t=np.clip((np.abs(deg)-15)/30,0,1); t=t*t*(3-2*t); s*=1-c.get('front_keep',0)*(1-t)
    r=np.hypot(P[:,0],P[:,1]); f=(r-s)/r; P[:,0]*=f; P[:,1]*=f; write(o,P); print('FIT belt',o.name,'shift low %.3f..%.3f top %.3f..%.3f'%(sl.min(),sl.max(),su.min(),su.max()),flush=True)
def tail_root(o,c):
    P=world(o); top=P[:,2].max(); ring=P[P[:,2]>top-.02]; cx,cy=ring[:,0].mean(),ring[:,1].mean(); s=top-P[:,2]; L=c['bend']; a0,a1=[math.radians(x) for x in c['angle']]
    g=np.linspace(0,s.max(),400); e=np.clip(g/L,0,1); phi=a0+(a1-a0)*e*e*(3-2*e); st=g[1]; Y=np.concatenate([[0],np.cumsum(np.sin(phi[:-1])*st)]); Z=np.concatenate([[0],np.cumsum(np.cos(phi[:-1])*st)])
    t=np.clip(s/L,0,1); t=t*t*(3-2*t); k=c.get('taper',1)*(1-t)+t; ph=np.interp(s,g,phi); dx=(P[:,0]-cx)*k; dy=(P[:,1]-cy)*k; to=c['to']
    Q=np.stack([to[0]+dx,to[1]+np.interp(s,g,Y)+dy*np.cos(ph),to[2]-np.interp(s,g,Z)+dy*np.sin(ph)],1); write(o,Q); print('FIT tail_root',o.name,'z %.2f..%.2f y %.2f..%.2f'%(Q[:,2].min(),Q[:,2].max(),Q[:,1].min(),Q[:,1].max()),flush=True)
def move(o,c):
    P=world(o); k=c.get('scale',1); q=np.array(c.get('center',P.mean(0))); write(o,(P-q)*k+q+np.array(c.get('d',[0,0,0]))); print('FIT move',o.name,flush=True)
def cut_inside(o,c):
    import bmesh
    B=tree(bpy.data.objects[c['body']]); P=world(o); dirs=[Vector(d).normalized() for d in ((1,.03,.02),(-.02,-1,.03),(.03,.02,1))]
    def inside(p):
        if not(c['z'][0]<=p[2]<=c['z'][1]) or abs(p[0])>c.get('x',9): return False
        n=0
        for d in dirs:
            q=Vector(p); k=0
            while k<40:
                h=B.ray_cast(q,d,5)
                if h[0] is None: break
                k+=1; q=h[0]+d*1e-4
            n+=k%2
        return n>=2 and B.find_nearest(Vector(p))[3]>=c.get('depth',.006)
    I=np.array([inside(p) for p in P]); bm=bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); f=[f for f in bm.faces if all(I[v.index] for v in f.verts)]; n=len(f)
    bmesh.ops.delete(bm,geom=f,context='FACES'); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bm.to_mesh(o.data); bm.free(); o.data.update(); print('FIT cut_inside',o.name,'faces removed',n,flush=True)
def tuck(o,c):
    T=tree(bpy.data.objects[c['under']]); P=world(o); m=c.get('margin',.01); tot=0; deep=0.
    for z in c['zones']:
        mx=z.get('max',.08)
        for i,p in enumerate(P):
            if 'point' in z:
                if p[2]<z['zmin']: continue
                q=np.array(z['point'])
            elif z['axis']=='z':
                if not(z['z'][0]<=p[2]<=z['z'][1]) or abs(p[0])>z.get('x',9): continue
                q=np.array([z['at'][0],z['at'][1],p[2]])
            else:
                if not(z['x'][0]<=abs(p[0])<=z['x'][1]): continue
                q=np.array([p[0],z['at'][0],z['at'][1]])
            r=np.linalg.norm(p-q)
            if r<1e-4 or (p[1]-q[1])/r<z.get('ymin',-1): continue
            h=T.ray_cast(Vector(q),Vector((p-q)/r),r+m)
            if h[0] is None or r-h[3]>mx: continue
            nr=max(h[3]-m,.2*r); deep=max(deep,r-nr); P[i]=q+(p-q)*nr/r; tot+=1
    write(o,P); print('FIT tuck',o.name,'under',c['under'],'verts',tot,'deepest %.3f'%deep,flush=True)
def apply(C):
    bpy.context.view_layer.update()
    F={'belt':belt,'tail_root':tail_root,'move':move,'tuck':tuck,'cut_inside':cut_inside}
    for n,cs in C.get('fit',{}).items():
        for c in (cs if isinstance(cs,list) else [cs]): F[c['type']](bpy.data.objects[n],c)
