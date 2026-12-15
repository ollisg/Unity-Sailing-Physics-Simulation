"""Fits the speed part of the GPU water solver's drag correction (docs/gpu-flow.md), per boat, on floating runs at each boat's
production cell size (ILCA 7: 5 cm, 1.32 % of the waterline; Delft Sysser 1: 15 cm, 1.49 %).

    corrected drag = solver pressure drag x DragFactor(dx / Lwl) x S(Fn)       compared with the tank's residuary resistance

DragFactor is the cell-size part (GpuFlowSim.DragFactor, tools/fit_gpu_flow_drag.py). S is fitted two ways, on the logs:
per boat, ln S = a + b Fn; and one formula for any hull (GpuFlowSim.SpeedFactor),
    ln S = ln A + B * max(0, lam - LAM0) * (Fn - FN0),     lam = Lwl / volume^(1/3), the length-displacement ratio,
LAM0 the heaviest hull fitted (the Delft): a heavy hull gets a flat factor, a light slender one a factor that swings with speed.
Linear in (ln A, B, -B FN0), so plain least squares over both boats. Two hulls fix it exactly: the lam term is a guess at how a
third hull would sit, to be tested. Cases are left out where the solver's drag is below its own stage-to-stage scatter (not measured) or where the
ILCA has no balance point (above 6 kn its stern lacks lift; the author's limit 2026-12-15). Writes TestResults/gpu_flow/speed_fit.csv."""
import csv, glob, math, os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'TestResults', 'gpu_flow')
X0, P = 0.01756, 0.888                       # GpuFlowSim.DragX0, DragPower
G = 9.81
BOATS = {'ILCA 7': 3.791, 'Delft Sysser 1': 10.04}
VOLUME = {'ILCA 7': 0.161, 'Delft Sysser 1': 9.005}      # m3, the rest meshes ilca_rest.stl and delft_rest.stl below z = 0
LAM = {b: BOATS[b] / VOLUME[b] ** (1 / 3) for b in BOATS}
LAM0 = min(LAM.values())
ILCA_MAX_KN = 6.0


def factor(cell_over_l):
    return (cell_over_l / X0) ** P


