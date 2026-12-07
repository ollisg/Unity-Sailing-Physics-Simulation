# Hydrostatics of a closed triangle mesh in flat water, measured as BuoyancyTest does it (plane mode): exact clipping of
# the mesh at the water plane. Blender axes: z up, bow towards -y; pitch about x, + = bow down. numpy only.
import numpy as np

def rot(w, deg):
    t = np.radians(deg); c, s = np.cos(t), np.sin(t)
    out = w.copy(); out[:, 1] = w[:, 1]*c - w[:, 2]*s; out[:, 2] = w[:, 1]*s + w[:, 2]*c
    return out

def _clip(P, T, h):
    """Submerged pieces of every triangle (as triangles), plus the points where edges cross the water."""
    A, B, C = P[T[:, 0]], P[T[:, 1]], P[T[:, 2]]
    out = []
    sa, sb, sc = A[:, 2] < h, B[:, 2] < h, C[:, 2] < h
    n = sa.astype(int) + sb + sc
    out.append(np.stack([A[n == 3], B[n == 3], C[n == 3]], 1))
    def cut(p, q):
        t = ((h - p[:, 2]) / (q[:, 2] - p[:, 2]))[:, None]
        return p + (q - p) * t
    # rotate so the odd vertex comes first, keeping orientation
    for k in (1, 2):
        m = n == k
        a, b, c = A[m], B[m], C[m]; ia, ib, ic = sa[m], sb[m], sc[m]
        odd = (ia == (k == 1)) if True else None
        odd_a = ia if k == 1 else ~ia
        odd_b = ib if k == 1 else ~ib
        X = np.where(odd_a[:, None], a, np.where(odd_b[:, None], b, c))
        Y = np.where(odd_a[:, None], b, np.where(odd_b[:, None], c, a))
        Z = np.where(odd_a[:, None], c, np.where(odd_b[:, None], a, b))
        xy, xz = cut(X, Y), cut(X, Z)
        if k == 1:      # X under water
            out.append(np.stack([X, xy, xz], 1))
        else:           # X dry: quad Y, Z, xz, xy
            out.append(np.stack([Y, Z, xz], 1)); out.append(np.stack([Y, xz, xy], 1))
    pieces = np.concatenate(out, 0)
    # crossing points of every edge
    E = np.concatenate([np.stack([A, B], 1), np.stack([B, C], 1), np.stack([C, A], 1)], 0)
    cr = (E[:, 0, 2] - h) * (E[:, 1, 2] - h) < 0
    xs = cut(E[cr, 0], E[cr, 1])
    return pieces, xs

def _vol(pieces, h):
    O = np.array([0.0, 0.0, h])
    a, b, c = pieces[:, 0] - O, pieces[:, 1] - O, pieces[:, 2] - O
    v = np.einsum('ij,ij->i', a, np.cross(b, c)) / 6.0
    cen = O + (a + b + c) / 4.0
    return v, cen

def volume(P, T, h):
    pieces, _ = _clip(P, T, h)
    v, cen = _vol(pieces, h)
    V = v.sum()
    return V, (v[:, None] * cen).sum(0) / V if V != 0 else cen.mean(0)

def water_for(P, T, Vt, sign):
    lo, hi = P[:, 2].min(), P[:, 2].min() + 0.6
    for _ in range(26):
        m = 0.5*(lo + hi)
        if sign*volume(P, T, m)[0] < Vt: lo = m
        else: hi = m
    return 0.5*(lo + hi)

def measure(W, T, Vt, pitch, sign):
    P = rot(W, pitch)
    h = water_for(P, T, Vt, sign)
    pieces, xs = _clip(P, T, h)
    v, cen = _vol(pieces, h); V = v.sum(); cb = (v[:, None]*cen).sum(0)/V
    ab = pieces[:, 1] - pieces[:, 0]; ac = pieces[:, 2] - pieces[:, 0]
    wet = 0.5*np.linalg.norm(np.cross(ab, ac), axis=1).sum()
    e = 1e-3
    V1, c1 = volume(P, T, h + e); V0, c0 = volume(P, T, h - e)
    Aw = sign*(V1 - V0)/(2*e)
    ycf = (sign*(V1*c1[1] - V0*c0[1])/(2*e)) / Aw
    fwd = -xs[:, 1]; bow = fwd.max(); Lwl = fwd.max() - fwd.min(); Bwl = xs[:, 0].max() - xs[:, 0].min()
    return dict(Lwl=Lwl, Bwl=Bwl, Aw=Aw, T=h - P[:, 2].min(), S=wet, LCB=(bow - (-cb[1]))/Lwl, LCF=(bow - (-ycf))/Lwl,
                h=h, cb=cb, P=P)

def pitch_for_lwl(W, T, Vt, target, sign, direction):
    lo, hi = 0.0, 6.0
    for _ in range(18):
        m = 0.5*(lo + hi)
        if measure_lwl(W, T, Vt, direction*m, sign) > target: lo = m
        else: hi = m
    return direction*0.5*(lo + hi)

def measure_lwl(W, T, Vt, pitch, sign):
    P = rot(W, pitch); h = water_for(P, T, Vt, sign)
    _, xs = _clip(P, T, h); f = -xs[:, 1]
    return f.max() - f.min()
