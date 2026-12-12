"""Half-hull STL for OpenFOAM from the Delft Sysser 1 hull (Assets/Graphics/Models/DSYHS/Sysser01.obj, from
tools/dsyhs_hull.py: closed, flat deck, Unity axes, model scale, origin on the waterline at mid length).
Run with Blender's Python (numpy):
    python3.13 -B tools/openfoam/make_delft_stl.py Sysser01.obj out.stl SCALE SINK_MM TRIM_DEG [YAW_DEG [full]]
Flow along +x, bow at the low end, z up from the waterline. SCALE 6.25 gives the 10 m boat. The pose sinks the hull
SINK_MM and turns it bow up TRIM_DEG about the centre of buoyancy (0.03664 m x SCALE aft of mid length); it is cut at
y = 0 (half model). With YAW_DEG the hull is also turned about the vertical axis through mid length (the flow then meets it
at that angle: a drift test), and with `full` it is kept whole (no cut, for a case without the symmetry plane)."""
import os, sys, math, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import panel_wave as pw
src, dst, scale, sink_mm, trim_deg = sys.argv[1], sys.argv[2], float(sys.argv[3]), float(sys.argv[4]), float(sys.argv[5])
yaw_deg = float(sys.argv[6]) if len(sys.argv) > 6 else 0.0
full = len(sys.argv) > 7 and sys.argv[7] == 'full'
t = np.array([[(-p[2] * scale, p[0] * scale, p[1] * scale) for p in tri] for tri in pw.read_obj(src)])   # x aft, y across, z up
vol = sum(np.dot(t[i][0], np.cross(t[i][1], t[i][2])) for i in range(len(t))) / 6
print('triangles', len(t), ' signed volume', round(vol, 3), ' (mirrored axes: reversed if negative)')
if vol < 0: t = t[:, ::-1, :]
# closed?
ids, F = {}, []
for tri in t:
    f = []
    for p in tri:
        k = tuple(np.round(p / 1e-5).astype(np.int64)); ids.setdefault(k, len(ids)); f.append(ids[k])
    F.append(f)
from collections import Counter
e = Counter()
for a, b, c in F:
    for u, v in ((a, b), (b, c), (c, a)): e[(min(u, v), max(u, v))] += 1
print('edges used once:', sum(1 for v in e.values() if v == 1), ' used 3+ times:', sum(1 for v in e.values() if v > 2))
h0 = pw.Hull(t)
print(f'rest: waterline length {h0.L:.3f} m, beam {h0.beam:.3f}, draft {h0.draft:.3f}, volume {h0.volume:.3f} m3, x {h0.x0:.3f}..{h0.x1:.3f}')
xm = 0.03664 * scale                       # centre of buoyancy, aft of mid length (x grows aft)
tp = pw.pose(t, xm, sink_mm / 1000, math.radians(trim_deg))
h = pw.Hull(tp)
print(f'posed: waterline length {h.L:.3f} m, displaced volume {h.volume:.3f} m3')
if yaw_deg:
    c, sn = math.cos(math.radians(yaw_deg)), math.sin(math.radians(yaw_deg))
    x, y = tp[:, :, 0].copy(), tp[:, :, 1].copy()
    tp[:, :, 0], tp[:, :, 1] = x * c - y * sn, x * sn + y * c
out = []
for tri in tp:
    if full:
        out.append(tuple(np.array(p) for p in tri)); continue
    poly = [np.array(p) for p in tri]
    res = []
    for i in range(3):
        p, q = poly[i], poly[(i + 1) % 3]
        pin, qin = p[1] >= 0, q[1] >= 0
        if pin: res.append(p)
        if pin != qin:
            f = p[1] / (p[1] - q[1]); r = p + f * (q - p); r[1] = 0.0; res.append(r)
    for k in range(1, len(res) - 1): out.append((res[0], res[k], res[k + 1]))
out = [o for o in out if np.linalg.norm(np.cross(o[1] - o[0], o[2] - o[0])) > 1e-12]
with open(dst, 'w') as f:
    f.write('solid hull\n')
    for a, b, c in out:
        n = np.cross(b - a, c - a); n /= np.linalg.norm(n)
        f.write(f'facet normal {n[0]:.6e} {n[1]:.6e} {n[2]:.6e}\n outer loop\n')
        for p in (a, b, c): f.write(f'  vertex {p[0]:.6f} {p[1]:.6f} {p[2]:.6f}\n')
        f.write(' endloop\nendfacet\n')
    f.write('endsolid hull\n')
A = np.array([p for o in out for p in o])
print('half hull STL:', len(out), 'triangles; x', A[:, 0].min().round(3), A[:, 0].max().round(3), ' y', A[:, 1].min().round(3), A[:, 1].max().round(3), ' z', A[:, 2].min().round(3), A[:, 2].max().round(3))
