# Low-poly copy of a rigged unit: every mesh is decimated, the skeleton, weights, UVs and the cloth colours stay.
import bpy, sys
a = sys.argv[sys.argv.index('--') + 1:]; ratio = float(a[0]); fbx = a[1]
before = after = 0
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
for o in meshes:
    o.data.calc_loop_triangles(); n = len(o.data.loop_triangles); before += n
    if n > 400:
        bpy.context.view_layer.objects.active = o
        m = o.modifiers.new('Low', 'DECIMATE'); m.ratio = max(ratio, 300 / n); m.use_collapse_triangulate = True
        while o.modifiers[0] != m: bpy.ops.object.modifier_move_up(modifier=m.name)
        bpy.ops.object.modifier_apply(modifier=m.name)
    o.data.calc_loop_triangles(); k = len(o.data.loop_triangles); after += k
    print('LOW', o.name, n, '->', k, 'groups', len(o.vertex_groups), 'colors', [c.name for c in o.data.color_attributes], 'mods', [x.type for x in o.modifiers], flush=True)
print('LOW total', before, '->', after, flush=True)
# as in rig_humanoid.py: Unity's Humanoid mapping wants its own bone names
for b in list(arm.data.bones):
    if b.name.endswith(('.L', '.R')): b.name = ('Left' if b.name.endswith('.L') else 'Right') + b.name[:-2]
bpy.ops.object.select_all(action='DESELECT')
for o in meshes + [arm]: o.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='OFF', use_tspace=False, add_leaf_bones=False, use_armature_deform_only=True, bake_anim=False, colors_type='LINEAR', object_types={'ARMATURE', 'MESH'})
print('LOW fbx written', flush=True)
