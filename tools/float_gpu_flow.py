"""Floats a hull in the GPU water-flow solver (docs/gpu-flow.md): a chain of short runs, each carrying on from the last,
the hull moved between them until the water's lift carries its weight and the pitching moment is zero. Needs the Unity
Editor open, outside Play.

    python3 tools/float_gpu_flow.py TAG rest=Assets/Experiments/GpuFlow/Hulls/delft_rest.stl kn=7.7014 rise=-93.3 trim=0.5643 \\
        dx=0.2 stages=12 xmin=-12 xmax=38 width=12 depth=5 air=2 sin=5 sout=12 sside=4 maxrise=0.15 maxtrim=1.5 steprise=0.02 steptrim=0.5

rise (mm, centre of buoyancy at rest) and trim (deg, bow up) are the first pose; first= and seconds= set the first and
later stage lengths (25 s and 12 s). Other keys go to the runner as they are. Writes TAG_summary.csv (one row per stage:
the pose it was run at and its mean drag and lift) and keeps the first and last stage's own files only."""
import csv, glob, os, re, subprocess, sys, time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'TestResults', 'gpu_flow')


def summarise(tag, new=None):
    new = new or tag
    rows = []
    for path in sorted(glob.glob(os.path.join(OUT, tag + '_[0-9]*_report.txt')),
                       key=lambda p: int(re.search(r'_(\d+)_report', p).group(1))):
        t = open(path).read()
        n = int(re.search(r'_(\d+)_report', path).group(1))
        g = lambda pat: re.search(pat, t, re.M)
        cells = g(r'= ([\d.]+) M cells of ([\d.]+) cm')
        drag = g(r'^drag (-?[\d.]+) ± ([\d.]+) N\s+vertical (-?[\d.]+) ± ([\d.]+) N')
        pose = g(r'^floating: rise (-?[\d.]+) mm, trim (-?[\d.]+) deg \(bow up\); lift -?[\d.]+ N of ([\d.]+) N weight, pitch moment (-?[\d.]+) Nm')
        if not (cells and drag and pose):
            continue
        rows.append([n, cells.group(2), cells.group(1), pose.group(1), pose.group(2), drag.group(1), drag.group(2),
                     drag.group(3), drag.group(4), pose.group(4), pose.group(3)])
    with open(os.path.join(OUT, new + '_summary.csv'), 'w') as f:
        w = csv.writer(f)
        w.writerow(['stage', 'cell_cm', 'million_cells', 'rise_mm_down_is_negative', 'trim_deg_bow_up', 'drag_n',
                    'drag_sd_n', 'lift_n', 'lift_sd_n', 'pitch_moment_nm', 'weight_n'])
        w.writerows(rows)
    keep = {0, rows[-1][0]} if rows else set()
    for path in glob.glob(os.path.join(OUT, tag + '_[0-9]*')):
        n = int(re.search(r'_(\d+)[_.]', os.path.basename(path)[len(tag):] + '.').group(1))
        base = os.path.basename(path)
        wanted = n in keep and (base.endswith('_report.txt') or base.endswith('.csv') or (n == rows[-1][0] and base.endswith('_side.png')))
        if wanted and tag != new:
            text = base.replace(tag, new)
            if base.endswith('.txt'):
                open(os.path.join(OUT, text), 'w').write(open(path).read().replace(tag, new)); os.remove(path)
            else:
                os.rename(path, os.path.join(OUT, text))
        elif not wanted:
            os.remove(path)
    half = rows[len(rows) // 2:] if rows else []
    if half:
        m = lambda i: sum(float(r[i]) for r in half) / len(half)
        print(f'{new}: {len(rows)} stages, last half: rise {m(3):.1f} mm, trim {m(4):.2f} deg bow up, drag {m(5):.0f} N, lift {m(7):.0f} N'
              f' of {float(half[-1][10]):.0f} N weight')
    return rows


def main():
    tag, keys = sys.argv[1], sys.argv[2:]
    kv = dict(k.split('=', 1) for k in keys)
    stages, first, later = int(kv.pop('stages', 10)), kv.pop('first', '25'), kv.pop('seconds', '12')
    rise, trim = kv.pop('rise'), kv.pop('trim')
    common = 'free=1 every=0.5 ' + ' '.join(f'{k}={v}' for k, v in kv.items())
    cases = [f'name={tag}_0 {common} rise={rise} trim={trim} seconds={first}']
    cases += [f'name={tag}_{i} {common} from=last seconds={later}' for i in range(1, stages + 1)]
    subprocess.run([sys.executable, os.path.join(ROOT, 'tools', 'run_gpu_flow.py')] + cases, stdout=subprocess.DEVNULL)
    summarise(tag)


if __name__ == '__main__':
    main()
