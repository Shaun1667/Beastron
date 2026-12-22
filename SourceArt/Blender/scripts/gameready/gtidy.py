"""gtidy: remove leftovers from a reduced part.
  islands:<key>:<max_faces>      delete loose pieces with at most max_faces faces from objects whose name contains key
  despike:<key>:<axis><sign>     press thin spikes that stick out of the end face of a round part back onto it
                                 (axis X/Y/Z = the part's long axis, sign = which end, e.g. Y- )
args: gr.blend(open) -- out.blend job [job...]"""
import bpy,bmesh,sys,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; outb=a[0]
for job in a[1:]:
    kind,key,val=job.split(':')
    for o in [o for o in bpy.data.objects if o.type=='MESH' and key in o.name]:
        me=o.data; mw=o.matrix_world; bm=bmesh.new(); bm.from_mesh(me); bm.transform(mw)
        if kind=='islands':
            left=set(bm.faces); kill=[]; n=0
            while left:
                f=left.pop(); st=[f]; c=[f]
                while st:
                    x=st.pop()
                    for e in x.edges:
                        for g in e.link_faces:
                            if g in left: left.discard(g); st.append(g); c.append(g)
                if len(c)<=int(val): kill+=c; n+=1
            if len(kill)<len(bm.faces)*.2: bmesh.ops.delete(bm,geom=kill,context='FACES'); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); print('TIDY',o.name,'removed',n,'loose pieces,',len(kill),'faces',flush=True)
            else: print('TIDY',o.name,'skipped: loose pieces are',len(kill),'of',len(bm.faces),'faces',flush=True)
        else:
            ax='XYZ'.index(val[0]); sg=-1.0 if val[1]=='-' else 1.0; oth=[i for i in range(3) if i!=ax]; bm.normal_update()
            V=np.array([v.co[:] for v in bm.verts]); c0=(V[:,oth].max(0)+V[:,oth].min(0))/2; h=V[:,ax]*sg; top=h.max(); zone=top-.25
            fc=np.array([f.calc_center_median()[:] for f in bm.faces]); fn=np.array([f.normal[:] for f in bm.faces]); fa=np.array([f.calc_area() for f in bm.faces])
            fr=np.hypot(*(fc[:,oth]-c0).T); fh=fc[:,ax]*sg; m=(fn[:,ax]*sg>.5)&(fh>zone); BW=.01; nb=int(fr.max()/BW)+2; prof=np.full(nb,-1e9)
            for b in range(nb):
                k=m&((fr/BW).astype(int)==b)
                if fa[k].sum()<1e-5: continue
                i=np.argsort(-fh[k]); cw=np.cumsum(fa[k][i])/fa[k].sum(); prof[b]=fh[k][i][np.searchsorted(cw,.15)]     # height reached by at least 15% of the outward-facing area
            for b in range(nb):      # empty rings take the nearest known ring
                if prof[b]<-1e8:
                    kn=[j for j in range(nb) if prof[j]>-1e8]; prof[b]=prof[min(kn,key=lambda j:abs(j-b))]
            p2=np.array([max(prof[max(0,b-1):b+2]) for b in range(nb)]); vr=np.hypot(*(V[:,oth]-c0).T); lim=p2[np.minimum((vr/BW).astype(int),nb-1)]; n=0
            bm.verts.ensure_lookup_table()
            for i in np.nonzero((h>lim+.008)&(h>zone))[0]: bm.verts[i].co[ax]=sg*(lim[i]+.001); n+=1
            bmesh.ops.dissolve_degenerate(bm,dist=1e-5,edges=bm.edges); print('TIDY',o.name,'pressed back',n,'spike vertices, max height %.1f mm'%((h-lim)[h>zone].max()*1e3),flush=True)
        bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3]); bm.transform(mw.inverted()); bm.normal_update(); bm.to_mesh(me); bm.free(); me.update()
print('TIDY total tris',sum(len(q.data.polygons) for q in bpy.data.objects if q.type=='MESH'),flush=True); bpy.ops.wm.save_as_mainfile(filepath=outb)
