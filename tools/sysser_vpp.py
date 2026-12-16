"""Reference velocity prediction (VPP) for the sailing Delft Sysser 1: a speed polar from the Delft tank data and a
published sail force method, with none of the simulation's force models. Pure Python.

What is what (the author's rule: say what is measured, published, assumed or chosen):
- Hull, keel and rudder forces: MEASURED. Delft Systematic Yacht Hull Series, Sysser 1 with the series' standard keel
  and rudder (TU Delft, 4TU.ResearchData, doi 10.4121/21501402, CC0; ReferenceData/dsyhs_sysser01_appended.csv):
  upright resistance (Fn 0.13 to 0.45) and resistance and side force at heel 0, 10, 20, 30 deg over a leeway sweep
  (Fn 0.20 to 0.45). Scaled to the 10 m boat by Froude (x6.25) with ITTC 1957 friction on hull, keel and rudder.
  Above Fn 0.45 (8.7 kn): the bare hull's measured rise (ReferenceData/dsyhs_sysser01_full_scale.csv, to Fn 0.60)
  plus the appendages' share at Fn 0.45 growing with V^2 (EXTRAPOLATED). Outside the heeled runs' speeds the fitted
  side-force and induced-drag terms are held at the nearest measured speed (EXTRAPOLATED).
- Righting moment: the Sysser 1 hull lines (Assets/Graphics/Models/DSYHS/Sysser01.obj, from the Delft geometry) cut at
  each heel at the displaced volume, with the boat's centre of mass (below). Keel buoyancy left out, as in the sim.
- Sail forces: PUBLISHED method. The ORC VPP Documentation (Offshore Racing Congress, 2025, section 5): the mainsail's
  "low" lift and drag coefficients against apparent wind angle (the IMS / Hazen table), the quadratic viscous drag
  factor, induced drag CL^2 A / (pi heff^2) with the effective span factor easing from 1.45 at 20 deg to 0.80 at 80 deg
  of apparent wind, depowering by flat (lift x flat, down to 0.53) and reef (area x reef^2, centre of effort height
  x reef). Read from the document; its own fine print (twist function, cd multiplier, blanketing) is left out.
- The boat (shared with the sim's 'Delft Sysser 1 Sailing', ASSUMED there, see docs/boats.md): 9413 kg, centre of mass
  0.22 m below the water, one 75.2 m2 mainsail, mast 18 m above the deck, boom 8.2 m. Wind the same at every height
  (as the sim). No crew weight, flat water.
- CHOSEN here: boom 2.3 m above the deck, centre of effort 0.39 of the luff above the boom (ORC's main formula),
  hydrodynamic side force centre 0.45 of the total draft below the water, windage of mast and hull (Cd 1.0 and 0.8),
  the effective-span base height = the sail head above the water, heel limited to the tank's 30 deg.

    python3 -B tools/sysser_vpp.py              # polar table to stdout and TestResults/sysser_vpp_polar.csv
    python3 -B tools/sysser_vpp.py --span 0.8   # induced drag sensitivity: effective span x0.8
"""
import csv, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, HERE)
from dsyhs_reference import cf, RHO_SEA, NU_SEA

G, RHO_AIR, KN = 9.81, 1.225, 0.514444
LAM = 6.25                                   # model to full size (the 10 m boat)

# ---- the boat (shared definition, assumed in the sim; see the docstring)
MASS = 9412.6
KG = -0.22                                   # centre of mass height above the water (m), sim stability report 2026-12-14
SAIL_AREA = 75.2
MAST_ABOVE_DECK, BOOM_LENGTH = 18.0, 8.2
BOOM_ABOVE_DECK = 2.3                        # chosen
CLR_SHARE = 0.45                             # chosen: side force centre, share of the total draft below the water

