"""Wave-making resistance of a hull by a Rankine source panel method (potential flow), from its mesh alone.

The wet hull and a patch of the water surface around it are cut into flat panels, each with a source of constant
strength, solved so that no water goes through the hull and the surface keeps the linearised (Neumann-Kelvin) wave
condition; waves are sent behind the hull by Dawson's four-point upwind difference. The pressure on the hull gives the
wave drag, the vertical force and the pitch moment, and with those the hull's sinkage and trim. A submerged transom is
closed by the hollow the water leaves behind it. No viscosity, no breaking waves, no spray; nothing fitted to a hull.

Status (docs/results-log.md, 2026-12-11): not in the sim. Good on the Delft hulls; on the ILCA it reads low held level
and blows up from 6 kn when it sinks and trims.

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

def flow_frame(tris, z_wl, bow_at_high_x=True):
    """Triangles (n, 3, 3) with x downstream (bow at the low end) and z up from the resting waterline."""
    t = np.asarray(tris, float).copy()
    t[:, :, 2] -= z_wl
    if bow_at_high_x:
        t[:, :, 0] *= -1
    return t


def pose(t, xm, sink, trim):
    """Sunk by 'sink' (m) and turned bow up by 'trim' (radians) about (x = xm, waterline)."""
    o = t.copy()
    X, Z = t[:, :, 0] - xm, t[:, :, 2]
    o[:, :, 0] = xm + X * math.cos(trim) + Z * math.sin(trim)
    o[:, :, 2] = -X * math.sin(trim) + Z * math.cos(trim) - sink
    return o


class Hull:
    """The wet half of a hull as sections: x stations (downstream), each a curve from the keel to the waterline."""

    def __init__(self, tris, z_wl=0.0, bow_at_high_x=False, stations=36, around=8):
        t = flow_frame(tris, z_wl, bow_at_high_x)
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
        grid = []
        for i, x in enumerate(self.x):
            xc = x + (1e-5 * self.L if i == 0 else -1e-5 * self.L if i == stations else 0)
            grid.append(self._section(wet, xc, x, around))
        self.grid = np.array(grid)                                          # (stations+1, around+1, 3)
        y, z = self.grid[:, :, 1], self.grid[:, :, 2]
        area = np.abs(np.sum((y[:, 1:] + y[:, :-1]) * np.diff(z, axis=1), axis=1))   # both halves
        dx = np.diff(self.x)
        am = 0.5 * (area[1:] + area[:-1]) * dx
        self.volume = am.sum()
        self.xb = np.sum(am * 0.5 * (self.x[1:] + self.x[:-1])) / self.volume
        self.beam, self.draft = 2 * y[:, -1].max(), -z.min()
        # the transom: where the bottom turns up more steeply than 25 degrees towards the stern, the flow leaves it
        # (assumed) and the face behind is not part of the shape the water follows
        keel, end = z[:, 0], stations
        while end > 0.7 * stations and keel[end] - keel[end - 1] > math.tan(math.radians(25)) * (self.x[end] - self.x[end - 1]):
            end -= 1
        self.end = end
        yt, zt = y[end], z[end]
        self.transom_depth = float(-zt.min()) if area[end] > 0.01 * area.max() else 0.0
        self.transom_moment = abs(np.sum(0.5 * (yt[1:] + yt[:-1]) * 0.5 * (zt[1:] + zt[:-1]) * np.diff(zt))) * 2
        self.panels = self._panels(self.grid[:end + 1])
        self.wetted = 2 * self.panels.area.sum()

    def _panels(self, grid):
        q = []
        for i in range(len(grid) - 1):
            for j in range(grid.shape[1] - 1):
                q.append((grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]))
        p = Panels(q)
        keep = p.area > 1e-3 * np.median(p.area)
        p = Panels(np.array(q)[keep])
        # the normal must point into the water: away from the centre line
        if np.sum(p.c[:, 1] * p.n[:, 1] * p.area) < 0:
            p = Panels(p.q[:, ::-1, :])
        return p

    def body(self, U, hollow=1.0):
        """The shape the water flows round at speed U: the hull and, behind a submerged transom, the hollow that closes
        it. The hollow is as long as water takes to rise the transom's depth under gravity, U sqrt(2T/g), times
        'hollow' (assumed; at least 4 T so that it stays slender at low speed), leaves the bottom level and tapers
        parabolically. Returns panels (hull first), how many are the hull's, and the waterline (x, half-breadth)."""
        H = self.panels
        e = self.end
        xw, yw = self.x[:e + 1], self.grid[:e + 1, -1, 1]
        T = self.transom_depth
        if T <= 0:
            return H, len(H.c), xw, yw
        length = max(hollow * U * math.sqrt(2 * T / G), 4 * T)
        n = max(int(round(length / (self.L / (len(self.x) - 1)))), 5)
        u = np.linspace(0, 1, n + 1)
        last = self.grid[e]
        tail = np.repeat(last[None], n + 1, axis=0)
        tail[:, :, 0] = self.x[e] + length * u[:, None]
        tail[:, :, 1] *= (1 - u * u)[:, None]
        tail[:, :, 2] *= (1 - u * u)[:, None]
        A = self._panels(tail)
        P = Panels(np.concatenate([H.q, A.q]))
        return P, len(H.c), np.concatenate([xw, tail[1:, -1, 0]]), np.concatenate([yw, tail[1:, -1, 1]])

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