def cases():
    out = []
    seen = set()
    for path in sorted(glob.glob(os.path.join(OUT, 'ilca_*_sweep.csv'))):
        for r in csv.DictReader(open(path)):
            if float(r['cell_cm']) != 5.0 or r['speed_kn'] in seen:
                continue
            seen.add(r['speed_kn'])
            kn = float(r['speed_kn'])
            d, sd = float(r['drag_n_last_half']), float(r['drag_sd_between_stages_n'])
            why = 'above 6 kn: no balance point' if kn > ILCA_MAX_KN else 'drag below its scatter' if d < 2 * sd else ''
            out.append(('ILCA 7', kn * 0.514444 / math.sqrt(G * BOATS['ILCA 7']), kn, d, sd, float(r['tank_residuary_n']), 0.05 / BOATS['ILCA 7'], why))
    tank = {}
    for r in csv.reader(l for l in open(os.path.join(ROOT, 'ReferenceData', 'dsyhs_sysser01_full_scale.csv')) if not l.startswith('#')):
        if r[0] == 'upright':
            tank[round(float(r[3]), 2)] = (float(r[9]) * 0.975, float(r[2]) / 0.514444)
    for path in sorted(glob.glob(os.path.join(OUT, 'delft_fn0*_15cm_summary.csv'))):
        fn = int(os.path.basename(path)[8:11]) / 100
        rows = list(csv.DictReader(open(path)))
        h = rows[len(rows) // 2:]
        dv = [float(x['drag_n']) for x in h]
        d = sum(dv) / len(dv)
        sd = (sum((v - d) ** 2 for v in dv) / len(dv)) ** 0.5
        rr, kn = tank[round(fn, 2)]
        out.append(('Delft Sysser 1', fn, kn, d, sd, rr, 0.15 / BOATS['Delft Sysser 1'], 'drag below its scatter' if d < 2 * sd else ''))
    return sorted(out, key=lambda c: (c[0], c[1]))


def main():
    data = cases()
    fits = {}
    for boat in BOATS:
        pts = [(c[1], math.log(c[5] / (c[3] * factor(c[6])))) for c in data if c[0] == boat and not c[7]]
        n = len(pts)
        mx, my = sum(p[0] for p in pts) / n, sum(p[1] for p in pts) / n
        sxx = sum((p[0] - mx) ** 2 for p in pts)
        b = sum((p[0] - mx) * (p[1] - my) for p in pts) / sxx if sxx > 0 else 0.0
        fits[boat] = (my - b * mx, b, min(p[0] for p in pts), max(p[0] for p in pts))
    # one formula for both boats: ln S = c0 + c1 * q * Fn + c2 * q, q = max(0, lam - LAM0)
    use = [(max(0.0, LAM[c[0]] - LAM0), c[1], math.log(c[5] / (c[3] * factor(c[6])))) for c in data if not c[7]]
    X = [[1.0, q * fn, q] for q, fn, _ in use]
    Y = [y for _, _, y in use]
    M = [[sum(r[i] * r[j] for r in X) for j in range(3)] for i in range(3)]
    v = [sum(r[i] * y for r, y in zip(X, Y)) for i in range(3)]
    for i in range(3):                                   # Gauss elimination, 3 x 3
        for k in range(i + 1, 3):
            f = M[k][i] / M[i][i]
            M[k] = [M[k][j] - f * M[i][j] for j in range(3)]; v[k] -= f * v[i]
    c = [0.0] * 3
    for i in (2, 1, 0):
        c[i] = (v[i] - sum(M[i][j] * c[j] for j in range(i + 1, 3))) / M[i][i]
    A, B, FN0 = math.exp(c[0]), c[1], -c[2] / c[1]
    general = lambda boat, fn: A * math.exp(B * max(0.0, LAM[boat] - LAM0) * (fn - FN0))
    rows = [['boat', 'froude', 'speed_kn', 'solver_n', 'scatter_n', 'tank_n', 'cell_factor', 'wanted_s', 'fitted_s', 'corrected_n', 'corrected_over_tank', 'general_s', 'general_corrected_n', 'general_over_tank', 'left_out']]
    print(f'{"boat":15} {"Fn":>5} {"kn":>5} {"solver":>7} {"tank":>7} {"cellF":>6} {"S want":>7} {"S fit":>6} {"corr":>7} {"c/tank":>6} {"S gen":>6} {"gen/tank":>8}')
    for boat, fn, kn, d, sd, rr, x, why in data:
        a, b, lo, hi = fits[boat]
        f = factor(x)
        s = math.exp(a + b * fn)
        want = rr / (d * f) if d > 0 else float('nan')
        rows.append([boat, f'{fn:.3f}', f'{kn:.2f}', f'{d:.1f}', f'{sd:.1f}', f'{rr:.1f}', f'{f:.3f}', f'{want:.3f}', f'{s:.3f}', f'{d * f * s:.1f}', f'{d * f * s / rr:.3f}', f'{general(boat, fn):.3f}', f'{d * f * general(boat, fn):.1f}', f'{d * f * general(boat, fn) / rr:.3f}', why])
        print(f'{boat:15} {fn:5.3f} {kn:5.2f} {d:7.0f} {rr:7.0f} {f:6.3f} {want:7.2f} {s:6.2f} {d * f * s:7.0f} {d * f * s / rr:6.2f} {general(boat, fn):6.2f} {d * f * general(boat, fn) / rr:8.2f}' + (f'   (left out: {why})' if why else ''))
    print()
    for boat, (a, b, lo, hi) in fits.items():
        print(f'{boat}: S(Fn) = exp({a:.3f} + {b:.3f} Fn), fitted over Fn {lo:.2f} to {hi:.2f}')
    print(f'Any hull: S = {A:.3f} * exp({B:.3f} * max(0, Lwl/vol^(1/3) - {LAM0:.3f}) * (Fn - {FN0:.4f}))   '
          f'(ILCA lam {LAM["ILCA 7"]:.2f}, Delft {LAM["Delft Sysser 1"]:.2f})')
    with open(os.path.join(OUT, 'speed_fit.csv'), 'w') as fh:
        csv.writer(fh).writerows(rows)


if __name__ == '__main__':
    main()
