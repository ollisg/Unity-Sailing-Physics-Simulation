#!/usr/bin/env python3
"""Offline copy of the wing sail model (Assets/Simulation/Air/SailWing.cs), for checking and refitting its numbers.

2-D, boat upright, uniform wind. See docs/sail-model.md.

    python3 tools/fit_sail_wing.py            evaluate the values used in the sim
    python3 tools/fit_sail_wing.py --refit    refit the five upwind numbers

Keep the formulas and values in step with SailWing.cs. Tunnel values are read from
TestResults/sail_wind_benchmark.csv (written by the sail aerodynamics tests).
"""
import csv
import math
import os
import random
import re
import sys

R = math.radians
HERE = os.path.dirname(os.path.abspath(__file__))
BENCH = os.path.join(HERE, "..", "TestResults", "sail_wind_benchmark.csv")

# chosen from theory
AR = 4.5
SLOPE = 2 * math.pi * AR / (AR + 2)
CAMBER_EFFECT = 0.65
LUFF_EMPTY_DEG, LUFF_FULL_DEG = 0.0, 10.0       # the refill delay (SailWing.refillTime) has no settled-flow effect
DEPTH = 0.10                                    # camber of the sail, depth / chord
# depowering, after Day (2017); 1 and 0 = full sail, which is what every fit and check here uses
FLAT, TWIST, TWIST_DRAG = 1.0, 0.0, 8.0
# fitted to the ILCA 7 wind tunnel, whose coefficients are on the 7.06 m2 triangle (luff x foot / 2)
PLATE = 1.378
PULL_4, PULL_7 = 0.094, 0.23
# areas (m2): the force coefficients here are on SAIL_AREA, the sail's cloth area with its roach from the class sail plan
# (BoomRig.ClothArea, since 2026-12-10); the plate force is scaled to it so that it stays as measured in newtons.
# SAIL_AREA = TUNNEL_AREA gives the model used before 2026-12-10.
TUNNEL_AREA, SAIL_AREA = 7.06, 8.35
PLATE_SCALE = TUNNEL_AREA / SAIL_AREA
# chosen 2026-12-05: lift bends over to its maximum as linear*cap / (linear^n + cap^n)^(1/n); 0 = hard cap (min),
# which was fitted to max_lift 1.47, loss 0.0082, stall 14, width 50, viscous 0.042
KNEE = 2.0
# fitted to the ORC mainsail table (with KNEE = 2; --refit, best of four seeds, rounded)
SIM = dict(max_lift=1.67, loss=0.0105, stall=20.0, width=45.0, viscous=0.032)

# Day (2017) Table 1, ORC "low lift" mainsail: apparent wind angle -> (lift, viscous drag)
ORC = {28: (1.347, 0.033), 60: (1.239, 0.113), 90: (1.125, 0.383), 120: (0.838, 0.969)}
ORC_NOT_FITTED = {150: (0.296, 1.316), 180: (-0.112, 1.345)}
# The same table below the angle of maximum lift: reported, not fitted. Day argues that there a sheet eased by X
# acts like sailing X closer to the wind, so these also stand for an eased or pinching sail. Compared at attack =
# apparent wind angle (boom on the centreline at these angles, assumed).
ORC_SMALL = {7: (0.862, 0.026), 9: (1.052, 0.023), 12: (1.164, 0.023)}


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def unit(x, y):
    m = math.hypot(x, y)
    return (x / m, y / m) if m > 1e-5 else (0.0, 0.0)


def force(p, awa, sheet, speed=4.0):
    """Returns drive and side coefficients on SAIL_AREA (side positive to leeward), lift, drag, angle of attack."""
    w = (-math.cos(R(awa)), math.sin(R(awa)))        # the wind blows towards (x forward, y to the boom side)
    c = (-math.cos(R(sheet)), math.sin(R(sheet)))    # chord, mast -> leech
    cos_a = max(-1.0, min(1.0, w[0] * c[0] + w[1] * c[1]))
    alpha = math.degrees(math.acos(cos_a))
    sin_a = math.sin(R(alpha))
    across = unit(w[0] - cos_a * c[0], w[1] - cos_a * c[1])
    d = across[0] * w[0] + across[1] * w[1]
    lift_dir = unit(across[0] - d * w[0], across[1] - d * w[1])

    filled = smooth(LUFF_EMPTY_DEG, LUFF_FULL_DEG, alpha)
    cap = max(0.5, p["max_lift"] - p["loss"] * abs(sheet))
    linear = max(0.0, SLOPE * (R(alpha) + CAMBER_EFFECT * 2 * DEPTH))
    shaped = linear * cap / (linear ** KNEE + cap ** KNEE) ** (1 / KNEE) if KNEE > 0 else min(linear, cap)
    cl = shaped * filled * FLAT
    cd = p["viscous"] + cl * cl * ((1 + TWIST_DRAG * TWIST * TWIST) / (math.pi * AR) + 0.005) + 0.08 * (1 - filled)

    pull = PULL_4 + (PULL_7 - PULL_4) * max(0.0, min(1.0, (speed - 4) / 3))
    along = 1.0 if alpha <= 130 else sin_a / math.sin(R(130))
    s = smooth(p["stall"], p["stall"] + p["width"], alpha)
    f = [(1 - s) * (cl * lift_dir[i] + cd * w[i]) + s * along * PLATE_SCALE * (PLATE * across[i] - pull * c[i]) for i in (0, 1)]
    return f[0], f[1], f[0] * lift_dir[0] + f[1] * lift_dir[1], f[0] * w[0] + f[1] * w[1], alpha


