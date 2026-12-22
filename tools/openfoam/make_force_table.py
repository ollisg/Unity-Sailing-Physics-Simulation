"""Pressure-drag, lift and pitch table for the sim from OpenFOAM runs, corrected to the tank.
Run with Blender's Python (numpy):
    python3.13 -B tools/openfoam/make_force_table.py OUT.csv RUN_DIR:FROUDE [RUN_DIR:FROUDE ...]

Per run: the whole-boat pressure drag along x averaged over the last 20 % of the iterations (half model x2). The
tank's residuary resistance at that Froude number (ReferenceData/dsyhs_sysser01_full_scale.csv, sea water, 10 m hull:
Rt less ITTC 1957 friction) gives the factor tank / CFD; the table's drag is CFD x factor. At the run speeds that is the
tank's value, so for the upright hull it is a calibration, not a test; the factor is kept so that it can be carried to
conditions the tank did not measure (docs/openfoam-method.md, section 4). Negative residuary (ITTC friction above the
tank's total at the lowest speeds) is written as 0.

Lift and pitch: the dynamic vertical force and bow-up moment (about the waterline at mid length) that make the hull sit
at the tank's own sinkage and trim at that speed. The hull is posed as in the tank (sinkage about the centre of buoyancy,
trim bow up), its buoyancy and centre of buoyancy come from its own mesh (so they match the sim's), and the weight
acts at the resting centre of buoyancy: lift = weight - buoyancy, moment = x_b buoyancy - x_g weight + R h, where R h is
the tank's tow force times the tow point's height above the waterline (the tank's towing couple, bow down; the sim's
tow test applies it itself). Not from the CFD: the CFD's vertical force at that pose, less buoyancy, is written beside it
(lift_cfd_n, pitch_cfd_nm) as a check; it is a difference of two large numbers and errs by the 2 to 8 % of the weight.
Columns: speed_ms, drag_n, lift_n, pitch_nm (used by the sim), then cfd_n, tank_n, factor, noise_n, lift_cfd_n, pitch_cfd_nm.
"""
import csv, glob, math, os, re, sys
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import panel_wave as pw

OBJ = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Graphics', 'Models', 'DSYHS', 'Sysser01.obj')
SCALE, RHO, G, MASS = 6.25, 1025.0, 9.81, 9412.58          # 10 m hull in sea water; 9.183 m3 displaced
X_G, TOW_H = 0.03664 * 6.25, 0.255 * 6.25                    # resting centre of buoyancy (aft of mid length), tow point height (m)

REF = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'ReferenceData', 'dsyhs_sysser01_full_scale.csv')


def tank():
    rows = [r for r in csv.reader(open(REF)) if r and not r[0].startswith('#')]
    return {round(float(r[3]), 3): (float(r[2]), float(r[9]), float(r[10]), float(r[6]), float(r[7])) for r in rows[1:] if r[0] == 'upright'}
    # Fn -> (speed, Rr, Rt, sinkage column (negative = down), trim column (negative = bow up))


def cfd(run):
    series, fz, my = {}, {}, {}
    files = sorted(glob.glob(os.path.join(os.path.expanduser(run), 'postProcessing/forces/*/force.dat')), key=lambda p: float(p.split('/')[-2]))
    for f in files:
        for line in open(f):
            if line.startswith('#') or not line.strip():
                continue
            v = [float(x) for x in re.findall(r'[-+]?\d*\.?\d+(?:[eE][-+]?\d+)?', line)]
            series[int(v[0])] = 2 * v[4]; fz[int(v[0])] = 2 * v[6]
    xs = [series[k] for k in sorted(series)]
    zs = [fz[k] for k in sorted(fz)]
    m = max(int(0.2 * len(xs)), 20)
    tail = xs[-m:]
    moments = {}
    for f in sorted(glob.glob(os.path.join(os.path.expanduser(run), 'postProcessing/forces/*/moment.dat')), key=lambda p: float(p.split('/')[-2])):
        for line in open(f):
            if line.startswith('#') or not line.strip():
                continue
            v = [float(x) for x in re.findall(r'[-+]?\d*\.?\d+(?:[eE][-+]?\d+)?', line)]
            moments[int(v[0])] = 2 * v[5]
    ms = [moments[k] for k in sorted(moments)]
    return sum(tail) / m, (max(tail) - min(tail)) / 2, len(xs), sum(zs[-m:]) / m, sum(ms[-m:]) / m


