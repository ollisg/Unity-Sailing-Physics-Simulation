"""Offline copy of the sim's wave-making resistance (Michell's thin-ship integral, Water/ThinShipHull.cs) for Delft
Systematic Yacht Hull Series hulls, compared with the tank's residuary resistance. For trying changes to the
wave-making model quickly on several hulls before touching the sim.

    python3 -B tools/michell_check.py ResearchMaterial/dsyhs [hull numbers ...] [--sides] [--stern=f] [--depth=f]

Variants tried on 2026-12-10 (docs/results-log.md), none in the sim: --sides puts each source pair on the hull's sides
(Hogner) instead of the centre plane; --stern scales the sources in the run (a weaker stern wave, Wigley's viscous
argument); --depth makes the waves decay faster with depth (the factor on z).

Needs ResearchMaterial/dsyhs/igs/SYSSERnn_surface.igs (from geometriesIGSmodelscale.zip) and the measurement and
hydrostatics workbooks in ResearchMaterial/dsyhs/download (TU Delft, 4TU.ResearchData, CC0). Pure Python.

Tank residuary: Rr = Rt - ITTC 1957 friction in the tank's fresh water (as tools/dsyhs_reference.py), model scale.
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import iges_nurbs, xlsx_read

G = 9.81
RHO = 998.7          # the tank's water; the comparison is in the tank, so no conversion
NX, NZ = 80, 12      # cut cells along and down (the sim uses 160 x 20; checked below that this is close)


def fresh_nu(t):
    table = {15: 1.1386e-6, 16: 1.1092e-6, 17: 1.0811e-6, 18: 1.0542e-6, 19: 1.0284e-6, 20: 1.0037e-6, 21: 0.9802e-6,
             22: 0.9578e-6}
    lo = int(math.floor(t)); return table[lo] + (t - lo) * (table[lo + 1] - table[lo])


def cf(re): return 0.075 / (math.log10(re) - 2.0) ** 2


def surface_triangles(surf, nu=40, nv=90):
    us = [surf.u0 + (surf.u1 - surf.u0) * i / nu for i in range(nu + 1)]
    vs = [surf.v0 + (surf.v1 - surf.v0) * (0.5 - 0.5 * math.cos(math.pi * j / nv)) for j in range(nv + 1)]
    P = [[surf.at(u, v) for v in vs] for u in us]
    tris = []
    for i in range(nu):
        for j in range(nv):
            a, b, c, d = P[i][j], P[i + 1][j], P[i + 1][j + 1], P[i][j + 1]
            tris.append((a, b, c)); tris.append((a, c, d))
    return tris


def cut(tris, z_wl, nx=NX, nz=NZ):
    """Half-breadths on the grid the sim uses: nodes along x between the waterline's ends, cell middles in depth."""
    wet = [t for t in tris if min(p[2] for p in t) < z_wl]
    xs = []
    for t in wet:
        for k in range(3):
            p, q = t[k], t[(k + 1) % 3]
            if (p[2] - z_wl) * (q[2] - z_wl) <= 0 and p[2] != q[2]:
                s = (z_wl - p[2]) / (q[2] - p[2]); xs.append(p[0] + s * (q[0] - p[0]))
            if p[2] <= z_wl: xs.append(p[0])
    xmin, xmax = min(xs), max(xs)
    zmin = min(p[2] for t in wet for p in t) - z_wl
    dx, dz = (xmax - xmin) / nx, -zmin / nz
    y = [[0.0] * nz for _ in range(nx + 1)]
    for i in range(nx + 1):
        xc = xmin + i * dx + (1e-6 if i == 0 else -1e-6 if i == nx else 0)
        segs = []
        for t in wet:
            d = [p[0] - xc for p in t]
            if min(d) > 0 or max(d) < 0: continue
            pts = []
            for k in range(3):
                p, q, dp, dq = t[k], t[(k + 1) % 3], d[k], d[(k + 1) % 3]
                if (dp > 0) != (dq > 0) and dp != dq:
                    f = dp / (dp - dq); pts.append((p[1] + (q[1] - p[1]) * f, p[2] + (q[2] - p[2]) * f - z_wl))
            if len(pts) >= 2: segs.append(pts[:2])
        for j in range(nz):
            zm = zmin + (j + 0.5) * dz
            best = 0.0
            for (s0, z0), (s1, z1) in segs:
                if (z0 - zm) * (z1 - zm) > 0 or z0 == z1: continue
                best = max(best, abs(s0 + (s1 - s0) * (zm - z0) / (z1 - z0)))
            y[i][j] = best
    vol = sum(2 * y[i][j] * dx * dz for i in range(nx + 1) for j in range(nz)) * nx / (nx + 1)
    return dict(y=y, xmin=xmin, xmax=xmax, zmin=zmin, dx=dx, dz=dz, nx=nx, nz=nz, vol=vol, L=xmax - xmin)


