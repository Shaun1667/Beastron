"""fit_parts: small shape corrections applied to parts before rigging, from the "fit" section of rig_<Unit>.json (the game-ready .blend is not changed).
  {"type":"belt","body":..,"z":[lo,hi],"gap":m,"front_keep":f}   pull a loose ring onto the waist, angle by angle; front_keep = share of the front gap to keep (room for cloth)
  {"type":"move","d":[x,y,z],"scale":f,"center":[x,y,z],"turn":degrees,"axis":"z"|"x"|"y"}   shift (scale, one factor or [x,y,z] after the turn, turn about the vertical, the arm line or the front-back line through center) a part
  {"type":"mirror","axis":"y","at":m}   flip a part (a right hand modelled for the left arm); its faces are turned back outward
  {"type":"follow","axis":"z"|"x","shift":[[t,du,dv],...]}   slide each height by its own amount (u,v = x,y or y,z), to line a straight sleeve up with a bent limb
  {"type":"split","part":new name,"box":[[x,y,z],[x,y,z]] | "cyl":[x,y,rx,ry,z0,z1]}   cut the faces inside a box / upright cylinder ("sphere":[x,y,z,r] too) off as a part of their own (later fits may name it) and close the holes;
        "half":[[point,normal],..] = the space in front of all these planes; the mesh is sliced along them first, for a clean cut through large faces
        "local":true = slice only what lies in that space, so that several planes do not add needless faces everywhere else
        "drop":true instead of "part" throws the cut piece away
  {"type":"carve","corners":[[x,y,z],...],"uv_at":[x,y,z]}   hollow a closed part out with the convex block of these corners; the clean new walls are coloured like the part at uv_at
  {"type":"mirror_patch","sphere":[x,y,z,r]}   cover a damaged spot with a copy of the same spot on the other side of the body, its rim laid onto the surface around (after a "split" with the same sphere)
  {"type":"shrink","near":part,"dist":m,"by":m,"side":"L"|"R"}   thin this part a little wherever `near` covers it closely (gloves)
  {"type":"loose","max":n}   delete stray islands of at most n vertices
  {"type":"bow","at":z,"by":m,"len":m}   string a bow standing along z: its limbs bend towards +x by `by` at `len` from the grip
  {"type":"string","part":new name,"ends":[[x,y,z],[x,y,z]],"r":radius,"like":[x,y,z]}   add a bowstring between two points, coloured like the bow at `like`
  {"type":"glove","body":..,"pairs":[[from u,v, to x,y],...],"gap":m}   lay a glove modelled palm to the front, thumb down (u = x, v = z) over the palm-down hand: mirrored, warped through the
        point pairs and pushed clear of the hand
  {"type":"stretch","axis":"x","from":a,"by":m,"z":[[lo,hi],...]}   lengthen a part: everything beyond a moves by up to `by` (sign = direction), growing evenly to the far end; optional z = only at these heights
  {"type":"join","into":name}   merge this part into another
  {"type":"cut_inside","body":..,"depth":m,"z":[lo,hi],"x":max}   delete faces buried in the body (linings that would poke out when it bends); list it before any tuck of the body
  {"type":"tuck","under":cloth,"margin":m,"zones":[...]}   press this part inside `cloth` wherever it sticks out; a zone is
        {"axis":"z","at":[x,y],"z":[lo,hi],"x":max} | {"axis":"x","at":[y,z],"x":[lo,hi]} (both arms) | {"point":[x,y,z],"zmin":z}, with "max" = deepest press and
        "xmin" = leave the middle alone, "center":[[t,u,v],...] + "side" instead of "at" = a bent limb's centre line on one side,
        "ymin" = skip directions facing further forward than this (-1 front .. 1 back; for open-fronted coats)
  {"type":"tail_root","to":[x,y,z],"angle":[root,rest],"bend":m,"taper":f}   seat a hanging tail's cut end at `to` inside the body and bend it back down over `bend` metres
  {"type":"over","body":..,"axis":"z"|"x","center":[[t,u,v],...],"range":[lo,hi],"gap":m,"cap":r,"snug":bool}   push a ring, sleeve or skirt out until its inner side clears the body by `gap`,
        measured around the limb's centre line (t along the axis; u,v = x,y or y,z); snug = also pull it in; cap = largest body radius to believe
        "axis":"loop" + "at":[x,y,z] instead of center: a strap lying in a tilted plane of its own (bandolier) moves in that plane, away from the point `at`
  {"type":"curl","x":knuckle,"z":finger mid-height,"r":bend radius,"max":degrees}   close the open fingers of both arms (T-pose, palm down) around a grip
  {"type":"fan","center":[[x,y,z],...],"r":[none,full],"back":[none,full],"x":[none,full],"zmin":z,"turn":degrees}   swing the flight feathers that hang below both arms backward about the arm's centre line, so that they
        trail behind an arm that is let down; r = distance from the line, back = how far behind it, over which the turn sets in
  {"type":"pinch","center":[x,y,z],"scale":f or [fx,fy,fz],"half":[[point,normal,width],...]}   draw what lies in front of all these planes together towards the centre, fading in over `width` (a tail too long for the robe over it)
  {"type":"rebend","from":[[x,y,z],...],"to":[[x,y,z],...],"r":m,"skip":[[lo],[hi]],"chain":prefix,"bones":n,"first":m}   lay a long tail along a new curve of the same length; both centre lines are smoothed and must start alike;
        only what lies within r of the old line and outside the box `skip` moves. Also gives the body chain `prefix` its points, n bones from `first` metres down the line
  {"type":"thumb","at":base,"dir":way it points,"to":new way,"r":m,"blend":m}   turn an open hand's thumb about its base (left-hand values, mirrored for .R; "both":true = both hands of a body)
  {"type":"hold","grip":point on part,"axis":long axis,"edge":cutting side,"to":point,"dir":..,"edge_to":..}   place a weapon in the hand; written for the left, mirrored for names ending in .R
  {"type":"tube","part":name,"start":..,"start_dir":..,"end":..,"end_dir":..,"length":m,"r":r,"rib":m,"pitch":m,"dark":[part,[x,y,z]],"glow":[part,[x,y,z]],"glowing":[[0..1,0..1],..]}   new part: a ribbed hose between two points,
        coloured like the given places; "glowing" stretches are smooth. Also gives the chain its "points"
  {"type":"bellows","part":name,"center":[x,y],"z":[z0,z1],"r":r,"bulge":m,"ribs":n,"depth":m,"uv_at":[x,y,z]}   new part: an upright ribbed sleeve that closes a gap between two parts (waist), coloured like this part at uv_at
  {"type":"lay","center":[x,y,z],"start":[x,y,z],"start_dir":..,"start_wide":..,"end":..,"end_dir":..,"end_wide":..,"scale":f,"end_scale":f,"taper":m}   lay an arched belt (centre of its arch given) along a new curve
        of the same length between two points; dir = the way it leaves each end, wide = where the inner side of the arch goes there; thinner at the ends. Also gives the chain its "points"
  {"type":"array","at":[x,y,z],"dir":[x,y,z],"copies":{name:degrees,..}}   copies of this part turned about an axis (the fingers of a claw), each a part of its own
  {"type":"links","part":name,"start":[x,y,z],"dir":..,"side":..,"n":count,"pitch":m,"wide":m,"r":m,"like":[[x,y,z],..]}   new part: a chain of n interlocked links, coloured like this part at the
        given places in turn. Also gives the chain its "joints" (where the links touch), each link then follows a bone of its own
  {"type":"plug","at":[x,y,z],"n":out,"r":radius,"from":[x,y,z],"from_n":out,"sink":m}   close a hole in a flat side with a disc lying just below the surface around it, coloured like the sound spot at `from`
  {"type":"peel","part":new name,"sat":f,"z":[lo,hi],"near":[x,y,z],"edge":m}   take cloth that was modelled as one piece with a grey body off it: the faces between these heights whose colour is
        stronger than `sat` and that hang together with the one nearest `near`; both holes are closed, long edges of the new part are divided down to `edge` so that it can drape
  {"type":"ball","center":[x,y,z],"r":radius,"uv_at":[x,y,z]}   add a ball to this part (a joint that fills the socket a thin limb comes out of), coloured like the part at uv_at
  {"type":"decimate","ratio":f}   thin the part's faces out to this share (a unit a little over its triangle budget); shape, UVs and seams are kept as well as edge collapse can
A part name may carry "#2", "#3" ... to be fitted again after other parts.
"offset" (top level): [x,y,z] added to every part first, for units not modelled around the origin; all other coordinates are after it"""
import bpy,math,numpy as np
from mathutils import Vector,Quaternion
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
    P=world(o); k=c.get('scale',1); q=np.array(c.get('center',P.mean(0))); t=math.radians(c.get('turn',0)); R=np.array([[math.cos(t),-math.sin(t),0],[math.sin(t),math.cos(t),0],[0,0,1]]); R=np.roll(R,'zxy'.index(c.get('axis','z')),(0,1)); write(o,(P-q)@R.T*k+q+np.array(c.get('d',[0,0,0]))); print('FIT move',o.name,flush=True)
