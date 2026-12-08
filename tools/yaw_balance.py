#!/usr/bin/env python3
"""Weather helm by hand, and two checks against published ILCA 7 measurements. Standard library only, no Unity.

    python3 tools/yaw_balance.py

1. The turning balance written out, fed with the sail force and positions of the last helm probe (../helm.csv).
2. The same formula for the conditions of an on-water tacking study (Semb et al. 2025), with assumed ranges,
   beside the rudder angle read from its figures (ilca_manoeuvre_reference.csv).
3. Downwind sail turning moment against the ILCA 7 wind tunnel (Magnander and Larsson, data on Zenodo,
   record 7905073, CC BY 4.0). Needs the data file in ResearchMaterial/ (not tracked).

None of this runs the simulator. Part 1 shares the sim's sail force, positions and hull formula, so it checks the
arithmetic of the balance, not the physics.
"""
import csv, math, os, random, re
from fit_sail_wing import force, SIM

HERE = os.path.dirname(os.path.abspath(__file__))
RHO = 1025.0
KNOT = 0.514444
# blades as the sim measures them from the mesh (docs/hydrodynamics.md)
BOARD_AREA, BOARD_AR = 0.264, 3.0
RUDDER_AREA, RUDDER_AR = 0.152, 4.8
RUDDER_INFLOW = 0.9          # share of the boat speed at the rudder (Day 2017)
DOWNWASH = 0.6               # share of the far-wake value 2 CL / (pi AR) (the sim's choice)


def lift_slope(ar):
    """Lift per radian of an unswept blade (Whicker and Fehlner, the form Day 2017 uses)."""
    return 5.7 * ar / (1.8 + math.sqrt(ar * ar + 4.0))


def hull_moment(speed, leeway_deg, heel_deg, mass=167.0):
    """The hull's own turning moment at leeway (Day 2017 eq. 13-14), N m towards the wind."""
    phi = min(abs(heel_deg), 35.0)
    volume = (0.0002164 * mass - 0.014572) * (1 + 0.00966 * phi + 0.00134 * phi * phi)
    return 0.5 * math.pi * RHO * speed * speed * math.radians(leeway_deg) * volume


def helm(S, D, x_ce, y_ce, y_res, x_board, x_rudder, speed, leeway_deg, heel_deg, other, wet=None):
    """Steady rudder angle (degrees, + = weather helm).

    S, D       sail force across and along the boat's course (N)
    x_ce, y_ce where it acts: ahead of and to leeward of the centre of mass (m)
    y_res      how far to leeward of the centre of mass the water's drag acts (m)
    x_board, x_rudder   where the blades' side forces act, ahead of the centre of mass (m)
    other      remaining moments towards the wind: wind drag on the boat, hull cross-flow (N m)
    """
    area, ar, inflow = wet or (RUDDER_AREA, RUDDER_AR, RUDDER_INFLOW)    # wet = the rudder as logged by the probe
    # turning moments about the centre of mass add to zero, and board + rudder carry the side force S
    f_rudder = (D * (y_ce - y_res) + S * (x_board - x_ce) + hull_moment(speed, leeway_deg, heel_deg) + other) \
               / (x_board - x_rudder)
    f_board = S - f_rudder
    cl_board = f_board / (0.5 * RHO * speed ** 2 * BOARD_AREA)
    cl_rudder = f_rudder / (0.5 * RHO * (inflow * speed) ** 2 * area)
    attack = math.degrees(cl_rudder / lift_slope(ar))
    downwash = math.degrees(DOWNWASH * 2 * cl_board / (math.pi * BOARD_AR))
    # leeway already gives the centred rudder an angle of attack; the board's wake takes some of it away
    return attack - leeway_deg + downwash, f_rudder


def steady(case):
    """Whether the rudder held still (within 5 degrees) over the 4 s the probe averages."""
    with open(os.path.join(HERE, "..", "TestResults", "helm_series.csv"), encoding="utf-8-sig") as f:
        a = [float(r["helm_deg"]) for r in csv.DictReader(f) if r["case"] == case and -4.0 <= float(r["t"]) <= 0.0]
    return not a or max(a) - min(a) <= 5.0


def wet_rudder(case, speed):
    """The rudder's wet area, its aspect ratio and the water speed at it (share of boat speed), over the same 4 s."""
    with open(os.path.join(HERE, "..", "TestResults", "helm_series.csv"), encoding="utf-8-sig") as f:
        rows = [r for r in csv.DictReader(f) if r["case"] == case and -4.0 <= float(r["t"]) <= 0.0]
    mean = lambda k: sum(float(r[k]) for r in rows) / len(rows)
    return mean("rudder_wet_area_m2"), mean("rudder_wet_aspect"), mean("rudder_flow_ms") / speed


