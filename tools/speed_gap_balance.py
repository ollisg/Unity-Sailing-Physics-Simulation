#!/usr/bin/env python3
"""Offline steady force balance of the boat sailing upwind, to split the speed test's gap to Day (2017) into causes.

    python3 -B tools/speed_gap_balance.py

Not the sim: a 2-D balance (boat flat, no yaw balance) that reuses the sim's own laws, so one assumption can be changed
at a time without running Unity:
  sail        the wing law of tools/fit_sail_wing.py (a copy of Air/SailWing.cs), best-drive sheet, flat to hold the heel
  wind drag   Air/Windage.cs: hull topsides, mast, sailor, Day's |sin beta| blend, same wind at every height
  foils       Water/FoilForces.cs: lift slope 2 pi AR/(AR+2), C_D0 0.012, span efficiency 0.85, carry-over, downwash
  hull        Day & Nixon (2014) tank resistance at the sim's displaced volume, or the General hull model as it sails
              (the tank value times 1.11 to 1.16, read off the speed test of 2026-12-09, see below)
With the sail on the 7.06 m2 triangle it reproduced the speed test of 2026-12-09 to 0.03 kn at 6 and 9 kn (3.22 / 4.45
against 3.24 / 4.42) and was about 0.15 kn fast at 12 and 15 kn (heel left out). Read its changes, not its absolute
speeds, there. Since 2026-12-10 the sim puts the sail force on the cloth area (SAIL_AREA), the default here too.

Findings of 2026-12-10: docs/results-log.md. Needs only the standard library.
"""
import csv
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import fit_sail_wing as sw  # noqa: E402

KN = 0.514444
RHO_W, RHO_A = 1025.0, 1.225
TRIANGLE_AREA = 7.06        # luff 5.12 m x foot 2.75 m / 2, without the roach: the sim's sail area before 2026-12-10
SAIL_AREA = 8.35            # the ILCA 7 MKII sail plan with its roach (class rules' widths at 1/4, 1/2, 3/4 leech), the sim's
VOLUME_SHARE = 0.29         # the sim's 0.1629 m3 between the tank's 80 kg (0.16) and 90 kg (0.17) crews
REF = os.path.join(HERE, "..", "ReferenceData", "day_nixon_2014_reference.csv")

# heights above the water (m): hull topsides centre, sailor, mast middle, sail centre of effort
Z = dict(hull=0.17, sailor=0.7, mast=2.6, sail=2.9)


# ---------- hull
def _tank_table():
    t = {}
    with open(REF, encoding="utf-8") as f:
        for r in csv.DictReader(f):
            if r["quantity"] == "drag_area_m2" and r["series"] in ("level_80kg", "level_90kg"):
                t.setdefault(r["series"], []).append((float(r["x"]), float(r["value"])))
    return {k: sorted(v) for k, v in t.items()}


TANK = _tank_table()


def _interp(pts, x):
    if x <= pts[0][0]:
        return pts[0][1]
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        if x <= x1:
            return y0 + (y1 - y0) * (x - x0) / (x1 - x0)
    return pts[-1][1]


def tank(v):
    """Day & Nixon's towed hull resistance (N) at this speed (m/s), level trim, sea water."""
    kn = v / KN
    a80, a90 = _interp(TANK["level_80kg"], kn), _interp(TANK["level_90kg"], kn)
    return 0.5 * RHO_W * v * v * (a80 + VOLUME_SHARE * (a90 - a80))


def general(v):
    """The General hull model as it sails upwind: its ResistanceN less the forward part of the trim-tilted thin-ship
    suction, against the tank at the same speed, from the speed test of 2026-12-09 (3.24 kn +15 %, 4.42 kn +11 %,
    4.85 kn +16 %)."""
    kn = v / KN
    return tank(v) * (1.15 if kn < 3.8 else 1.11 if kn < 4.6 else 1.16)


# ---------- foils (board span 0.709 m, area 0.264 m2, end plate 1.6; rudder 0.747 m, 0.152 m2, 1.3)
AR_B, AR_R = 0.709 ** 2 / 0.264 * 1.6, 0.747 ** 2 / 0.152 * 1.3
GAIN_B = 1 + 1.8 * 0.094 / 0.709


