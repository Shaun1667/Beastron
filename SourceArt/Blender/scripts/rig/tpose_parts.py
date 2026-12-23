"""tpose_parts: turn a robot built with its arms hanging into a T-pose before the skeleton is made (Unity Humanoid needs one).
All values describe the LEFT side in the model as built; the right side is mirrored. Config "tpose":
  shoulder, elbow, wrist   joint positions (wrist = the end of the forearm)
  hand   {"parts":[...], "at": wrist point on the hand, "dir": wrist->fingers, "palm": palm normal, "out": m further along the arm}
  upper / fore             part names without side, moved with each segment
  right                    names among these that exist once and sit on the right arm
  held   {part: {"grip": point on the part, "axis": its long axis, "flat": its thin axis, "yaw": degrees from the arm towards the thumb, "roll": degrees, "shift":[x,y,z]}}; a part without .L/.R is held by the left hand only;
                           "to": point on the hand (as built) that the grip goes to
Writes the new UpperArm/LowerArm/Hand/HandTip into C['joints']."""
import bpy
from mathutils import Vector,Matrix,Quaternion
import math
def apply(C):
    T=C.get('tpose')
    if not T: return
    X=Vector((1,0,0)); pre=C['unit']+'_'; V=lambda k:Vector(k); S,E,W=V(T['shoulder']),V(T['elbow']),V(T['wrist']); H=T['hand']
    about=lambda p,q:Matrix.Translation(p)@q.to_matrix().to_4x4()@Matrix.Translation(-p)
    U=about(S,(E-S).rotation_difference(X)); E1=U@E; F=about(E1,(U@W-E1).rotation_difference(X))@U; W1=F@W
    d=V(H['dir']).normalized(); p=V(H['palm']); p=(p-d*p.dot(d)).normalized(); src=Matrix((d,p,d.cross(p))).transposed(); a=X; b=Vector((0,0,-1)); dst=Matrix((a,b,a.cross(b))).transposed()
    RH=dst@src.inverted(); HM=Matrix.Translation(W1+X*H.get('out',0))@RH.to_4x4()@Matrix.Translation(-V(H['at']))
    M={n:U for n in T['upper']}; M.update({n:F for n in T['fore']}); M.update({n:HM for n in H['parts']})
    for n,h in T.get('held',{}).items():
        g=V(h['grip']); ax=V(h['axis']).normalized(); fl=V(h['flat']); fl=(fl-ax*fl.dot(ax)).normalized(); src=Matrix((ax,fl,ax.cross(fl))).transposed(); y=math.radians(h.get('yaw',45)); a=Vector((math.cos(y),-math.sin(y),0)); b=Quaternion(a,math.radians(h.get('roll',0)))@Vector((0,0,1)); dst=Matrix((a,b,a.cross(b))).transposed()
        M[n]=Matrix.Translation(HM@V(h.get('to',h['grip']))+V(h.get('shift',(0,0,0))))@(dst@src.inverted()).to_4x4()@Matrix.Translation(-g)
    mir=Matrix.Diagonal((-1,1,1,1))
    for n,m in M.items():
        for s in('.L','.R') if pre+n+'.L' in bpy.data.objects else ('',):
            o=bpy.data.objects[pre+n+s]; mm=mir@m@mir if s=='.R' or n in T.get('right',[]) else m; w=o.matrix_world.copy(); o.data.transform(w.inverted()@mm@w); o.data.update()
    J=C['joints']; J['UpperArm']=list(S); J['LowerArm']=list(E1); J['Hand']=list(W1); J['HandTip']=list(W1+X*T.get('hand_length',.25))
    print('TPOSE arm',[round(v,3) for v in (*S,*E1,*W1)],flush=True)
