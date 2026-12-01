import bpy, json, numpy as np

V_TARGET = 155.5 / 1025.0   # m^3 displaced at the boat's mass (same as the Unity tests)

def hull_world(obj):
    me = obj.data
    me.calc_loop_triangles()
    mw = np.array(obj.matrix_world)
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    co = co @ mw[:3, :3].T + mw[:3, 3]
    tr = np.empty(len(me.loop_triangles) * 3, dtype=np.int64); me.loop_triangles.foreach_get("vertices", tr)
    return co, tr.reshape(-1, 3)

def below(co, tris, zw, nbins=0, ylo=0.0, yhi=1.0):
    """Volume, centre of volume and waterline outline of the mesh below the plane z = zw (tetrahedra from a point on the plane)."""
    a = co[tris[:, 0]]; b = co[tris[:, 1]]; c = co[tris[:, 2]]
    da = a[:, 2] - zw; db = b[:, 2] - zw; dc = c[:, 2] - zw
    ins = (da <= 0) & (db <= 0) & (dc <= 0)
    out = (da > 0) & (db > 0) & (dc > 0)
    mix = ~ins & ~out
    r = np.array([0.0, 0.0, zw])
    def tet(p, q, s):
        v = np.einsum('ij,ij->i', p - r, np.cross(q - r, s - r)) / 6.0
        cen = (p + q + s + r) / 4.0
        return v, cen
    vs, cs = [], []
    v, cen = tet(a[ins], b[ins], c[ins]); vs.append(v); cs.append(cen)
    pts = []
    for i in np.nonzero(mix)[0]:
        P = (a[i], b[i], c[i]); D = (da[i], db[i], dc[i]); poly = []
        for k in range(3):
            cur, nxt = P[k], P[(k + 1) % 3]; dcur, dnxt = D[k], D[(k + 1) % 3]
            cin = dcur <= 0; nin = dnxt <= 0
            if cin: poly.append(cur)
            if cin != nin:
                x = cur + (nxt - cur) * (dcur / (dcur - dnxt)); poly.append(x); pts.append(x)
        for k in range(1, len(poly) - 1):
            v, cen = tet(poly[0][None], poly[k][None], poly[k + 1][None]); vs.append(v); cs.append(cen)
    v = np.concatenate(vs); cen = np.concatenate(cs, axis=0)
    tot = v.sum(); sg = 1.0 if tot >= 0 else -1.0
    v = v * sg; vol = v.sum()
    cb = (v[:, None] * cen).sum(0) / vol if vol > 1e-12 else np.zeros(3)
    pts = np.array(pts) if pts else np.zeros((0, 3))
    bins = None
    if nbins:
        idx = np.clip(((cen[:, 1] - ylo) / (yhi - ylo) * nbins).astype(int), 0, nbins - 1)
        bins = np.bincount(idx, weights=v, minlength=nbins) / vol
    return vol, cb, pts, bins

def float_level(co, tris, vtarget=V_TARGET):
    lo = float(co[:, 2].min()); hi = lo + 0.4
    for _ in range(40):
        mid = 0.5 * (lo + hi)
        if below(co, tris, mid)[0] < vtarget: lo = mid
        else: hi = mid
    return 0.5 * (lo + hi)

def report(obj, bow_sign=-1):
    """bow_sign: the bow is at -Y in this file."""
    co, tris = hull_world(obj)
    zw = float_level(co, tris)
    vol, cb, pts, _ = below(co, tris, zw)
    y = pts[:, 1]; yb, ys = (y.min(), y.max()) if bow_sign < 0 else (y.max(), y.min())
    lwl = abs(ys - yb); bwl = pts[:, 0].max() - pts[:, 0].min()
    pct = lambda yy: abs(yy - yb) / lwl
    # volume shares in 10 % slices of Lwl (from the bow), bow first
    ylo, yhi = (yb, ys) if bow_sign < 0 else (ys, yb)
    _, _, _, bins = below(co, tris, zw, 10, ylo, yhi)
    if bow_sign > 0: bins = bins[::-1]
    full = below(co, tris, float(co[:, 2].max()) + 1.0)[0]
    return {"zw": zw, "draft_m": zw - float(co[:, 2].min()), "lwl": lwl, "bwl": float(bwl), "cb_pct_from_bow": 100 * pct(cb[1]),
            "volume": vol, "mesh_volume": full, "share_by_10pct_bow_first": [round(100 * float(x), 1) for x in bins],
            "bow_y": float(yb), "stern_y": float(ys)}