def surface_grid(hull, U, xw, yw_line, per_wave=16, up=0.7, down=1.6, width=1.1, rows=14, min_per_length=30):
    L = hull.L
    lam = 2 * math.pi * U * U / G
    dx = min(L / min_per_length, lam / per_wave)
    x_a = hull.x0 - max(up * L, 0.4 * lam)
    x_b = hull.x1 + max(down * L, 1.2 * lam)
    n_up = max(int(round((hull.x0 - x_a) / dx)), 6)                       # a panel edge at the bow
    n_dn = int(math.ceil((x_b - hull.x0) / dx))
    xe = hull.x0 + dx * np.arange(-n_up, n_dn + 1)
    W = max(width * L, 0.35 * (x_b - hull.x1))
    first = min(dx, W / rows)
    lo, hi = 1.0 + 1e-9, 2.0                                              # row spacing grows from the hull side
    for _ in range(60):
        r = 0.5 * (lo + hi)
        if first * (r ** rows - 1) / (r - 1) > W: hi = r
        else: lo = r
    off = np.concatenate([[0], np.cumsum(first * r ** np.arange(rows))])
    yw = np.interp(xe, xw, yw_line, left=0.0, right=0.0)
    fade = 1 - off / off[-1]                                              # outer lines straighten out
    ye = off[None, :] + yw[:, None] * fade[None, :]
    nx = len(xe) - 1
    q = np.zeros((nx, rows, 4, 3))
    for i in range(nx):
        for j in range(rows):                                             # normal downwards, into the water
            q[i, j] = [(xe[i], ye[i, j], 0), (xe[i], ye[i, j + 1], 0), (xe[i + 1], ye[i + 1, j + 1], 0), (xe[i + 1], ye[i + 1, j], 0)]
    p = Panels(q.reshape(-1, 4, 3))
    assert p.n[:, 2].mean() < -0.9, "surface normals must point down"
    return p, nx, rows


def along_derivative(nx, rows, s):
    """Dawson's four-point upwind difference along each grid line, as a matrix on values at panel centres."""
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

