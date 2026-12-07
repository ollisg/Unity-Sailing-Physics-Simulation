import numpy as np, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import hydro as H, grade as G, heel as K
Gh = np.load(os.path.join(HERE, "G_hull.npy"))
for f, unity in (("hull.npz", 176.2), ("hull_after.npz", 167.4)):
    d = np.load(os.path.join(HERE, f)); W, T = d["w"], d["tri"]; T = T[W[T].min(axis=1)[:, 2] < 0.35]
    sign = 1.0 if H.volume(W, T, 10.0)[0] > 0 else -1.0
    p = G.float_pitch(W, T, sign, Gh)
    print(f, "pitch", round(p, 3), "rm75", round(K.rm75(W, T, sign, Gh, p), 1), "unity", unity)