def follow(o,c):
    P=world(o); a='xyz'.index(c['axis']); u,v=[i for i in range(3) if i!=a]; T=np.array(c['shift'],float); t=P[:,a].copy(); P[:,u]+=np.interp(t,T[:,0],T[:,1]); P[:,v]+=np.interp(t,T[:,0],T[:,2]); write(o,P); print('FIT follow',o.name,flush=True)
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
            if 'side' in z and (p[0]>0)!=(z['side']=='L'): continue
            if abs(p[0])<z.get('xmin',0): continue
            if 'center' in z:
                a='xz'.index(z['axis'])*2; cl=np.array(z['center'],float); sg=1 if z['side']=='L' else -1; t=p[a]*(sg if a==0 else 1)
                if not(z['range'][0]<=t<=z['range'][1]): continue
                u,v=np.interp(t,cl[:,0],cl[:,1]),np.interp(t,cl[:,0],cl[:,2]); q=np.array([p[0],u,v] if a==0 else [u*sg,v,p[2]])
            elif 'point' in z:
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
    if c['axis']=='loop':       # turn body and strap so that the plane of the strap is level, fit, turn back
        b=bpy.data.objects[c['body']]; P=world(o); q=np.array(c['at'],float); n=np.linalg.svd(P-P.mean(0),full_matrices=False)[2][2]; n*=np.sign(n[2]) or 1
        R=np.array(Vector(n).rotation_difference(Vector((0,0,1))).to_matrix()); B=world(b); keep=np.empty(len(B)*3,np.float32); b.data.vertices.foreach_get('co',keep)
        write(b,(B-q)@R.T); T=(P-q)@R.T; write(o,T); z=T[:,2]; over(o,{**c,'axis':'z','center':[[-1,0,0],[1,0,0]],'range':[float(np.percentile(z,8)),float(np.percentile(z,92))]})
        write(o,world(o)@R+q); b.data.vertices.foreach_set('co',keep); b.data.update(); print('FIT loop normal',n.round(2).tolist(),flush=True); return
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
def mirror(o,c):
    import bmesh
    P=world(o); i='xyz'.index(c['axis']); P[:,i]=2*c.get('at',0)-P[:,i]; write(o,P); bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.reverse_faces(bm,faces=bm.faces); bm.to_mesh(o.data); bm.free(); o.data.update(); print('FIT mirror',o.name,flush=True)