def solve(hull, U, hollow=1.0, dry_from=2.5, dry_at=4.5, **grid):
    """Neumann-Kelvin: U^2 f_xx + g f_z = 0 on the surface. Returns, per rho U^2, the wave drag of the closed shape, the
    vertical force and bow-up moment on the hull itself, and the transom's lost hydrostatic push (N, per rho g).

    A dry transom has air on it, not water: the hydrostatic push on it is missing, which is drag. It dries between depth
    Froude numbers U / sqrt(g T) of dry_from and dry_at (chosen, as in the sim's ThinShipHull)."""
    P, nh, xw, yw = hull.body(U, hollow)
    S, nx, rows = surface_grid(hull, U, xw, yw, **grid)
    np_, ns = len(P.c), len(S.c)
    A_hh = self_term(influence(P, P.c, (1, 2)), P)                        # for the flat-surface flow
    M1 = np.einsum('ijx,ix->ij', A_hh, P.n)
    A_fh = influence(P, S.c, (1, 2))
    A_hf = influence(S, P.c, (1,))
    A_ff = influence(S, S.c, (1,))
    i = np.arange(ns)
    A_ff[i, i, 2] = -0.5                                                  # just below the source sheet
    c = S.c.reshape(nx, rows, 3)
    d = np.concatenate([np.zeros((1, rows)), np.cumsum(np.diff(c[:, :, 0], axis=0), axis=0)]).reshape(ns)
    D = along_derivative(nx, rows, d)
    g = G / (U * U)
    fx = np.concatenate([A_fh[:, :, 0], A_ff[:, :, 0]], axis=1)
    fz = np.concatenate([np.zeros((ns, np_)), A_ff[:, :, 2]], axis=1)     # the hull and its image add to nothing
    M_f = D @ fx + g * fz                                                 # fx is f_x already
    M_h = np.concatenate([M1, np.einsum('ijx,ix->ij', A_hf, P.n)], axis=1)
    sig = np.linalg.solve(np.vstack([M_h, M_f]), np.concatenate([-P.n[:, 0], np.zeros(ns)]))

    stream = np.array([1.0, 0, 0])
    v = np.einsum('ijx,j->ix', A_hh, sig[:np_]) + np.einsum('ijx,j->ix', A_hf, sig[np_:]) + stream
    v0 = np.einsum('ijx,j->ix', A_hh, np.linalg.solve(M1, -P.n[:, 0])) + stream
    speed2 = np.einsum('ix,ix->i', v, v)
    # wave drag: pressure beyond the flat-surface flow, over the whole closed shape, both halves
    dw = 0.5 * (np.einsum('ix,ix->i', v0, v0) - speed2)
    drag = -2 * np.sum(dw * P.n[:, 0] * P.area)
    # sinkage and trim: the whole dynamic pressure, on the hull itself
    F = -(0.5 * (1 - speed2) * P.area)[:, None] * P.n
    F = F[:nh]; r = P.c[:nh]
    xm = hull.x0 + 0.5 * hull.L
    lift = 2 * F[:, 2].sum()
    moment = 2 * np.sum(r[:, 2] * F[:, 0] - (r[:, 0] - xm) * F[:, 2])
    dry = 0.0
    if hull.transom_depth > 0:
        dry = min(max((U / math.sqrt(G * hull.transom_depth) - dry_from) / (dry_at - dry_from), 0.0), 1.0)
    return dict(drag=drag, lift=lift, moment=moment, transom=dry * hull.transom_moment, dry=dry, n=np_ + ns)


def resistance(hull, U, rho=998.7, **kw):
    r = solve(hull, U, **kw)
    return r['drag'] * rho * U * U + r['transom'] * rho * G, r


