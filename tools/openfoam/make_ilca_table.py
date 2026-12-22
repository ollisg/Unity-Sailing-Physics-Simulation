"""The ILCA hull's force table for the sim (Resources/HullTables) from the OpenFOAM run set (run_ilca_suite.py).

    python3 tools/openfoam/make_ilca_table.py SUITE_DIR OUT.csv

Speed rows (speed m/s, drag N): the pressure drag along the hull upright. It is Day and Nixon's (2014, 80 kg, level
trim) residuary resistance plus GAP, what the sim's tow then still missed of the tank's total: the upright CFD is corrected
to the tank, so upright the tank is the input, not a test.
Attitude rows: what heel and leeway change. drag_add_n = CFD(heel, leeway) - CFD(upright) at the same speed (the CFD's
own upright error cancels). side_n (+ = to port) and yaw_nm (+ = bow to port) are raw CFD, less what the zero run
(whole hull, upright, straight) shows, which is error: a symmetric hull going straight has neither.
Signs: heel + = starboard side down, leeway + = the hull slides to starboard (both as in the runs). Forces are pressure
only; friction stays per face in the sim. Vertical force and pitch moment are left to the sim (the CFD's are not
usable at 6 and 7 kn). yaw_nm is about a vertical line REF aft of the bow on the centreline.
"""
import glob, os, re, sys

KNOT = 0.514444
REF_FROM_BOW = 2.383      # the OBJ's origin (the CFD's moment point) is this far aft of the hull's bow (m)
# knots: Day and Nixon's residuary resistance, 80 kg (N); the same numbers as HullHydrodynamics
TANK = {2: 0.92, 3: 3.84, 4: 13.07, 5: 38.27, 6: 72.51, 7: 101.88, 8: 115.49, 9: 132.52}
# N to add so that the sim's tow meets the tank's total at the boat's own 167 kg in sea water (2026-12-22, docs/results-log.md): the sim's friction
# falls with the wet area at speed, the residuary was split off with the area at rest, for 160 kg in fresh water. From the towing test
# with the residuary alone; 3 and 8 kn interpolated. Goes stale if the hull mesh, mass or friction model changes: tow again.
GAP = {2: -0.2, 3: -1.0, 4: -2.0, 5: -1.9, 6: 2.3, 7: 7.2, 8: 9.5, 9: 11.8}
STATES = {'h15': (15, 0), 'h00_y04': (0, 4), 'h00_y08': (0, 8), 'h15_y04': (15, 4)}


def forces(case, name, column):
    """Mean of one column of postProcessing forces over the iterations after 3000; None without them."""
    rows = {}
    for f in sorted(glob.glob(os.path.join(case, 'postProcessing/forces/*', name + '.dat'))):
        for line in open(f):
            if line.startswith('#') or not line.strip():
                continue
            v = [float(x) for x in re.findall(r'[-+]?\d*\.?\d+(?:[eE][-+]?\d+)?', line)]
            if len(v) >= 10:
                rows[int(v[0])] = v[column]
    tail = [rows[k] for k in rows if k > 3000]
    return sum(tail) / len(tail) if tail else None


def main(suite, out):
    zero = os.path.join(suite, 'h00_y00_v03')
    side0, yaw0 = -(forces(zero, 'force', 5) or 0.0), forces(zero, 'moment', 6) or 0.0
    lines = [
        '# ILCA 7 hull: pressure forces from OpenFOAM (60k-cell grid, hull fixed at the tank pose), corrected. tools/openfoam/make_ilca_table.py',
        "# Upright drag = Day and Nixon (2014) residuary resistance, 160 kg, plus the gap the sim's tow left to the tank's total (-2 to +12 N): a calibration. Heel and leeway: CFD, unchecked by any measurement.",
        f'# zero run (upright, straight, 3 kn) subtracted from side and yaw: side {side0:.1f} N, yaw {yaw0:.1f} N m',
        f'# hull_moment_ref_from_bow_m={REF_FROM_BOW}',
        '# speed_ms,drag_n',
    ]
    lines += [f'{kn * KNOT:.3f},{n + GAP[kn]:.2f}' for kn, n in TANK.items()]
    lines.append('# attitude,speed_ms,heel_deg,leeway_deg,drag_add_n,side_n,yaw_nm')
    print(f'zero run: side {side0:.2f} N, yaw {yaw0:.2f} N m, drag {forces(zero, "force", 4)}')
    for kn in (3, 5, 7):
        upright = 2 * forces(os.path.join(suite, f'v{kn:02d}'), 'force', 4)
        for state, (heel, leeway) in STATES.items():
            case = os.path.join(suite, f'{state}_v{kn:02d}')
            drag = forces(case, 'force', 4)
            if drag is None:
                sys.exit(f'{case}: no settled forces yet')
            side = -forces(case, 'force', 5) - side0
            yaw = forces(case, 'moment', 6) - yaw0
            lines.append(f'attitude,{kn * KNOT:.3f},{heel},{leeway},{drag - upright:.2f},{side:.2f},{yaw:.2f}')
            print(f'{kn} kn heel {heel:2} leeway {leeway}: drag {drag - upright:+6.1f} N, side {side:6.1f} N, yaw {yaw:6.1f} N m')
    open(out, 'w').write('\n'.join(lines) + '\n')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