def _foil(alpha, ar, gain=1.0):
    cl = 2 * math.pi * ar / (ar + 2) * alpha * gain
    return cl, 0.012 + cl * cl / (math.pi * 0.85 * ar)


def hydro(v, lee, hull):
    """Side force (N, to windward) and drag (N) of hull, board and rudder at leeway lee (rad), rudder central."""
    q = 0.5 * RHO_W * v * v
    clb, cdb = _foil(lee, AR_B, GAIN_B)
    clr, cdr = _foil(lee - 0.6 * 2 * clb / (math.pi * 0.85 * AR_B), AR_R)
    return q * (0.264 * clb + 0.152 * clr), hull(v) + q * (0.264 * cdb + 0.152 * cdr)


# ---------- wind
def _profile(z, opt):
    zref = opt.get("zref")
    if zref is None:
        return 1.0
    z0 = opt.get("z0", 0.0002)
    return math.log(z / z0) / math.log(zref / z0)


def _apparent(tws, twa, v, lee, z, opt):
    """Apparent wind speed (m/s), its angle off the bow and off the track (deg); the bow is lee rad above the track."""
    t = tws * _profile(z, opt)
    ax, ay = t * math.cos(math.radians(twa)) + v, t * math.sin(math.radians(twa))
    awa_track = math.degrees(math.atan2(ay, ax))
    return math.hypot(ax, ay), awa_track - math.degrees(lee), awa_track


def _sailor_area(beta):
    skin = 0.0769 * (80 * 9.81) ** 0.425 * 1.829 ** 0.725
    front, abeam = 0.326 * skin * 1.075, 0.219 * skin * 0.954
    return (abeam + (front - abeam) * abs(math.sin(math.radians(beta)))) * 0.9 * 0.8   # facing across the boat


def aero(tws, twa, v, lee, opt, flat=1.0, ease=0.0):
    """Force along the track (N), across it (N, to windward) and the sail's own side force (N); the sheet at its best
    drive, eased by 'ease' degrees past it."""
    aws, awa, _ = _apparent(tws, twa, v, lee, Z["sail"], opt)
    area = opt.get("area", SAIL_AREA)
    sw.PLATE_SCALE = sw.TUNNEL_AREA / area      # the tunnel-fitted plate keeps its newtons, as in the sim
    sw.FLAT = flat
    p = dict(sw.SIM)
    best = max(((sw.force(p, awa, 0.5 * s, aws)[0], 0.5 * s) for s in range(int(2 * min(awa, 90)) + 1)))[1]
    fx, fy = sw.force(p, awa, min(best + ease, 90.0), aws)[:2]
    sw.FLAT = 1.0
    q = 0.5 * RHO_A * aws * aws * area
    along = q * (fx * math.cos(lee) + fy * math.sin(lee))
    across = q * (fx * math.sin(lee) - fy * math.cos(lee))
    hull_wind = opt.get("hull_wind", True)
    for part, cda in (("hull", None), ("sailor", None), ("mast", 0.8 * 0.0635 * 0.64 + 0.15 * 0.057 * 5.17)):
        if part == "hull" and not hull_wind:
            continue
        if not opt.get("wind_drag", True):
            break
        o = opt if opt.get("profile_on_wind_drag", True) else dict(opt, zref=None)
        a, b, bt = _apparent(tws, twa, v, lee, Z[part], o)
        if part == "hull":
            cda = 0.816 * (1.45 * 0.256 + (4.34 - 1.45) * 0.256 * abs(math.sin(math.radians(b))))
        elif part == "sailor":
            cda = _sailor_area(b)
        f = 0.5 * RHO_A * a * a * cda
        along -= f * math.cos(math.radians(bt))
        across -= f * math.sin(math.radians(bt))
    return along, across, q * fy