def peel(o,c):
    import bmesh
    lo,hi=c['z']; tex=[n.image for m in o.data.materials for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and 'color' in n.image.name.lower()][0]; w,h=tex.size; px=np.empty(w*h*4,np.float32); tex.pixels.foreach_get(px); px=px.reshape(h,w,4)
    bm=bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world); bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],dist=1e-5,plane_co=(0,0,hi),plane_no=(0,0,1)); bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3])
    bm.faces.ensure_lookup_table(); bm.faces.index_update(); uv=bm.loops.layers.uv.active; n=len(bm.faces); ce=np.array([f.calc_center_median() for f in bm.faces]); U=np.array([[l[uv].uv for l in f.loops] for f in bm.faces]); col=np.zeros((n,3))
    for a in ((1/3,1/3,1/3),(.6,.2,.2),(.2,.6,.2),(.2,.2,.6)): q=np.tensordot(U,np.array(a),([1],[0])); col+=px[(q[:,1]%1*h).astype(int)%h,(q[:,0]%1*w).astype(int)%w,:3]/4
    inz=(ce[:,2]>lo)&(ce[:,2]<hi); on=((col[:,0]-col[:,2])/(col.max(1)+1e-6)>c['sat'])&inz; nb=[[g.index for e in f.edges for g in e.link_faces if g is not f] for f in bm.faces]
    for _ in range(3): on=np.array([sum(on[j] for j in nb[i])+1.5*on[i]>=2 for i in range(n)])&inz
    k=np.nonzero(on)[0]; s=int(k[np.linalg.norm(ce[k]-np.array(c['near'],float),axis=1).argmin()]); got={s}; q=[s]
    while q:
        for j in nb[q.pop()]:
            if on[j] and j not in got: got.add(j); q.append(j)
    base=bm.copy(); base.faces.ensure_lookup_table(); new=o.copy(); new.data=o.data.copy(); new.name=c['part']; o.users_collection[0].objects.link(new); iv=o.matrix_world.inverted()
    for ob,m,keep in ((o,bm,False),(new,base,True)):
        uv=m.loops.layers.uv.active; had={e for e in m.edges if e.is_boundary}; bmesh.ops.delete(m,geom=[f for f in m.faces if (f.index in got)!=keep],context='FACES'); bmesh.ops.delete(m,geom=[v for v in m.verts if not v.link_faces],context='VERTS')
        cap=bmesh.ops.holes_fill(m,edges=[e for e in m.edges if e.is_boundary and e not in had],sides=0)['faces']; cs=set(cap)
        for f in cap:
            u=next((x[uv].uv.copy() for l in f.loops for x in l.vert.link_loops if x.face not in cs),None)
            for l in f.loops: l[uv].uv=u or l[uv].uv
        if cap: bmesh.ops.triangulate(m,faces=cap,ngon_method='EAR_CLIP')
        if keep:
            for _ in range(5):
                E=[e for e in m.edges if e.calc_length()>c.get('edge',.05)]
                if not E: break
                bmesh.ops.subdivide_edges(m,edges=E,cuts=1); bmesh.ops.triangulate(m,faces=[f for f in m.faces if len(f.verts)>3],quad_method='SHORT_EDGE')
        bmesh.ops.remove_doubles(m,verts=m.verts[:],dist=5e-4); bmesh.ops.dissolve_degenerate(m,edges=m.edges[:],dist=2e-4); bmesh.ops.triangulate(m,faces=[f for f in m.faces if len(f.verts)>3])      # slivers along the cut upset the automatic weights
        m.transform(iv); m.to_mesh(ob.data); print('FIT peel',ob.name,'faces',len(m.faces),'caps',len(cs),'open edges',sum(e.is_boundary for e in m.edges),'not manifold',sum(not e.is_manifold for e in m.edges),flush=True); m.free(); ob.data.update()
def plug(o,c):
    import bmesh
    T=tree(o); n=Vector(c['n']).normalized(); at=Vector(c['at']); m=Vector(c['from_n']).normalized(); fr=Vector(c['from']); r=c['r']; rot=m.rotation_difference(n)
    u=(m.orthogonal() if abs(m.z)>.9 else Vector((0,0,1)).cross(m)).normalized(); v=m.cross(u); hit=lambda q,d:T.ray_cast(q+d*.3,-d,.6)
    top=[h[0].dot(n) for h in (hit(at+rot@(u*math.cos(a)+v*math.sin(a))*r*1.3,n) for a in np.linspace(0,2*math.pi,24,endpoint=False)) if h[0] is not None]; z=float(np.median(top))-c.get('sink',.004)
    me=o.data; me.calc_loop_triangles(); uv=me.uv_layers.active.data; W=world(o)
    def uv_of(q):
        _,_,f,_=hit(q,m); L=list(me.polygons[f].loop_indices)[:3]; A,B,C=[Vector(W[me.loops[i].vertex_index]) for i in L]; p=hit(q,m)[0]
        from mathutils.geometry import barycentric_transform
        return barycentric_transform(p,A,B,C,*[Vector((*uv[i].uv,0)) for i in L]).to_2d(),me.polygons[f].material_index
    pts=[Vector((0,0,0))]+[(u*math.cos(a)+v*math.sin(a))*r*k for k in (.5,1) for a in np.linspace(0,2*math.pi,16,endpoint=False)]; info=[uv_of(fr+p) for p in pts]
    F=[(0,1+i,1+(i+1)%16) for i in range(16)]+[f for i in range(16) for f in ((1+i,17+i,17+(i+1)%16),(1+i,17+(i+1)%16,1+(i+1)%16))]
    bm=bmesh.new(); bm.from_mesh(me); lay=bm.loops.layers.uv.active; iv=o.matrix_world.inverted(); V=[]
    for p in pts: q=at+rot@p; V.append(bm.verts.new(iv@(q+n*(z-q.dot(n)))))
    for f in F:
        g=bm.faces.new([V[i] for i in f]); g.normal_update()
        if (o.matrix_world.to_3x3()@g.normal).dot(n)<0: g.normal_flip()
        g.smooth=True; g.material_index=info[0][1]
        for l in g.loops: l[lay].uv=info[V.index(l.vert)][0]
    bm.to_mesh(me); bm.free(); me.update(); U=np.array([i[0] for i in info]); print('FIT plug',o.name,'level %.3f (%.3f..%.3f) uv size %s'%(z,min(top),max(top),np.ptp(U,axis=0).round(3)),flush=True)
def curl(o,c):
    P=world(o); x0,z0,R=c['x'],c['z'],c['r']; mx=math.radians(c.get('max',170)); s=np.abs(P[:,0])-x0; m=(s>0)&(np.abs(P[:,2]-z0)<c.get('h',.12)); s=s[m]; h=P[m,2]-z0; t=np.minimum(s/R,mx); rest=s-t*R; h=np.maximum(h,-R*.6)
    P[m,0]=np.sign(P[m,0])*(x0+(R+h)*np.sin(t)+rest*np.cos(t)); P[m,2]=z0-R+(R+h)*np.cos(t)-rest*np.sin(t); write(o,P); print('FIT curl',o.name,'verts',int(m.sum()),'most %.0f deg'%math.degrees(t.max()),flush=True)
