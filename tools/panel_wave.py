"""Wave-making resistance of a hull by a Rankine source panel method (potential flow), from its mesh alone.

The hull below the resting waterline and a patch of the water surface around it are cut into flat panels, each with a
source of constant strength. Strengths are solved so that no water goes through the hull and the surface keeps the
linearised wave condition; the pressure on the hull then gives the resistance. Two linearisations:

  dawson  about the flow past the hull with the surface held flat (Dawson 1977): (F² f_l)_l + g f_z = 2 F² F_ll along the
          grid lines, which follow the waterline.  f = whole potential, F = flat-surface flow, l = along the line.
  kelvin  about the uniform stream (Neumann-Kelvin): U² f_xx + g f_z = 0.

Waves are sent behind the hull by Dawson's four-point upwind difference. The hull is held at its resting waterline (no
sinkage or trim). No viscosity, no breaking waves, nothing fitted.

Status 2026-12-11 (docs/results-log.md): not in the sim. Use kelvin: dawson is unstable on shallow hulls. kelvin
matches the six Delft hulls far better than Michell but reads low on the ILCA, and a submerged transom breaks it.

Needs numpy; Blender's Python has it:
    "/Applications/Blender.app/Contents/Resources/5.2/python/bin/python3.13" -B tools/panel_wave.py wigley
    ... tools/panel_wave.py laser ilca.obj        (the physics hull, tools/blender_export_obj.py)
    ... tools/panel_wave.py delft ResearchMaterial/dsyhs [hull numbers]
Coordinates here: x downstream (bow at the low end), y to the side (only y >= 0 is stored), z up from the waterline.
"""
import math, os, sys, time
import numpy as np

G = 9.81
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))


# ---------------------------------------------------------------- panels and their influence

class Panels:
    """Flat quadrilaterals. quads: (n, 4, 3). The normal follows the corner order (right hand)."""

    def __init__(self, quads):
        q = np.asarray(quads, float)
        n = np.cross(q[:, 2] - q[:, 0], q[:, 3] - q[:, 1])
        area = 0.5 * np.linalg.norm(n, axis=1)
        n = n / np.maximum(2 * area, 1e-30)[:, None]
        c = q.mean(axis=1)
        q = q - (((q - c[:, None, :]) * n[:, None, :]).sum(-1))[:, :, None] * n[:, None, :]   # flatten
        self.q, self.n, self.area, self.c = q, n, area, c

    def mirrored(self, axis):
        q = self.q.copy()
        q[:, :, axis] *= -1
        return Panels(q[:, ::-1, :])

    def velocity(self, pts, chunk=128):
        """Velocity at pts per unit source strength of each panel: (len(pts), n, 3). Potential -1/(4 pi r)."""
        pts = np.asarray(pts, float)
        out = np.empty((len(pts), len(self.q), 3))
        e = np.roll(self.q, -1, axis=1) - self.q                          # edges (n, 4, 3)
        d = np.linalg.norm(e, axis=2)
        m = np.cross(e, self.n[:, None, :]) / np.maximum(d, 1e-12)[:, :, None]   # outward, in the panel's plane
        use = d > 1e-9
        for s in range(0, len(pts), chunk):
            p = pts[s:s + chunk]
            rv = self.q[None, :, :, :] - p[:, None, None, :]              # (p, n, 4, 3) point -> corner
            r = np.linalg.norm(rv, axis=3)
            r2 = np.roll(r, -1, axis=2)
            den = np.maximum(r + r2 - d[None], 1e-12)
            L = np.where(use[None], np.log((r + r2 + d[None]) / den), 0.0)
            v = np.einsum('pnk,nkx->pnx', L, m)
            # signed solid angle (positive on the side the normal points to), as two triangles
            omega = 0.0
            for a, b, c in ((0, 1, 2), (0, 2, 3)):
                A, B, C = rv[:, :, a], rv[:, :, b], rv[:, :, c]
                ra, rb, rc = r[:, :, a], r[:, :, b], r[:, :, c]
                num = np.einsum('pnx,pnx->pn', A, np.cross(B, C))
                dn = (ra * rb * rc + np.einsum('pnx,pnx->pn', A, B) * rc + np.einsum('pnx,pnx->pn', B, C) * ra
                      + np.einsum('pnx,pnx->pn', C, A) * rb)
                omega = omega - 2.0 * np.arctan2(num, dn)
            v = v + omega[:, :, None] * self.n[None]
            out[s:s + chunk] = v / (4 * math.pi)
        return out


