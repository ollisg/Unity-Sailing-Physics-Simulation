import sys, importlib
P = "/Users/ollituunanen/Documents/GitHub/Unity Sailing Physics Simulation/Blender"
if P not in sys.path: sys.path.insert(0, P)
import _hull_lib; importlib.reload(_hull_lib)
import bpy, json
out = {"Hull1": _hull_lib.report(bpy.data.objects["Hull1"])}
if "Backuphull" in bpy.data.objects:
    try: out["Backuphull"] = _hull_lib.report(bpy.data.objects["Backuphull"])
    except Exception as e: out["Backuphull"] = str(e)
try:
    pr = bpy.context.window_manager.operator_properties_last("export_scene.fbx")
    out["fbx_last_props"] = {k: (list(v) if hasattr(v, "__len__") and not isinstance(v, str) else v) for k, v in ((k, getattr(pr, k)) for k in pr.bl_rna.properties.keys() if k != "rna_type")} if pr else None
except Exception as e:
    out["fbx_last_props"] = "error: " + str(e)
data = open(P + "/../Assets/Graphics/Models/ILCA7.fbx", "rb").read()
out["fbx_names"] = {n: (n.encode() in data) for n in ["Hull1", "Backuphull", "Boom", "Mast", "Sail", "Cube", "Cube.001", "Empty", "Ref_Left", "Character"]}
json.dump(out, open(P + "/_hull_metrics.json", "w"), indent=1, default=str)
print("metrics written")
