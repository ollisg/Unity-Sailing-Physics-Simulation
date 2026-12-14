"""The ILCA run set on the even 60k grid (2026-12-14). 45 runs in four stages.

    python3 tools/openfoam/run_ilca_suite.py HULL.obj OUT_DIR speeds|trim|heel|leeway|trimmed|short ...
    JOBS=2 in the environment runs two at a time (half the cores, cooler) instead of four.

speeds: upright, straight, 2 to 9 kn (8). trim: three crew trims at 4, 5, 7 kn (9). heel: 15 and 30 degrees at 3 to 7 kn
(10, whole hull). leeway: 4 and 8 degrees at 0, 15, 30 degrees of heel and 3, 5, 7 kn (18, whole hull).

Builds one case per speed (the pose differs, so each has its own grid), then runs four at a time on 2 cores each with
run_case.py. Existing folders are left alone and finished runs are not repeated. Sinkage and trim are Day and Nixon's
(2014, 80 kg, level trim), the same tables HullHydrodynamics uses; 160 kg, so the weight is 1570 N.
"""
import os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
import make_grid_variants as grids

HERE = os.path.dirname(os.path.abspath(__file__))
BLENDER_PYTHON = '/Applications/Blender.app/Contents/Resources/5.2/python/bin/python3.13'
KNOT, LWL = 0.514444, 3.791
# knots: (dynamic trim bow up in degrees, rise as a share of Lwl; negative = sinks)
TANK_POSE = {2: (0.0, -0.00143), 3: (0.0, -0.00222), 4: (0.1, -0.00301), 5: (0.74, -0.00371),
             6: (1.86, -0.00143), 7: (2.70, 0.00273), 8: (2.93, 0.00561), 9: (3.17, 0.00788)}


def run(case):
    log = os.path.join(case, 'log.runcase')
    if os.path.exists(log) and ('settled at' in open(log).read() or 'NOT settled' in open(log).read()):
        return
    with open(log, 'w') as f:
        subprocess.run([sys.executable, os.path.join(HERE, 'run_case.py'), case, '--np', '2'], stdout=f, stderr=subprocess.STDOUT)
    lines = open(log).read().strip().split('\n')
    print(os.path.basename(case), lines[-2] if len(lines) > 1 else lines[-1], flush=True)


def case(obj, out, name, kn, trim_offset=0.0, yaw=None, heel=None):
    """Build one case at the tank's pose for `kn`, trimmed by `trim_offset` degrees; with yaw and heel, the whole hull."""
    trim, rise = TANK_POSE[kn]
    stl = os.path.join(out, 'stl', name + '.stl')
    if not os.path.exists(stl):
        os.makedirs(os.path.dirname(stl), exist_ok=True)
        extra = [] if yaw is None else [str(yaw), str(heel)]
        r = subprocess.run([BLENDER_PYTHON, '-B', os.path.join(HERE, 'make_hull_stl.py'), obj, stl,
                            f'{-rise * LWL * 1000:.1f}', f'{trim + trim_offset:.2f}'] + extra, check=True, capture_output=True, text=True)
        open(stl + '.log', 'w').write(r.stdout)
    variant = 'even60' if yaw is None else 'full60'
    grids.build(variant, grids.VARIANTS[variant], stl, out, speed=kn * KNOT, folder=name)
    return os.path.join(out, name)


def speeds(obj, out):
    return [case(obj, out, f'v{kn:02d}', kn) for kn in TANK_POSE]


def trim(obj, out):     # crew trim on top of the running trim: the tank's bow-down -2.1 and stern-down +1.1, and +2.5
    return [case(obj, out, f't{kn:02d}_{'m' if d < 0 else 'p'}{abs(d) * 10:02.0f}', kn, trim_offset=d)
            for kn in (4, 5, 7) for d in (-2.1, 1.1, 2.5)]


def heel(obj, out):
    return [case(obj, out, f'h{h:02d}_v{kn:02d}', kn, yaw=0, heel=h) for h in (15, 30) for kn in (3, 4, 5, 6, 7)]


def leeway(obj, out):
    return [case(obj, out, f'h{h:02d}_y{y:02d}_v{kn:02d}', kn, yaw=y, heel=h)
            for kn in (3, 5, 7) for h in (0, 15, 30) for y in (4, 8)]


def trimmed(obj, out):  # the 12 runs that carry new information, 5 kn first; same names as in the full set
    return [c for kn in (5, 3, 7) for c in (
        case(obj, out, f'h15_v{kn:02d}', kn, yaw=0, heel=15),
        case(obj, out, f'h00_y04_v{kn:02d}', kn, yaw=4, heel=0),
        case(obj, out, f'h00_y08_v{kn:02d}', kn, yaw=8, heel=0),
        case(obj, out, f'h15_y04_v{kn:02d}', kn, yaw=4, heel=15))]


def short(obj, out):    # five of the trimmed runs: the four at 5 kn and one at 7 kn to test scaling with speed squared
    return [case(obj, out, 'h15_v05', 5, yaw=0, heel=15),
            case(obj, out, 'h00_y04_v05', 5, yaw=4, heel=0),
            case(obj, out, 'h00_y08_v05', 5, yaw=8, heel=0),
            case(obj, out, 'h15_y04_v05', 5, yaw=4, heel=15),
            case(obj, out, 'h00_y04_v07', 7, yaw=4, heel=0)]


if __name__ == '__main__':
    obj, out, stages = sys.argv[1], sys.argv[2], sys.argv[3:]
    table = {'speeds': speeds, 'trim': trim, 'heel': heel, 'leeway': leeway, 'trimmed': trimmed, 'short': short}
    cases = [c for name in stages for c in table[name](obj, out)]
    with ThreadPoolExecutor(max_workers=int(os.environ.get('JOBS', 4))) as pool:
        list(pool.map(run, cases))
