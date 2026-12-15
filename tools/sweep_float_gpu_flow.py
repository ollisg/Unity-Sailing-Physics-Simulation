"""Floats the ILCA hull in the GPU water-flow solver (docs/gpu-flow.md) at several speeds and cell sizes, each case a chain of
stages (tools/float_gpu_flow.py) started from the tank's pose for that speed (Day and Nixon 2014, Fig. 5) and then left to
find its own. Prints and writes the drag of the last half of the stages against the tank's residuary resistance
(total minus ITTC friction, approximate). Needs the Unity Editor open, outside Play. Small tank, sliding walls.

    python3 tools/sweep_float_gpu_flow.py TAG "5,6,7" "8,6.5,5,4" [stages] [seconds]

Floating only: the ILCA has no balance point in this solver above about 6.5 kn (its stern lacks lift), so keep to 6.5 kn or less
(2026-12-15, docs/gpu-flow.md).
"""
import csv, math, os, subprocess, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'TestResults', 'gpu_flow')
LWL, ARM = 3.791, 0.125


def tank(speed):
    rows = [r for r in csv.DictReader(open(os.path.join(ROOT, 'ReferenceData', 'day_nixon_2014_reference.csv')))
            if r['series'].startswith('level_80kg') and r['x'] and abs(float(r['x']) - speed) < 1e-6]
    get = lambda q: float([r['value'] for r in rows if r['quantity'] == q][0])
    return (get('dynamic_sinkage_over_Lwl_(+down)') * LWL * 1000, get('dynamic_trim_deg_(+bow_up)'), get('Rr_residuary_N'))


def main():
    tag, speeds, sizes = sys.argv[1], [float(s) for s in sys.argv[2].split(',')], [float(s) for s in sys.argv[3].split(',')]
    stages = sys.argv[4] if len(sys.argv) > 4 else '9'
    seconds = sys.argv[5] if len(sys.argv) > 5 else '6'
    out = [['speed_kn', 'cell_cm', 'cell_over_lwl', 'drag_n_last_half', 'drag_sd_between_stages_n', 'tank_residuary_n', 'sinkage_mm', 'trim_deg', 'lift_over_weight', 'tank_sinkage_at_pivot_mm', 'tank_trim_deg']]
    for kn in speeds:
        sink, trim, rr = tank(kn)
        rise = -sink + ARM * math.tan(math.radians(trim)) * 1000
        for cm in sizes:
            name = f'{tag}_{kn:g}kn_{cm:g}cm'
            subprocess.run([sys.executable, os.path.join(ROOT, 'tools', 'float_gpu_flow.py'), name,
                            'rest=Assets/Experiments/GpuFlow/Hulls/ilca_rest.stl', f'kn={kn}', f'rise={rise:.1f}', f'trim={trim}',
                            f'dx={cm / 100}', f'stages={stages}', f'first={seconds}', f'seconds={seconds}', 'xmin=-5', 'xmax=8' if kn <= 6.5 else 'xmax=14',
                            'width=4', 'depth=2', 'air=0.4', 'sin=2', 'sout=4' if kn <= 6.5 else 'sout=6', 'sside=1.5', 'waveScale=0.15'], stdout=subprocess.DEVNULL)
            rows = list(csv.DictReader(open(os.path.join(OUT, name + '_summary.csv'))))
            half = rows[len(rows) // 2:]
            d = [float(r['drag_n']) for r in half]
            m = sum(d) / len(d)
            sd = (sum((v - m) ** 2 for v in d) / len(d)) ** 0.5
            out.append([kn, cm, f'{cm / 100 / 3.791:.5f}', f'{m:.1f}', f'{sd:.1f}', rr,
                        f"{-sum(float(r['rise_mm_down_is_negative']) for r in half) / len(half):.1f}",
                        f"{sum(float(r['trim_deg_bow_up']) for r in half) / len(half):.2f}",
                        f"{sum(float(r['lift_n']) for r in half) / len(half) / float(half[-1]['weight_n']):.3f}", f'{-rise:.1f}', trim])
            print(out[-1], flush=True)
            with open(os.path.join(OUT, tag + '_sweep.csv'), 'w') as f:
                csv.writer(f).writerows(out)


if __name__ == '__main__':
    main()
