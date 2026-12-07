import numpy as np, os, sys, time, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import hydro as H, grade as G
d = np.load(os.path.join(HERE, "hull.npz")); W, T = d["w"], d["tri"]
T = T[W[T].min(axis=1)[:, 2] < 0.35]   # triangles that can reach the water (the rest add nothing below it)
sign = 1.0 if H.volume(W, T, 10.0)[0] > 0 else -1.0
# G of the whole boat in the hull frame: the test sees the boat float 0.781° bow up with G 0.430 m above B
p0 = -0.781; P = H.rot(W, p0); h = H.water_for(P, T, G.VBOAT, sign); _, cb = H.volume(P, T, h)
Gw = cb + np.array([0, 0, 0.430]); Gh = H.rot(Gw[None, :], -p0)[0]
np.save(os.path.join(HERE, "G_hull.npy"), Gh)
t0 = time.time(); out = G.grade(W, T, sign, Gh); print("seconds", round(time.time() - t0, 1))
for n, m, r, e in out: print(f"{'OUT ' if e > 1 else '    '}{e:5.2f}  {n:48s} {m:8.4f}  ref {r:8.4f}")