def influence(panels, pts, planes):
    """velocity() of panels together with their mirror images; planes: axes mirrored, e.g. (1,) or (1, 2)."""
    sets = [panels]
    for ax in planes:
        sets += [s.mirrored(ax) for s in sets]
    return sum(s.velocity(pts) for s in sets)


def self_term(A, panels):
    """On a panel's own centre the normal velocity jumps: take the water side (the normal's side), +1/2."""
    i = np.arange(len(panels.c))
    own = np.einsum('ix,ix->i', A[i, i], panels.n[i])
    A[i, i] += (0.5 - own)[:, None] * panels.n[i]
    return A


# ---------------------------------------------------------------- hull grid from a triangle mesh

class Hull:
    """The wet half of a hull as sections: x stations (downstream), each a curve from the keel to the waterline."""

    def __init__(self, tris, z_wl, bow_at_high_x=True, stations=40, around=8):
        t = np.asarray(tris, float).copy()
        t[:, :, 2] -= z_wl
        if bow_at_high_x:
            t[:, :, 0] *= -1
        wet = t[t[:, :, 2].min(axis=1) < 0]
        xs = []
        for k in range(3):
            p, q = wet[:, k], wet[:, (k + 1) % 3]
            cross = (p[:, 2] * q[:, 2] <= 0) & (p[:, 2] != q[:, 2])
            s = -p[cross, 2] / (q[cross, 2] - p[cross, 2])
            xs.append(p[cross, 0] + s * (q[cross, 0] - p[cross, 0]))
            xs.append(p[p[:, 2] <= 0, 0])
        xs = np.concatenate(xs)
        self.x0, self.x1 = xs.min(), xs.max()
        self.L = self.x1 - self.x0
        u = np.linspace(0, 1, stations + 1)
        u = 0.5 * u + 0.5 * (0.5 - 0.5 * np.cos(math.pi * u))               # finer towards the ends
        self.x = self.x0 + self.L * u
        grid, bw = [], []
        for i, x in enumerate(self.x):
            xc = x + (1e-5 * self.L if i == 0 else -1e-5 * self.L if i == stations else 0)
            grid.append(self._section(wet, xc, x, around))
            bw.append(grid[-1][-1][1])
        self.grid = np.array(grid)                                          # (stations+1, around+1, 3)
        self.xw, self.yw = self.x.copy(), np.array(bw)
        q = []
        for i in range(stations):
            for j in range(around):
                a, b = self.grid[i, j], self.grid[i + 1, j]
                c, d = self.grid[i + 1, j + 1], self.grid[i, j + 1]
                q.append((a, b, c, d))
        p = Panels(q)
        keep = p.area > 1e-6 * self.L ** 2 / (stations * around)
        p = Panels(np.array(q)[keep])
        # the normal must point into the water: away from the centre line at the waterline
        out = p.c * np.array([0, 1, 1])
        if np.sum(np.einsum('ix,ix->i', out, p.n) * p.area) < 0:
            p = Panels(p.q[:, ::-1, :])
        self.panels = p
        beam, draft = 2 * self.yw.max(), -self.grid[:, :, 2].min()
        self.beam, self.draft = beam, draft
        self.wetted = 2 * p.area.sum()
        self.volume = 2 * abs(np.sum(p.c[:, 1] * p.n[:, 1] * p.area))

    def _section(self, wet, xc, x, around):
        d = wet[:, :, 0] - xc
        hit = wet[(d.min(axis=1) <= 0) & (d.max(axis=1) >= 0)]
        pts = []
        for tri in hit:
            seg = []
            for k in range(3):
                p, q = tri[k], tri[(k + 1) % 3]
                dp, dq = p[0] - xc, q[0] - xc
                if (dp > 0) != (dq > 0) and dp != dq:
                    f = dp / (dp - dq)
                    seg.append(p + f * (q - p))
            if len(seg) < 2:
                continue
            a, b = seg[0], seg[1]
            ya, za, yb, zb = abs(a[1]), a[2], abs(b[1]), b[2]
            if za > 0 and zb > 0:
                continue
            if za > 0:
                f = zb / (zb - za); ya, za = yb + f * (ya - yb), 0.0
            if zb > 0:
                f = za / (za - zb); yb, zb = ya + f * (yb - ya), 0.0
            pts += [(ya, za), (yb, zb)]
        if not pts:
            return [np.array((x, 0.0, 0.0))] * (around + 1)
        pts = np.array(pts)
        ang = np.arctan2(pts[:, 0], -pts[:, 1])                             # 0 at the keel, pi/2 at the waterline
        order = np.argsort(ang, kind='stable')
        pts, ang = pts[order], ang[order]
        first = np.concatenate([[True], np.diff(ang) > 1e-4])
        pts = pts[first]
        keel = np.array([0.0, pts[0, 1]])
        line = np.vstack([keel, pts])
        s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
        if s[-1] < 1e-9:
            return [np.array((x, 0.0, 0.0))] * (around + 1)
        u = np.linspace(0, 1, around + 1) * s[-1]
        y = np.interp(u, s, line[:, 0]); z = np.interp(u, s, line[:, 1])
        return [np.array((x, y[j], z[j])) for j in range(around + 1)]


