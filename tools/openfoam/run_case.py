"""Run interFoam on a prepared, decomposed case and stop it when the forces have settled.

    python3 tools/openfoam/run_case.py CASE_DIR [--np 8] [--max 6000] [--min 4000] [--window 200] [--tol-x 0.01] [--tol-z 0.02]

Starts (or continues from the latest written time) the steady solver and, every 10 s, compares the mean of the last
`window` iterations of the pressure drag along x, with the mean of the window before it, and the same for the
vertical pressure force; both must change by less than their tolerance, after `min` iterations. Then it writes the
fields and stops (stopAt writeNow, which the solver reads each step). `min` was 1000 until 2026-12-14: the drag dips around iteration 1000 to 2000 and climbs until about 3000, so those runs
stopped too early. A run that reaches `max` iterations stops there
and is reported as not settled. Forces are whole boat (half model x2).
"""
import argparse, glob, os, re, subprocess, sys, time

OF = os.path.expanduser('~/Applications/OpenFOAM-v2606.app/Contents/Resources/etc/openfoam')


def series(case):
    """(iteration, pressure x, pressure z, viscous x) over every forces file of the case, whole boat."""
    rows = {}
    for f in sorted(glob.glob(os.path.join(case, 'postProcessing/forces/*/force.dat')), key=lambda p: float(p.split('/')[-2])):
        for line in open(f):
            if line.startswith('#') or not line.strip():
                continue
            v = [float(x) for x in re.findall(r'[-+]?\d*\.?\d+(?:[eE][-+]?\d+)?', line)]
            if len(v) >= 10:
                rows[int(v[0])] = (2 * v[4], 2 * v[6], 2 * v[7])
    return [(k,) + rows[k] for k in sorted(rows)]


def settled(rows, window, min_iter, tol_x, tol_z):
    n = len(rows)
    if n < max(min_iter, 2 * window):
        return False, ''
    mean = lambda lo, hi, c: sum(r[c] for r in rows[lo:hi]) / (hi - lo)
    out = []
    ok = True
    for c, tol, name in ((1, tol_x, 'drag'), (2, tol_z, 'vertical')):
        a, b = mean(n - window, n, c), mean(n - 2 * window, n - window, c)
        d = abs(a - b) / max(abs(a), 1e-9)
        out.append(f'{name} {a:.1f} N ({100 * (a - b) / max(abs(a), 1e-9):+.2f} %)')
        ok = ok and d < tol
    return ok, ', '.join(out)


def set_control(case, **kw):
    path = os.path.join(case, 'system/controlDict')
    s = open(path).read()
    for key, val in kw.items():
        s, n = re.subn(rf'^({key}\s+)[^;]*;', rf'\g<1>{val};', s, flags=re.M)
        assert n == 1, key
    open(path, 'w').write(s)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('case'); ap.add_argument('--np', type=int, default=8); ap.add_argument('--max', type=int, default=6000)
    ap.add_argument('--min', type=int, default=4000); ap.add_argument('--window', type=int, default=200)
    ap.add_argument('--tol-x', type=float, default=0.01); ap.add_argument('--tol-z', type=float, default=0.02)
    a = ap.parse_args()
    case = os.path.abspath(a.case)
    set_control(case, startFrom='latestTime', stopAt='endTime', endTime=a.max)
    t0 = time.time()
    p = subprocess.Popen([OF, '-c', f'cd "{case}" && mpirun -np {a.np} interFoam -parallel >> log.interFoam 2>&1'])
    verdict = 'reached the iteration limit, NOT settled'
    last = ''
    while p.poll() is None:
        time.sleep(10)
        rows = series(case)
        ok, msg = settled(rows, a.window, a.min, a.tol_x, a.tol_z)
        if msg and msg != last:
            print(f'{time.time() - t0:5.0f} s  iteration {rows[-1][0]}: {msg}', flush=True); last = msg
        if ok:
            verdict = f'settled at iteration {rows[-1][0]} ({a.window}-iteration means change under {a.tol_x * 100:g} % / {a.tol_z * 100:g} %)'
            set_control(case, stopAt='writeNow')
            break
    p.wait()
    rows = series(case)
    print(f'{verdict}; {time.time() - t0:.0f} s this run')
    w = a.window
    if len(rows) >= w:
        tail = rows[-w:]
        print('last window means (whole boat): pressure x %.1f N, pressure z %.1f N, viscous x %.1f N' %
              tuple(sum(r[c] for r in tail) / w for c in (1, 2, 3)))


if __name__ == '__main__':
    main()