def fan(o,c):
    P=world(o); L=np.array(c['center'],float); x=np.abs(P[:,0]); u=P[:,1]-np.interp(x,L[:,0],L[:,1]); v=P[:,2]-np.interp(x,L[:,0],L[:,2]); s=lambda t,r:(lambda q:q*q*(3-2*q))(np.clip((t-r[0])/(r[1]-r[0]),0,1))
    f=s(np.hypot(u,v),c['r'])*s(u,c['back'])*s(x,c['x'])*(v<0)*(P[:,2]>c.get('zmin',-9)); a=f*math.radians(c['turn']); P[:,1]+=u*np.cos(a)-v*np.sin(a)-u; P[:,2]+=u*np.sin(a)+v*np.cos(a)-v; write(o,P); print('FIT fan',o.name,'verts',int((f>.5).sum()),flush=True)
def rebend(o,c):
    P=world(o); N=400
    def curve(p,L=None):
        p=np.array(p,float)
        for _ in range(4): p=np.concatenate([p[:1],np.stack([.75*p[:-1]+.25*p[1:],.25*p[:-1]+.75*p[1:]],1).reshape(-1,3),p[-1:]])      # corners cut off
        cum=np.concatenate([[0],np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]); L=L or cum[-1]
        q=np.linspace(0,L,N); X=np.stack([np.interp(q,cum,p[:,i]) for i in range(3)],1); d=(p[-1]-p[-2])/np.linalg.norm(p[-1]-p[-2]); X+=np.clip(q-cum[-1],0,None)[:,None]*d      # too short: goes straight on
        T=np.gradient(X,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True); U=np.zeros_like(T); u=np.cross(T[0],[1.,0,0])
        for k in range(N): u=u-T[k]*(u@T[k]); u/=np.linalg.norm(u); U[k]=u
        return X,T,U,np.cross(T,U),L
    A=curve(c['from']); B=curve(c['to'],A[4]); print('FIT rebend',o.name,'length %.2f'%A[4],'new line %.2f'%curve(c['to'])[4],flush=True)
    d=((P[:,None]-A[0][None])**2).sum(2); k=d.argmin(1); lo,hi=np.array(c['skip'],float); m=(d.min(1)<c['r']**2)&(k>0)&~((P>lo)&(P<hi)).all(1); v=P-A[0][k]
    Q=B[0][k]+sum((v*A[i][k]).sum(1)[:,None]*B[i][k] for i in (1,2,3)); P[m]=Q[m]; write(o,P)
    s=np.linspace(c.get('first',0)/A[4],1,c['bones']+1)*(N-1); pts=[B[0][int(round(x))].round(4).tolist() for x in s]
    for b in CFG['body_chains']:
        if b['prefix']==c['chain']: b['points']=pts
    print('FIT rebend verts',int(m.sum()),'points',pts,flush=True)
def pinch(o,c):
    P=world(o); f=np.ones(len(P)); q=np.array(c['center'],float)
    for p,n,w in c['half']: n=np.array(n,float); t=np.clip((P-np.array(p,float))@(n/np.linalg.norm(n))/w,0,1); f*=t*t*(3-2*t)
    write(o,q+(P-q)*(1-f[:,None]*(1-np.asarray(c['scale'])))); print('FIT pinch',o.name,'verts',int((f>.5).sum()),flush=True)
def hold(o,c):
    k=np.array([-1,1,1]) if o.name.endswith('.R') else np.ones(3)
    def frame(a,e): a=np.array(a,float); a/=np.linalg.norm(a); e=np.array(e,float); e-=a*(e@a); e/=np.linalg.norm(e); return np.stack([a,e,np.cross(a,e)],1)
    R=frame(c['dir'],c['edge_to'])@frame(c['axis'],c['edge']).T; write(o,(((world(o)*k-np.array(c['grip']))@R.T)+np.array(c['to']))*k); print('FIT hold',o.name,flush=True)
def thumb(o,c,k=None):
    if c.get('both') and k is None: thumb(o,c,np.array([-1,1,1])); k=np.ones(3)
    if k is None: k=np.array([-1,1,1]) if o.name.endswith('.R') else np.ones(3)
    P=world(o)*k; b=np.array(c['at'],float); d=Vector(c['dir']).normalized(); q=d.rotation_difference(Vector(c['to']).normalized()); s=(P-b)@np.array(d); m=(s>0)&(np.linalg.norm(P-b-s[:,None]*np.array(d),axis=1)<c['r']); I=Quaternion()
    for i in np.nonzero(m)[0]: P[i]=b+np.array(I.slerp(q,min(1,s[i]/c['blend']))@Vector(P[i]-b))
    write(o,P*k); print('FIT thumb',o.name,'verts',int(m.sum()),flush=True)
def split(o,c):
    import bmesh
    if 'half' in c:
        bm=bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world)
        for q,n in c['half']:
            F=bm.faces[:]
            if c.get('local'): F=[f for f in F if not any(all((v.co-Vector(p)).dot(Vector(m))<-1e-5 for v in f.verts) for p,m in c['half'])]
            bmesh.ops.bisect_plane(bm,geom=list({v for f in F for v in f.verts})+list({e for f in F for e in f.edges})+F,dist=1e-5,plane_co=q,plane_no=n)
        bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3]); bm.transform(o.matrix_world.inverted()); bm.to_mesh(o.data); bm.free(); o.data.update()
    P=world(o)
    if 'half' in c: I=np.all([(P-np.array(q,float))@np.array(n,float)>=-3e-5 for q,n in c['half']],0)
    elif 'box' in c: lo,hi=np.array(c['box']); I=((P>=lo)&(P<=hi)).all(1)
    elif 'sphere' in c: I=np.linalg.norm(P-np.array(c['sphere'][:3]),axis=1)<=c['sphere'][3]
    else: x,y,rx,ry,z0,z1=c['cyl']; I=(np.hypot((P[:,0]-x)/rx,(P[:,1]-y)/ry)<=1)&(P[:,2]>=z0)&(P[:,2]<=z1)
    n=o.copy(); n.data=o.data.copy(); n.name=c.get('part','dropped'); o.users_collection[0].objects.link(n)
    for ob,keep in ((o,False),(n,True)):
        bm=bmesh.new(); bm.from_mesh(ob.data); bm.verts.ensure_lookup_table(); uv=bm.loops.layers.uv.active; had={e for e in bm.edges if e.is_boundary}
        near=[f for f in bm.faces if all(I[v.index] for v in f.verts)!=keep]; bmesh.ops.delete(bm,geom=near,context='FACES'); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
        new=bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary and e not in had],sides=0)['faces']; nc=len(new)
        for f in new:
            u=next((k[uv].uv.copy() for l in f.loops for k in l.vert.link_loops if k.face not in new),None)      # one texel: a plain cap
            for l in f.loops: l[uv].uv=u or l[uv].uv
        if new: bmesh.ops.triangulate(bm,faces=new,ngon_method='EAR_CLIP')      # Unity drops crooked many-sided faces
        m=len(ob.data.polygons); bm.to_mesh(ob.data); k=len(bm.faces); b=sum(e.is_boundary for e in bm.edges); bm.free(); ob.data.update(); print('FIT split',ob.name,'faces',k,'of',m,'caps',nc,'open edges',b,flush=True)
    if c.get('drop'): bpy.data.objects.remove(n)
