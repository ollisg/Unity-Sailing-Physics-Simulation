"""Compare your sailed track in an Altea 2025 race with the real fleet, leg by leg.

RaceDay writes your track (one row a second of race time) to TestResults/race_tracks/race<N>_leg<L>_<time>.csv when
Play stops. This reads it with the race (Assets/Resources/Race/altea_races.json) and the fleet's GPS tracks
(ResearchMaterial/altea2025/fleet/race_<N>.json, git-ignored; docs/race-altea.md says how to make them) and prints,
for each leg you sailed: your time, speed, angle to the wind, speed made good, tacks or gybes and what each cost, the
same for the fleet on that leg, and your place at the mark.

    python3 tools/race_compare.py                       # the newest track
    python3 tools/race_compare.py TestResults/race_tracks/race7_leg4_20261210_153500.csv

Angles and speeds are over the ground, every 10 s (from positions), for you and the fleet alike; the wind is the
race's inferred direction (shifts included). A leg's fleet numbers are from the fleet's median leg window (between its
median roundings), keeping only boats sailing that leg's way (beat: within 75 deg of the wind, run: beyond 105 deg).
Pure Python.
"""
import csv, glob, json, math, os, re, statistics as st, sys

KNOT = 0.514444
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def wrap(a):
    return (a + 180.0) % 360.0 - 180.0


def wind_from_at(race, t):
    s = race.get('shifts') or []
    if not s: return race['windFrom']
    for i, k in enumerate(s):
        if t >= k['t'] + 150: continue
        if i == 0: return k['from']
        a = s[i - 1]
        f = min(1.0, max(0.0, (t - 150 - a['t']) / (k['t'] - a['t'])))
        return a['from'] + f * wrap(k['from'] - a['from'])
    return s[-1]['from']


def mark_pos(race, token):
    name = token.split(':')[1]
    if name == 'F': return (race['finish']['x'], race['finish']['y'])
    m = {k['name']: (k['x'], k['y']) for k in race['marks']}
    if name == 'G': return ((m['Gl'][0] + m['Gr'][0]) / 2, (m['Gl'][1] + m['Gr'][1]) / 2)
    return m.get(name, (race['finish']['x'], race['finish']['y']))


def kind(token):
    return 'beat' if token.startswith('U') else 'run' if token.startswith('D') else 'reach'


def mode_ok(k, a):
    return abs(a) < 75 if k == 'beat' else abs(a) > 105 if k == 'run' else True


def ground(t, x, y, i, half):
    """Speed (kn) and course over the ground (deg) at sample i, over +-half samples."""
    i0, i1 = max(0, i - half), min(len(t) - 1, i + half)
    if t[i1] <= t[i0]: return 0.0, 0.0
    dx, dy = x[i1] - x[i0], y[i1] - y[i0]
    return math.hypot(dx, dy) / (t[i1] - t[i0]) / KNOT, math.degrees(math.atan2(dx, dy)) % 360


def med(xs, f='.2f'):
    return format(st.median(xs), f) if xs else '-'


