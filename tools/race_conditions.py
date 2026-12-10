#!/usr/bin/env python3
"""Race conditions from GPS tracks: gun, wind direction and shifts, marks, start line, fleet speeds.

Input: folders of TracTrac KML files, one folder per race, one file per boat (Copa de Espana ILCA 7 2025, Altea;
see docs/race-altea.md for the source). The tracks hold position and time only, so everything here is inferred:
wind direction from the headings of the boats while beating, marks from where the fleet rounds. No wind speed.
Pure Python, no packages.

    python3 -I tools/race_conditions.py <tracks root> <full results.json> <game.json> [fleet folder]

The fleet folder gets race_<n>.json with every boat's track (sail number, positions, headings) for RaceDay to replay.
The tracks are third-party data with sailors' positions: keep that folder under ResearchMaterial/ (not committed).
"""

import datetime as dt
import glob
import json
import math
import os
import re
import sys

KNOT = 0.514444
EARTH = 6371000.0
STEP = 2.0  # resampling step, s

# Leg type and mark of each race's course (trapezoid outer, reach to finish). 2a/2b: the wing mark was moved.
OUTER = "U:1 R:2 D:G U:2 D:G R:F"
OUTER_WING = "U:1 R:2a D:G U:2b D:G R:F"
COURSES = {2: OUTER_WING, 5: OUTER_WING}

# Wind speed per race (kn), chosen, not measured: between the weather models for the start hour (Open-Meteo: AROME,
# ICON, ECMWF, ERA5, which differ by up to a factor of two or more) and the wind that gives the fleet's upwind speed
# in the sim's own speed test. See docs/race-altea.md.
WIND_KN = [7.0, 8.0, 8.0, 7.0, 6.5, 5.0, 10.0, 10.0, 10.5]

POINT = re.compile(r"<when>([^<]+)</when></TimeStamp>.{0,200}?<coordinates>([-\d.]+),([-\d.]+)")


def wrap(a):
    return (a + 180.0) % 360.0 - 180.0


