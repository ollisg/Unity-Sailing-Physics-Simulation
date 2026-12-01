import sys, importlib, json
P = "/Users/ollituunanen/Documents/GitHub/Unity Sailing Physics Simulation/Blender"
for p in (P, P + "/_to_delete"):
    if p not in sys.path: sys.path.insert(0, p)
import _hull_lib; importlib.reload(_hull_lib)
import bpy, numpy as np, math
AMP = 0.06; T0, T1 = 0.35, 0.80          # peak widening and span (fraction of Lwl from bow)
obj = bpy.data.objects["Hull1"]
before = _hull_lib.report(obj)
bow, stern, zw = before["bow_y"], before["stern_y"], before["zw"]
me = obj.data
mw = np.array(obj.matrix_world); mwi = np.linalg.inv(mw)
co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
w = co @ mw[:3, :3].T + mw[:3, 3]
x0 = 0.5 * (w[:, 0].min() + w[:, 0].max())
t = (w[:, 1] - bow) / (stern - bow)
bump = np.where((t > T0) & (t < T1), np.sin(math.pi * (t - T0) / (T1 - T0)) ** 2, 0.0)
s = np.clip((w[:, 2] - (zw + 0.03)) / 0.12, 0, 1); wz = 1 - s * s * (3 - 2 * s)
f = 1 + AMP * bump * wz
w[:, 0] = x0 + (w[:, 0] - x0) * f
new = (w - mw[:3, 3]) @ mwi[:3, :3].T
me.vertices.foreach_set("co", new.ravel()); me.update()
after = _hull_lib.report(obj)
json.dump({"x0": float(x0), "AMP": AMP, "before": before, "after": after}, open(P + "/_hull_widen.json", "w"), indent=1)
print("widen done", after["bwl"], after["cb_pct_from_bow"])
