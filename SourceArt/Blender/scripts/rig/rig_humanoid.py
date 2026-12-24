"""rig_humanoid: build a Unity-Humanoid skeleton for a game-ready unit and bind its parts.
  body      skinned with automatic weights
  rigid     armour / weapons: every vertex follows one bone (weight 1)
  chain     tails and the like: `count` extra bones laid along the part's long axis, starting at the end nearest `bone`,
            weights blended along the chain -> driven in Unity by SpringChain
            optional "points": [...] a rough centre line for a part that curves back (hose); the bones then start at its first point
            "joints" (written by the fit "links"): a chain of separate links, each rigid on its own bone
  skin      garments that bend with the body (sleeves): weights copied from the nearest body surface; below `hips_below` only Hips.
            optional "cloth": [zones] frees parts of it: {"z":[pinned,free],"xmin":,"xmax":,"ymin":,"max":0..1}; "calm": {"r":m,"k":f} damps it near the body chain
  body_chain (top level) a tail that is part of the body mesh: {"prefix","bone","points":[...],"y":[none,full],"z":[none,full]}
            "also":{"x":..,"y":..,"z":..} = and everything inside these ramps too (a tail that curls round to the front), "r":[none,full] = only within this distance of the line of points
  body_chains (top level) several such chains (ears, a jaw of one bone): a list; each also takes "x":[none,full] and "half":[[point,normal,width],..] = only in front of these planes, fading in over `width`,
            and "island":{"seed":[x,y,z],"box":[[lo],[hi]]} = only the part of the surface that hangs together with the point nearest `seed` inside this box (a trunk close in front of the chest)
  hard_body (top level) {"bone","y":[none,full],"z":[none,full],"x":[none,full] (leaves the elbows out),"color":{"min":f,"x":m,"z":[lo,hi]}}: a shell that is part of the body mesh and must not bend follows one bone: everything behind
            the y ramp and above the z ramp, and the breast plate, told from the green skin by its texture colour (red over green, share of the brightness, above `min`)
  feathers (top level) {"y":[none,full],"x":[none,full],"z":[none,full],"elbow":[upper,lower]}: flight feathers behind the arms (see the fit "fan") follow only upper arm and forearm, changing over wide around the elbow so
            that they spread when it bends; clothes do not copy their weights
  wing      a bat-like wing, left and right part, see "wings"
  wings (top level) {"parts":"<Name>_Wing","bone","arm":[shoulder,elbow,wrist],"fingers":[[knuckle,tip],..],"edge":[[..],..]}: left-hand points as [x,z], the depth is taken from the mesh. Bones Wing, WingFore and
            WingF<k>a, WingF<k>b per finger; the skin between them follows the nearest ones, the inner edge follows Wing
  wing_arms (top level) true: the wings are the arms (wyvern): the arm bones are only there for the clips, the skin of the shoulder stumps follows the wing bones, the collarbones follow the chest
  string    a bowstring: its ends follow `bone`, its middle follows `mid` (see extra_bones), straight in between
  extra_bones (top level) {name: {"bone","head","tail"}}: a bone of its own for a held weapon, so Unity can turn it apart from the hand (UprightWeapon)
  cloth     follows one bone; vertex colour 'Cloth' red channel = how free the vertex is (0 pinned at the top edge, 1 fully free)
            -> read in Unity to fill Cloth.coefficients
            optional with "cloth" zones: "legs": {"share":f,"z":[none,full],"x":m} lets a loincloth's rest pose follow both thighs (changing over from right to left across -x..x)
  bend      a hard part that flexes in places (robot waist, toes): {"axis":"z","bones":[a,b,c],"at":[ab,bc],"width":m}, smooth change-over around each `at`
  cull (top level) [[parts],..]: groups of parts that never move against each other; their faces that can never be seen are deleted (track_belt.cull)
  no "body": a robot made of separate parts only; "tpose": see tpose_parts.py
args: <unit>_GR.blend(open) -- rig_<Unit>.json out.blend [out.fbx]"""
import bpy,sys,os,json,math,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import fit_parts,tpose_parts
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; C=json.load(open(a[0],encoding='utf8')); outb=a[1]; fbx=a[2] if len(a)>2 else None; 
fit_parts.apply(C); tpose_parts.apply(C);
for g in C.get('cull',[]): __import__('track_belt').cull(g,[o.name for o in bpy.data.objects if o.type=='MESH' and o.name not in g],[])
J={k:Vector(v) for k,v in C['joints'].items()}
mir=lambda v: Vector((-v.x,v.y,v.z))
ad=bpy.data.armatures.new('Armature'); ar=bpy.data.objects.new(C['unit']+'_Rig',ad); bpy.context.scene.collection.objects.link(ar); bpy.context.view_layer.objects.active=ar; bpy.ops.object.mode_set(mode='EDIT')
def bone(n,par,h,t,con=False):
    b=ad.edit_bones.new(n); b.head=h; b.tail=t; b.parent=ad.edit_bones[par] if par else None; b.use_connect=con; return b