# ---- ORC VPP Documentation 2025, Table 5.1, mainsail, low set (published)
BETA = [0, 7, 9, 12, 28, 60, 90, 120, 150, 180]
CL_MAIN = [0.00000, 0.86207, 1.05172, 1.16379, 1.34698, 1.35345, 1.26724, 0.93103, 0.38793, -0.11207]
CD_MAIN = [0.04310, 0.02586, 0.02328, 0.02328, 0.03259, 0.11302, 0.38250, 0.96888, 1.31578, 1.34483]
KPM = 0.01379                                # quadratic viscous drag factor x CL^2
FLAT_MIN = 0.53
MAX_LEEWAY = 15.0                            # chosen: beyond the tank's 12 deg the keel is taken as stalled
SPAN_CORR = 1.1 + 0.5 * (0.68 + 0.31 * 1.0 - 1.1)   # eq. 5.42 with roach 0.2, fractionality 1, no overlap: 1.045


def interp(x, xs, ys):
    if x <= xs[0]: return ys[0]
    if x >= xs[-1]: return ys[-1]
    for i in range(1, len(xs)):
        if x <= xs[i]:
            t = (x - xs[i - 1]) / (xs[i] - xs[i - 1])
            return ys[i - 1] + t * (ys[i] - ys[i - 1])


def kh_eff(awa):
    """Effective span factor against apparent wind angle: 1.45 at 20 deg to 0.80 at 80 deg (ORC, Figure 5.15 ends)."""
    return interp(awa, [20.0, 80.0], [1.45, 0.80])


# ---- the hull lines: deck height, draft, righting arm
def load_obj(path):
    v, t = [], []
    for line in open(path):
        p = line.split()
        if not p: continue
        if p[0] == 'v': v.append(tuple(float(c) * LAM for c in p[1:4]))
        elif p[0] == 'f': t.append(tuple(int(c.split('/')[0]) - 1 for c in p[1:4]))
    return v, t


def clip_below(poly):
    out = []
    for k in range(len(poly)):
        p, q = poly[k], poly[(k + 1) % len(poly)]
        pin, qin = p[1] <= 0.0, q[1] <= 0.0
        if pin: out.append(p)
        if pin != qin:
            s = -p[1] / (q[1] - p[1])
            out.append(tuple(p[i] + s * (q[i] - p[i]) for i in range(3)))
    return out


def immersed(verts, tris, heel, sink):
    """Volume and centre (x across, y up) of the hull below the water, heeled to +x by heel (deg), sunk by sink."""
    c, s = math.cos(math.radians(heel)), math.sin(math.radians(heel))
    w = [(x * c + y * s, -x * s + y * c - sink, z) for x, y, z in verts]   # rotate about the bow-stern axis
    vol = mx = my = 0.0
    for tr in tris:
        poly = clip_below([w[i] for i in tr])
        for k in range(1, len(poly) - 1):
            a, b, d = poly[0], poly[k], poly[k + 1]
            ny = (b[2] - a[2]) * (d[0] - a[0]) - (b[0] - a[0]) * (d[2] - a[2])
            cx, cy = (a[0] + b[0] + d[0]) / 3.0, (a[1] + b[1] + d[1]) / 3.0
            dv = 0.5 * ny * cy                    # divergence theorem on (0, y, 0); the lid at y = 0 adds nothing
            vol += dv; mx += dv * cx; my += dv * cy * 0.5
    return vol, (mx / vol if vol else 0.0), (my / vol if vol else 0.0)


def righting_arms(verts, tris, vol_target, heels):
    """Righting arm GZ (m) at each heel: buoyancy centre to the centre of mass, across, in the water's frame."""
    out = []
    for h in heels:
        lo, hi = -1.5, 1.5
        for _ in range(40):
            mid = 0.5 * (lo + hi)
            v, _, _ = immersed(verts, tris, h, mid)
            if v > vol_target: hi = mid
            else: lo = mid
        v, bx, _ = immersed(verts, tris, h, 0.5 * (lo + hi))
        gx = KG * math.sin(math.radians(h))      # the centre of mass (0, KG) turned with the boat; the sinkage moves both alike
        out.append(bx - gx if h > 0 else 0.0)
    return out


# ---- the tank data, scaled to full size
def friction(V, parts):
    return sum(0.5 * RHO_SEA * V * V * s * cf(V * c / NU_SEA) for s, c in parts)