def floating(t, U, rho=998.7, stations=36, around=8, rounds=5, tow=0.0, **kw):
    """Wave drag of the hull at the sinkage and trim its own flow gives it. t: flow_frame() triangles at rest.
    The weight's centre is taken at the waterline over the resting centre of buoyancy; 'tow' (N m, bow down) is added.
    Returns resistance (N), sinkage (m, + down), trim (rad, + bow up), and the last solution."""
    rest = Hull(t, stations=stations, around=around)
    V0, xb0, xm = rest.volume, rest.xb, rest.x0 + 0.5 * rest.L
    at = lambda s, a: Hull(pose(t, xm, s, a), stations=stations, around=around)
    s = a = 0.0
    hull = rest
    for _ in range(rounds):
        R, r = resistance(hull, U, rho=rho, **kw)
        Fz, My = r['lift'] * rho * U * U, r['moment'] * rho * U * U - tow

        def residual(h):
            return np.array([rho * G * (h.volume - V0) + Fz,
                             -rho * G * (h.volume * (h.xb - xm) - V0 * (xb0 - xm)) + My])
        s1, a1 = s, a
        for _ in range(6):                                                # hydrostatics alone: where it floats
            f = residual(at(s1, a1))
            ds, da = 0.002 * rest.L, 0.004
            J = np.column_stack([(residual(at(s1 + ds, a1)) - f) / ds, (residual(at(s1, a1 + da)) - f) / da])
            step = np.linalg.solve(J, -f)
            step = np.clip(step, [-0.01 * rest.L, -0.015], [0.01 * rest.L, 0.015])
            s1, a1 = s1 + step[0], a1 + step[1]
            if abs(step[0]) < 2e-4 * rest.L and abs(step[1]) < 5e-4:
                break
        moved = max(abs(s1 - s) / rest.L, abs(a1 - a) / 10)
        if moved < 5e-4:
            break
        s, a = s + 0.8 * (s1 - s), a + 0.8 * (a1 - a)
        hull = at(s, a)
    r['moved'] = moved
    return R, s, a, r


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
    for B, label in ((0.02, 'thin (B/L 0.02)'), (0.1, 'standard (B/L 0.1)')):
        tris = wigley_tris(B=B)
        hull = Hull(tris)
        S = hull.wetted
        print(f"Wigley {label}: wetted {S:.4f} m2, volume {hull.volume:.6f} m3 (exact {4 / 9 * B * 0.0625:.6f})")
        print('   Fn     Cw x1000: Michell   panels')
        for Fn in (0.25, 0.30, 0.35, 0.40, 0.50):
            U = Fn * math.sqrt(G)
            q = 0.5 * rho * U * U * S
            print(f"   {Fn:.2f}            {michell_of(tris, 0.0, U) / q * 1000:7.3f}  {resistance(hull, U)[0] / q * 1000:7.3f}")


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


def score(name, errs):
    print(f"total resistance, rms log error over {len(errs)} runs, {name}: {math.sqrt(sum(x * x for x in errs) / len(errs)):.3f}")


def laser(path, speeds=None):
    """The ILCA's physics hull (OBJ: x across, y along with the bow low, z up, as Blender imports the FBX) against
    Day and Nixon's towing tank at 80 kg (fresh water, 15 C)."""
    import csv
    tris = [[(-p[1], p[0], p[2]) for p in t] for t in read_obj(path)]    # x to the bow
    ref = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'ReferenceData', 'day_nixon_2014_reference.csv')
    data = {}
    for r in csv.DictReader(open(ref)):
        if r['series'].startswith('level_80kg') and r['x_name'] == 'speed_kn':
            data.setdefault(float(r['x']), {})[r['quantity']] = float(r['value'])
    target = 0.160                                                          # m3, Day's displaced volume at 80 kg
    lo, hi = min(p[2] for t in tris for p in t), max(p[2] for t in tris for p in t)
    for _ in range(22):
        z = 0.5 * (lo + hi)
        if Hull(tris, z, True, stations=24).volume > target: hi = z
        else: lo = z
    t = flow_frame(tris, z)
    rest = Hull(t)
    print(f"ILCA: length {rest.L:.3f} (tank Lwl 3.791), beam {rest.beam:.3f} (1.103), draft {rest.draft:.3f} (0.094), "
          f"volume {rest.volume:.4f}, wetted {rest.wetted:.3f} (2.959)")
    print('   kn   tank Rr  Michell   level  floating   total/tank: Michell level floating   sink mm (tank)  trim deg (tank)  dry')
    errs = [[], [], []]
    for kn in sorted(data):
        d = data[kn]
        if 'Rr_residuary_N' not in d or (speeds and kn not in speeds):
            continue
        Rt, Rr = d['Rt_N_hull_only_fresh15C'], d['Rr_residuary_N']
        V = kn * 0.514444
        Rm = michell_of(tris if False else [[(-p[0], p[1], p[2] + z) for p in tr] for tr in t], z, V, rho=999.1)
        Rl = resistance(rest, V, rho=999.1)[0]
        Rf, s, a, r = floating(t, V, rho=999.1)
        tot = [(Rt - Rr + x) / Rt for x in (Rm, Rl, Rf)]
        for e, x in zip(errs, tot):
            e.append(math.log(max(x, 1e-6)))
        print(f"   {kn:3.1f}  {Rr:7.2f}  {Rm:7.2f}  {Rl:6.2f}  {Rf:8.2f}        " + '  '.join(f'{x:6.2f}' for x in tot) +
              f"   {s * 1000:6.1f} ({d.get('dynamic_sinkage_over_Lwl_(+down)', float('nan')) * 3791:5.1f})"
              f"  {math.degrees(a):5.2f} ({d.get('dynamic_trim_deg_(+bow_up)', float('nan')):5.2f})  {r['dry']:.1f}"
              + ('' if r['moved'] < 2e-3 else '  not settled'), flush=True)
    for name, e in zip(('Michell', 'panels, level', 'panels, floating'), errs):
        score(name, e)


