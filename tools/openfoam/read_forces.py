"""Average the forces OpenFOAM wrote (postProcessing/forces) over the last share of the run; a half model, so x2.
    python3 tools/openfoam/read_forces.py CASE_DIR [LAST_SHARE=0.2]"""
import re, sys, glob, math
case = sys.argv[1]; frac = float(sys.argv[2]) if len(sys.argv) > 2 else 0.2
def read(path):
    rows = []
    for line in open(path):
        if line.startswith('#') or not line.strip(): continue
        v = [float(x) for x in re.findall(r'[-+]?\d*\.?\d+(?:[eE][-+]?\d+)?', line)]
        rows.append(v)
    return rows
f = sorted(glob.glob(case + '/postProcessing/forces/*/force.dat'))[-1]
m = sorted(glob.glob(case + '/postProcessing/forces/*/moment.dat'))[-1]
F, M = read(f), read(m)
n = len(F); k0 = int(n * (1 - frac))
def avg(rows, col): 
    xs = [r[col] for r in rows[k0:]]; return sum(xs) / len(xs), (max(xs) - min(xs)) / 2
names = ['total', 'pressure', 'viscous']
print(f'{n} iterations, averaged over the last {n - k0} (N, whole boat: the half hull x 2)')
for i, nm in enumerate(names):
    for j, ax in enumerate('xyz'):
        a, sp = avg(F, 1 + 3 * i + j)
        print(f'  force {nm:8} {ax}: {2*a:9.2f} N  (+-{2*sp:.2f} over the window)')
a, sp = avg(M, 1 + 3 + 1); print(f'  pressure moment about y through (0,0,0): {2*a:.1f} N m')
# convergence trace of the drag every 10 % of the run
print('  drag (total x, whole boat) along the run:', ' '.join(f'{2*F[min(n-1,int(n*q/10))][1]:.1f}' for q in range(1, 11)))