def load_tank():
    path = os.path.join(ROOT, 'ReferenceData', 'dsyhs_sysser01_appended.csv')
    rows = [r for r in csv.DictReader(l for l in open(path) if not l.startswith('#'))]
    model = [(0.642534, 1.6), (0.1539, 0.5 * (0.414 + 0.262)), (0.055, 0.5 * (0.124 + 0.096))]
    full = [(s * LAM * LAM, c * LAM) for s, c in model]
    pts = []
    for r in rows:
        Vm = float(r['V_m_s']); Vf = Vm * math.sqrt(LAM)
        rt = (float(r['Rt_sea_N']) - friction(Vm, model)) * LAM ** 3 + friction(Vf, full)
        pts.append(dict(cond=r['condition'], heel=float(r['heel_deg']), Fn=float(r['Fn']), V=Vf,
                        lee=float(r['leeway_deg']), Rt=rt, side=float(r['side_sea_N']) * LAM ** 3))
    return pts, full


def fit_line(xs, ys):
    n = len(xs); mx = sum(xs) / n; my = sum(ys) / n
    sxx = sum((x - mx) ** 2 for x in xs)
    if sxx < 1e-12: return 0.0, my
    k = sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / sxx
    return k, my - k * mx


class Hull:
    def __init__(self):
        pts, self.full = load_tank()
        up = sorted((p for p in pts if p['cond'] == 'upright'), key=lambda p: p['Fn'])
        self.up_fn = [p['Fn'] for p in up]; self.up_R = [p['Rt'] for p in up]
        bare = [r for r in csv.DictReader(l for l in open(os.path.join(ROOT, 'ReferenceData', 'dsyhs_sysser01_full_scale.csv'))
                                          if not l.startswith('#')) if r['condition'] == 'upright']
        self.bare_fn = [float(r['Fn']) for r in bare]; self.bare_R = [float(r['Rt_sea_N']) for r in bare]
        # per heel and speed group: side = a * leeway + b ; Rt = c + k * side^2
        groups = {}
        for p in pts:
            if p['cond'] != 'yawed': continue
            key = (p['heel'], round(p['Fn'] / 0.05) * 0.05)
            groups.setdefault(key, []).append(p)
        self.fits = {}
        for (h, fn), g in groups.items():
            if len(g) < 2: continue
            a, b = fit_line([p['lee'] for p in g], [p['side'] for p in g])
            k, c = fit_line([p['side'] ** 2 for p in g], [p['Rt'] for p in g])
            V = sum(p['V'] for p in g) / len(g)
            dR = 0.0 if h == 0 else (c - self.upright(V)) / (V * V)   # heel's added resistance, a coefficient of V^2
            self.fits.setdefault(h, []).append((fn, a / (V * V), b / (V * V), max(k, 0.0) * V * V, dR))
        for h in self.fits: self.fits[h].sort()
        self.heels = sorted(self.fits)

    def upright(self, V):
        fn = V / math.sqrt(G * 10.0)
        if fn <= self.up_fn[-1]: return interp(fn, self.up_fn, self.up_R) if fn >= self.up_fn[0] else self.up_R[0] * (fn / self.up_fn[0]) ** 2
        f0 = self.up_fn[-1]
        extra = self.up_R[-1] - interp(f0, self.bare_fn, self.bare_R)
        return interp(min(fn, self.bare_fn[-1]), self.bare_fn, self.bare_R) * (1.0 if fn <= self.bare_fn[-1] else (fn / self.bare_fn[-1]) ** 2) \
            + extra * (fn / f0) ** 2

    def coeffs(self, heel, V):
        fn = V / math.sqrt(G * 10.0)
        def at(h):
            f = self.fits[h]
            return [interp(fn, [x[0] for x in f], [x[i] for x in f]) for i in range(1, 5)]
        hs = self.heels
        if heel <= hs[0]: return at(hs[0])
        if heel >= hs[-1]: return at(hs[-1])
        for i in range(1, len(hs)):
            if heel <= hs[i]:
                t = (heel - hs[i - 1]) / (hs[i] - hs[i - 1])
                lo, hi = at(hs[i - 1]), at(hs[i])
                return [l + t * (u - l) for l, u in zip(lo, hi)]

    def forces(self, V, heel, side):
        """Resistance (N) and leeway (deg) carrying a horizontal side force side (N) at speed V (m/s) and heel."""
        a, b, kk, dR = self.coeffs(heel, V)
        V2 = V * V
        lee = (side - b * V2) / (a * V2) if a > 0 else 0.0
        R = self.upright(V) + max(dR, 0.0) * V2 + kk / V2 * side * side
        return R, lee


