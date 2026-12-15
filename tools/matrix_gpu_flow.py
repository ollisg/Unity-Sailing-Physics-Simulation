"""Heel and leeway matrix of the ILCA 7 hull in the GPU water-flow solver (author's plan 2026-12-15: a hull force table for
the sim). The whole hull (full=1) is held at Day and Nixon's measured upright sinkage and trim for each speed; heeled, it is
raised so that in still water it displaces what it does upright. One 30 s run per case, means of the last 15 s.
Needs the Unity Editor open, outside Play, and in front (in the background macOS slows it about tenfold).

    python3 tools/matrix_gpu_flow.py TAG [kn=5,6,7] [leeway=0,4,8] [heel=0,15] [seconds=30]

Writes TestResults/gpu_flow/TAG_matrix.csv (signs: side + to starboard, yaw + bow to port, roll + starboard up, about the
pivot; heel + starboard down, leeway + slides to starboard)."""
import csv, math, os, re, subprocess, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'TestResults', 'gpu_flow')
LWL, ARM = 3.791, 0.125
args = dict(a.split('=') for a in sys.argv[2:])
tag = sys.argv[1]
grid = lambda k, d: [float(v) for v in args.get(k, d).split(',')]
rows = list(csv.DictReader(open(os.path.join(ROOT, 'ReferenceData', 'day_nixon_2014_reference.csv'))))
tank = lambda kn, q: float([r['value'] for r in rows if r['series'].startswith('level_80kg') and r['x']
                            and abs(float(r['x']) - kn) < 1e-6 and r['quantity'] == q][0])
NUM = r'(-?[\d.]+) ± ([\d.]+)'
out = [['speed_kn', 'heel_deg', 'leeway_deg', 'drag_n', 'drag_sd', 'lift_n', 'side_n', 'side_sd', 'yaw_nm', 'yaw_sd',
        'roll_nm', 'roll_sd', 'pitch_nm', 'heel_rise_mm', 'tank_residuary_n']]
for kn in grid('kn', '5,6,7'):
    sink = tank(kn, 'dynamic_sinkage_over_Lwl_(+down)') * LWL * 1000
    trim = tank(kn, 'dynamic_trim_deg_(+bow_up)')
    rise = -sink + ARM * math.tan(math.radians(trim)) * 1000
    box = 'xmax=8 sout=4' if kn <= 6.5 else 'xmax=14 sout=6'
    for heel in grid('heel', '0,15'):
        for lee in grid('leeway', '0,4,8'):
            name = f'{tag}_{kn:g}kn_h{heel:g}_y{lee:g}'
            subprocess.run([sys.executable, os.path.join(ROOT, 'tools', 'run_gpu_flow.py'),
                            f'name={name} free=1 hold=1 full=1 rest=Assets/Experiments/GpuFlow/Hulls/ilca_rest.stl kn={kn:g} '
                            f'rise={rise:.1f} trim={trim} heel={heel:g} leeway={lee:g} dx=0.05 seconds={args.get("seconds", "30")} '
                            f'every=0.25 xmin=-5 {box} width=4 depth=2 air=0.4 sin=2 sside=1.5 waveScale=0.15'],
                           stdout=subprocess.DEVNULL)
            t = open(os.path.join(OUT, name + '_report.txt')).read()
            d = re.search(r'^drag ' + NUM + r' N\s+vertical (-?[\d.]+)', t, re.M)
            w = re.search(r'heel rise (-?[\d.]+) mm: side ' + NUM + r' N.*yaw ' + NUM + r' Nm.*roll ' + NUM + r' Nm.*pitch (-?[\d.]+)', t)
            out.append([kn, heel, lee, d.group(1), d.group(2), d.group(3), w.group(2), w.group(3), w.group(4), w.group(5),
                        w.group(6), w.group(7), w.group(8), w.group(1), tank(kn, 'Rr_residuary_N')])
            print(out[-1], flush=True)
            for f in os.listdir(OUT):
                if f.startswith(name) and f.endswith(('.csv', '_top.png', '_profile.csv')) and not f.endswith('_hullforce.csv'):
                    os.remove(os.path.join(OUT, f))
            csv.writer(open(os.path.join(OUT, tag + '_matrix.csv'), 'w')).writerows(out)