def orc(awa, table=ORC):
    """ORC lift, total drag (induced drag with the model's aspect ratio) and drive."""
    cl, cdv = table[awa]
    cd = cdv + cl * cl * (1 / (math.pi * AR) + 0.005)
    return cl, cd, cl * math.sin(R(awa)) - cd * math.cos(R(awa))


def trimmed(p, awa):
    """Sheet angle (0.5 deg steps) that gives the most drive."""
    sheets = (i * 0.5 for i in range(181) if i * 0.5 <= min(awa, 90))
    return max((force(p, awa, s) + (s,) for s in sheets), key=lambda r: r[0])


def upwind_error(p):
    e = 0.0
    for awa in ORC:
        cl, cd, drive = orc(awa)
        fx, _, m_cl, m_cd, _, _ = trimmed(p, awa)
        e += ((m_cl - cl) / 0.08) ** 2 + ((m_cd - cd) / 0.08) ** 2 + ((fx - drive) / 0.06) ** 2
    return e / len(ORC)


def tunnel_rows():
    rows = []
    with open(BENCH, encoding="utf-8-sig") as f:
        for r in csv.DictReader(f):
            m = re.match(r"W (\d) m/s AWA (\d+)\D+sheet (\d+)\D+(drive CFx|side CFy)", r["check"])
            if m:
                rows.append((float(m[1]), float(m[2]), float(m[3]), m[4][-3:],
                             float(r["tunnel"]), float(r["tolerance"]), float(r["model"])))
    return rows


def tunnel(p, rows):
    """Passed checks, mean squared error in tolerances, largest difference from the sim's own values."""
    passed, error, apart = 0, 0.0, 0.0
    for speed, awa, sheet, axis, ref, tol, sim in rows:
        fx, fy, *_ = force(p, awa, sheet, speed)
        value = (fx if axis == "CFx" else -fy) * SAIL_AREA / TUNNEL_AREA    # on the tunnel's area
        passed += abs(value - ref) <= tol
        error += ((value - ref) / tol) ** 2
        apart = max(apart, abs(value - sim))
    return passed, error / len(rows), apart


def refit(rows, seeds=4, steps=3000):
    ranges = dict(max_lift=(1.2, 1.9), loss=(0.0, 0.016), stall=(14.0, 60.0), width=(8.0, 60.0), viscous=(0.02, 0.12))
    cost = lambda q: upwind_error(q) + 0.3 * tunnel(q, rows)[1]
    results = []
    for seed in range(1, seeds + 1):
        random.seed(seed)
        best = dict(max_lift=1.42, loss=0.0065, stall=20.0, width=43.0, viscous=0.058)
        best_cost = cost(best)
        for i in range(steps):
            q = dict(best)
            for k in random.sample(list(ranges), random.randint(1, 3)):
                lo, hi = ranges[k]
                q[k] = min(hi, max(lo, q[k] + random.gauss(0, (hi - lo) * (0.2 if i < steps // 2 else 0.03))))
            c = cost(q)
            if c < best_cost:
                best, best_cost = q, c
        print(f"seed {seed}: cost {best_cost:.3f}  " + "  ".join(f"{k} {v:.4f}" for k, v in best.items()))
        results.append((best_cost, best))
    return min(results, key=lambda r: r[0])[1]


def report(p, rows):
    passed, _, apart = tunnel(p, rows)
    print(f"wind tunnel: {passed} / {len(rows)} within tolerance (largest difference from the sim's values {apart:.3f})")
    print("\nAWA | lift model/ORC | drag model/ORC | drive model/ORC | side | sheet, attack")
    for table, note in ((ORC, ""), (ORC_NOT_FITTED, "  not fitted")):
        for awa in table:
            cl, cd, drive = orc(awa, table)
            fx, fy, m_cl, m_cd, alpha, sheet = trimmed(p, awa)
            print(f"{awa:3} | {m_cl:5.2f} / {cl:5.2f} | {m_cd:.2f} / {cd:.2f} | {fx:.2f} / {drive:.2f} | {fy:.2f} | "
                  f"{sheet:.1f}, {alpha:.0f}{note}")
    print("\nORC at small angles (not fitted), same angle of attack with the boom at 0 and 20 deg:")
    print("attack | ORC lift, drag | model sheet 0: lift, drag | model sheet 20: lift, drag")
    for attack in ORC_SMALL:
        cl, cd, _ = orc(attack, ORC_SMALL)
        cells = []
        for sheet in (0, 20):
            _, _, m_cl, m_cd, _ = force(p, attack + sheet, sheet)
            cells.append(f"{m_cl:.2f} ({100 * (m_cl / cl - 1):+.0f} %), {m_cd:.2f}")
        print(f"{attack:6} | {cl:.2f}, {cd:.2f} | {cells[0]} | {cells[1]}")
    print("\nclose-hauled (apparent wind 32 deg, 8 m/s): sheet, side, drive")
    for sheet in range(0, 33, 4):
        fx, fy, *_ = force(p, 32, sheet, 8.0)
        print(f"  {sheet:2}  {fy:5.2f}  {fx:5.2f}")


if __name__ == "__main__":
    data = tunnel_rows()
    if "--refit" in sys.argv:
        values = refit(data)
        print()
    else:
        values = SIM
    report(values, data)