class Boat:
    def __init__(self, span_factor=1.0):
        verts, tris = load_obj(os.path.join(ROOT, 'Assets', 'Graphics', 'Models', 'DSYHS', 'Sysser01.obj'))
        self.vol = MASS / RHO_SEA
        mid = [v for v in verts if abs(v[2]) < 0.3]
        self.deck = max(v[1] for v in mid)                         # deck height amidships above the water
        canoe_draft = -min(v[1] for v in verts)
        self.draft = canoe_draft + 0.219 * LAM                    # plus the keel's span
        self.z_clr = CLR_SHARE * self.draft
        luff = 2.0 * SAIL_AREA / BOOM_LENGTH                       # a triangle of the same area
        luff = min(luff, MAST_ABOVE_DECK - BOOM_ABOVE_DECK - 0.3)
        self.luff = luff
        self.z_boom = self.deck + BOOM_ABOVE_DECK
        self.span_factor = span_factor
        self.heels = [0, 5, 10, 15, 20, 25, 30, 35, 40]
        self.gz = righting_arms(verts, tris, self.vol, self.heels)
        self.hull = Hull()
        self.windage = 1.0 * 0.20 * (MAST_ABOVE_DECK + self.deck) + 0.8 * 3.17 * self.deck   # Cd x area, chosen

    def rm(self, heel):
        return MASS * G * interp(heel, self.heels, self.gz)

    def sail(self, Vt, twa, V, heel, flat, reef):
        """Drive and heeling force (N, the sail's own plane) and heeling moment (N m)."""
        wx = V + Vt * math.cos(math.radians(twa)); wy = Vt * math.sin(math.radians(twa))
        va = math.hypot(wx, wy); awa = math.degrees(math.atan2(wy, wx))
        # the heeled sail sees the wind component across the mast only
        wy_e = wy * math.cos(math.radians(heel))
        va_e = math.hypot(wx, wy_e); awa_e = math.degrees(math.atan2(wy_e, wx))
        area = SAIL_AREA * reef * reef
        z_ce = self.z_boom + 0.39 * self.luff * reef
        b = self.z_boom + self.luff * reef
        h_eff = SPAN_CORR * kh_eff(awa_e) * b * self.span_factor
        cl = flat * interp(awa_e, BETA, CL_MAIN)
        cd = interp(awa_e, BETA, CD_MAIN) + KPM * cl * cl + cl * cl * area / (math.pi * h_eff * h_eff)
        q = 0.5 * RHO_AIR * va_e * va_e
        L, D = q * area * cl, q * area * cd
        Dw = 0.5 * RHO_AIR * va * va * self.windage
        ra = math.radians(awa_e); rw = math.radians(awa)
        drive = L * math.sin(ra) - D * math.cos(ra) - Dw * math.cos(rw)
        heelf = L * math.cos(ra) + D * math.sin(ra)
        return drive, heelf, heelf * (z_ce + self.z_clr), awa

    def balance(self, Vt, twa, V, flat, reef):
        """Heel where the sail's moment meets the righting moment; returns net drive (N), heel, leeway, awa."""
        lo, hi = 0.0, 30.0
        if self.sail(Vt, twa, V, hi, flat, reef)[2] > self.rm(hi): return None
        for _ in range(25):
            h = 0.5 * (lo + hi)
            if self.sail(Vt, twa, V, h, flat, reef)[2] > self.rm(h): lo = h
            else: hi = h
        h = 0.5 * (lo + hi)
        drive, heelf, _, awa = self.sail(Vt, twa, V, h, flat, reef)
        side = heelf * math.cos(math.radians(h))
        R, lee = self.hull.forces(V, h, side)
        return drive - R, h, lee, awa

    def speed(self, Vt, twa, flat, reef):
        # the fastest speed with drive to spare: scan down from 16 kn (at low speed the keel cannot carry the side force,
        # so the net drive is not monotonic), then bisect up to the crossing above it
        ok = lambda b: b is not None and b[0] > 0 and abs(b[2]) <= MAX_LEEWAY
        step = 0.25 * KN
        V = 16.0 * KN
        while V > step and not ok(self.balance(Vt, twa, V, flat, reef)): V -= step
        if V <= step: return None
        lo, hi = V, V + step
        for _ in range(20):
            V = 0.5 * (lo + hi)
            if ok(self.balance(Vt, twa, V, flat, reef)): lo = V
            else: hi = V
        b = self.balance(Vt, twa, lo, flat, reef)
        return (lo,) + b[1:] if b else None

    def best(self, Vt, twa):
        best = None
        for reef in (1.0, 0.95, 0.9, 0.85, 0.8, 0.75, 0.7, 0.6, 0.5):
            for flat in (1.0, 0.95, 0.9, 0.85, 0.8, 0.75, 0.7, 0.65, 0.6, 0.53):
                r = self.speed(Vt, twa, flat, reef)
                if r and (best is None or r[0] > best[0][0]): best = (r, flat, reef)
        return best


