"""Build the ILCA grid variants of about 30k or 60k cells: the same budget spent in different places (2026-12-14).

    python3 tools/openfoam/make_grid_variants.py HULL.stl OUT_DIR [NAME ...]

Each variant is a copy of ilca_case/ with its own grid, built and split for 2 cores, ready for
`run_case.py OUT_DIR/NAME --np 2`. An existing folder is left alone. Results: docs/openfoam-method.md.
"""
import os, re, shutil, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
OF = os.path.expanduser('~/Applications/OpenFOAM-v2606.app/Contents/Resources/etc/openfoam')

# base: background cells (x, y, z below the water, z above); grade: z grading towards the waterline;
# levels: refinement of (hull surface min, max, hull box, wake box, water band, mid band).
VARIANTS = {
    'even':   dict(base=(39, 11, 8, 5), grade=1, levels=(2, 3, 3, 2, 1, 1)),
    'thin':   dict(base=(29, 8, 8, 5), grade=5, levels=(2, 3, 3, 2, 1, 1)),
    'hull':   dict(base=(31, 8, 7, 4), grade=1, levels=(3, 4, 4, 2, 1, 1),
                   hull_box=((-2.5, 0, -0.14), (2.15, 0.8, 0.08))),
    'wake':   dict(base=(26, 8, 5, 4), grade=1, levels=(2, 3, 3, 3, 1, 1)),
    'layers': dict(base=(37, 11, 7, 5), grade=1, levels=(2, 3, 3, 2, 1, 1), layers=3),
    # 'even60' for the whole hull (about 120k cells), for heel and leeway.
    'full60':  dict(base=(47, 26, 10, 6), grade=1, levels=(2, 3, 3, 2, 1, 1), full=True),
    # About 60k cells. 'even60b' is 'even60' nudged, to show what layout alone does; 'curve60' is 'thin' with one more
    # level where the hull surface turns by more than `angle` degrees.
    'even60':  dict(base=(47, 13, 10, 6), grade=1, levels=(2, 3, 3, 2, 1, 1)),
    'even60b': dict(base=(46, 13, 10, 6), grade=1, levels=(2, 3, 3, 2, 1, 1)),
    'thin60':  dict(base=(38, 11, 10, 6), grade=5, levels=(2, 3, 3, 2, 1, 1)),
    'hull60':  dict(base=(41, 11, 9, 5), grade=1, levels=(3, 4, 4, 2, 1, 1), hull_box=((-2.5, 0, -0.14), (2.15, 0.8, 0.08))),
    'wake60':  dict(base=(35, 11, 6, 5), grade=1, levels=(2, 3, 3, 3, 1, 1)),
    'curve60': dict(base=(37, 11, 9, 6), grade=5, levels=(2, 4, 3, 2, 1, 1), angle=15),
}

LAYERS = """addLayersControls
{
    relativeSizes true;
    layers { hull { nSurfaceLayers %d; } }
    expansionRatio 1.3; finalLayerThickness 0.5; minThickness 0.1; nGrow 0;
    featureAngle 130; nRelaxIter 5; nSmoothSurfaceNormals 1; nSmoothNormals 3; nSmoothThickness 10;
    maxFaceThicknessRatio 0.5; maxThicknessToMedialRatio 0.3; minMedialAxisAngle 90; nBufferCellsNoExtrude 0;
    nLayerIter 50;
}
"""


def sub(path, pattern, new, count=1):
    s = open(path).read()
    s, n = re.subn(pattern, new, s, flags=re.M | re.S)
    assert n == count, (path, pattern, n)
    open(path, 'w').write(s)