def michell(c, U, rho=RHO, stern=1.0, nt=300, lam_max=25.0, fx_fn=None, sides=False, depth=1.0):
    """Michell's integral as ThinShipHull.Michell (the sheet ends at the transom). stern scales the sources in the run
    (where the hull narrows towards the stern): 1 = the theory."""
    nx, nz, dx, dz, zmin, y = c['nx'], c['nz'], c['dx'], c['dz'], c['zmin'], c['y']
    fx = [[(y[i + 1][j] - y[i][j]) / dx for j in range(nz)] for i in range(nx)]
    if fx_fn: fx = fx_fn(c, fx, U)
    if stern != 1.0:
        fx = [[v * (stern if v > 0 else 1.0) for v in row] for row in fx]   # x from the transom: + slope = run (closing)
    k0 = G / (U * U)
    ze = [depth * (zmin + j * dz) for j in range(nz + 1)]
    xe = [i * dx for i in range(nx + 1)]
    tmax = math.log(lam_max + math.sqrt(lam_max ** 2 - 1)); ht = tmax / nt
    total = 0.0
    for it in range(nt + 1):
        lam = math.cosh(it * ht); a = lam * lam * k0; b = lam * k0
        ez = [(math.exp(a * ze[j + 1]) - math.exp(a * ze[j])) / a / depth for j in range(nz)]
        ky = k0 * lam * math.sqrt(max(lam * lam - 1.0, 0.0))
        P = Q = 0.0; sp, cp = 0.0, 1.0
        for i in range(nx):
            if sides:   # Hogner: the two sides' sources at +-y, not on the centre plane: a pair gives cos(ky y)
                col = sum(fx[i][j] * ez[j] * math.cos(ky * 0.5 * (y[i][j] + y[i + 1][j])) for j in range(nz))
            else:
                col = sum(fx[i][j] * ez[j] for j in range(nz))
            th = b * xe[i + 1]; sn, cs = math.sin(th), math.cos(th)
            P += col * (sn - sp) / b; Q += -col * (cs - cp) / b; sp, cp = sn, cs
        total += (0.5 if it in (0, nt) else 1.0) * lam * lam * (P * P + Q * Q)
    return 4 * rho * G * G / (math.pi * U * U) * total * ht


def tank(folder, n, h):
    sheet = xlsx_read.sheets(os.path.join(folder, 'download', 'DSYHS_all_measurements_modelscale.xlsx')).get(f'Sys {n}')
    out, on, temp = [], False, 17.3
    if not sheet: return out
    for r in sheet:
        cells = [v for v in r if v is not None]
        if not cells: continue
        if isinstance(cells[0], str):
            if cells[0].startswith('V ['): continue
            on = cells[0].lower().startswith('bare hull upright')
            if on and '[°C]' in cells: temp = float(cells[cells.index('[°C]') + 1])
            continue
        if on and isinstance(cells[0], float) and len(cells) >= 2:
            V, Rt = cells[0], cells[1]
            rf = 0.5 * 998.7 * V * V * h['sc0'] * cf(V * h['lwl0'] / fresh_nu(temp))
            out.append((V, Rt, Rt - rf, rf))
    return out


def load(folder, n):
    hyd = xlsx_read.sheets(os.path.join(folder, 'download', 'DSYHS_hydrostatics_modelscale.xlsx'))['Canoe body hydrostatics']
    head = hyd[0]; row = next(r for r in hyd[1:] if r and r[0] == n)
    h = {head[i]: row[i] for i in range(min(len(head), len(row)))}
    surfs = iges_nurbs.read_surfaces(os.path.join(folder, 'igs', f'SYSSER{n:02d}_surface.igs'))
    hull = max(surfs, key=lambda s: (s.k1 + 1) * (s.k2 + 1))
    tris = surface_triangles(hull)
    z_keel = min(p[2] for t in tris for p in t)
    c = cut(tris, z_keel + h['tc0'])
    return h, c


if __name__ == '__main__':
    folder = sys.argv[1]
    nums = [int(a) for a in sys.argv[2:] if a.isdigit()] or [1]
    stern = depth = 1.0; sides = '--sides' in sys.argv
    for a in sys.argv[2:]:
        if a.startswith('--stern='): stern = float(a.split('=')[1])
        if a.startswith('--depth='): depth = float(a.split('=')[1])
    for n in nums:
        h, c = load(folder, n)
        print(f"Sysser {n}: L/B {h['lwl0'] / h['bwl0']:.2f}, B/T {h['bwl0'] / h['tc0']:.2f}, Cp {h['cp0']:.3f}; cut length "
              f"{c['L']:.3f} (Lwl {h['lwl0']:.3f}), volume {c['vol']:.5f} ({h['volc0']:.5f})")
        print('   Fn     Rr tank   Michell   ratio')
        for V, Rt, Rr, Rf in tank(folder, n, h):
            Rw = michell(c, V, stern=stern, sides=sides, depth=depth)
            print(f"   {V / math.sqrt(G * h['lwl0']):.3f}  {Rr:8.3f}  {Rw:8.3f}  {Rw / Rr if Rr > 0.05 else float('nan'):6.2f}")
