"""fit_parts: small shape corrections applied to parts before rigging, from the "fit" section of rig_<Unit>.json (the game-ready .blend is not changed).
  {"type":"belt","body":..,"z":[lo,hi],"gap":m,"front_keep":f}   pull a loose ring onto the waist, angle by angle; front_keep = share of the front gap to keep (room for cloth)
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
def apply(C):
    bpy.context.view_layer.update()
    for n,c in C.get('fit',{}).items(): {'belt':belt,'tail_root':tail_root}[c['type']](bpy.data.objects[n],c)
