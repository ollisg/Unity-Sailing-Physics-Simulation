import numpy as np, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import hydro as H
d = np.load(os.path.join(HERE, "hull.npz")); W, T = d["w"], d["tri"]
V, _ = H.volume(W, T, 10.0); sign = 1.0 if V > 0 else -1.0
print("closed volume", sign*V)
for name, vol in [("150 L level", 0.150), ("160 L level", 0.160), ("170 L level", 0.170)]:
    r = H.measure(W, T, vol, 0.0, sign); print(name, {k: round(float(r[k]), 4) for k in ["Lwl", "Bwl", "Aw", "T", "S", "LCB", "LCF"]})
for name, L, dirn in [("bow-down", 3.455, 1), ("extreme bow-down", 3.379, 1), ("stern-down", 3.603, -1)]:
    p = H.pitch_for_lwl(W, T, 0.160, L, sign, dirn); r = H.measure(W, T, 0.160, p, sign)
    print(name, "pitch", round(p, 3), {k: round(float(r[k]), 4) for k in ["Lwl", "Bwl", "Aw", "T", "S", "LCB", "LCF"]})
