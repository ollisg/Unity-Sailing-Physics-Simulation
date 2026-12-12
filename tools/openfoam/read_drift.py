"""Whole-boat forces of a drift run (no symmetry cut), averaged over the last 20 % of the iterations.
    python3 tools/openfoam/read_drift.py RUN_DIR [RUN_DIR ...]
Flow along +x, z up. Prints for pressure and total (pressure + viscous): drag Fx, side force Fy (N), yaw moment Mz about the
vertical axis through mid length at the waterline (N m), vertical force Fz, and the window noise of Fx and Fy."""
import glob, os, re, sys


def read(run, name):
    rows = {}
    for f in sorted(glob.glob(os.path.join(os.path.expanduser(run), f'postProcessing/forces/*/{name}.dat')), key=lambda p: float(p.split('/')[-2])):
        for line in open(f):
            if line.startswith('#') or not line.strip():
                continue
            v = [float(x) for x in re.findall(r'[-+]?\d*\.?\d+(?:[eE][-+]?\d+)?', line)]
            if len(v) >= 10:
                rows[int(v[0])] = v
    return [rows[k] for k in sorted(rows)]


def avg(rows, col, share=0.2):
    m = max(int(len(rows) * share), 20)
    xs = [r[col] for r in rows[-m:]]
    return sum(xs) / m, (max(xs) - min(xs)) / 2


for run in sys.argv[1:]:
    F, M = read(run, 'force'), read(run, 'moment')
    print(f'{os.path.basename(run.rstrip("/"))}: {len(F)} iterations')
    for name, cf, cm in (('pressure', 4, 4), ('total', 1, 1)):
        fx, nx = avg(F, cf); fy, ny = avg(F, cf + 1); fz, _ = avg(F, cf + 2); mz, nm = avg(M, cm + 2)
        print(f'   {name:9} Fx {fx:9.1f} (+-{nx:.0f})  Fy {fy:9.1f} (+-{ny:.0f})  Fz {fz:9.0f}  Mz {mz:9.0f} N m (+-{nm:.0f})')