def _leeway(tws, twa, v, opt, flat, hull, ease=0.0):
    lo, hi = 0.0, math.radians(15)
    for _ in range(30):
        lee = 0.5 * (lo + hi)
        side, _ = hydro(v, lee, hull)
        if side + aero(tws, twa, v, lee, opt, flat, ease)[1] > 0:
            hi = lee
        else:
            lo = lee
    return lee


def solve(tws_kn, twa, opt, side_cap):
    """Steady speed (kn): to keep the sail's side force under side_cap the sailor flattens to 0.6, then eases the
    sheet (as the speed test's sailor does, twist left out)."""
    tws, hull = tws_kn * KN, opt.get("hull", general)
    v, flat, ease = 2.0, 1.0, 0.0
    for _ in range(300):
        lee = _leeway(tws, twa, v, opt, flat, hull, ease)
        along, _, sail_side = aero(tws, twa, v, lee, opt, flat, ease)
        if sail_side > side_cap * 1.002:
            if flat > 0.6:
                flat = max(0.6, flat - 0.01)
            else:
                ease += 0.5
        elif sail_side < side_cap * 0.99:
            if ease > 0:
                ease = max(0.0, ease - 0.5)
            elif flat < 1.0:
                flat = min(1.0, flat + 0.01)
        v = max(0.3, v + (along - hydro(v, lee, hull)[1]) / 400.0)
    return v / KN, flat


def main():
    # the heel limit: the sail's side force on the sim's own 15 kn upwind leg of 2026-12-09 (sail on the triangle,
    # 4.85 kn, flat 0.60, heel 8°); a property of the boat's righting moment, so it does not move with the sail area
    old = dict(area=TRIANGLE_AREA)
    lee = _leeway(15 * KN, 45, 4.85 * KN, old, 0.60, general)
    cap = aero(15 * KN, 45, 4.85 * KN, lee, old, 0.60)[2]

    print("1. At Day's (2017) own states, with the sim's laws (flat, tank hull):")
    for tws, twa, kn, share in ((6, 43.6, 3.70, 0.67), (9, 45.0, 4.90, 0.66)):
        v = kn * KN
        lee = _leeway(tws * KN, twa, v, {}, 1.0, tank)
        along = aero(tws * KN, twa, v, lee, {})[0]
        print(f"   {tws} kn wind, {twa}°, {kn} kn: water drag {hydro(v, lee, tank)[1]:5.1f} N (Day's total from his "
              f"Fig. 11: about {tank(v) / share:5.1f} N); the sim's sail less wind drag gives {along:5.1f} N")

    print(f"\n2. Course 45°, the sail's side force held under {cap:.0f} N (the sim's 15 kn heel limit). Speed, kn:")
    cases = [
        ("the sim as it is (speed test 2026-12-10: 3.57 4.76 4.86 5.22)", {}),
        ("sail on the 7.06 m2 triangle (before; test 3.24 4.42 4.83 4.85)", dict(area=TRIANGLE_AREA)),
        ("tank hull instead of the General hull", dict(hull=tank)),
        ("wind drag in a sea-surface profile, stated wind at the sail", dict(zref=Z["sail"])),
        ("sail effective aspect ratio 6 (chosen 4.5)", dict(ar=6.0)),
        ("tank hull + wind profile", dict(hull=tank, zref=Z["sail"])),
        ("ORC wind profile on everything, stated wind at 10 m, z0 0.005", dict(zref=10.0, z0=0.005)),
        ("no wind drag", dict(wind_drag=False)),
    ]
    print(f"   {'':62s}   6 kn    9 kn   12 kn   15 kn")
    for name, opt in cases:
        sw.AR = opt.get("ar", 4.5)
        sw.SLOPE = 2 * math.pi * sw.AR / (sw.AR + 2)
        row = [solve(w, 45, opt, cap)[0] for w in (6, 9, 12, 15)]
        print(f"   {name:62s} " + "  ".join(f"{s:6.2f}" for s in row))
    sw.AR, sw.SLOPE = 4.5, 2 * math.pi * 4.5 / 6.5
    print("   Day (2017) near 45°:                                             ~3.78    4.90    5.25    5.25")


if __name__ == "__main__":
    main()
