import sys, importlib, json, numpy as np
P = "/Users/ollituunanen/Documents/GitHub/Unity Sailing Physics Simulation/Blender"
if P not in sys.path: sys.path.insert(0, P)
import _hull_lib; importlib.reload(_hull_lib)
import bpy
co0, tris = _hull_lib.hull_world(bpy.data.objects["Hull1"])
out = {}
for deg in (-1.0, -0.57, -0.3, 0.0, 0.3, 0.57, 1.0):     # deg > 0: bow (-Y) up
    phi = np.radians(-deg)
    c, s = np.cos(phi), np.sin(phi)
    co = co0.copy()
    co[:, 1] = co0[:, 1] * c - co0[:, 2] * s
    co[:, 2] = co0[:, 1] * s + co0[:, 2] * c
    zw = _hull_lib.float_level(co, tris)
    vol, cb, pts, _ = _hull_lib.below(co, tris, zw)
    y = pts[:, 1]; yb, ys = y.min(), y.max(); lwl = ys - yb
    out[str(deg)] = {"cb_pct_from_bow": round(100 * (cb[1] - yb) / lwl, 2), "lwl": round(float(lwl), 3), "bwl": round(float(pts[:, 0].max() - pts[:, 0].min()), 3)}
json.dump(out, open(P + "/_hull_pitch_check.json", "w"), indent=1)
print("pitch check written")
