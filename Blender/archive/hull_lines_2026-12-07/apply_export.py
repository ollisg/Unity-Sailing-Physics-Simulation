# Applies the fitted hull reshape to Hull1 and exports the same objects as before. Args after --: blend_out fbx_out
import bpy, sys, json, math, numpy as np
import os; HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import hydro_lib as H
fit = json.load(open(os.path.join(HERE, "fit.json")))
a, bb, bs, c, m = fit["params"]; zw, bow, stern, T0, x0 = fit["zw"], fit["bow"], fit["stern"], fit["T0"], fit["x0"]
fbx = sys.argv[sys.argv.index("--")+1]
o = bpy.data.objects["Hull1"]; me = o.data
mw = np.array(o.matrix_world); mwi = np.linalg.inv(mw)
co = np.empty(len(me.vertices)*3); me.vertices.foreach_get("co", co); co = co.reshape(-1,3)
w0 = co @ mw[:3,:3].T + mw[:3,3]
t = np.clip((w0[:,1]-bow)/(stern-bow), -0.1, 1.1); d = np.clip((zw - w0[:,2])/T0, 0, 1)
s = np.clip((w0[:,2]-zw)/0.25, 0, 1); above = 1 - s*s*(3-2*s)
eb = np.clip(1 - t/0.45, 0, 1)**2; es = np.clip((t-0.55)/0.45, 0, 1)**2
mid = np.where((t > 0.2) & (t < 0.85), np.sin(math.pi*(t-0.2)/0.65)**2, 0.0); aft = np.clip((t-0.4)/0.6, 0, 1)**2
f = (1 + a*np.sin(math.pi*d)) * (1 - (bb*eb + bs*es)*above) * (1 + m*mid*above)
w = w0.copy(); w[:,0] = x0 + (w0[:,0]-x0)*f; w[:,2] = w0[:,2] + c*aft*d
me.vertices.foreach_set("co", ((w - mw[:3,3]) @ mwi[:3,:3].T).ravel()); me.update()
print("MOVED max", float(np.abs(w-w0).max()), "verts moved", int((np.abs(w-w0).max(1) > 1e-6).sum()))
g = H.bottoms(o); z = H.level_at(g[0], g[1], g[2], g[3], g[4], 0.16293); hy = H.hydro(g[0], g[1], g[2], g[3], g[4], z)
print("CHECK", {k: round(float(v),4) for k,v in H.coeffs(hy, True).items()})
bpy.ops.object.select_all(action='DESELECT')
for n in ['Boom', 'Cube', 'Cube.001', 'Hull1', 'Mast', 'MastCurve', 'Sail']: bpy.data.objects[n].select_set(True)
bpy.context.view_layer.objects.active = o
bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_NONE',
    use_space_transform=True, bake_space_transform=True, object_types={'CAMERA','MESH','EMPTY','LIGHT','ARMATURE','OTHER'},
    use_mesh_modifiers=True, mesh_smooth_type='OFF', add_leaf_bones=True, primary_bone_axis='Y', secondary_bone_axis='X',
    bake_anim=True, path_mode='AUTO', axis_forward='-Z', axis_up='Y')
bpy.ops.wm.save_mainfile()
print("EXPORTED", fbx)
