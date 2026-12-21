"""gprep: weld each unique mesh, pre-reduce to 80k, record every instance. args: out.blend out.json"""
import bpy,sys,json,bmesh
out,oj=sys.argv[-2:]
G={}
for o in sorted([x for x in bpy.data.objects if x.type=='MESH'],key=lambda o:(o.matrix_world.determinant()<0,o.name)): G.setdefault(o.data.name,[]).append(o)
INST={}; keep=set()
for objs in G.values():
    o=objs[0]; me=o.data.copy(); lo=bpy.data.objects.new('LOW_'+o.name,me); bpy.context.scene.collection.objects.link(lo); lo.matrix_world=o.matrix_world
    bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-6); bm.to_mesh(me); bm.free()
    lo.data.name=lo.name; keep.add(lo); inv=o.matrix_world.inverted()
    INST[lo.name]=[[i.name,[list(r) for r in (i.matrix_world@inv)]] for i in objs]
    print('CHK prep',o.name,len(objs),len(lo.data.polygons),flush=True)
json.dump(INST,open(oj,'w')); bpy.data.libraries.write(out,keep)
