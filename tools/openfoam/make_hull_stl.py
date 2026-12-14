"""Half-hull STL for OpenFOAM from the ILCA physics hull OBJ (tools/blender_export_obj.py), at a given sinkage and trim.
Run with Blender's Python (numpy): python3.13 -B tools/openfoam/make_hull_stl.py hull.obj out.stl SINK_MM TRIM_DEG [YAW_DEG HEEL_DEG]
Flow along +x, bow at the low end, z up from the resting waterline (found from the 0.160 m3 displacement of Day and
Nixon's 80 kg case). The pose turns the hull bow up about the tank's centre of flotation (0.565 of the waterline
length from the bow) and sinks it SINK_MM; it is cut at y = 0 (half model, symmetry plane). With YAW_DEG and HEEL_DEG
(both given, even as 0) the hull is kept whole: rolled so the side that meets the flow goes down (leeward), raised or
lowered to displace what the upright pose does, then turned by YAW_DEG about the vertical axis through the origin."""
import os, sys, math, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import panel_wave as pw
src, dst, sink_mm, trim_deg = sys.argv[1], sys.argv[2], float(sys.argv[3]), float(sys.argv[4])
full = len(sys.argv) > 6
yaw_deg, heel_deg = (float(sys.argv[5]), float(sys.argv[6])) if full else (0.0, 0.0)
tris = [[(-p[1], p[0], p[2]) for p in t] for t in pw.read_obj(src)]          # bow at high x, as laser() does
lo, hi = min(p[2] for t in tris for p in t), max(p[2] for t in tris for p in t)
for _ in range(22):
    z = 0.5 * (lo + hi)
    if pw.Hull(tris, z, True, stations=24).volume > 0.160: hi = z
    else: lo = z
t = pw.flow_frame(tris, z)                                                   # x downstream, bow low, z up from waterline
print('waterline z in the file', round(z, 4), ' hull z range', t[:, :, 2].min().round(3), t[:, :, 2].max().round(3))
# watertight?
key = lambda p: tuple(np.round(p / 1e-5).astype(np.int64))
ids, pts = {}, []
F = []
for tri in t:
    f = []
    for p in tri:
        k = key(p)
        if k not in ids: ids[k] = len(pts); pts.append(p)
        f.append(ids[k])
    F.append(f)
from collections import Counter
e = Counter()
for a, b, c in F:
    for u, v in ((a, b), (b, c), (c, a)): e[(min(u, v), max(u, v))] += 1
print('vertices', len(pts), 'triangles', len(F), ' edges used once:', sum(1 for v in e.values() if v == 1), ' used 3+ times:', sum(1 for v in e.values() if v > 2))
vol = sum(np.dot(t[i][0], np.cross(t[i][1], t[i][2])) for i in range(len(t))) / 6
print('signed volume', round(vol, 4))
if vol < 0: t = t[:, ::-1, :]
rest = pw.Hull(t)
xm = rest.x0 + 0.5 * rest.L
a = math.radians(trim_deg)
xm = rest.x0 + 0.565 * rest.L        # the tank's longitudinal centre of flotation (Day and Nixon: 0.565 of Lwl from the bow)
sink = sink_mm / 1000
tp = pw.pose(t, xm, sink, a)
h = pw.Hull(tp)
print(f'posed: wet length {h.L:.3f} m, displaced volume {h.volume:.4f} m3 (rest {rest.volume:.4f}), x range {h.x0:.3f} to {h.x1:.3f}')
def volume_below(tr):
    """Displaced volume (m3) of the outward-wound triangles tr below z = 0."""
    v = 0.0
    for tri in tr:
        poly = []
        for i in range(3):
            p, q = tri[i], tri[(i + 1) % 3]
            pin, qin = p[2] <= 0, q[2] <= 0
            if pin: poly.append(p)
            if pin != qin: poly.append(p + (p[2] / (p[2] - q[2])) * (q - p))
        for k in range(1, len(poly) - 1):
            v += np.dot(poly[0], np.cross(poly[k], poly[k + 1])) / 6
    return v
if full:
    tp = np.array(tp, dtype=float)
    if heel_deg:
        target = volume_below(tp)
        c, sn = math.cos(math.radians(heel_deg)), math.sin(math.radians(heel_deg))
        y, z = tp[:, :, 1].copy(), tp[:, :, 2].copy()
        tp[:, :, 1], tp[:, :, 2] = y * c + z * sn, -y * sn + z * c          # the +y side goes down
        lo, hi = -1.0, 1.0
        for _ in range(40):
            m = 0.5 * (lo + hi)
            shifted = tp.copy(); shifted[:, :, 2] += m
            if volume_below(shifted) > target: lo = m
            else: hi = m
        tp[:, :, 2] += 0.5 * (lo + hi)
        print(f'heeled {heel_deg} deg: raised {500 * (lo + hi):.1f} mm, displaced {volume_below(tp):.4f} m3 (upright {target:.4f})')
    c, sn = math.cos(math.radians(yaw_deg)), math.sin(math.radians(yaw_deg))
    x, y = tp[:, :, 0].copy(), tp[:, :, 1].copy()
    tp[:, :, 0], tp[:, :, 1] = x * c - y * sn, x * sn + y * c
# clip to y >= 0 (half model)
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
print(('whole' if full else 'half') + ' hull STL:', len(out), 'triangles; x', A[:, 0].min().round(3), A[:, 0].max().round(3), ' y', A[:, 1].min().round(3), A[:, 1].max().round(3), ' z', A[:, 2].min().round(3), A[:, 2].max().round(3))
