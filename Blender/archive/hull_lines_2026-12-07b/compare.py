# Imports two FBX files and compares every mesh object's world-space vertices. Args after --: old new
import bpy, sys, numpy as np
a, b = sys.argv[sys.argv.index("--")+1:][:2]
def load(p):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p)
    out = {}
    for o in bpy.data.objects:
        if o.type == 'MESH':
            out[o.name] = np.array([o.matrix_world @ v.co for v in o.data.vertices])
        else: out[o.name] = o.type
    return out
A, Bn = load(a), load(b)
print("NAMES same", sorted(A) == sorted(Bn), sorted(A))
for n in sorted(A):
    x, y = A[n], Bn.get(n)
    if isinstance(x, str): print("OBJ", n, x, y); continue
    if y is None or isinstance(y, str) or len(x) != len(y): print("DIFF", n, "shape", len(x), None if y is None else len(y)); continue
    print("MESH", n, len(x), "max move %.4f m" % float(np.abs(x-y).max()))
