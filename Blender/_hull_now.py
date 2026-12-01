import sys, importlib, json
P = "/Users/ollituunanen/Documents/GitHub/Unity Sailing Physics Simulation/Blender"
for p in (P, P + "/_to_delete"):
    if p not in sys.path: sys.path.insert(0, p)
import _hull_lib; importlib.reload(_hull_lib)
import bpy
out = {}
for n in ("Hull1", "Hull1.001"):
    if n in bpy.data.objects:
        o = bpy.data.objects[n]
        try: out[n] = _hull_lib.report(o)
        except Exception as e: out[n] = str(e)
        out[n]["collections"] = [c.name for c in o.users_collection]
        out[n]["verts"] = len(o.data.vertices)
json.dump(out, open(P + "/_hull_now.json", "w"), indent=1)
print("now written")
