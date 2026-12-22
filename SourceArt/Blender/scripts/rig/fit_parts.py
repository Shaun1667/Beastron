"""fit_parts: small shape corrections applied to parts before rigging, from the "fit" section of rig_<Unit>.json (the game-ready .blend is not changed).
  {"type":"belt","body":..,"z":[lo,hi],"gap":m,"front_keep":f}   pull a loose ring onto the waist, angle by angle; front_keep = share of the front gap to keep (room for cloth)
  {"type":"move","d":[x,y,z],"scale":f,"center":[x,y,z],"turn":degrees}   shift (scale, turn about the vertical through center) a part
  {"type":"split","part":new name,"box":[[x,y,z],[x,y,z]] | "cyl":[x,y,rx,ry,z0,z1]}   cut the faces inside a box / upright cylinder off as a part of their own (later fits may name it) and close the holes
  {"type":"stretch","axis":"x","from":a,"by":m,"z":[[lo,hi],...]}   lengthen a part: everything beyond a moves by up to `by` (sign = direction), growing evenly to the far end; optional z = only at these heights
  {"type":"join","into":name}   merge this part into another
  {"type":"cut_inside","body":..,"depth":m,"z":[lo,hi],"x":max}   delete faces buried in the body (linings that would poke out when it bends); list it before any tuck of the body
  {"type":"tuck","under":cloth,"margin":m,"zones":[...]}   press this part inside `cloth` wherever it sticks out; a zone is
        {"axis":"z","at":[x,y],"z":[lo,hi],"x":max} | {"axis":"x","at":[y,z],"x":[lo,hi]} (both arms) | {"point":[x,y,z],"zmin":z}, with "max" = deepest press and
        "ymin" = skip directions facing further forward than this (-1 front .. 1 back; for open-fronted coats)
  {"type":"tail_root","to":[x,y,z],"angle":[root,rest],"bend":m,"taper":f}   seat a hanging tail's cut end at `to` inside the body and bend it back down over `bend` metres
  {"type":"over","body":..,"axis":"z"|"x","center":[[t,u,v],...],"range":[lo,hi],"gap":m,"cap":r,"snug":bool}   push a ring, sleeve or skirt out until its inner side clears the body by `gap`,
        measured around the limb's centre line (t along the axis; u,v = x,y or y,z); snug = also pull it in; cap = largest body radius to believe
  {"type":"curl","x":knuckle,"z":finger mid-height,"r":bend radius,"max":degrees}   close the open fingers of both arms (T-pose, palm down) around a grip
  {"type":"hold","grip":point on part,"axis":long axis,"edge":cutting side,"to":point,"dir":..,"edge_to":..}   place a weapon in the hand; written for the left, mirrored for names ending in .R
"offset" (top level): [x,y,z] added to every part first, for units not modelled around the origin; all other coordinates are after it"""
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
    P=world(o); k=c.get('scale',1); q=np.array(c.get('center',P.mean(0))); t=math.radians(c.get('turn',0)); R=np.array([[math.cos(t),-math.sin(t),0],[math.sin(t),math.cos(t),0],[0,0,1]]); write(o,(P-q)@R.T*k+q+np.array(c.get('d',[0,0,0]))); print('FIT move',o.name,flush=True)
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
def over(o,c):
    B,K=tree(bpy.data.objects[c['body']]),tree(o); P=world(o); ax='xyz'.index(c['axis']); u,v=[i for i in range(3) if i!=ax]; cl=np.array(c['center'],float); cap=c.get('cap',9); lo,hi=c.get('range',[P[:,ax].min()+.004,P[:,ax].max()-.004])
    cen=lambda t:(np.interp(t,cl[:,0],cl[:,1]),np.interp(t,cl[:,0],cl[:,2])); nt,na=c.get('grid',[14,48]); T=np.linspace(lo,hi,nt); S=np.full((nt,na),np.nan)
    for i,t in enumerate(T):
        for k in range(na):
            a=2*math.pi*k/na; q=np.zeros(3); d=np.zeros(3); q[ax]=t; q[u],q[v]=cen(t); d[u],d[v]=math.cos(a),math.sin(a); hb=B.ray_cast(Vector(q),Vector(d),cap); hk=K.ray_cast(Vector(q),Vector(d),3)
            if hk[0] is not None and hb[0] is not None: S[i,k]=hb[3]+c.get('gap',.004)-hk[3]
    for i in range(nt):
        ok=~np.isnan(S[i])
        if ok.any(): S[i]=np.interp(np.arange(na),np.nonzero(ok)[0],S[i,ok],period=na)
    ok=~np.isnan(S[:,0])
    for k in range(na): S[:,k]=np.interp(np.arange(nt),np.nonzero(ok)[0],S[ok,k])
    if not c.get('snug'): S=np.maximum(S,0)
    pad=lambda M:np.pad(np.pad(M,((1,1),(0,0)),'edge'),((0,0),(1,1)),'wrap'); nb=lambda M:[pad(M)[1+i:1+i+nt,1+j:1+j+na] for i in(-1,0,1) for j in(-1,0,1)]
    S=np.mean(nb(np.max(nb(S),0)),0)
    cu,cv=cen(P[:,ax]); du,dv=P[:,u]-cu,P[:,v]-cv; r=np.hypot(du,dv).clip(1e-6); a=(np.arctan2(dv,du)/(2*math.pi)*na)%na; t=np.clip((P[:,ax]-lo)/(hi-lo),0,1)*(nt-1); i0=np.minimum(t.astype(int),nt-2); f=t-i0; k0=a.astype(int)%na; g=a-np.floor(a); k1=(k0+1)%na
    s=(S[i0,k0]*(1-g)+S[i0,k1]*g)*(1-f)+(S[i0+1,k0]*(1-g)+S[i0+1,k1]*g)*f; P[:,u]+=du/r*s; P[:,v]+=dv/r*s; write(o,P); print('FIT over',o.name,'shift %.3f..%.3f'%(s.min(),s.max()),flush=True)
