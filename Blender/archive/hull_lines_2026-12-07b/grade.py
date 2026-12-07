# Every hull-shape check of the hydrostatics test, computed offline as BuoyancyTest does (see hydro.py), for a vertex set W.
import numpy as np, hydro as H

LEVEL = [("150 L level", 0.150, dict(Lwl=3.763, Bwl=1.095, T=0.089, S=2.904, Aw=2.813, LCB=0.535, LCF=0.565)),
         ("160 L level", 0.160, dict(Lwl=3.791, Bwl=1.103, T=0.094, S=2.959, Aw=2.859, LCB=0.532, LCF=0.565)),
         ("170 L level", 0.170, dict(Lwl=3.812, Bwl=1.111, T=0.099, S=3.012, Aw=2.901, LCB=0.529, LCF=0.565))]
TRIM = [("160 L bow-down trim", 3.455, 1, dict(Bwl=1.076, T=0.117, S=2.711, Aw=2.572, LCB=0.513, LCF=0.570)),
        ("160 L extreme bow-down trim", 3.379, 1, dict(Bwl=1.066, T=0.124, S=2.653, Aw=2.504, LCB=0.509, LCF=0.571)),
        ("160 L stern-down trim", 3.603, -1, dict(Bwl=1.116, T=0.094, S=2.910, Aw=2.827, LCB=0.592, LCF=0.582))]
REAL = dict(Lwl=(3.797, .05), Bwl=(1.105, .05), LCB=(0.531, .03), Cp=(0.537, .05), Cm=(0.758, .05), LCB_LCF=(0.94, .03), Aw=(2.871, .05), T=(0.095, .05))
VBOAT = 0.16293
RM_SCALE = 0.968

def tol(q, trimmed):
    return dict(Lwl=.05, Bwl=.05, Aw=.08 if trimmed else .05, T=.10 if trimmed else .05, S=.05, LCB=.04 if trimmed else .03, LCF=.04 if trimmed else .03)[q]

def section_max(P, T, h, sign):
    """Largest submerged cross-section area (m²) across the hull (plane y = const)."""
    pieces, _ = H._clip(P, T, h)
    ys = np.linspace(-0.6, 0.6, 25)   # midship region (the largest section is near y = 0)
    def vol_upto(y0):
        Q = pieces.reshape(-1, 3)[:, [0, 2, 1]].copy()   # swap so the y axis plays 'z' in the clipper
        Tq = np.arange(len(Q)).reshape(-1, 3)
        sub, _ = H._clip(Q, Tq, y0)
        O = np.array([0.0, h, y0])   # on both the water plane and the section plane (permuted axes: x, z, y)
        a, b, c = sub[:, 0] - O, sub[:, 1] - O, sub[:, 2] - O
        return np.einsum('ij,ij->i', a, np.cross(b, c)).sum()/6.0
    e = 0.005
    best = 0.0
    for y in ys:
        a = abs(vol_upto(y + e) - vol_upto(y - e))/(2*e); best = max(best, a)
    return best

def transom_vertex(W):
    aft = W[:, 1].max()   # the stern is towards +y
    reg = W[W[:, 1] > aft - 0.3]
    mid, centre = 0.5*(reg[:, 2].min() + reg[:, 2].max()), 0.5*(reg[:, 0].min() + reg[:, 0].max())
    ok = (W[:, 1] > aft - 0.3) & (np.abs(W[:, 0] - centre) < 0.02) & (W[:, 2] <= mid)
    i = np.where(ok)[0]; best = W[i, 1].max()
    ok2 = (W[:, 1] >= best - 0.02) & (np.abs(W[:, 0] - centre) < 0.02)
    j = np.where(ok2)[0]
    return j[np.argmin(W[j, 2])]