# ---------------------------------------------------------------- free surface

def surface_grid(hull, U, per_wave=16, up=0.7, down=1.6, width=1.1, rows=14, min_per_length=30):
    L = hull.L
    lam = 2 * math.pi * U * U / G
    dx = min(L / min_per_length, lam / per_wave)
    x_a = hull.x0 - max(up * L, 0.4 * lam)
    x_b = hull.x1 + max(down * L, 1.2 * lam)
    # a station boundary at the bow
    n_up = max(int(round((hull.x0 - x_a) / dx)), 6)
    n_dn = int(math.ceil((x_b - hull.x0) / dx))
    xe = hull.x0 + dx * np.arange(-n_up, n_dn + 1)
    W = max(width * L, 0.35 * (x_b - hull.x1))
    first = min(dx, W / rows)
    # row spacing grows geometrically from the hull side
    lo, hi = 1.0 + 1e-9, 2.0
    for _ in range(60):
        r = 0.5 * (lo + hi)
        if first * (r ** rows - 1) / (r - 1) > W: hi = r
        else: lo = r
    off = np.concatenate([[0], np.cumsum(first * r ** np.arange(rows))])
    yw = np.interp(xe, hull.xw, hull.yw, left=0.0, right=0.0)
    fade = 1 - off / off[-1]                                              # outer lines straighten out
    ye = off[None, :] + yw[:, None] * fade[None, :]
    nx = len(xe) - 1
    q = np.zeros((nx, rows, 4, 3))
    for i in range(nx):
        for j in range(rows):
            # normal downwards (into the water)
            q[i, j] = [(xe[i], ye[i, j], 0), (xe[i], ye[i, j + 1], 0), (xe[i + 1], ye[i + 1, j + 1], 0), (xe[i + 1], ye[i + 1, j], 0)]
    p = Panels(q.reshape(-1, 4, 3))
    assert p.n[:, 2].mean() < -0.9, "surface normals must point down"
    return p, nx, rows


def along_derivative(nx, rows, s):
    """Dawson's upwind difference along each grid line, as a matrix on values at panel centres. s: arc length."""
    n = nx * rows
    D = np.zeros((n, n))
    for j in range(rows):
        k = lambda i: i * rows + j
        for i in range(nx):
            if i >= 3:
                h = (s[k(i)] - s[k(i - 3)]) / 3
                for off, w in ((0, 10), (1, -15), (2, 6), (3, -1)):
                    D[k(i), k(i - off)] += w / (6 * h)
            elif i >= 1:
                h = s[k(i)] - s[k(i - 1)]
                D[k(i), k(i)] += 1 / h; D[k(i), k(i - 1)] -= 1 / h
    return D


# ---------------------------------------------------------------- the solution