def median(v):
    s = sorted(v)
    n = len(s)
    return s[n // 2] if n % 2 else 0.5 * (s[n // 2 - 1] + s[n // 2])


def circ_mean(angles):
    x = sum(math.cos(math.radians(a)) for a in angles)
    y = sum(math.sin(math.radians(a)) for a in angles)
    return math.degrees(math.atan2(y, x)) % 360.0


def read_kml(path):
    out = []
    for when, lon, lat in POINT.findall(open(path, encoding="utf-8").read()):
        t = dt.datetime.strptime(when, "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=dt.timezone.utc).timestamp()
        out.append((t, float(lon), float(lat)))
    out.sort()
    return out


class Boat:
    def __init__(self, name, points, origin):
        lon0, lat0 = origin
        k = math.radians(1) * EARTH
        raw = [(t, (lon - lon0) * k * math.cos(math.radians(lat0)), (lat - lat0) * k) for t, lon, lat in points]
        self.name = name
        self.t0 = math.ceil(raw[0][0] / STEP) * STEP
        n = int((raw[-1][0] - self.t0) / STEP) + 1
        self.x, self.y = [], []
        j = 0
        for i in range(n):
            t = self.t0 + i * STEP
            while j < len(raw) - 2 and raw[j + 1][0] < t:
                j += 1
            (ta, xa, ya), (tb, xb, yb) = raw[j], raw[j + 1]
            f = 0.0 if tb == ta else min(max((t - ta) / (tb - ta), 0.0), 1.0)
            self.x.append(xa + f * (xb - xa))
            self.y.append(ya + f * (yb - ya))
        # Speed (knots) and course (compass degrees) over a 6 s window.
        self.sog, self.cog = [], []
        for i in range(n):
            a, b = max(i - 2, 0), min(i + 1, n - 1)
            dx, dy = self.x[b] - self.x[a], self.y[b] - self.y[a]
            self.sog.append(math.hypot(dx, dy) / max((b - a) * STEP, STEP) / KNOT)
            self.cog.append(math.degrees(math.atan2(dx, dy)) % 360.0)

    def index(self, t):
        i = int(round((t - self.t0) / STEP))
        return i if 0 <= i < len(self.x) else None


def find_gun(boats, t_start, t_end):
    """The gun: the minute from which most of the fleet is sailing, after being slow. Searched as the largest
    rise in the median speed from the 60 s before to the 60 s after, followed by 5 minutes of sailing."""
    grid = [t_start + i * STEP for i in range(int((t_end - t_start) / STEP))]
    speed = []
    for t in grid:
        v = [b.sog[b.index(t)] for b in boats if b.index(t) is not None]
        speed.append(median(v) if v else 0.0)
    w = int(60 / STEP)
    best = None
    for i in range(w, min(len(grid) - 5 * w, int(1500 / STEP))):
        before = sum(speed[i - w:i]) / w
        after = sum(speed[i:i + w]) / w
        later = sum(speed[i:i + 5 * w]) / (5 * w)
        if later < 3.0:
            continue
        score = after - before
        if best is None or score > best[0]:
            best = (score, grid[i])
    return best[1]


def wind_axis(boats, t0, t1, guess=None):
    """Wind from, as the middle of the emptiest heading arc of the moving fleet (a boat cannot point there)."""
    hist = [0] * 360
    for b in boats:
        i = b.index(t0)
        j = b.index(t1)
        for k in range(i or 0, j if j is not None else len(b.x)):
            if b.sog[k] > 2.0:
                hist[int(b.cog[k]) % 360] += 1
    # The two beating headings are the strongest pair of peaks about 90 degrees apart.
    smooth = [sum(hist[(h + d) % 360] for d in range(-6, 7)) for h in range(360)]
    best = None
    for w in range(360):
        if guess is not None and abs(wrap(w - guess)) > 35:
            continue
        port = max(smooth[(w + a) % 360] for a in range(35, 61))
        starboard = max(smooth[(w - a) % 360] for a in range(35, 61))
        empty = sum(hist[(w + d) % 360] for d in range(-25, 26))
        score = min(port, starboard) + 0.5 * (port + starboard) - 0.5 * empty / 4
        if best is None or score > best[0]:
            best = (score, w)
    wind = best[1]
    for _ in range(3):
        sides = []
        for sign in (1, -1):
            v = []
            for b in boats:
                i = b.index(t0)
                j = b.index(t1)
                for k in range(i or 0, j if j is not None else len(b.x)):
                    rel = wrap(b.cog[k] - wind)
                    if b.sog[k] > 2.0 and 25 < sign * rel < 70:
                        v.append(rel)
            sides.append(median(v) if v else sign * 45.0)
        wind = (wind + 0.5 * (sides[0] + sides[1])) % 360.0
    return wind, 0.5 * (sides[0] - sides[1])


def along(b, k, deg):
    return b.x[k] * math.sin(math.radians(deg)) + b.y[k] * math.cos(math.radians(deg))


def roundings(boats, gun, wind, course):
    """Time and place where each boat rounds each mark: the extreme point toward the mark's side of the leg."""
    # Direction each mark lies in, relative to the wind: windward, wing (reach), leeward gate.
    out = {b.name: [] for b in boats}
    legs = [leg.split(":") for leg in course.split()]
    for b in boats:
        t = gun
        for li, (kind, mark) in enumerate(legs[:-1]):
            i = b.index(t)
            if i is None:
                break
            if kind == "U":
                direction, drop, limit = wind, 120.0, 25 * 60
            elif kind == "D":
                direction, drop, limit = wind + 180.0, 90.0, 25 * 60
            else:
                # The reach leaves the windward mark across the wind, then turns downwind.
                direction, drop, limit = wind + 90.0 * REACH_SIDE[0] + 180.0 * 0.12, 40.0, 8 * 60
            best, bk = -1e18, i
            for k in range(i, min(len(b.x), i + int(limit / STEP))):
                p = along(b, k, direction)
                if p > best:
                    best, bk = p, k
                elif best - p > drop and k - i > 60 / STEP:
                    break
            t = b.t0 + bk * STEP
            out[b.name].append((li, mark, t, b.x[bk], b.y[bk]))
    return out


REACH_SIDE = [-1]  # -1: marks to port, the reach goes left looking upwind


def fleet_file(boats, gun, path):
    """Each boat every 2 s from its first fix: time from the gun (s), east and north (dm), heading (deg)."""
    out = []
    for b in boats:
        heading, h = [], None
        for k in range(len(b.x)):
            if b.sog[k] > 0.6 or h is None:
                h = b.cog[k]
            heading.append(int(round(h)) % 360)
        out.append({"sail": b.name.split("-")[0], "t0": round(b.t0 - gun), "dt": STEP,
                    "x": [int(round(v * 10)) for v in b.x], "y": [int(round(v * 10)) for v in b.y], "h": heading})
    with open(path, "w") as f:
        json.dump({"boats": out}, f, separators=(",", ":"))


def analyse(folder, race, origin, fleet_dir=None):
    files = sorted(glob.glob(os.path.join(folder, "*.kml")))
    boats = []
    for f in files:
        p = read_kml(f)
        if len(p) > 100:
            boats.append(Boat(os.path.basename(f)[:-4], p, origin))
    t0 = min(b.t0 for b in boats)
    t1 = max(b.t0 + len(b.x) * STEP for b in boats)
    gun = find_gun(boats, t0, t1)
    if fleet_dir:
        fleet_file(boats, gun, os.path.join(fleet_dir, "race_%d.json" % race))
    wind, beat_angle = wind_axis(boats, gun + 20, gun + 600)

    course = COURSES.get(race, OUTER)
    rounds = roundings(boats, gun, wind, course)
    marks = {}
    legs = [leg.split(":") for leg in course.split()]
    for li, (kind, mark) in enumerate(legs[:-1]):
        pts = [r[3:5] for v in rounds.values() for r in v if r[0] == li]
        if not pts:
            continue
        if mark == "G":
            # A gate has two marks: split the fleet across the wind and take each side's median.
            side = [p[0] * math.cos(math.radians(wind)) - p[1] * math.sin(math.radians(wind)) for p in pts]
            mid = median(side)
            for name, keep in (("Gl", [p for p, s in zip(pts, side) if s < mid]),
                               ("Gr", [p for p, s in zip(pts, side) if s >= mid])):
                marks.setdefault(name, []).append((median([p[0] for p in keep]), median([p[1] for p in keep])))
        else:
            marks.setdefault(mark, []).append((median([p[0] for p in pts]), median([p[1] for p in pts])))
    marks = {k: (sum(p[0] for p in v) / len(v), sum(p[1] for p in v) / len(v)) for k, v in marks.items()}

    # Start line: where the boats are at the gun, the two ends of the fleet across the wind.
    cross = lambda x, y: x * math.cos(math.radians(wind)) - y * math.sin(math.radians(wind))
    at_gun = [(b.x[b.index(gun)], b.y[b.index(gun)]) for b in boats if b.index(gun) is not None]
    # Only boats near the line: within 60 m up or down the wind of the fleet's middle (not those still elsewhere).
    upwind = lambda p: p[0] * math.sin(math.radians(wind)) + p[1] * math.cos(math.radians(wind))
    level = median([upwind(p) for p in at_gun])
    at_gun = [p for p in at_gun if abs(upwind(p) - level) < 60.0]
    at_gun.sort(key=lambda p: cross(*p))
    pin, rc = at_gun[int(0.03 * len(at_gun))], at_gun[int(0.97 * (len(at_gun) - 1))]

    # Wind direction over the race: refit every 5 minutes from boats on the beats.
    beats = []
    for v, b in ((rounds[b.name], b) for b in boats):
        times = [gun] + [r[2] for r in v]
        for li, r in enumerate(v):
            if legs[r[0]][0] == "U":
                beats.append((b, times[li], times[li + 1]))
    series = []
    w = gun
    while w < t1:
        sel = {1: [], -1: []}
        for b, a, z in beats:
            for k in range(b.index(max(a + 20, w)) or 10 ** 9, min(len(b.x), b.index(min(z - 20, w + 300)) or 0)):
                rel = wrap(b.cog[k] - wind)
                if b.sog[k] > 2.0 and 22 < abs(rel) < 70:
                    sel[1 if rel > 0 else -1].append(rel)
        if len(sel[1]) > 150 and len(sel[-1]) > 150:
            shift = 0.5 * (median(sel[1]) + median(sel[-1]))
            series.append([round(w - gun), round((wind + shift) % 360.0, 1)])
        w += 300

    # Fleet speeds per leg: median over boats of each boat's mean speed and mean speed made good.
    stats = []
    finish_dir = None
    for li, (kind, mark) in enumerate(legs[:-1]):
        speeds, vmgs, durations = [], [], []
        for b in boats:
            v = rounds[b.name]
            if len(v) <= li:
                continue
            a = gun if li == 0 else v[li - 1][2]
            z = v[li][2]
            i, j = b.index(a + 10), b.index(z - 10)
            if i is None or j is None or j - i < 30:
                continue
            speeds.append(sum(b.sog[i:j]) / (j - i))
            sign = 1 if kind == "U" else -1
            vmgs.append(sum(sign * b.sog[k] * math.cos(math.radians(b.cog[k] - wind)) for k in range(i, j)) / (j - i))
            durations.append(z - a)
        stats.append({"leg": li + 1, "type": kind, "to": mark, "boats": len(speeds),
                      "speed_kn": round(median(speeds), 2), "vmg_kn": round(median(vmgs), 2) if kind != "R" else None,
                      "duration_s": round(median(durations))})

    # When each leg starts: the fleet's median rounding of the mark before it (the gun for the first leg).
    leg_starts = [0]
    for li in range(len(legs) - 1):
        times = [v[li][2] - gun for v in rounds.values() if len(v) > li]
        leg_starts.append(round(median(times)) if times else None)

    # Finish: not marked in the tracks. Taken as where the fleet is 100 s after the last gate (assumed), as an offset
    # from the gate's middle in wind coordinates. Some races' tracks stop sooner: finish_offsets fills those in.
    ends = []
    for b in boats:
        v = rounds[b.name]
        if len(v) == len(legs) - 1 and b.index(v[-1][2] + 100) is not None:
            k = b.index(v[-1][2] + 100)
            ends.append((b.x[k], b.y[k]))
    gate = (0.5 * (marks["Gl"][0] + marks["Gr"][0]), 0.5 * (marks["Gl"][1] + marks["Gr"][1]))
    offset = None
    if len(ends) > len(boats) / 2:
        e = (median([p[0] for p in ends]) - gate[0], median([p[1] for p in ends]) - gate[1])
        sw, cw = math.sin(math.radians(wind)), math.cos(math.radians(wind))
        offset = (e[0] * sw + e[1] * cw, e[0] * cw - e[1] * sw)        # (upwind, across)

    back = lambda p: [round(origin[1] + math.degrees(p[1] / EARTH), 6),
                      round(origin[0] + math.degrees(p[0] / (EARTH * math.cos(math.radians(origin[1])))), 6)]
    local = lambda p: [round(p[0], 1), round(p[1], 1)]
    return {
        "race": race,
        "boats": len(boats),
        "gun_utc": dt.datetime.fromtimestamp(gun, dt.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        "wind_from_deg": round(wind, 1),
        "beat_angle_over_ground_deg": round(beat_angle, 1),
        "wind_shifts_s_deg": series,
        "course": course,
        "marks_en_m": {k: local(v) for k, v in sorted(marks.items())},
        "marks_latlon": {k: back(v) for k, v in sorted(marks.items())},
        "start_line_en_m": {"pin": local(pin), "committee": local(rc)},
        "legs": stats,
        "leg_starts_s": leg_starts,
        "gate_en_m": local(gate),
        "finish_offset_wind_m": None if offset is None else local(offset),
    }


def finish_offsets(races):
    """Places each race's finish; a race without one gets the median offset of the races that have it."""
    known = [r["finish_offset_wind_m"] for r in races if r["finish_offset_wind_m"] is not None]
    common = (median([k[0] for k in known]), median([k[1] for k in known]))
    for r in races:
        up, across = r["finish_offset_wind_m"] or common
        sw, cw = math.sin(math.radians(r["wind_from_deg"])), math.cos(math.radians(r["wind_from_deg"]))
        r["finish_en_m"] = [round(r["gate_en_m"][0] + up * sw + across * cw, 1),
                            round(r["gate_en_m"][1] + up * cw - across * sw, 1)]


def game_file(origin, races):
    """The same results in the flat shape Unity's JsonUtility reads (Assets/Resources/Race)."""
    point = lambda name, p: {"name": name, "x": p[0], "y": p[1]}
    out = []
    for r in races:
        out.append({
            "number": r["race"], "gunUtc": r["gun_utc"], "windFrom": r["wind_from_deg"],
            "windKnots": WIND_KN[r["race"] - 1],
            "shifts": [{"t": t, "from": d} for t, d in r["wind_shifts_s_deg"]],
            "pin": point("pin", r["start_line_en_m"]["pin"]),
            "committee": point("committee", r["start_line_en_m"]["committee"]),
            "marks": [point(k, p) for k, p in r["marks_en_m"].items()],
            "finish": point("finish", r["finish_en_m"]),
            "course": r["course"],
            "legStarts": r["leg_starts_s"],
        })
    return {"originLat": origin[1], "originLon": origin[0], "races": out}


def main(root, out, game, fleet_dir=None):
    folders = sorted(glob.glob(os.path.join(root, "0*")))
    # One origin for the whole event, in the middle of the race area; tools/altea_terrain.py uses the same one.
    origin = (-0.03, 38.59)
    if fleet_dir:
        os.makedirs(fleet_dir, exist_ok=True)
    races = [analyse(f, i + 1, origin, fleet_dir) for i, f in enumerate(folders)]
    finish_offsets(races)
    json.dump({"origin_lat_lon": [origin[1], origin[0]], "races": races}, open(out, "w"), indent=1)
    json.dump(game_file(origin, races), open(game, "w"), indent=1)
    for r in races:
        up = [l for l in r["legs"] if l["type"] == "U"]
        dn = [l for l in r["legs"] if l["type"] == "D"]
        beat = math.dist(r["marks_en_m"]["1"], r["start_line_en_m"]["pin"])
        print("race %d gun %s wind %5.1f beat angle %4.1f  1st mark %4.0f m  up %s kn vmg %s  down %s kn vmg %s  boats %s" % (
            r["race"], r["gun_utc"][5:19], r["wind_from_deg"], r["beat_angle_over_ground_deg"], beat,
            [l["speed_kn"] for l in up], [l["vmg_kn"] for l in up], [l["speed_kn"] for l in dn],
            [l["vmg_kn"] for l in dn], [l["boats"] for l in r["legs"]]))
        print("   shifts", r["wind_shifts_s_deg"])
        print("   marks", r["marks_en_m"], "line", r["start_line_en_m"])


if __name__ == "__main__":
    main(*sys.argv[1:5])