bone('Hips',None,J['Hips'],J['Spine']); bone('Spine','Hips',J['Spine'],J['Chest'],True); bone('Chest','Spine',J['Chest'],J['UpperChest'],True); bone('UpperChest','Chest',J['UpperChest'],J['Neck'],True)
bone('Neck','UpperChest',J['Neck'],J['Head'],True); bone('Head','Neck',J['Head'],J['HeadTop'],True)
for s,f in (('.L',lambda v:v),('.R',mir)):
    bone('Shoulder'+s,'UpperChest',f(J['Shoulder']),f(J['UpperArm'])); bone('UpperArm'+s,'Shoulder'+s,f(J['UpperArm']),f(J['LowerArm']),True); bone('LowerArm'+s,'UpperArm'+s,f(J['LowerArm']),f(J['Hand']),True); bone('Hand'+s,'LowerArm'+s,f(J['Hand']),f(J['HandTip']),True)
    bone('UpperLeg'+s,'Hips',f(J['UpperLeg']),f(J['LowerLeg'])); bone('LowerLeg'+s,'UpperLeg'+s,f(J['LowerLeg']),f(J['Foot']),True); bone('Foot'+s,'LowerLeg'+s,f(J['Foot']),f(J['Toes']),True); bone('Toes'+s,'Foot'+s,f(J['Toes']),f(J['ToesTip']),True)
chains={}
def along(P,L):     # position along a line of points, in segments, and distance to it
    best=np.full(len(P),1e9); pos=np.zeros(len(P))
    for k in range(len(L)-1):
        a,b=L[k],L[k+1]; u=np.clip((P-a)@(b-a)/((b-a)@(b-a)),0,1); d=np.linalg.norm(P-a-u[:,None]*(b-a),axis=1); m=d<best; best[m]=d[m]; pos[m]=k+u[m]
    return pos,best