def double_body(hull):
    """The flow past the hull with the water surface as a flat wall, U = 1."""
    H = hull.panels
    A = self_term(influence(H, H.c, (1, 2)), H)
    M = np.einsum('ijx,ix->ij', A, H.n)
    s = np.linalg.solve(M, -H.n[:, 0])
    vel = np.einsum('ijx,j->ix', A, s) + np.array([1.0, 0, 0])
    return s, A, vel


def solve(hull, U, linear='dawson', **grid):
    H = hull.panels
    S, nx, rows = surface_grid(hull, U, **grid)
    nh, ns = len(H.c), len(S.c)
    s0, A_hh, V_h = double_body(hull)

    A_fh = influence(H, S.c, (1, 2))                                      # hull sources (and image) at the surface
    A_hf = influence(S, H.c, (1,))
    A_ff = influence(S, S.c, (1,))
    i = np.arange(ns)
    A_ff[i, i, 2] = -0.5                                                  # just below the source sheet

    # along-line direction and arc length at the surface centres
    c = S.c.reshape(nx, rows, 3)
    t = np.gradient(c, axis=0)
    s = np.concatenate([np.zeros((1, rows)), np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=2), axis=0)])
    t = (t / np.linalg.norm(t, axis=2)[:, :, None]).reshape(ns, 3)
    s = s.reshape(ns)
    D = along_derivative(nx, rows, s)

    if linear == 'dawson':
        base = np.einsum('ijx,j->ix', A_fh, s0) + np.array([1.0, 0, 0])
        F = np.einsum('ix,ix->i', base, t)
        F_l = D @ F
    else:
        F = np.ones(ns); F_l = np.zeros(ns); t = np.tile([1.0, 0, 0], (ns, 1))

    along = np.concatenate([np.einsum('ijx,ix->ij', A_fh, t), np.einsum('ijx,ix->ij', A_ff, t)], axis=1)
    w = np.concatenate([np.zeros((ns, nh)), A_ff[:, :, 2]], axis=1)       # f_z: the hull and its image add to nothing
    along2 = D @ along
    g = G / (U * U)
    # F^2 f_ll + 2 F F_l f_l + g f_z = -F^2 F_l          (f_z up)
    M_f = (F ** 2)[:, None] * along2 + (2 * F * F_l)[:, None] * along + g * w
    rhs_f = -(F ** 2) * F_l
    M_h = np.concatenate([np.einsum('ijx,ix->ij', A_hh, H.n), np.einsum('ijx,ix->ij', A_hf, H.n)], axis=1)
    if linear == 'dawson':
        rhs_h = np.zeros(nh)
    else:
        s0 = np.zeros(nh); V_h = np.tile([1.0, 0, 0], (nh, 1)); rhs_h = -H.n[:, 0]
    M = np.vstack([M_h, M_f])
    b = np.concatenate([rhs_h, rhs_f])
    sig = np.linalg.solve(M, b)

    dv = np.einsum('ijx,j->ix', A_hh, sig[:nh]) + np.einsum('ijx,j->ix', A_hf, sig[nh:])
    # pressure p/(rho U^2) beyond the flat-surface flow; drag = -∮ p n dS over both halves
    if linear == 'dawson':
        dp = -(np.einsum('ix,ix->i', V_h, dv) + 0.5 * np.einsum('ix,ix->i', dv, dv))
    else:
        s1, _, V1 = double_body(hull)
        v = V_h + dv
        dp = 0.5 * (np.einsum('ix,ix->i', V1, V1) - np.einsum('ix,ix->i', v, v))
    Fv = -(dp[:, None] * H.n * H.area[:, None]).sum(axis=0) * 2
    pitch = -(dp * H.area * ((H.c[:, 2] * H.n[:, 0]) - ((H.c[:, 0] - (hull.x0 + 0.5 * hull.L)) * H.n[:, 2]))).sum() * 2
    elev = None
    return dict(R_per_rhoU2=Fv[0], lift_per_rhoU2=Fv[2], pitch_per_rhoU2=pitch, n=nh + ns, elev=elev,
                sigma=sig, surface=S, shape=(nx, rows))


