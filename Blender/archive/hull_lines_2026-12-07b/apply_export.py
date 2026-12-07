# Applies the fitted reshape (fit.json) to Hull1, checks it, saves the .blend and exports the FBX as before.
# Args after --: fbx_out
import bpy, sys, json, numpy as np, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import deform as D, hydro as H, grade as G
fit = json.load(open(os.path.join(HERE, "fit.json")))
fbx = sys.argv[sys.argv.index("--") + 1]
o = bpy.data.objects["Hull1"]; me = o.data
mw = np.array(o.matrix_world); mwi = np.linalg.inv(mw)
co = np.empty(len(me.vertices)*3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
w0 = co @ mw[:3, :3].T + mw[:3, 3]
F = D.fields(w0, fit["zw"], fit["bow"], fit["stern"], fit["T0"], fit["x0"])
w = D.deform(w0, F, fit["params"])
me.vertices.foreach_set("co", ((w - mw[:3, 3]) @ mwi[:3, :3].T).ravel()); me.update()
moved = np.abs(w - w0).max(1)
print("MOVED max %.4f m, verts moved %d, highest moved vertex z %.3f (waterline %.3f)" % (moved.max(), int((moved > 1e-6).sum()), w0[moved > 1e-5, 2].max(), fit["zw"]))
me.calc_loop_triangles(); tri = np.empty(len(me.loop_triangles)*3, dtype=np.int64); me.loop_triangles.foreach_get("vertices", tri)
np.savez(os.path.join(HERE, "hull_after.npz"), w=w, tri=tri.reshape(-1, 3), mw=mw)
bpy.ops.object.select_all(action='DESELECT')
for n in ['Boom', 'Cube', 'Cube.001', 'Hull1', 'Mast', 'MastCurve', 'Sail']: bpy.data.objects[n].select_set(True)
bpy.context.view_layer.objects.active = o
bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_NONE',
    use_space_transform=True, bake_space_transform=True, object_types={'CAMERA','MESH','EMPTY','LIGHT','ARMATURE','OTHER'},
    use_mesh_modifiers=True, mesh_smooth_type='OFF', add_leaf_bones=True, primary_bone_axis='Y', secondary_bone_axis='X',
    bake_anim=True, path_mode='AUTO', axis_forward='-Z', axis_up='Y')
bpy.ops.wm.save_mainfile()
print("EXPORTED", fbx)