def float_pitch(W, T, sign, Gh):
    """Pitch (+ bow down) where the centre of buoyancy is under G (hull frame point Gh)."""
    def gap(p):
        P = H.rot(W, p); h = H.water_for(P, T, VBOAT, sign); _, cb = H.volume(P, T, h)
        g = H.rot(Gh[None, :], p)[0]
        return cb[1]*sign**0 - g[1]
    lo, hi = -3.0, 3.0; glo = gap(lo)
    for _ in range(18):
        m = 0.5*(lo + hi); gm = gap(m)
        if np.sign(gm) == np.sign(glo): lo, glo = m, gm
        else: hi = m
    return 0.5*(lo + hi)

def touch_pitch(W, T, sign, iv):
    def depth(p):
        P = H.rot(W, p); h = H.water_for(P, T, VBOAT, sign); return h - P[iv, 2]
    lo, hi = -3.0, 3.0; dlo = depth(lo)
    for _ in range(18):
        m = 0.5*(lo + hi); dm = depth(m)
        if np.sign(dm) == np.sign(dlo): lo, dlo = m, dm
        else: hi = m
    return 0.5*(lo + hi)

def grade(W, T, sign, Gh, full=True):
    """Returns a list of (name, measured, reference, error/limit)."""
    out = []
    lv = {}
    for name, vol, ref in LEVEL:
        r = H.measure(W, T, vol, 0.0, sign); lv[name] = r
        for q, rv in ref.items(): out.append((f"{name}: {q}", r[q], rv, abs(r[q] - rv)/rv/tol(q, False)))
    for name, L, dirn, ref in TRIM:
        p = H.pitch_for_lwl(W, T, 0.160, L, sign, dirn); r = H.measure(W, T, 0.160, p, sign)
        for q, rv in ref.items(): out.append((f"{name}: {q}", r[q], rv, abs(r[q] - rv)/rv/tol(q, True)))
        ch = (r["S"]/lv["160 L level"]["S"] - 1)*100; rch = (ref["S"]/2.959 - 1)*100
        out.append((f"{name}: wetted change pp", ch, rch, abs(ch - rch)/2.0))
        out.append((f"{name}: pitch found", p, p, 0.0))
    g = {}
    for q, key, refv in [("Lwl", "Lwl", 3.763), ("Aw", "Aw", 2.813), ("S", "S", 2.904)]:
        a, b, c = lv["150 L level"][key], lv["170 L level"][key], lv["160 L level"][key]
        paper = {"Lwl": (3.812 - 3.763)/3.791, "Aw": (2.901 - 2.813)/2.859, "S": (3.012 - 2.904)/2.959}[q]*100
        meas = (b - a)/c*100; out.append((f"growth {q} %", meas, paper, abs(meas - paper)/{"Lwl": 0.5, "Aw": 1.0, "S": 1.0}[q]))
    if full:
        r = H.measure(W, T, VBOAT, 0.0, sign)
        amax = section_max(r["P"], T, r["h"], sign)
        cp = VBOAT/(amax*r["Lwl"]); cm = amax/(r["Bwl"]*r["T"])
        vals = dict(Lwl=r["Lwl"], Bwl=r["Bwl"], LCB=r["LCB"], Cp=cp, Cm=cm, LCB_LCF=r["LCB"]/r["LCF"], Aw=r["Aw"], T=r["T"])
        for q, (rv, lim) in REAL.items(): out.append((f"real Laser: {q}", vals[q], rv, abs(vals[q] - rv)/rv/lim))
        fp = float_pitch(W, T, sign, Gh); tp = touch_pitch(W, T, sign, transom_vertex(W))
        out.append(("trim at rest: pitch vs transom touch (deg)", fp, tp, abs(fp - tp)/0.5))
        # hull restoring moment at 7.5° heel (Taylor: about 200 N·m, limit 15 %); offline reads 2 to 3 % above Unity on
        # both hulls tried (179.9 / 176.2 and 173.0 / 167.4 N·m), so it is scaled by Unity's lower ratio
        import heel as K
        rm = K.rm75(W, T, sign, Gh, fp)*RM_SCALE
        out.append(("real Laser: restoring moment 7.5 deg (N m)", rm, 200.0, abs(rm - 200.0)/200.0/0.15))
    return out