def resistance(hull, U, rho=998.7, **kw):
    r = solve(hull, U, **kw)
    return r['R_per_rhoU2'] * rho * U * U, r


# ---------------------------------------------------------------- hulls

def wigley_tris(L=1.0, B=0.1, T=0.0625, nx=120, nz=30):
    def p(i, k, side):
        x = -L / 2 + L * i / nx
        z = -T + T * k / nz
        y = side * B / 2 * (1 - (2 * x / L) ** 2) * (1 - (z / T) ** 2)
        return (x, y, z)
    tris = []
    for i in range(nx):
        for k in range(nz):
            a, b, c, d = p(i, k, 1), p(i + 1, k, 1), p(i + 1, k + 1, 1), p(i, k + 1, 1)
            tris += [(a, b, c), (a, c, d)]
    return tris


def michell_of(tris, z_wl, U, rho=998.7):
    import michell_check as mc
    c = mc.cut([tuple(map(tuple, t)) for t in tris], z_wl, nx=100, nz=16)
    return mc.michell(c, U, rho=rho)


def run_wigley(args):
    rho = 998.7
    for B, label in ((0.02, 'thin (B/L 0.02): Michell should be right here'), (0.1, 'standard Wigley (B/L 0.1)')):
        tris = wigley_tris(B=B)
        hull = Hull(tris, 0.0, bow_at_high_x=False, stations=36, around=8)
        S = hull.wetted
        print(f"Wigley {label}: wetted {S:.4f} m2, volume {hull.volume:.6f} m3 (exact {4 / 9 * B * 0.0625:.6f})")
        print('   Fn     Cw x1000: Michell   dawson   kelvin   unknowns')
        for Fn in (0.25, 0.30, 0.35, 0.40, 0.50):
            U = Fn * math.sqrt(G)
            q = 0.5 * rho * U * U * S
            cm = michell_of(tris, 0.0, U) / q
            d, r = resistance(hull, U, linear='dawson')
            k, _ = resistance(hull, U, linear='kelvin')
            print(f"   {Fn:.2f}            {cm * 1000:7.3f}  {d / q * 1000:7.3f}  {k / q * 1000:7.3f}   {r['n']}")


def read_obj(path):
    v, tris = [], []
    for line in open(path):
        a = line.split()
        if a and a[0] == 'v':
            v.append(tuple(map(float, a[1:4])))
        elif a and a[0] == 'f':
            k = [int(x.split('/')[0]) - 1 for x in a[1:]]
            tris += [(v[k[0]], v[k[i]], v[k[i + 1]]) for i in range(1, len(k) - 1)]
    return tris


def laser(path, bow='low', stations=36, around=8, linear=('kelvin',), **grid):
    """The ILCA's physics hull (OBJ: x across, y along, z up, as Blender imports the FBX) against Day and Nixon's
    towing tank at 80 kg (fresh water, 15 C)."""
    import csv, michell_check as mc
    sign = -1.0 if bow == 'low' else 1.0
    tris = [[(sign * p[1], p[0], p[2]) for p in t] for t in read_obj(path)]   # now x to the bow
    ref = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'ReferenceData', 'day_nixon_2014_reference.csv')
    data = {}
    for r in csv.DictReader(open(ref)):
        if r['series'] == 'level_80kg' and r['x_name'] == 'speed_kn':
            data.setdefault(float(r['x']), {})[r['quantity']] = float(r['value'])
    target = 0.160                                                          # m3, Day's displaced volume at 80 kg
    lo, hi = min(p[2] for t in tris for p in t), max(p[2] for t in tris for p in t)
    for _ in range(22):
        z = 0.5 * (lo + hi)
        if Hull(tris, z, stations=24, around=8).volume > target: hi = z
        else: lo = z
    hull = Hull(tris, z, stations=stations, around=around)
    print(f"ILCA: grid length {hull.L:.3f} (tank Lwl 3.791), beam {hull.beam:.3f} (1.103), draft {hull.draft:.3f} (0.094), "
          f"volume {hull.volume:.4f}, wetted {hull.wetted:.3f} (2.959)")
    print('   kn   tank Rr  Michell  ' + '  '.join(f'{m:>8}' for m in linear) + '   total/tank: Michell  ' + '  '.join(linear))
    errs = [[] for _ in range(len(linear) + 1)]
    for kn in sorted(data):
        d = data[kn]
        Rt, Rr = d['Rt_N_hull_only_fresh15C'], d['Rr_residuary_N']
        V = kn * 0.514444
        Rm = michell_of(tris, z, V, rho=999.1)
        Rp = [resistance(hull, V, rho=999.1, linear=m, **grid)[0] for m in linear]
        tot = [(Rt - Rr + x) / Rt for x in [Rm] + Rp]
        for e, t in zip(errs, tot):
            e.append(math.log(max(t, 1e-6)))
        print(f"   {kn:3.1f}  {Rr:7.2f}  {Rm:7.2f}  " + '  '.join(f'{x:8.2f}' for x in Rp) +
              f"     {tot[0]:5.2f}  " + '  '.join(f'{x:6.2f}' for x in tot[1:]), flush=True)
    for name, e in zip(['Michell'] + list(linear), errs):
        print(f"total resistance, rms log error over {len(e)} speeds, {name}: {math.sqrt(sum(x * x for x in e) / len(e)):.3f}")