def curl(o,c):
    P=world(o); x0,z0,R=c['x'],c['z'],c['r']; mx=math.radians(c.get('max',170)); s=np.abs(P[:,0])-x0; m=(s>0)&(np.abs(P[:,2]-z0)<.12); s=s[m]; h=P[m,2]-z0; t=np.minimum(s/R,mx); rest=s-t*R; h=np.maximum(h,-R*.6)
    P[m,0]=np.sign(P[m,0])*(x0+(R+h)*np.sin(t)+rest*np.cos(t)); P[m,2]=z0-R+(R+h)*np.cos(t)-rest*np.sin(t); write(o,P); print('FIT curl',o.name,'verts',int(m.sum()),'most %.0f deg'%math.degrees(t.max()),flush=True)
def hold(o,c):
    k=np.array([-1,1,1]) if o.name.endswith('.R') else np.ones(3)
    def frame(a,e): a=np.array(a,float); a/=np.linalg.norm(a); e=np.array(e,float); e-=a*(e@a); e/=np.linalg.norm(e); return np.stack([a,e,np.cross(a,e)],1)
    R=frame(c['dir'],c['edge_to'])@frame(c['axis'],c['edge']).T; write(o,(((world(o)*k-np.array(c['grip']))@R.T)+np.array(c['to']))*k); print('FIT hold',o.name,flush=True)
def split(o,c):
    import bmesh
    P=world(o)
    if 'box' in c: lo,hi=np.array(c['box']); I=((P>=lo)&(P<=hi)).all(1)
    else: x,y,rx,ry,z0,z1=c['cyl']; I=(np.hypot((P[:,0]-x)/rx,(P[:,1]-y)/ry)<=1)&(P[:,2]>=z0)&(P[:,2]<=z1)
    n=o.copy(); n.data=o.data.copy(); n.name=c['part']; o.users_collection[0].objects.link(n)
    for ob,keep in ((o,False),(n,True)):
        bm=bmesh.new(); bm.from_mesh(ob.data); bm.verts.ensure_lookup_table(); uv=bm.loops.layers.uv.active; had={e for e in bm.edges if e.is_boundary}
        near=[f for f in bm.faces if all(I[v.index] for v in f.verts)!=keep]; bmesh.ops.delete(bm,geom=near,context='FACES'); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
        new=bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary and e not in had],sides=0)['faces']; nc=len(new)
        for f in new:
            u=next((k[uv].uv.copy() for l in f.loops for k in l.vert.link_loops if k.face not in new),None)      # one texel: a plain cap
            for l in f.loops: l[uv].uv=u or l[uv].uv
        if new: bmesh.ops.triangulate(bm,faces=new,ngon_method='EAR_CLIP')      # Unity drops crooked many-sided faces
        m=len(ob.data.polygons); bm.to_mesh(ob.data); k=len(bm.faces); b=sum(e.is_boundary for e in bm.edges); bm.free(); ob.data.update(); print('FIT split',ob.name,'faces',k,'of',m,'caps',nc,'open edges',b,flush=True)
def stretch(o,c):
    P=world(o); i='xyz'.index(c['axis']); s=1 if c['by']>0 else -1; d=np.maximum((P[:,i]-c['from'])*s,0); d*=np.any([(P[:,2]>=a)&(P[:,2]<=b) for a,b in c.get('z',[[-9,99]])],0); P[:,i]+=c['by']*d/d.max(); write(o,P); print('FIT stretch',o.name,flush=True)
def join(o,c):
    t=bpy.data.objects[c['into']]; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); t.select_set(True); bpy.context.view_layer.objects.active=t; n=o.name; bpy.ops.object.join(); print('FIT join',n,'into',t.name,flush=True)
def apply(C):
    bpy.context.view_layer.update()
    if 'offset' in C:
        for o in bpy.data.objects:
            if o.type=='MESH': write(o,world(o)+np.array(C['offset']))
    F={'belt':belt,'tail_root':tail_root,'move':move,'tuck':tuck,'cut_inside':cut_inside,'over':over,'curl':curl,'hold':hold,'split':split,'stretch':stretch,'join':join}
    for n,cs in C.get('fit',{}).items():
        for c in (cs if isinstance(cs,list) else [cs]): F[c['type']](bpy.data.objects[n],c)
