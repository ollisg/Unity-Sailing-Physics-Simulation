"""The ILCA hull's force table for the sim (Resources/HullTables) from the GPU water-flow matrix (tools/matrix_gpu_flow.py),
in the same format as the OpenFOAM one (tools/openfoam/make_ilca_table.py), author's plan 2026-12-15.

    python3 tools/make_ilca_gpu_table.py TestResults/gpu_flow/TAG_matrix.csv Assets/Resources/HullTables/ILCA7_hull_gpu.csv

Speed rows: Day and Nixon's (2014, 80 kg, level) residuary resistance, as in the OpenFOAM table: upright the tank is the input.
Attitude rows, at each run speed: what heel and leeway change, each less the same speed's upright straight run (the solver's own
error at that speed cancels: a symmetric hull going straight has no side force or yaw), times the ILCA's speed factor
S(Fn) = exp(0.01 - 2.6 (Fn - 0.5) + 4 (Fn - 0.5)^2) fitted on upright drag (GpuFlowSim.IlcaHeldFactor). That S corrects
side force and yaw too is the author's choice (one correction by speed), not something checked.
Signs as the sim reads them: side_n + = to port, yaw_nm + = bow to port, about a point REF aft of the bow on the centreline."""
import csv, math, sys

KNOT, LWL = 0.514444, 3.791
REF_FROM_BOW = 2.383                 # the same moment point as the OpenFOAM table
BOW_X, PIVOT_X = -2.3807, 0.089      # in the GPU runs: the rest hull's bow, and the point its moments are about
TANK = {2: 0.92, 3: 3.84, 4: 13.07, 5: 38.27, 6: 72.51, 7: 101.88, 8: 115.49, 9: 132.52}
KEEP = {(15, 0), (0, 4), (0, 8), (15, 4)}            # the rows the sim's interpolation reads (HullFaceForces.AttitudeAt)


def factor(kn):
    fn = kn * KNOT / math.sqrt(9.81 * LWL)
    return math.exp(0.01 - 2.6 * (fn - 0.5) + 4 * (fn - 0.5) ** 2)


rows = list(csv.DictReader(open(sys.argv[1])))
get = lambda r, k: float(r[k])
lines = ['# ILCA 7 hull: pressure forces from the GPU water-flow solver (whole hull, 5 cm cells, held at the tank pose, 30 s runs), corrected. tools/make_ilca_gpu_table.py',
         '# Upright drag = Day and Nixon (2014) residuary resistance: a calibration. Heel and leeway: GPU solver less its upright run at that speed,',
         '# times the ILCA speed factor S(Fn) (fitted on upright drag only). Unchecked by any measurement; OpenFOAM (ILCA7_hull_cfd.csv) disagrees.',
         f'# hull_moment_ref_from_bow_m={REF_FROM_BOW}', '# speed_ms,drag_n']
lines += [f'{kn * KNOT:.3f},{n:.2f}' for kn, n in TANK.items()]
lines.append('# attitude,speed_ms,heel_deg,leeway_deg,drag_add_n,side_n,yaw_nm')
ref_x = BOW_X + REF_FROM_BOW
for kn in sorted({get(r, 'speed_kn') for r in rows}):
    at = [r for r in rows if get(r, 'speed_kn') == kn]
    zero = [r for r in at if get(r, 'heel_deg') == 0 and get(r, 'leeway_deg') == 0][0]
    s = factor(kn)
    for r in at:
        h, l = get(r, 'heel_deg'), get(r, 'leeway_deg')
        if (h, l) not in KEEP:
            continue
        side_stbd = get(r, 'side_n') - get(zero, 'side_n')
        yaw = get(r, 'yaw_nm') - get(zero, 'yaw_nm') + (PIVOT_X - ref_x) * side_stbd
        drag = s * (get(r, 'drag_n') - get(zero, 'drag_n'))
        lines.append(f'attitude,{kn * KNOT:.3f},{h:g},{l:g},{drag:.2f},{-s * side_stbd:.2f},{s * yaw:.2f}')
        print(f'{kn:g} kn heel {h:g} leeway {l:g}: S {s:.2f}, drag +{drag:.1f} N, side {-s * side_stbd:.1f} N to port, yaw {s * yaw:.1f} N m')
open(sys.argv[2], 'w').write('\n'.join(lines) + '\n')