def delft(folder, nums, stations=36, around=8, linear=('dawson', 'kelvin'), speeds=None, **grid):
    import michell_check as mc
    import iges_nurbs
    rows = []
    for n in nums:
        h, c = mc.load(folder, n)
        surfs = iges_nurbs.read_surfaces(os.path.join(folder, 'igs', f'SYSSER{n:02d}_surface.igs'))
        surf = max(surfs, key=lambda s: (s.k1 + 1) * (s.k2 + 1))
        tris = mc.surface_triangles(surf)
        z_wl = min(p[2] for t in tris for p in t) + h['tc0']
        hull = Hull(tris, z_wl, stations=stations, around=around)
        print(f"Sysser {n}: L/B {h['lwl0'] / h['bwl0']:.2f}, B/T {h['bwl0'] / h['tc0']:.2f}; grid length {hull.L:.3f} "
              f"(Lwl {h['lwl0']:.3f}), volume {hull.volume:.5f} ({h['volc0']:.5f}), wetted {hull.wetted:.3f} ({h['sc0']:.3f})")
        print('   Fn     tank Rr   Michell  ' + '  '.join(f'{m:>8}' for m in linear) + '    friction   total/tank: Michell  ' + '  '.join(linear))
        for V, Rt, Rr, Rf in mc.tank(folder, n, h):
            Fn = V / math.sqrt(G * h['lwl0'])
            if Fn < 0.19 or (speeds and not any(abs(Fn - f) < 0.02 for f in speeds)):
                continue
            Rm = mc.michell(c, V)
            Rp = [resistance(hull, V, linear=m, **grid)[0] for m in linear]
            rows.append((n, Fn, Rt, Rr, Rf, Rm, Rp))
            print(f"   {Fn:.3f}  {Rr:8.3f}  {Rm:8.3f}  " + '  '.join(f'{x:8.3f}' for x in Rp) +
                  f"    {Rf:8.3f}              {(Rf + Rm) / Rt:5.2f}  " + '  '.join(f'{(Rf + x) / Rt:6.2f}' for x in Rp), flush=True)
    if rows:
        for k, name in enumerate(['Michell'] + list(linear)):
            e = [math.log(max(r[4] + (r[5] if k == 0 else r[6][k - 1]), 1e-6) / r[2]) for r in rows]
            print(f"total resistance, rms log error over {len(rows)} runs, {name}: {math.sqrt(sum(x * x for x in e) / len(e)):.3f}")


if __name__ == '__main__':
    t0 = time.time()
    mode = sys.argv[1] if len(sys.argv) > 1 else 'wigley'
    if mode == 'wigley':
        run_wigley(sys.argv[2:])
    elif mode == 'delft':
        nums = [int(a) for a in sys.argv[3:] if a.isdigit()] or [1, 3, 23, 27, 39, 26]
        delft(sys.argv[2], nums)
    elif mode == 'laser':
        laser(sys.argv[2], linear=('dawson', 'kelvin'))
    print(f"({time.time() - t0:.0f} s)")
