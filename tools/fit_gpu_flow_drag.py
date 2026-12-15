"""Fits the cell-size drag correction of the GPU water solver (docs/gpu-flow.md) from floating-hull runs.

    factor = (dx / Lwl / X0) ** P      multiplies the solver's pressure drag

Each case: the solver's drag (mean of the last half of a floated chain of stages) against the tank's residuary resistance at
the same speed (ILCA 7: Day and Nixon 2014, ReferenceData/day_nixon_2014_reference.csv; Delft Sysser 1: DSYHS, Rr in
ReferenceData/dsyhs_sysser01_full_scale.csv x 0.975 for the solver's fresh water). Wanted: tank / solver. Fit by least
squares on the logs, every case weighted alike. Prints the table, X0 and P, and the corrected drag against the tank."""
import csv, glob, math, os, re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'TestResults', 'gpu_flow')
DELFT_L = 10.04          # waterline length of Hulls/delft_rest.stl at z = 0 (m)


def delft_tank():
    t = {}
    for r in csv.reader(l for l in open(os.path.join(ROOT, 'ReferenceData', 'dsyhs_sysser01_full_scale.csv')) if not l.startswith('#')):
        if r[0] == 'upright' and r[3] in ('0.300', '0.400', '0.500'):
            t[float(r[3])] = float(r[9]) * 0.975
    return t


def cases():
    out = []
    for path in glob.glob(os.path.join(OUT, 'ilca_sweep*_sweep.csv')):
        for r in csv.DictReader(open(path)):
            out.append(('ILCA 7 %g kn' % float(r['speed_kn']), float(r['cell_cm']) / 100 / 3.791, float(r['drag_n_last_half']), float(r['tank_residuary_n']),
                        float(r['drag_sd_between_stages_n']) / float(r['drag_n_last_half'])))
    tank = delft_tank()
    for path in glob.glob(os.path.join(OUT, 'delft_fn0[345]0_*cm_summary.csv')):
        m = re.search(r'fn0(\d)0_(\d+)cm', path)
        fn, cm = int(m.group(1)) / 10, int(m.group(2))
        rows = list(csv.DictReader(open(path)))
        half = rows[len(rows) // 2:]
        d = [float(r['drag_n']) for r in half]
        drag = sum(d) / len(d)
        sd = (sum((v - drag) ** 2 for v in d) / len(d)) ** 0.5
        out.append(('Delft Fn %.1f' % fn, cm / 100 / DELFT_L, drag, tank[fn], sd / drag))
    return sorted(out, key=lambda c: (c[0], c[1]))


NOISY = 0.5     # stage-to-stage scatter over the mean drag: above it the drag is not measured and the case is left out
NOT_FITTED = ('ILCA 7 5 kn', 'ILCA 7 7 kn', 'ILCA 7 9 kn')     # the floated ILCA trims 0.6 deg (tank 0.0), 7.2 and 7 deg (3.2): a pose error, not a cell-size one


def main():
    all_cases = cases()
    data = [c for c in all_cases if c[0] not in NOT_FITTED and c[4] <= NOISY]
    xs = [math.log(c[1]) for c in data]
    ys = [math.log(c[3] / c[2]) for c in data]          # log of the wanted factor
    n = len(data)
    mx, my = sum(xs) / n, sum(ys) / n
    p = sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / sum((x - mx) ** 2 for x in xs)
    x0 = math.exp(mx - my / p)
    print(f'{"case":14} {"cell/Lwl %":>10} {"solver N":>9} {"tank N":>8} {"wanted":>7} {"fitted":>7} {"corrected N":>11} {"corr/tank":>9}')
    err = []
    for name, x, d, t, sc in all_cases:
        f = (x / x0) ** p
        if name not in NOT_FITTED and sc <= NOISY:
            err.append(math.log(f * d / t))
        print(f'{name:14} {x * 100:10.2f} {d:9.0f} {t:8.0f} {t / d:7.2f} {f:7.2f} {f * d:11.0f} {f * d / t:9.2f}' + ('   (not fitted)' if name in NOT_FITTED else '   (too noisy, left out: scatter %.0f %% of the drag)' % (100 * sc) if sc > NOISY else ''))
    rms = math.sqrt(sum(e * e for e in err) / n)
    print(f'\nX0 = {x0:.5f}  P = {p:.3f}   rms error of the corrected drag {100 * (math.exp(rms) - 1):.0f} % ({n} cases)')


if __name__ == '__main__':
    main()