def carve(o,c):
    import bmesh
    bm=bmesh.new(); V=[bm.verts.new(p) for p in c['corners']]; bmesh.ops.convex_hull(bm,input=V); bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]); me=bpy.data.meshes.new('cutter'); bm.to_mesh(me); bm.free()
    k=bpy.data.objects.new('cutter',me); o.users_collection[0].objects.link(k); mark=bpy.data.materials.new('cutter'); me.materials.append(mark)
    P=world(o); near=int(np.linalg.norm(P-np.array(c['uv_at'],float),axis=1).argmin()); L=o.data.uv_layers.active.data; u=next(L[l.index].uv.copy() for l in o.data.loops if l.vertex_index==near); was=len(o.data.polygons)
    m=o.modifiers.new('carve','BOOLEAN'); m.object=k; m.operation='DIFFERENCE'; m.solver='EXACT'; m.use_self=True; m.material_mode='TRANSFER'; bpy.context.view_layer.update()
    n=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.remove(m); s=[i for i,x in enumerate(n.materials) if x==mark]; U=n.uv_layers.active.data; cut=0
    for f in n.polygons:
        if f.material_index in s:
            cut+=1; f.material_index=0; f.use_smooth=False
            for l in f.loop_indices: U[l].uv=u
    for i in reversed(s): n.materials.pop(index=i)
    old=o.data; o.data=n; bpy.data.objects.remove(k); bpy.data.meshes.remove(old); bpy.data.materials.remove(mark)
    bm=bmesh.new(); bm.from_mesh(n); bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3]); e=sum(x.is_boundary for x in bm.edges); bm.to_mesh(n); bm.free(); n.update(); print('FIT carve',o.name,'faces',was,'->',len(n.polygons),'walls',cut,'open edges',e,flush=True)
def mirror_patch(o,c):
    import bmesh
    P=world(o); ce,r=np.array(c['sphere'][:3]),c['sphere'][3]; B=tree(o); I=np.linalg.norm(P*[-1,1,1]-ce,axis=1)<r*1.25; n=o.copy(); n.data=o.data.copy(); o.users_collection[0].objects.link(n); bpy.context.view_layer.update()
    bm=bmesh.new(); bm.from_mesh(n.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm,geom=[f for f in bm.faces if not all(I[v.index] for v in f.verts)],context='FACES'); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bm.to_mesh(n.data); bm.free()
    Q=world(n)*[-1,1,1]; d=np.linalg.norm(Q-ce,axis=1); w=np.clip((d-r*.75)/(r*.35),0,1); w=w*w*(3-2*w); sink=.0015*np.clip((d-r*1.05)/(r*.15),-1,1)
    for i,q in enumerate(Q): h=B.find_nearest(Vector(q)); Q[i]=q*(1-w[i])+(np.array(h[0])-np.array(h[1])*sink[i])*w[i]
    write(n,Q); n.data.flip_normals(); k=len(Q); C=np.linalg.norm(P-ce,axis=1)<=r      # what is left inside the sphere is the plain cap of the cut
    bm=bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm,geom=[f for f in bm.faces if all(C[v.index] for v in f.verts)],context='FACES_ONLY'); bm.to_mesh(o.data); bm.free(); bpy.ops.object.select_all(action='DESELECT'); n.select_set(True); o.select_set(True); bpy.context.view_layer.objects.active=o; bpy.ops.object.join(); print('FIT mirror_patch',o.name,'verts',k,flush=True)
def shrink(o,c):
    T=tree(bpy.data.objects[c['near']]); P=world(o); N=np.array([v.normal for v in o.data.vertices]); k=0
    for i,p in enumerate(P):
        if 'side' in c and (p[0]>0)!=(c['side']=='L'): continue
        h=T.find_nearest(Vector(p),c['dist'])
        if h[0] is not None: P[i]=p-N[i]*c['by']*min(1,2*(1-h[3]/c['dist'])); k+=1
    write(o,P); print('FIT shrink',o.name,'verts',k,flush=True)
def loose(o,c):
    import bmesh
    bm=bmesh.new(); bm.from_mesh(o.data); seen=set(); bad=[]
    for v in bm.verts:
        if v in seen: continue
        st=[v]; isl=[]; seen.add(v)
        while st:
            a=st.pop(); isl.append(a)
            for e in a.link_edges:
                b=e.other_vert(a)
                if b not in seen: seen.add(b); st.append(b)
        if len(isl)<=c['max']: bad+=isl
    bmesh.ops.delete(bm,geom=bad,context='VERTS'); bm.to_mesh(o.data); bm.free(); o.data.update(); print('FIT loose',o.name,'verts removed',len(bad),flush=True)