def delft(folder, nums, speeds=None, float_it=True):
    import michell_check as mc
    import iges_nurbs
    errs = [[], [], []]
    for n in nums:
        h, c = mc.load(folder, n)
        surfs = iges_nurbs.read_surfaces(os.path.join(folder, 'igs', f'SYSSER{n:02d}_surface.igs'))
        surf = max(surfs, key=lambda s: (s.k1 + 1) * (s.k2 + 1))
        tris = mc.surface_triangles(surf, nu=24, nv=60)
        z_wl = min(p[2] for t in tris for p in t) + h['tc0']
        t = flow_frame(tris, z_wl)
        rest = Hull(t)
        print(f"Sysser {n}: L/B {h['lwl0'] / h['bwl0']:.2f}, B/T {h['bwl0'] / h['tc0']:.2f}; length {rest.L:.3f} "
              f"(Lwl {h['lwl0']:.3f}), volume {rest.volume:.5f} ({h['volc0']:.5f}), wetted {rest.wetted:.3f} ({h['sc0']:.3f})")
        print('   Fn     tank Rr   Michell     level  floating   total/tank: Michell level floating   sink mm  trim deg  dry')
        seen = []
        for V, Rt, Rr, Rf in mc.tank(folder, n, h):
            Fn = V / math.sqrt(G * h['lwl0'])
            if Fn < 0.19 or (speeds and not any(abs(Fn - f) < 0.015 for f in speeds)):
                continue
            Rm = mc.michell(c, V)
            old = next((o for o in seen if abs(o[0] - V) < 0.004), None)    # repeated runs: the same flow
            if old:
                _, Rl, Rs, s, a, r = old
            else:
                Rl = resistance(rest, V)[0]
                Rs, s, a, r = floating(t, V) if float_it else (Rl, 0.0, 0.0, dict(dry=0.0, moved=0.0))
                seen.append((V, Rl, Rs, s, a, r))
            tot = [(Rf + x) / Rt for x in (Rm, Rl, Rs)]
            for e, x in zip(errs, tot):
                e.append(math.log(max(x, 1e-6)))
            print(f"   {Fn:.3f}  {Rr:8.3f}  {Rm:8.3f}  {Rl:8.3f}  {Rs:8.3f}        " + '  '.join(f'{x:6.2f}' for x in tot) +
                  f"   {s * 1000:6.1f}    {math.degrees(a):5.2f}   {r['dry']:.1f}" + ('' if r['moved'] < 2e-3 else '  not settled'),
                  flush=True)
    for name, e in zip(('Michell', 'panels, level', 'panels, floating'), errs):
        score(name, e)


if __name__ == '__main__':
    t0 = time.time()
    mode = sys.argv[1] if len(sys.argv) > 1 else 'wigley'
    if mode == 'wigley':
        run_wigley(sys.argv[2:])
    elif mode == 'delft':
        delft(sys.argv[2], [int(a) for a in sys.argv[3:] if a.isdigit()] or [1, 3, 23, 27, 39, 26])
    elif mode == 'laser':
        laser(sys.argv[2], [float(a) for a in sys.argv[3:]])
    print(f"({time.time() - t0:.0f} s)")