def part1():
    print("1. By hand from the helm probe's sail force and positions (14 kn, flat water)")
    print("   case                                        sim helm   by hand   difference")
    with open(os.path.join(HERE, "..", "TestResults", "helm.csv"), encoding="utf-8-sig") as f:
        for r in csv.DictReader(f):
            if not r["speed_kn"]:
                continue    # starts from stopped: no steady part
            v = lambda k: float(r[k])
            if v("speed_kn") < 3:
                continue    # stalled: the formula assumes attached flow
            if not steady(r["case"]):
                print(f"   {r['name'][:42]:42s} {v('helm_deg'):7.1f}°   not compared: the rudder swung more than 5° while 'steady'")
                continue
            S, D = v("sail_side_N"), v("sail_drive_N")
            y_res = -v("m_hull_resistance") / D
            h, _ = helm(S, D, v("sail_ce_fwd_m"), v("sail_ce_lee_m"), y_res, v("board_cp_fwd_m"),
                        v("rudder_cp_fwd_m"), v("speed_kn") * KNOT, v("leeway_deg"), v("heel_deg"),
                        v("m_windage") + v("m_hull_cross"), wet_rudder(r["case"], v("speed_kn") * KNOT))
            print(f"   {r['name'][:42]:42s} {v('helm_deg'):7.1f}° {h:8.1f}°  {h - v('helm_deg'):+8.1f}°")


# assumed ranges for an elite sailor close-hauled in about 18 kn (speed and entry course are from the study)
RANGES = {
    "speed": (2.2, 2.6), "leeway_deg": (3.0, 5.0), "heel_deg": (5.0, 20.0), "S": (260.0, 340.0),
    "drive_share": (0.40, 0.55), "x_ce": (-0.15, 0.20), "y_ce": (1.0, 1.6), "y_res": (0.20, 0.45),
    "x_board": (0.30, 0.38), "x_rudder": (-1.82, -1.75), "other": (-30.0, -5.0),
}


def evaluate(p):
    return helm(p["S"], p["S"] * p["drive_share"], p["x_ce"], p["y_ce"], p["y_res"], p["x_board"], p["x_rudder"],
                p["speed"], p["leeway_deg"], p["heel_deg"], p["other"])[0]


def part2(n=20000):
    print("\n2. Theory for the on-water tacking study (about 18 kn, entry speed 2.4 m/s), assumed ranges")
    random.seed(1)
    values = sorted(evaluate({k: random.uniform(*r) for k, r in RANGES.items()}) for _ in range(n))
    mid = {k: 0.5 * (a + b) for k, (a, b) in RANGES.items()}
    print(f"   middle of every range: {evaluate(mid):.1f}°;  90 % of random draws: {values[n // 20]:.1f} to {values[-n // 20]:.1f}°")
    print("   what each input alone does to the answer (low end to high end of its range):")
    swings = sorted(((evaluate({**mid, k: b}) - evaluate({**mid, k: a}), k) for k, (a, b) in RANGES.items()),
                    key=lambda s: -abs(s[0]))
    for swing, k in swings:
        print(f"      {k:12s} {RANGES[k][0]:8.2f} .. {RANGES[k][1]:7.2f}   {swing:+5.1f}°")
    measured = measured_helm()
    if measured:
        print(f"   read from the study's figures: {measured[0]:.1f}° weather helm (standard error about {measured[1]:.1f}°; "
              f"port tack {measured[2]:.1f}°, starboard {measured[3]:.1f}°)")


def measured_helm():
    path = os.path.join(HERE, "..", "ReferenceData", "ilca_manoeuvre_reference.csv")
    if not os.path.exists(path):
        return None
    sides = {"port": [], "starboard": []}
    with open(path, encoding="utf-8") as f:
        for r in csv.DictReader(line for line in f if not line.startswith("#")):
            if r["source"] != "Semb2025":
                continue
            side = r["tack_from"]
            other = "port" if side == "starboard" else "starboard"
            # positive rudder in the figures bears away on starboard tack and heads up on port tack
            sign = {"starboard": 1.0, "port": -1.0}
            sides[side].append(sign[side] * float(r["rudder_before_deg"]))
            sides[other].append(sign[other] * float(r["rudder_after_deg"]))
    mean = {k: sum(v) / len(v) for k, v in sides.items()}
    var = {k: sum((x - mean[k]) ** 2 for x in v) / (len(v) - 1) / len(v) for k, v in sides.items()}
    return (0.5 * (mean["port"] + mean["starboard"]), 0.5 * math.sqrt(var["port"] + var["starboard"]),
            mean["port"], mean["starboard"])