def bow(o,c): P=world(o); P[:,0]+=c['by']*((P[:,2]-c['at'])/c['len'])**2; write(o,P); print('FIT bow',o.name,flush=True)
def string(o,c):
    a,b=(np.array(e,float) for e in c['ends']); n,k=16,6; r=c['r']; P=world(o); near=int(np.linalg.norm(P-np.array(c['like']),axis=1).argmin()); uv=next(o.data.uv_layers.active.data[l.index].uv.copy() for l in o.data.loops if l.vertex_index==near)
    d=(b-a)/np.linalg.norm(b-a); u=np.cross(d,[0,1,0]); u/=np.linalg.norm(u); w=np.cross(d,u); V=[tuple(a+(b-a)*i/n+r*(math.cos(2*math.pi*j/k)*u+math.sin(2*math.pi*j/k)*w)) for i in range(n+1) for j in range(k)]
    F=[(i*k+j,i*k+(j+1)%k,(i+1)*k+(j+1)%k,(i+1)*k+j) for i in range(n) for j in range(k)]+[tuple(range(k))[::-1],tuple(range(n*k,(n+1)*k))]
    m=bpy.data.meshes.new(c['part']); m.from_pydata(V,[],F); l=m.uv_layers.new(name=o.data.uv_layers.active.name)
    for q in l.data: q.uv=uv
    for f in m.polygons: f.use_smooth=True
    m.materials.append(o.data.materials[0]); s=bpy.data.objects.new(c['part'],m); o.users_collection[0].objects.link(s); bpy.context.view_layer.update(); print('FIT string',s.name,'length %.2f'%np.linalg.norm(b-a),flush=True)
def glove(o,c):
    P=world(o); K=np.array(c['pairs'],float); A,Bq=K[:,:2],K[:,2:]; phi=lambda r:np.where(r>0,r*r*np.log(np.maximum(r,1e-9)),0); n=len(A); one=lambda X:np.c_[np.ones(len(X)),X]
    L=np.zeros((n+3,n+3)); L[:n,:n]=phi(np.linalg.norm(A[:,None]-A[None],axis=2)); L[:n,n:]=one(A); L[n:,:n]=one(A).T; w=np.linalg.solve(L,np.r_[Bq,np.zeros((3,2))])
    U=P[:,[0,2]]; Q=phi(np.linalg.norm(U[:,None]-A[None],axis=2))@w[:n]+one(U)@w[n:]; t=(P[:,1]-(P[:,1].min()+P[:,1].max())/2)*c.get('thick',1); o.data.flip_normals()
    B=tree(bpy.data.objects[c['body']]); R=np.c_[Q,np.zeros(len(P))]; far=0
    for i,(x,y,_) in enumerate(R):     # ride at the hand's mid-height there
        zs=[h[0].z for h in (B.find_nearest(Vector((x,y,z))) for z in (c['z']+.03,c['z']-.03)) if h[0] is not None]; R[i,2]=np.mean(zs)+t[i]
    E=np.array([e.vertices for e in o.data.edges]); deg=np.bincount(E.ravel(),minlength=len(R))[:,None].clip(1); D=np.zeros_like(R)
    for i,p in enumerate(R):
        h=B.find_nearest(Vector(p)); nv=np.array(h[1]); s=(p-np.array(h[0]))@nv; g=c['gap']
        if s<g: D[i]=nv*(g-s)
        elif s>g*2.5: D[i]=-nv*(s-g*2.5)*.6
    for _ in range(3):
        q=np.zeros_like(D); np.add.at(q,E[:,0],D[E[:,1]]); np.add.at(q,E[:,1],D[E[:,0]]); D=.5*D+.5*q/deg
    R+=D
    for i,p in enumerate(R):
        h=B.find_nearest(Vector(p)); nv=np.array(h[1]); s=(p-np.array(h[0]))@nv
        if s<c['gap']: R[i]=p+nv*(c['gap']-s); far+=1
    write(o,R); print('FIT glove',o.name,'pushed out',far,'of',len(R),flush=True)
def stretch(o,c):
    P=world(o); i='xyz'.index(c['axis']); s=1 if c['by']>0 else -1; d=np.maximum((P[:,i]-c['from'])*s,0); d*=np.any([(P[:,2]>=a)&(P[:,2]<=b) for a,b in c.get('z',[[-9,99]])],0); P[:,i]+=c['by']*d/d.max(); write(o,P); print('FIT stretch',o.name,flush=True)
def join(o,c):
    t=bpy.data.objects[c['into']]; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); t.select_set(True); bpy.context.view_layer.objects.active=t; n=o.name; bpy.ops.object.join(); print('FIT join',n,'into',t.name,flush=True)
def lay(o,c):
    P=world(o); q=np.array(c['center'],float); ref=P.mean(0)-q; n=np.linalg.svd(P-P.mean(0),full_matrices=False)[2][2]; e1=ref-n*(ref@n); e1/=np.linalg.norm(e1); e2=np.cross(n,e1); th=np.arctan2((P-q)@e2,(P-q)@e1); m=20; ed=np.linspace(th.min(),th.max(),m+1)
    M=np.array([(lambda r:(r.min(0)+r.max(0))/2)(P[(th>=ed[k])&(th<=ed[k+1])]) for k in range(m)]); M[1:-1]=(M[:-2]+M[1:-1]*2+M[2:])/4; tm=(ed[1:]+ed[:-1])/2; S=np.concatenate([[0],np.cumsum(np.linalg.norm(np.diff(M,axis=0),axis=1))]); G=np.gradient(M,S,axis=0)
    it=lambda x,X,Y: np.stack([np.interp(x,X,Y[:,i]) for i in range(3)],1); unit=lambda v: v/np.linalg.norm(v,axis=-1,keepdims=True)
    C0,T=it(th,tm,M),unit(it(th,tm,G)); W=q-C0; W=unit(W-T*(W*T).sum(1)[:,None]); N=np.cross(T,W); d=P-C0; al=np.interp(th,tm,S)+(d*T).sum(1); u,v=(d*W).sum(1),(d*N).sum(1); lo,hi=al.min(),al.max(); L=hi-lo; al-=lo
    if (P[al.argmin()]-np.array(c['start']))@(P[al.argmin()]-np.array(c['start']))>(P[al.argmax()]-np.array(c['start']))@(P[al.argmax()]-np.array(c['start'])): al=L-al; v=-v
    a,b,da,db=[np.array(c[k],float) for k in('start','end','start_dir','end_dir')]; da,db=unit(da),unit(db); t=np.linspace(0,1,129)[:,None]; bez=lambda h:(1-t)**3*a+3*(1-t)**2*t*(a+da*h)+3*(1-t)*t*t*(b+db*h)+t**3*b; ln=lambda X:np.linalg.norm(np.diff(X,axis=0),axis=1).sum(); h0,h1=.02*L,1.5*L
    for _ in range(40):
        h=(h0+h1)/2
        if ln(bez(h))<L: h0=h
        else: h1=h
    X=bez(h0); s=np.concatenate([[0],np.cumsum(np.linalg.norm(np.diff(X,axis=0),axis=1))]); T=unit(np.gradient(X,s,axis=0)); w=np.array(c['start_wide'],float); F=[unit(w-T[0]*(w@T[0]))]
    for k in range(1,len(T)): F.append(np.array(Vector(T[k-1]).rotation_difference(Vector(T[k]))@Vector(F[-1])))
    F=np.array(F); w=np.array(c['end_wide'],float); tw=math.atan2(np.cross(F[-1],w)@T[-1],w@F[-1])*s/s[-1]; F=F*np.cos(tw)[:,None]+np.cross(T,F)*np.sin(tw)[:,None]
    To,Wo=unit(it(al,s,T)),unit(it(al,s,F)); k=np.clip(np.minimum(al,L-al)/c.get('taper',.15),0,1); k=k*k*(3-2*k); k=c.get('end_scale',1)*(1-k)+c.get('scale',1)*k
    write(o,it(al,s,X)+Wo*(u*k)[:,None]+np.cross(To,Wo)*(v*k)[:,None]); CFG['parts'][o.name]['points']=it(np.linspace(0,s[-1],11),s,X).round(3).tolist(); print('FIT lay',o.name,'length %.2f of %.2f'%(s[-1],L),'twist %.0f'%math.degrees(tw[-1]),flush=True)