for name,p in C['parts'].items():       # chain bones follow the part's centre line
    if p['mode']!='chain': continue
    o=bpy.data.objects[name]; P=np.array([o.matrix_world@v.co for v in o.data.vertices]); c=P.mean(0); ax=np.linalg.svd(P-c,full_matrices=False)[2][0]; t=(P-c)@ax
    par=np.array(ad.edit_bones[p['bone']].head); n=p.get('count',3); pre=p.get('prefix',name.split('_')[-1])
    if 'joints' in p: js=p['joints']; n=len(js)-1; t=(np.arange(len(P))//(len(P)//n)+.5)/n
    elif 'points' in p:
        L=np.array(p['points'],float)
        for _ in range(4):      # settle the line into the middle of the part, evenly divided
            cum=np.concatenate([[0],np.cumsum(np.linalg.norm(np.diff(L,axis=0),axis=1))]); L=np.stack([np.interp(np.linspace(0,cum[-1],2*n+1),cum,L[:,i]) for i in range(3)],1)
            u,_d=along(P,L); u=u/(2*n); w=np.exp(-((u[:,None]-np.linspace(0,1,2*n+1))/.04)**2); M=(w.T@P)/w.sum(0)[:,None]; M[0],M[-1]=L[0],L[-1]; L=M
        u,_d=along(P,L); t=u/(2*n); js=list(L[::2])
        print('RIG hose line',name,'length %.2f'%np.linalg.norm(np.diff(L,axis=0),axis=1).sum(),'radius %.3f'%np.median(_d),flush=True)
    else:
        if np.linalg.norm(P[t.argmin()]-par)>np.linalg.norm(P[t.argmax()]-par): t=-t
        t=(t-t.min())/(t.max()-t.min()); js=[P[np.abs(t-k/n)<=.06].mean(0) for k in range(n+1)]
    for k in range(n): bone(f'{pre}{k+1}',p['bone'] if k==0 else f'{pre}{k}',Vector(js[k]),Vector(js[k+1]),k>0).use_deform=False
    chains[name]=(pre,n,t)
BC=C.get('body_chain'); chains_b=C.get('body_chains',[BC] if BC else [])
for BC in chains_b:
    for k in range(len(BC['points'])-1): bone(f"{BC['prefix']}{k+1}",BC['bone'] if k==0 else f"{BC['prefix']}{k}",Vector(BC['points'][k]),Vector(BC['points'][k+1]),k>0).use_deform=False
wing=C.get('wings'); wsegs={}
if wing:
    for s,sg in (('.L',1),('.R',-1)):
        o=bpy.data.objects[wing['parts']+s]; P=np.array([o.matrix_world@v.co for v in o.data.vertices])
        def at(q):
            d=np.hypot(P[:,0]-sg*q[0],P[:,2]-q[1]); k=d<max(.05,d.min()+.02); return Vector((sg*q[0],float(P[k,1].mean()),q[1]))
        A=[at(q) for q in wing['arm']]; seg=[]
        for n,h,t,par in (('Wing',A[0],A[1],wing['bone']),('WingFore',A[1],A[2],'Wing'+s)): bone(n+s,par,h,t).use_deform=False; seg.append((n+s,h,t))
        for k,f in enumerate(wing['fingers']):
            a1,b1=at(f[0]),at(f[1])
            for n,h,t,par in ((f'WingF{k+1}a',A[2],a1,'WingFore'+s),(f'WingF{k+1}b',a1,b1,f'WingF{k+1}a'+s)): bone(n+s,par,h,t).use_deform=False; seg.append((n+s,h,t))
        E=[at(q) for q in wing['edge']]; seg+=[('Wing'+s,a,b) for a,b in zip(E,E[1:])]; wsegs[o.name]=seg
for n,e in C.get('extra_bones',{}).items(): bone(n,e['bone'],Vector(e['head']),Vector(e['tail'])).use_deform=False
for b in ad.edit_bones: b.roll=0
bpy.ops.object.mode_set(mode='OBJECT')
def sel(objs,act):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active=act
from mathutils.kdtree import KDTree
smooth=lambda x,a,b:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
if 'body' in C:
    body=bpy.data.objects[C['body']]; sel([body,ar],ar); bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    W=np.zeros(len(body.data.vertices))
    for v in body.data.vertices: W[v.index]=sum(g.weight for g in v.groups)
    for n in C.get('extra_bones',{}): ad.bones[n].use_deform=True
    for pre,n,t in chains.values():
        for k in range(n): ad.bones[f'{pre}{k+1}'].use_deform=True
    print('RIG body verts',len(W),'unweighted',int((W<1e-4).sum()),'groups',len(body.vertex_groups),flush=True)
    if (W<1e-4).any():      # automatic weights can miss loose pieces: give them the nearest bone
        hb={b.name:(ar.matrix_world@b.head_local,ar.matrix_world@b.tail_local) for b in ad.bones if b.name in body.vertex_groups}
        for i in np.nonzero(W<1e-4)[0]:
            p=body.matrix_world@body.data.vertices[i].co; best=min(hb,key=lambda n:((p-hb[n][0]).length+(p-hb[n][1]).length)); body.vertex_groups[best].add([int(i)],1.0,'REPLACE')
    BP=np.array([body.matrix_world@v.co for v in body.data.vertices]); names=[g.name for g in body.vertex_groups]; BW=np.zeros((len(BP),len(names)))
    for v in body.data.vertices:
        for g in v.groups: BW[v.index,g.group]=g.weight
    BW/=BW.sum(1,keepdims=True)
    plume=np.zeros(len(BP))
    if 'feathers' in C:
        c=C['feathers']; x=np.abs(BP[:,0]); plume=smooth(BP[:,1],*c['y'])*smooth(x,*c['x'])*smooth(BP[:,2],*c['z']); e=smooth(x,*c['elbow']); t=np.zeros_like(BW); ix=np.arange(len(BP)); L=BP[:,0]>0
        for sd,m in (('.L',L),('.R',~L)): t[m,names.index('UpperArm'+sd)]=1-e[m]; t[m,names.index('LowerArm'+sd)]=e[m]
        BW=BW*(1-plume[:,None])+t*plume[:,None]; print('RIG feathers verts',int((plume>.5).sum()),flush=True)
        for g in body.vertex_groups:
            g.remove(list(range(len(BP))))
            for i in np.nonzero(BW[:,g.index]>1e-3)[0]: g.add([int(i)],float(BW[i,g.index]),'REPLACE')
    if 'hard_body' in C:
        c=C['hard_body']; f=smooth(BP[:,1],*c['y'])*smooth(BP[:,2],*c['z'])*smooth(np.abs(BP[:,0]),*c.get('x',[1e9,1e8])); E=np.array([e.vertices for e in body.data.edges]); deg=np.bincount(E.ravel(),minlength=len(BP)).clip(1)
        def blur(q,n):
            for _ in range(n): t=np.zeros(len(q)); np.add.at(t,E[:,0],q[E[:,1]]); np.add.at(t,E[:,1],q[E[:,0]]); q=.5*q+.5*t/deg
            return q
        if 'color' in c:
            k=c['color']; im=[n.image for m in body.data.materials for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and 'color' in n.image.name.lower()][0]; tw,th=im.size; px=np.empty(tw*th*4,np.float32); im.pixels.foreach_get(px); px=px.reshape(th,tw,4)
            uv=np.empty(len(body.data.loops)*2); body.data.uv_layers.active.data.foreach_get('uv',uv); uv=uv.reshape(-1,2); vi=np.empty(len(body.data.loops),int); body.data.loops.foreach_get('vertex_index',vi)
            q=px[(uv[:,1]%1*th).astype(int)%th,(uv[:,0]%1*tw).astype(int)%tw,:3]; q=(q[:,0]-q[:,1])/(q.max(1)+1e-6); red=np.zeros(len(BP)); np.add.at(red,vi,q); red/=np.bincount(vi,minlength=len(BP)).clip(1)
            p=(blur(red,2)>k['min'])&(np.abs(BP[:,0])<k['x'])&(BP[:,2]>k['z'][0])&(BP[:,2]<k['z'][1]); p=blur(p.astype(float),6)>.5; print('RIG breast plate verts',int(p.sum()),flush=True); f=np.maximum(f,p)
        f=np.maximum(f,blur(f,3))[:,None]; one=np.zeros(len(names)); one[names.index(c['bone'])]=1; BW=BW*(1-f)+one*f; print('RIG hard body verts',int((f>.99).sum()),flush=True)
        for g in body.vertex_groups:
            g.remove(list(range(len(BP))))
            for i in np.nonzero(BW[:,g.index]>1e-3)[0]: g.add([int(i)],float(BW[i,g.index]),'REPLACE')
    def polyline(P,pts):    # distance to a polyline and position along it, in bones
        best=np.full(len(P),1e9); pos=np.zeros(len(P))
        for k in range(len(pts)-1):
            a,b=np.array(pts[k]),np.array(pts[k+1]); u=np.clip((P-a)@(b-a)/((b-a)@(b-a)),0,1); d=np.linalg.norm(P-a-u[:,None]*(b-a),axis=1); m=d<best; best[m]=d[m]; pos[m]=k+u[m]
        return best,pos
    if C.get('wing_arms'):
        for s in ('.L','.R'):
            for n,t in ((x+s,'Wing'+s) for x in ('UpperArm','LowerArm','Hand')):
                if t not in names: names.append(t); BW=np.concatenate([BW,np.zeros((len(BP),1))],1); body.vertex_groups.new(name=t)
                BW[:,names.index(t)]+=BW[:,names.index(n)]; BW[:,names.index(n)]=0
            BW[:,names.index('UpperChest')]+=BW[:,names.index('Shoulder'+s)]; BW[:,names.index('Shoulder'+s)]=0
        for g in body.vertex_groups:
            g.remove(list(range(len(BP))))
            for i in np.nonzero(BW[:,names.index(g.name)]>1e-3)[0]: g.add([int(i)],float(BW[i,names.index(g.name)]),'REPLACE')
        print('RIG wing arms, stump verts',int((BW[:,names.index('Wing.L')]>.5).sum()),flush=True)
    keep=plume<.05; full,allg=BW,names      # garments keep copying BW, the weights without the chains
    for c in chains_b:
        n=len(c['points'])-1; f=np.ones(len(BP))
        for i,ax in enumerate('xyz'):
            if ax in c: f*=smooth(BP[:,i],*c[ax])
        if 'also' in c:
            g=np.ones(len(BP))
            for i,ax in enumerate('xyz'):
                if ax in c['also']: g*=smooth(BP[:,i],*c['also'][ax])
            f=np.maximum(f,g)
        if 'r' in c: f*=smooth(polyline(BP,c['points'])[0],*c['r'])
        for q,m,wd in c.get('half',[]): m=np.array(m,float); f*=smooth((BP-np.array(q,float))@(m/np.linalg.norm(m)),-wd/2,wd/2)
        if 'island' in c:
            lo,hi=np.array(c['island']['box'],float); inb=((BP>=lo)&(BP<=hi)).all(1); link=[[] for _ in BP]
            for e in body.data.edges:
                a,b=e.vertices
                if inb[a] and inb[b]: link[a].append(b); link[b].append(a)
            s=np.nonzero(inb)[0]; s=int(s[np.linalg.norm(BP[s]-np.array(c['island']['seed'],float),axis=1).argmin()]); got={s}; q=[s]
            while q:
                for b in link[q.pop()]:
                    if b not in got: got.add(b); q.append(b)
            g=np.array(sorted(got)); f*=np.isin(np.arange(len(BP)),g); print('RIG island',c['prefix'],len(g),'verts',BP[g].min(0).round(2).tolist(),BP[g].max(0).round(2).tolist(),flush=True)
        d,t=polyline(BP,c['points']); t=t-.5; tw=np.zeros((len(BP),n)); i0=np.clip(np.floor(t),0,n-1).astype(int); i1=np.clip(np.floor(t)+1,0,n-1).astype(int); w=np.clip(t-np.floor(t),0,1); ix=np.arange(len(BP))
        np.add.at(tw,(ix,i0),1-w); np.add.at(tw,(ix,i1),w); new=[f"{c['prefix']}{k+1}" for k in range(n)]
        for nm in new: ad.bones[nm].use_deform=True; body.vertex_groups.new(name=nm)
        for g in body.vertex_groups: g.remove(list(range(len(BP))))
        full=np.concatenate([full*(1-f[:,None]),tw*f[:,None]],1); allg=allg+new
        for j,nm in enumerate(allg):
            g=body.vertex_groups[nm]
            for i in np.nonzero(full[:,j]>1e-3)[0]: g.add([int(i)],float(full[i,j]),'REPLACE')
        print('RIG body chain',c['prefix'],n,'bones, verts',int((f>.5).sum()),flush=True)
        keep&=f<.05
    kd=KDTree(int(keep.sum()))
    for i in np.nonzero(keep)[0]: kd.insert(BP[i],int(i))
    kd.balance()
for b in ad.bones: b.use_deform=True
def skin(o,p):
    P=np.array([o.matrix_world@v.co for v in o.data.vertices]); w=np.zeros((len(P),len(names)))
    for i,q in enumerate(P):
        for co,j,d in kd.find_n(q,8): w[i]+=BW[j]/(d+.01)
    w/=w.sum(1,keepdims=True); E=np.array([e.vertices for e in o.data.edges]); deg=np.bincount(E.ravel(),minlength=len(P))[:,None].clip(1)
    if 'hips_below' in p:
        a,b=p['hips_below']; f=smooth(P[:,2],a,b)[:,None]; hp=np.zeros(len(names)); hp[names.index('Hips')]=1; w=w*f+hp*(1-f)
    for _ in range(p.get('smooth',12)):
        q=np.zeros_like(w); np.add.at(q,E[:,0],w[E[:,1]]); np.add.at(q,E[:,1],w[E[:,0]]); w=.5*w+.5*np.where(np.bincount(E.ravel(),minlength=len(P))[:,None]>0,q/deg,w)
    top=np.sort(w,1)[:,-4][:,None]; w=np.where(w>=top,w,0); w/=w.sum(1,keepdims=True)
    for j,nm in enumerate(names):
        ii=np.nonzero(w[:,j]>1e-3)[0]
        if len(ii):
            g=o.vertex_groups.new(name=nm)
            for i in ii: g.add([int(i)],float(w[i,j]),'REPLACE')
    print('RIG skin',o.name,'verts',len(P),flush=True)
def zones(o,p):
    P=np.array([o.matrix_world@v.co for v in o.data.vertices]); free=np.zeros(len(P))
    for z in p['cloth']:
        f=np.clip((P[:,2]-z['z'][0])/(z['z'][1]-z['z'][0]),0,1)**.8*z.get('max',1); x=np.abs(P[:,0]); f[(x<z.get('xmin',0))|(x>z.get('xmax',9))|(P[:,1]<z.get('ymin',-9))]=0; free=np.maximum(free,f)
    if 'calm' in p and BC: d,_=polyline(P,BC['points']); free*=p['calm']['k']+(1-p['calm']['k'])*smooth(d,p['calm']['r']*.5,p['calm']['r'])
    ca=o.data.color_attributes.new('Cloth','FLOAT_COLOR','POINT')
    for i,f in enumerate(free): ca.data[i].color=(f,0,0,1)
    print('RIG cloth zones',o.name,'pinned',int((free==0).sum()),'of',len(free),flush=True)
def legs(o,p):
    P=np.array([o.matrix_world@v.co for v in o.data.vertices]); c=p['legs']; f=c['share']*(1-smooth(P[:,2],c['z'][1],c['z'][0])); l=smooth(P[:,0],-c['x'],c['x'])
    for n,w in ((p['bone'],1-f),('UpperLeg.L',f*l),('UpperLeg.R',f*(1-l))):
        g=o.vertex_groups.new(name=n)
        for i in np.nonzero(w>1e-3)[0]: g.add([int(i)],float(w[i]),'REPLACE')
    print('RIG legs',o.name,'share %.2f'%c['share'],flush=True)
bpy.ops.object.select_all(action='DESELECT')
for name,p in C['parts'].items():
    o=bpy.data.objects[name]; mw=o.matrix_world.copy(); o.parent=ar; o.matrix_world=mw
    for g in list(o.vertex_groups): o.vertex_groups.remove(g)
    m=o.modifiers.new('Armature','ARMATURE'); m.object=ar; o['rig_mode']=p['mode']
    if p['mode'] in('skin','cloth') and 'cloth' in p:
        zones(o,p)
        if p['mode']=='cloth' and 'legs' in p: legs(o,p)
        elif p['mode']=='cloth': o.vertex_groups.new(name=p['bone']).add(list(range(len(o.data.vertices))),1.0,'REPLACE')
    if p['mode']=='skin': skin(o,p)
    if p['mode']=='wing':
        P=np.array([mw@v.co for v in o.data.vertices]); seg=wsegs[name]; nm=list(dict.fromkeys(x[0] for x in seg)); w=np.zeros((len(P),len(nm))); ed=np.array([e.vertices for e in o.data.edges]); deg=np.bincount(ed.ravel(),minlength=len(P))[:,None].clip(1)
        for n,a0,b0 in seg: d,_=polyline(P,[a0,b0]); j=nm.index(n); w[:,j]=np.maximum(w[:,j],1/(d+.012)**4)
        w/=w.sum(1,keepdims=True)
        for _ in range(p.get('smooth',6)): q=np.zeros_like(w); np.add.at(q,ed[:,0],w[ed[:,1]]); np.add.at(q,ed[:,1],w[ed[:,0]]); w=.5*w+.5*q/deg
        top=np.sort(w,1)[:,-4][:,None]; w=np.where(w>=top,w,0); w/=w.sum(1,keepdims=True)
        for j,n in enumerate(nm):
            g=o.vertex_groups.new(name=n)
            for i in np.nonzero(w[:,j]>1e-3)[0]: g.add([int(i)],float(w[i,j]),'REPLACE')
        print('RIG wing',name,len(nm),'bones',flush=True); continue
    if p['mode']=='skin' or 'cloth' in p: continue
    if p['mode']=='bend':
        x=np.array([(mw@v.co)['xyz'.index(p['axis'])] for v in o.data.vertices]); wd=p.get('width',.06)/2; sg=p.get('sign',1); step=[smooth(sg*x,sg*c-wd,sg*c+wd) for c in p['at']]; st=[np.ones(len(x))]+step+[np.zeros(len(x))]
        for k,bn in enumerate(p['bones']):
            g=o.vertex_groups.new(name=bn); w=st[k]-st[k+1]
            for i in np.nonzero(w>1e-3)[0]: g.add([int(i)],float(w[i]),'REPLACE')
        print('RIG bend',name,p['bones'],flush=True); continue
    if p['mode']=='string':
        q=np.array([mw@v.co for v in o.data.vertices]); i=int(np.ptp(q,0).argmax()); t=np.abs((q[:,i]-q[:,i].min())/np.ptp(q[:,i])*2-1)
        for bn,w in ((p['bone'],t),(p['mid'],1-t)):
            g=o.vertex_groups.new(name=bn)
            for k in np.nonzero(w>1e-3)[0]: g.add([int(k)],float(w[k]),'REPLACE')
        print('RIG string',name,p['bone'],p['mid'],flush=True); continue
    if p['mode']=='chain':
        pre,n,t=chains[name]; gs=[o.vertex_groups.new(name=f'{pre}{k+1}') for k in range(n)]
        for i,f in enumerate(t*n-.5):
            a0=int(np.clip(math.floor(f),0,n-1)); a1=int(np.clip(math.floor(f)+1,0,n-1)); w=float(np.clip(f-math.floor(f),0,1))
            if a0==a1: gs[a0].add([i],1.0,'REPLACE')
            else: gs[a0].add([i],1-w,'REPLACE'); gs[a1].add([i],w,'REPLACE')
        print('RIG chain',name,'->',p['bone'],n,'bones',flush=True); continue
    o.vertex_groups.new(name=p['bone']).add(list(range(len(o.data.vertices))),1.0,'REPLACE')
    if p['mode']=='cloth':
        z=np.array([(mw@v.co).z for v in o.data.vertices]); top=z.max(); h=top-z.min(); pin=p.get('pin',.1)*h; free=np.clip((top-pin-z)/(h-pin),0,1)**.8
        ca=o.data.color_attributes.new('Cloth','FLOAT_COLOR','POINT')
        for i,f in enumerate(free): ca.data[i].color=(f,0,0,1)
        print('RIG cloth',name,'verts',len(z),'pinned',int((free==0).sum()),'height %.2f'%h,flush=True)
    else: print('RIG rigid',name,'->',p['bone'],flush=True)
left=[o.name for o in bpy.data.objects if o.type=='MESH' and o.parent!=ar]; print('RIG unbound objects',left,flush=True)
bpy.ops.wm.save_as_mainfile(filepath=outb)
if fbx:
    # Unity's Humanoid auto-mapping wants its own bone names; the .blend keeps Blender's .L/.R names
    for b in list(ad.bones):
        if b.name.endswith(('.L','.R')): b.name=('Left' if b.name.endswith('.L') else 'Right')+b.name[:-2]
    sel([ar]+[o for o in bpy.data.objects if o.type=='MESH' and o.parent==ar],ar)
    bpy.ops.export_scene.fbx(filepath=fbx,use_selection=True,apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,mesh_smooth_type='OFF',use_tspace=False,add_leaf_bones=False,use_armature_deform_only=True,bake_anim=False,colors_type='LINEAR',object_types={'ARMATURE','MESH'})
    print('RIG fbx written',flush=True)