def build(name, v, stl, out, speed=None, folder=None):
    """Build variant `v` in OUT/folder (name by default) for the STL, at `speed` m/s (the template's 3.0867 by default)."""
    name = folder or name
    case = os.path.join(out, name)
    if os.path.exists(case):
        print(f'{name}: {case} exists, left alone')
        return
    shutil.copytree(os.path.join(HERE, 'ilca_case'), case)
    os.makedirs(os.path.join(case, 'constant/triSurface'), exist_ok=True)
    if speed is not None:
        sub(os.path.join(case, '0.orig/U'), r'^(m?Umean)\s+[\d.]+;', lambda m: f'{m.group(1)} {speed:.4f};', count=2)
    shutil.copy(stl, os.path.join(case, 'constant/triSurface/ilca.stl'))
    nx, ny, nzl, nzu = v['base']
    g = v['grade']
    block = os.path.join(case, 'system/blockMeshDict')
    sub(block, r'(hex \(0 1 2 3 4 5 6 7\)\s*)\([\d ]+\)\s+simpleGrading \([^)]*\)',
        rf'\g<1>({nx} {ny} {nzl}) simpleGrading (1 1 {1 / g:g})')
    sub(block, r'(hex \(4 5 6 7 8 9 10 11\)\s*)\([\d ]+\)\s+simpleGrading \([^)]*\)',
        rf'\g<1>({nx} {ny} {nzu}) simpleGrading (1 1 {g:g})')
    snappy = os.path.join(case, 'system/snappyHexMeshDict')
    lo, hi, hull, wake, surf, mid = v['levels']
    sub(snappy, r'level \(\d+ \d+\);', f'level ({lo} {hi});')
    for zone, level in (('hullZone', hull), ('wakeZone', wake), ('surfZone', surf), ('midZone', mid)):
        sub(snappy, rf'({zone}\s+\{{ mode inside; levels \(\(1e15 )\d+', rf'\g<1>{level}')
    if 'hull_box' in v:
        a, b = v['hull_box']
        sub(snappy, r'hullZone\s+\{ type searchableBox;[^}]*\}',
            'hullZone  { type searchableBox; min (%g %g %g); max (%g %g %g); }' % (a + b))
    if v.get('full'):      # the whole hull, for heel and leeway: y from -6 to 6 and the refinement boxes mirrored
        sub(block, r'\((-6|14) 0 ', r'(\1 -6 ', count=6)
        sub(snappy, r'min \((\S+) 0 (\S+)\); max \((\S+) (\S+) (\S+)\)', r'min (\1 -\4 \2); max (\3 \4 \5)', count=4)
    if 'angle' in v:
        sub(snappy, r'resolveFeatureAngle \d+;', 'resolveFeatureAngle %d;' % v['angle'])
    if 'layers' in v:
        sub(snappy, r'^addLayers\s+false;', 'addLayers       true;')
        sub(snappy, r'^addLayersControls .*?$', LAYERS % v['layers'])
    sub(os.path.join(case, 'system/decomposeParDict'), r'^(numberOfSubdomains\s+)\d+;', r'\g<1>2;')
    for step in ('blockMesh', 'snappyHexMesh -overwrite', 'checkMesh', 'setFields', 'decomposePar'):
        if step == 'setFields':
            os.makedirs(os.path.join(case, '0'), exist_ok=True)
            for f in os.listdir(os.path.join(case, '0.orig')):
                shutil.copy(os.path.join(case, '0.orig', f), os.path.join(case, '0', f))
        log = 'log.' + step.split()[0]
        r = subprocess.run([OF, '-c', f'cd "{case}" && {step} > {log} 2>&1'])
        if r.returncode:
            print(f'{name}: {step} ended with code {r.returncode} (see {log})')
    check = open(os.path.join(case, 'log.checkMesh')).read()
    cells = re.search(r'^\s*cells:\s+(\d+)', check, re.M).group(1)
    split = 0
    for p in ('processor0', 'processor1'):
        head = open(os.path.join(case, p, 'constant/polyMesh/owner'), 'rb').read(2000)
        split += int(re.search(rb'nCells:(\d+)', head).group(1))
    print(f'{name}: {cells} cells ({split} in the pieces), mesh {"OK" if "Mesh OK" in check else "FAILED checks"}')


if __name__ == '__main__':
    stl, out, names = sys.argv[1], sys.argv[2], sys.argv[3:] or ['even', 'thin', 'hull', 'wake', 'layers']
    os.makedirs(out, exist_ok=True)
    for n in names:
        build(n, VARIANTS[n], stl, out)