def bellows(o,c):
    import bmesh
    q=np.array(c['uv_at'],float); M=o.matrix_world; f=min(o.data.polygons,key=lambda f:np.linalg.norm(np.array(M@f.center)-q)); uv=o.data.uv_layers.active.data; t=np.mean([uv[i].uv[:] for i in f.loop_indices],0)
    n=o.copy(); n.data=o.data.copy(); n.name=c['part']; o.users_collection[0].objects.link(n); n.matrix_world.identity(); bm=bmesh.new(); L=bm.loops.layers.uv.new(o.data.uv_layers.active.name); (x,y),(a,b),k,seg=c['center'],c['z'],c['ribs']*c.get('steps',6),c.get('seg',48); R=[]
    for i in range(k+1):
        s=i/k; r=c['r']+c['bulge']*math.sin(math.pi*s)-c['depth']*(.5+.5*math.cos(2*math.pi*c['ribs']*s)); R.append([bm.verts.new((x+r*math.cos(w),y+r*math.sin(w),a+(b-a)*s)) for w in np.linspace(0,2*math.pi,seg,endpoint=False)])
    for A,B in zip(R,R[1:]):
        for j in range(seg): bm.faces.new((A[j],A[(j+1)%seg],B[(j+1)%seg],B[j])).smooth=True
    bm.faces.new(R[0][::-1]); bm.faces.new(R[-1]); bmesh.ops.triangulate(bm,faces=bm.faces[:])
    for g in bm.faces:
        for l in g.loops: v=l.vert.co; w=math.atan2(v.y-y,v.x-x); l[L].uv=(t[0]+.001*abs(w)/math.pi,t[1]+.001*(v.z-a)/(b-a))      # a tiny patch, so that the tangents stay valid
    n.data.clear_geometry(); bm.to_mesh(n.data); m=len(bm.faces); bm.free(); n.data.update(); print('FIT bellows',n.name,'faces',m,'materials',[x.name for x in n.data.materials],'uv',t.round(3).tolist(),flush=True)
def ball(o,c):
    import bmesh
    from mathutils import Matrix
    q=np.array(c['uv_at'],float); M=o.matrix_world; f=min(o.data.polygons,key=lambda f:np.linalg.norm(np.array(M@f.center)-q)); uv=o.data.uv_layers.active.data; t=np.mean([uv[i].uv[:] for i in f.loop_indices],0)
    bm=bmesh.new(); bm.from_mesh(o.data); L=bm.loops.layers.uv.verify(); old=set(bm.faces); r=c['r']
    bmesh.ops.create_uvsphere(bm,u_segments=c.get('seg',16),v_segments=c.get('rings',10),radius=r,matrix=M.inverted()@Matrix.Translation(Vector(c['center'])))
    new=[g for g in bm.faces if g not in old]; new=bmesh.ops.triangulate(bm,faces=new)['faces']; ctr=M.inverted()@Vector(c['center'])
    for g in new:
        g.smooth=True
        for l in g.loops: d=(l.vert.co-ctr)/r; l[L].uv=(t[0]+.001*d.x,t[1]+.001*d.z)      # a tiny patch, so that the tangents stay valid
    bm.to_mesh(o.data); bm.free(); o.data.update(); print('FIT ball',o.name,'faces',len(new),'uv',t.round(3).tolist(),flush=True)
def decimate(o,c):
    o.data.calc_loop_triangles(); n=len(o.data.loop_triangles); bpy.context.view_layer.objects.active=o
    m=o.modifiers.new('Low','DECIMATE'); m.ratio=c['ratio']; m.use_collapse_triangulate=True
    while o.modifiers[0]!=m: bpy.ops.object.modifier_move_up(modifier=m.name)
    bpy.ops.object.modifier_apply(modifier=m.name); o.data.calc_loop_triangles(); print('FIT decimate',o.name,n,'->',len(o.data.loop_triangles),flush=True)
def texel(k):
    o=bpy.data.objects[k[0]]; q=np.array(k[1],float); M=o.matrix_world; f=min(o.data.polygons,key=lambda f:np.linalg.norm(np.array(M@f.center)-q)); uv=o.data.uv_layers.active.data; return np.mean([uv[i].uv[:] for i in f.loop_indices],0)