# ---- wind tunnel
SHEETS = [60, 70, 80, 90, 100, 110, 120]
AREA_C = 1.75                # moment reference length at full scale (m): 0.25 m at 1/7
CE_ALONG_BOOM = 0.90         # the sim's: 33 % of a 2.74 m foot aft of the mast


def tunnel_data(path):
    data, quantity, awa, heel, trim = {}, None, None, None, None
    for line in open(path, encoding="latin-1"):
        s = line.strip()
        if "STRONG WIND" in s:
            break
        m = re.search(r"\((CF[MSL]|CM[PRY])\)", s)
        if m:
            quantity = m[1]
        elif re.search(r"AWA:\s*(\d+)", s):
            awa = int(re.search(r"AWA:\s*(\d+)", s)[1])
        elif re.search(r"HEEL ANGLE:\s*(\d+)", s):
            heel = int(re.search(r"HEEL ANGLE:\s*(\d+)", s)[1])
        elif re.match(r"%\s*(LKT|MKT|TKT)", s):
            trim = re.search(r"LKT|MKT|TKT", s)[0]
        elif s and s[0] in "-0123456789" and quantity:
            data[(quantity, awa, heel, trim)] = [float(x) for x in s.split()]
    return data


def part3():
    path = os.path.join(HERE, "..", "ResearchMaterial", "ILCA_7_MKII_SAIL_COEFFICIENTS_FOR_DOWNWIND_SAILING.txt")
    print("\n3. Downwind sail moments against the ILCA 7 wind tunnel (4 m/s, upright, medium kicker)")
    if not os.path.exists(path):
        print("   data file not found in ResearchMaterial/; skipped")
        return
    d = tunnel_data(path)
    awas = [150, 160, 170, 180, 190]
    # check of the reference length: roll moment against side force gives the height of the force
    xy = [(d[("CFS", a, 0, "MKT")][i], d[("CMR", a, 0, "MKT")][i]) for a in awas for i in range(7)]
    mx, my = sum(x for x, _ in xy) / len(xy), sum(y for _, y in xy) / len(xy)
    slope = sum((x - mx) * (y - my) for x, y in xy) / sum((x - mx) ** 2 for x, _ in xy)
    print(f"   height of the side force above the water, from the roll moment: {slope * AREA_C:.1f} m")
    print("   turning moment towards the wind about the mast, coefficient, mean of 150 to 190 degrees")
    print("   sheet   tunnel    sim    sim/tunnel   lever the tunnel implies (sim: %.2f m along the boom)" % CE_ALONG_BOOM)
    for i, sheet in enumerate(SHEETS):
        tun = sim = lever = 0.0
        th = math.radians(sheet)
        for a in awas:
            m = d[("CMY", a, 0, "MKT")][i]
            drive, side_wind = d[("CFM", a, 0, "MKT")][i], d[("CFS", a, 0, "MKT")][i]
            # 190 degrees is by the lee: the wing model takes it as it comes
            fx, fy, *_ = force(SIM, a, sheet, 4.0)
            arm = lambda D, S_lee: D * math.sin(th) + S_lee * math.cos(th)     # per metre along the boom
            tun += m / len(awas)
            sim += CE_ALONG_BOOM * arm(fx, fy) / AREA_C / len(awas)
            lever += m * AREA_C / arm(drive, -side_wind) / len(awas)
        print(f"   {sheet:4d}°  {tun:7.3f} {sim:7.3f} {sim / tun:9.1f}      {lever:5.2f} m")
    # the paper counts leeward heel positive and tested 0, -10 and -20; the data file lists the sizes
    print("   effect of heel to windward at sheet 90, mean of 150 to 190: tunnel CMY "
          + ", ".join(f"{h}°: {sum(d[('CMY', a, h, 'MKT')][3] for a in awas) / 5:+.2f}" for h in (0, 10, 20)))
    print("   effect of the kicker at sheet 90, upright:                  tunnel CMY "
          + ", ".join(f"{t}: {sum(d[('CMY', a, 0, t)][3] for a in awas) / 5:+.2f}" for t in ("LKT", "MKT", "TKT")))


if __name__ == "__main__":
    part1()
    part2()
    part3()