def main(path=None):
    if path is None:
        files = sorted(glob.glob(os.path.join(ROOT, 'TestResults', 'race_tracks', 'race*_leg*_*.csv')), key=os.path.getmtime)
        if not files: sys.exit('No track in TestResults/race_tracks: sail a race (Tools > Race) and stop Play.')
        path = files[-1]
    number = int(re.search(r'race(\d+)_', os.path.basename(path)).group(1))
    race = [r for r in json.load(open(os.path.join(ROOT, 'Assets', 'Resources', 'Race', 'altea_races.json')))['races']
            if r['number'] == number][0]
    legs = race['course'].split(' ')
    starts = race.get('legStarts') or [0.0]
    fleet_file = os.path.join(ROOT, 'ResearchMaterial', 'altea2025', 'fleet', f'race_{number}.json')
    fleet = json.load(open(fleet_file))['boats'] if os.path.exists(fleet_file) else []

    rows = list(csv.DictReader(open(path)))
    t = [float(r['clock_s']) for r in rows]
    x = [float(r['east_m']) for r in rows]
    y = [float(r['north_m']) for r in rows]
    spd = [float(r['speed_kn']) for r in rows]
    nxt = [int(r['next_mark']) for r in rows]
    wfrom = [float(r['wind_from_deg']) for r in rows]
    print(f'{os.path.basename(path)}: race {number}, {len(rows)} s sailed from race time {t[0]:.0f} s to {t[-1]:.0f} s, '
          f'wind {st.median(float(r["wind_kn"]) for r in rows):.1f} kn')
    print(f'fleet: {len(fleet)} boats' if fleet else f'fleet: no tracks at {fleet_file}; your numbers only')

    # your legs: runs of the same next mark
    segs, i0 = [], 0
    for i in range(1, len(rows) + 1):
        if i == len(rows) or nxt[i] != nxt[i0]:
            if 0 <= nxt[i0] < len(legs): segs.append((nxt[i0], i0, i - 1, i < len(rows)))
            i0 = i

    for k, a, b, rounded in segs:
        token = legs[k]
        kd = kind(token)
        target = mark_pos(race, token)
        dur = t[b] - t[a]
        # yours, every 10 s
        sog, ang, vmg = [], [], []
        for i in range(a, b + 1, 10):
            v, cog = ground(t, x, y, i, 5)
            if v < 0.5: continue
            w = wrap(cog - wfrom[i])
            sog.append(v); ang.append(abs(w)); vmg.append(v * math.cos(math.radians(w)))
        heading_side = [wrap(float(rows[i]['angle_to_wind_deg'])) for i in range(a, b + 1)]
        def turned(i):
            """The wind changed sides: through the wind (a tack) off a run, through the stern (a gybe) on one."""
            p, q = heading_side[i - 1], heading_side[i]
            if (p > 0) == (q > 0): return False
            return min(abs(p), abs(q)) < 60 if kd != 'run' else min(abs(p), abs(q)) > 120
        turns = [i for i in range(1, len(heading_side)) if turned(i)]
        # cost of each tack or gybe: metres made good lost over -10..+30 s against the 30 s before it, in seconds at that pace
        costs = []
        for j in turns:
            c = a + j
            before = [i for i in range(c - 40, c - 10) if a <= i]
            if len(before) < 10 or c + 30 > b: continue
            def made(i0, i1):
                w = math.radians(wfrom[i0])
                d = (x[i1] - x[i0]) * math.sin(w) + (y[i1] - y[i0]) * math.cos(w)   # towards the wind
                return d if kd != 'run' else -d
            pace = made(before[0], before[-1]) / (t[before[-1]] - t[before[0]])
            if pace <= 0.2: continue
            costs.append((t[c + 30] - t[c - 10]) - made(c - 10, c + 30) / pace)
        slow = sum(1 for i in range(a, b + 1) if spd[i] < 1.5)
        sheet = [float(rows[i]['sheet_deg']) for i in range(a, b + 1)]
        left = math.dist((x[b], y[b]), target)
        print(f'\nleg {k + 1} of {len(legs)}, {kd} to {token.split(":")[1]}:')
        print(f'  you:   {dur / 60:.1f} min{"" if rounded else f" (not finished: {left:.0f} m to go)"}; speed {med(sog)} kn, '
              f'angle to the wind {med(ang, ".0f")} deg, made good {med([abs(v) for v in vmg])} kn, '
              f'{"tacks" if kd != "run" else "gybes"} {len(turns)}'
              + (f' (each cost {med(costs, ".0f")} s, {sum(costs):.0f} s in all)' if costs else '')
              + f', {slow} s under 1.5 kn, sheet {med(sheet, ".0f")} deg')

        if not fleet: continue
        f0 = starts[k] if k < len(starts) else starts[-1]
        f1 = starts[k + 1] if k + 1 < len(starts) else f0 + (starts[-1] - starts[-2] if len(starts) > 1 else 600)
        fs, fa, fv, ft = [], [], [], []
        for boat in fleet:
            bt = [boat['t0'] + i * boat['dt'] for i in range(len(boat['x']))]
            bx = [v * 0.1 for v in boat['x']]; by = [v * 0.1 for v in boat['y']]
            side, n = None, 0
            for i in range(len(bt)):
                if not (f0 + 30 <= bt[i] <= f1 - 30) or i % 5: continue
                v, cog = ground(bt, bx, by, i, 5)
                w = wrap(cog - wind_from_at(race, bt[i]))
                if v < 1.0 or not mode_ok(kd, w): continue
                fs.append(v); fa.append(abs(w)); fv.append(abs(v * math.cos(math.radians(w))))
                s = w > 0
                if side is not None and s != side: n += 1
                side = s
            ft.append(n)
        print(f'  fleet: {(f1 - f0) / 60:.1f} min (median roundings); speed {med(fs)} kn, angle to the wind {med(fa, ".0f")} deg, '
              f'made good {med(fv)} kn, {"tacks" if kd != "run" else "gybes"} {med(ft, ".0f")} a boat')

        if rounded:
            # your place at the mark: boats whose closest pass of it (in this leg's window) came before yours
            before, n = 0, 0
            for boat in fleet:
                bt = [boat['t0'] + i * boat['dt'] for i in range(len(boat['x']))]
                best = None
                for i in range(len(bt)):
                    if f0 <= bt[i] <= f1 + 1200:
                        d = math.dist((boat['x'][i] * 0.1, boat['y'][i] * 0.1), target)
                        if best is None or d < best[0]: best = (d, bt[i])
                if best is None or best[0] > 150: continue
                n += 1
                before += best[1] < t[b]
            print(f'  at the mark: {before + 1} of {n + 1} (the fleet\'s median rounding was {f1:.0f} s, yours {t[b]:.0f} s)')


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else None)