def tube(o,c):
    import bmesh
    unit=lambda v:v/np.linalg.norm(v,axis=-1,keepdims=True); a,b=np.array(c['start'],float),np.array(c['end'],float); da,db=unit(np.array(c['start_dir'],float)),unit(np.array(c['end_dir'],float)); t=np.linspace(0,1,257)[:,None]; Z=c['length']
    bez=lambda h:(1-t)**3*a+3*(1-t)**2*t*(a+da*h)+3*(1-t)*t*t*(b+db*h)+t**3*b; ln=lambda X:np.linalg.norm(np.diff(X,axis=0),axis=1).sum(); h0,h1=.02*Z,1.5*Z
    for _ in range(40):
        h=(h0+h1)/2
        if ln(bez(h))<Z: h0=h
        else: h1=h
    X=bez(h0); s=np.concatenate([[0],np.cumsum(np.linalg.norm(np.diff(X,axis=0),axis=1))]); it=lambda x,Y:np.stack([np.interp(x,s,Y[:,i]) for i in range(3)],1); n=int(round(s[-1]/c['pitch']))*4; w=np.linspace(0,s[-1],n+1); P=it(w,X); T=unit(np.gradient(P,w,axis=0))
    N=unit(np.cross(T[0],[.3,.2,1.])); D,G=texel(c['dark']),texel(c['glow']); lit=lambda k:any(u<=k/n<=v for u,v in c['glowing']); bm=bmesh.new(); L=bm.loops.layers.uv.new(o.data.uv_layers.active.name); seg=c.get('seg',14); R=[]
    for k in range(n+1):
        if k: N=np.array(Vector(T[k-1]).rotation_difference(Vector(T[k]))@Vector(N))
        r=c['r'] if lit(k) else c['r']+(c['rib'] if k%4 in(1,2) else 0); B=np.cross(T[k],N); R.append([bm.verts.new(P[k]+r*(math.cos(v)*N+math.sin(v)*B)) for v in np.linspace(0,2*math.pi,seg,endpoint=False)])
    def face(v,u,k):
        f=bm.faces.new(v); f.smooth=len(v)==4
        for i,l in enumerate(f.loops): l[L].uv=(u[0]+.0006*(i in(1,2)),u[1]+.0006*(i>1))
    for k in range(n):
        for j in range(seg): face((R[k][j],R[k][(j+1)%seg],R[k+1][(j+1)%seg],R[k+1][j]),G if lit(k) and lit(k+1) else D,k)
    face(R[0][::-1],D,0); face(R[-1],D,n); bmesh.ops.triangulate(bm,faces=bm.faces[:]); q=o.copy(); q.data=o.data.copy(); q.name=c['part']; o.users_collection[0].objects.link(q); q.matrix_world.identity(); q.data.clear_geometry(); bm.to_mesh(q.data); m=len(bm.faces); bm.free(); q.data.update()
    CFG['parts'][q.name]['points']=it(np.linspace(0,s[-1],11),X).round(3).tolist(); print('FIT tube',q.name,'faces',m,'length %.2f'%s[-1],flush=True)
def links(o,c):
    a=np.array(c['start'],float); d=np.array(c['dir'],float); d/=np.linalg.norm(d); s=np.array(c['side'],float); s-=d*(s@d); s/=np.linalg.norm(s); e=np.cross(d,s); p,r,n=c['pitch'],c['r'],c['n']; w=c['wide']/2-r; h=p/2+r-w; V,F,U=[],[],[]; m,k=16,6
    uvs=[texel([o.name,q]) for q in c['like']]
    for i in range(n):
        q,z=(s,e) if i%2 else (e,s); mid=a+d*p*(i+.5); b=len(V)
        for j in range(m):      # a stadium: two half circles, h apart from the middle
            t=2*math.pi*(j+.5)/m; out=d*math.cos(t)+q*math.sin(t); C=mid+out*w+d*h*(1 if math.cos(t)>0 else -1)
            V+=[tuple(C+r*(math.cos(f)*out+math.sin(f)*z)) for f in np.linspace(0,2*math.pi,k,endpoint=False)]
        for j in range(m):
            for f in range(k): F.append((b+j*k+f,b+j*k+(f+1)%k,b+(j+1)%m*k+(f+1)%k,b+(j+1)%m*k+f)); U.append(uvs[i%len(uvs)])
    me=bpy.data.meshes.new(c['part']); me.from_pydata(V,[],F); l=me.uv_layers.new(name=o.data.uv_layers.active.name)
    for f,u in zip(me.polygons,U):
        f.use_smooth=True
        for g,i in enumerate(f.loop_indices): l.data[i].uv=(u[0]+.0006*(g in(1,2)),u[1]+.0006*(g>1))
    import bmesh
    bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]); bmesh.ops.triangulate(bm,faces=bm.faces[:]); bm.to_mesh(me); bm.free()
    me.materials.append(o.data.materials[0]); x=bpy.data.objects.new(c['part'],me); o.users_collection[0].objects.link(x); bpy.context.view_layer.update(); CFG['parts'][x.name]['joints']=[(a+d*p*i).round(4).tolist() for i in range(n+1)]; print('FIT links',x.name,n,'faces',len(me.polygons),flush=True)
def array(o,c):
    a=np.array(c['at'],float); P=world(o)-a
    for name,deg in c['copies'].items():
        n=o.copy(); n.data=o.data.copy(); n.name=name; o.users_collection[0].objects.link(n); bpy.context.view_layer.update(); R=np.array(Quaternion(Vector(c['dir']).normalized(),math.radians(deg)).to_matrix()); write(n,P@R.T+a); print('FIT array',n.name,deg,flush=True)
CFG=None
def apply(C):
    global CFG; CFG=C
    bpy.context.view_layer.update()
    if 'offset' in C:
        for o in bpy.data.objects:
            if o.type=='MESH': write(o,world(o)+np.array(C['offset']))
    F={'peel':peel,'plug':plug,'carve':carve,'belt':belt,'tail_root':tail_root,'move':move,'tuck':tuck,'cut_inside':cut_inside,'over':over,'curl':curl,'fan':fan,'pinch':pinch,'rebend':rebend,'hold':hold,'split':split,'stretch':stretch,'loose':loose,'bow':bow,'string':string,'glove':glove,'mirror_patch':mirror_patch,'shrink':shrink,'follow':follow,'join':join,'thumb':thumb,'mirror':mirror,'lay':lay,'bellows':bellows,'ball':ball,'decimate':decimate,'tube':tube,'array':array,'links':links}
    for n,cs in C.get('fit',{}).items():
        for c in (cs if isinstance(cs,list) else [cs]): F[c['type']](bpy.data.objects[n.split('#')[0]],c)