def main(argv):
    span = 1.0
    if '--span' in argv: span = float(argv[argv.index('--span') + 1])
    boat = Boat(span)
    print(f'# Sysser 1 reference VPP: mass {MASS:.0f} kg, sail {SAIL_AREA} m2, deck {boat.deck:.2f} m, draft {boat.draft:.2f} m, '
          f'boom {boat.z_boom:.2f} m and luff {boat.luff:.2f} m above the water / boom, span factor x{span}')
    print('# righting arm m: ' + ', '.join(f'{h}:{g:.2f}' for h, g in zip(boat.heels, boat.gz)))
    tws_list = [4, 6, 8, 10, 12, 14, 15, 16, 20]
    twa_list = [35, 40, 45, 50, 55, 60, 70, 80, 90, 100, 110, 120, 135, 150, 165, 180]
    out = [['tws_kn', 'twa_deg', 'speed_kn', 'vmg_kn', 'heel_deg', 'leeway_deg', 'awa_deg', 'flat', 'reef', 'extrapolated']]
    print('tws twa  speed  vmg   heel  lee   awa  flat reef')
    for tws in tws_list:
        for twa in twa_list:
            r = boat.best(tws * KN, twa)
            if r is None:
                out.append([tws, twa, '', '', '', '', '', '', '', '']); continue
            (V, h, lee, awa), flat, reef = r
            fn = V / math.sqrt(G * 10.0)
            ext = 'speed' if fn > 0.454 or fn < 0.126 else ('heeled' if h > 0.5 and (fn < 0.25 or fn > 0.455) else '')
            row = [tws, twa, round(V / KN, 2), round(V / KN * math.cos(math.radians(twa)), 2), round(h, 1), round(lee, 1),
                   round(awa, 1), flat, reef, ext]
            out.append(row)
            print(f'{tws:3d} {twa:3d} {V / KN:6.2f} {row[3]:5.2f} {h:5.1f} {lee:5.1f} {awa:5.1f} {flat:4.2f} {reef:4.2f} {ext}')
    path = os.path.join(ROOT, 'TestResults', 'sysser_vpp_polar.csv' if span == 1.0 else f'sysser_vpp_polar_span{span:g}.csv')
    with open(path, 'w', newline='') as f: csv.writer(f).writerows(out)
    print('wrote', os.path.relpath(path, ROOT))


if __name__ == '__main__':
    main(sys.argv[1:])