def main():
    out, runs = sys.argv[1], sys.argv[2:]
    ref = tank()
    tris = np.array([[(-p[2] * SCALE, p[0] * SCALE, p[1] * SCALE) for p in tri] for tri in pw.read_obj(OBJ)])
    tris = tris[:, ::-1, :]                                   # mirrored axes: winding reversed (see make_delft_stl.py)
    weight = MASS * G
    rows = []
    for item in runs:
        run, fn = item.rsplit(':', 1)
        speed, rr, rt, zcol, tcol = ref[round(float(fn), 3)]
        c, noise, n, fz, my = cfd(run)
        used = max(rr, 0.0)
        h = pw.Hull(pw.pose(tris, X_G, -zcol / 1000.0, math.radians(-tcol)))       # sunk and trimmed as the tank's hull was
        buoy = RHO * G * h.volume
        lift = weight - buoy
        pitch = h.xb * buoy - X_G * weight + rt * TOW_H
        lift_cfd = fz - buoy
        pitch_cfd = my + h.xb * buoy
        rows.append((speed, used, lift, pitch, c, rr, used / c if c > 0 else float('nan'), noise, lift_cfd, pitch_cfd))
        print(f'Fn {fn}: {speed:.3f} m/s  drag CFD {c:9.1f} tank {rr:9.1f} (x{used / c:.3f})  lift tank-pose {lift:9.0f} CFD {lift_cfd:9.0f} N  pitch {pitch:9.0f} CFD {pitch_cfd:9.0f} N m  (buoyancy {buoy:.0f} N, x_b {h.xb:.3f})')
    rows.sort()
    with open(out, 'w') as f:
        f.write('# Delft Sysser 1, 10 m (6.25 x the DSYHS model), sea water: pressure drag along the hull against speed (wave making plus viscous pressure).\n')
        f.write('# CFD: OpenFOAM interFoam, 77k-cell grid, hull fixed at the tank pose; corrected by the tank factor (tank residuary / CFD) at each speed.\n')
        f.write('# Source of the tank values: TU Delft DSYHS (CC0), ReferenceData/dsyhs_sysser01_full_scale.csv. docs/openfoam-method.md.\n')
        f.write('# lift_n, pitch_nm: dynamic vertical force (N, + up) and bow-up moment (N m, about the waterline at mid length) that put the hull at the tank pose (make_force_table.py).\n')
        f.write('# hull_side_lift_scale=0.54   (the bare hull\'s yaw couple in OpenFOAM drift runs, Froude 0.3, 4 to 12 degrees, against the slender-body theory)\n')
        f.write('# hull_side_force_coeff=0  (0.14 from the CFD drift runs, set to 0 on 2026-12-17: the keel hull carry-over already contains it). docs/results-log.md, 2026-12-17\n')
        f.write('# hull_heel_yaw_moment_nm=0:0,20:789,30:1365   (a heeled bare hull\'s own yaw moment with no slant, bow to the high side, Froude 0.3 = 2.973 m/s; OpenFOAM, docs/results-log.md 2026-12-12)\n')
        f.write('# hull_heel_side_force_n=0:0,20:0,30:0   (its side force to the high side; the CFD gave 295 N at 20 and 196 N at 30 degrees. Set to 0 on 2026-12-22: most likely counted twice, since the keel hull carry-over is a regression of hull plus keel; docs/results-log.md 2026-12-22)\n')
        f.write('# hull_heel_ref_speed_ms=2.973\n')
        f.write('speed_ms,drag_n,lift_n,pitch_nm,cfd_n,tank_n,factor,noise_n,lift_cfd_n,pitch_cfd_nm\n')
        for r in rows:
            f.write(f'{r[0]:.3f},{r[1]:.1f},{r[2]:.0f},{r[3]:.0f},{r[4]:.1f},{r[5]:.1f},{r[6]:.3f},{r[7]:.1f},{r[8]:.0f},{r[9]:.0f}\n')
    print('wrote', out)


if __name__ == '__main__':
    main()
