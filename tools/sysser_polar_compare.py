"""Compare the sim's yacht speed legs (TestResults/yacht_speed.csv, the 'Delft Sysser 1 Sailing' boat) with the
reference polar from tools/sysser_vpp.py (TestResults/sysser_vpp_polar.csv). Not a grade: the reference is a prediction
from the Delft tank data and the ORC sail method, not a measured boat (docs/boats.md). Pure Python.

    python3 -B tools/sysser_polar_compare.py
"""
import csv, os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def load(name):
    return list(csv.DictReader(open(os.path.join(ROOT, 'TestResults', name))))


def polar_at(polar, tws, twa, key):
    rows = [r for r in polar if r[key] != '' and float(r['tws_kn']) == tws]
    if not rows: return None
    pts = sorted((float(r['twa_deg']), float(r[key])) for r in rows)
    for (a0, v0), (a1, v1) in zip(pts, pts[1:]):
        if a0 <= twa <= a1: return v0 + (twa - a0) / (a1 - a0) * (v1 - v0)
    return None


def main():
    sim, polar = load('yacht_speed.csv'), load('sysser_vpp_polar.csv')
    print('wind kn  twa   sim kn   ref kn   sim/ref   heel sim/ref   leeway sim/ref')
    for r in sim:
        tws, twa = float(r['wind_kn']), float(r['twa_deg'])
        ref = polar_at(polar, tws, twa, 'speed_kn')
        if ref is None: print(f'{tws:6.0f} {twa:5.0f}   no reference point'); continue
        s = float(r['speed_kn'])
        print(f'{tws:6.0f} {twa:5.0f} {s:8.2f} {ref:8.2f} {s / ref:8.0%}   {float(r["heel_lee_deg"]):5.1f} / {polar_at(polar, tws, twa, "heel_deg"):4.1f}'
              f'    {float(r["leeway_deg"]):5.1f} / {polar_at(polar, tws, twa, "leeway_deg"):4.1f}')


if __name__ == '__main__':
    main()
