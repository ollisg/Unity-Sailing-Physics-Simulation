"""Runs the GPU water-flow solver with each hull held at the tank's measured pose for every upright tank point (author's
choice 2026-12-15, to get both boats into a data set; docs/gpu-flow.md): ILCA 7 against Day and Nixon 2014 (80 kg, level),
Delft Sysser 1 against DSYHS. One run per point; drag, lift and pitching moment are the means of the last half. At the tank's own
pose the water should carry the weight with no pitching moment, so lift and moment are a check as well as the drag.
Needs the Unity Editor open, outside Play.

    python3 tools/held_gpu_flow.py TAG [ilca] [delft] [kn=8,9]      (kn= picks the ILCA speeds)

Writes TestResults/gpu_flow/TAG_ilca.csv and TAG_delft.csv and keeps each run's report and hull-force file."""
import csv, math, os, re, subprocess, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'TestResults', 'gpu_flow')
ILCA_LWL, ILCA_ARM = 3.791, 0.125       # tank sinkage is at the centre of flotation, 0.125 m aft of the pivot
ILCA_KN = [3, 4, 4.5, 5, 5.5, 6, 6.5, 7, 8, 9]
DELFT_FN = ['0.200', '0.250', '0.300', '0.350', '0.400', '0.450', '0.500', '0.550', '0.600']


def run(name, case):
    subprocess.run([sys.executable, os.path.join(ROOT, 'tools', 'run_gpu_flow.py'), f'name={name} ' + case], stdout=subprocess.DEVNULL)
    t = open(os.path.join(OUT, name + '_report.txt')).read()
    drag = re.search(r'^drag (-?[\d.]+) ± ([\d.]+) N\s+vertical (-?[\d.]+) ± ([\d.]+) N', t, re.M)
    pose = re.search(r'lift -?[\d.]+ N of ([\d.]+) N weight, pitch moment (-?[\d.]+) Nm', t)
    cells = re.search(r'= ([\d.]+) M cells of ([\d.]+) cm', t)
    for f in os.listdir(OUT):
        if f.startswith(name + '_') and not f.endswith(('_report.txt', '_hullforce.csv')):
            os.remove(os.path.join(OUT, f))
    if os.path.exists(os.path.join(OUT, name + '.csv')):
        os.remove(os.path.join(OUT, name + '.csv'))
    return [float(drag.group(1)), float(drag.group(2)), float(drag.group(3)), float(drag.group(4)), float(pose.group(1)),
            float(pose.group(2)), float(cells.group(1))]


def ilca(tag, speeds=None):
    rows = list(csv.DictReader(open(os.path.join(ROOT, 'ReferenceData', 'day_nixon_2014_reference.csv'))))
    get = lambda kn, q: float([r['value'] for r in rows if r['series'].startswith('level_80kg') and r['x']
                               and abs(float(r['x']) - kn) < 1e-6 and r['quantity'] == q][0])
    out = [['speed_kn', 'froude', 'rise_mm', 'trim_deg', 'drag_n', 'drag_sd_n', 'lift_n', 'lift_sd_n', 'weight_n', 'moment_nm',
            'million_cells', 'tank_residuary_n']]
    for kn in speeds or ILCA_KN:
        sink, trim, rr = get(kn, 'dynamic_sinkage_over_Lwl_(+down)') * ILCA_LWL * 1000, get(kn, 'dynamic_trim_deg_(+bow_up)'), get(kn, 'Rr_residuary_N')
        rise = -sink + ILCA_ARM * math.tan(math.radians(trim)) * 1000
        box = 'xmin=-5 xmax=8 sout=4' if kn <= 6.5 else 'xmin=-5 xmax=14 sout=6'
        r = run(f'{tag}_ilca_{kn:g}kn', f'free=1 hold=1 rest=Assets/Experiments/GpuFlow/Hulls/ilca_rest.stl kn={kn} rise={rise:.1f} '
                f'trim={trim} dx=0.05 seconds=12 every=0.25 {box} width=4 depth=2 air=0.4 sin=2 sside=1.5 waveScale=0.15')
        out.append([kn, f'{kn * 0.514444 / math.sqrt(9.81 * ILCA_LWL):.3f}', f'{rise:.1f}', trim] + r + [rr])
        print('ILCA', out[-1], flush=True)
        csv.writer(open(os.path.join(OUT, tag + '_ilca.csv'), 'w')).writerows(out)


def delft(tag):
    tank = {}
    for r in csv.reader(l for l in open(os.path.join(ROOT, 'ReferenceData', 'dsyhs_sysser01_full_scale.csv')) if not l.startswith('#')):
        if r[0] == 'upright':
            tank[r[3]] = (float(r[2]) / 0.514444, float(r[6]), -float(r[7]), float(r[9]) * 0.975)    # kn, rise mm, trim bow up, Rr fresh
    out = [['froude', 'speed_kn', 'rise_mm', 'trim_deg', 'drag_n', 'drag_sd_n', 'lift_n', 'lift_sd_n', 'weight_n', 'moment_nm',
            'million_cells', 'tank_residuary_n']]
    for fn in DELFT_FN:
        kn, rise, trim, rr = tank[fn]
        f = float(fn)
        box = 'xmax=38 depth=5 sout=12' if f <= 0.4 else 'xmax=38 depth=6 sout=15' if f <= 0.5 else 'xmax=48 depth=6 sout=18'
        r = run(f'{tag}_delft_fn{fn[2:]}', f'free=1 hold=1 rest=Assets/Experiments/GpuFlow/Hulls/delft_rest.stl kn={kn:.3f} rise={rise:.1f} '
                f'trim={trim:.4f} dx=0.2 seconds=25 every=0.5 xmin=-12 width=12 air=2 sin=5 sside=4 {box} waveScale=0.3')
        out.append([fn, f'{kn:.3f}', f'{rise:.1f}', f'{trim:.3f}'] + r + [f'{rr:.1f}'])
        print('Delft', out[-1], flush=True)
        csv.writer(open(os.path.join(OUT, tag + '_delft.csv'), 'w')).writerows(out)


if __name__ == '__main__':
    tag, which = sys.argv[1], [a for a in sys.argv[2:] if not a.startswith('kn=')] or ['delft', 'ilca']
    picked = [float(v) for a in sys.argv[2:] if a.startswith('kn=') for v in a[3:].split(',')]
    if 'delft' in which:
        delft(tag)
    if 'ilca' in which:
        ilca(tag, [int(v) if v == int(v) else v for v in picked] or None)
