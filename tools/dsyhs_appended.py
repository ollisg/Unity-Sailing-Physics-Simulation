"""Write a DSYHS hull's towing results with the series' standard keel and rudder as a reference CSV, converted from
the tank's fresh water to the sim's sea water.

Source: Delft Systematic Yacht Hull Series measurement data, model scale (TU Delft, 4TU.ResearchData,
doi 10.4121/21501402, CC0) and hydrostatics with the appendage table (doi 10.4121/21501375, CC0).

Runs: upright with appendages (V, Rt), and yawed and heeled with appendages (V, Rt, the side forces Ff and Fa at the
fore and aft guides, the trimming moment M_theta applied by shifting weight forward, the extra weight FH sin(phi) for the
sail force's downward part, and the yaw angle beta), free to heave and pitch, heel and yaw fixed.

Conversion (as tools/dsyhs_reference.py, ITTC 1957, no form factor): Rt_sea = (Rt - Rf_fresh) * rho_sea / rho_fresh
+ Rf_sea, the friction of the canoe body (Lwl, wetted area at rest), keel and rudder (each its mean chord and wetted
area from the appendage table) recomputed for sea water. Side force, M_theta and the extra weight scale with density
(same shape, same speed: lift and the weight that keeps the same waterline both go with rho).

Centre of lateral resistance, from the guides: x = (Ff * dF + Fa * dA) / (Ff + Fa) from the centre of gravity, + forward
(dF, dA: the sheet's distances of the guides to the CoG), left empty below 0.5 N of side force.

    python3 tools/dsyhs_appended.py ResearchMaterial/dsyhs/download 1 ReferenceData/dsyhs_sysser01_appended.csv
Pure Python.
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import xlsx_read
from dsyhs_reference import fresh_water, cf, RHO_SEA, NU_SEA


def info(sheet, label):
    for r in sheet:
        cells = [c for c in r if c is not None]
        if cells and isinstance(cells[0], str) and cells[0].startswith(label):
            return float(cells[-1])
    raise KeyError(label)


def main(folder, number, out):
    hyd = xlsx_read.sheets(os.path.join(folder, 'DSYHS_hydrostatics_modelscale.xlsx'))
    head = hyd['Canoe body hydrostatics'][0]
    row = next(r for r in hyd['Canoe body hydrostatics'][1:] if r and r[0] == number)
    h = {head[i]: row[i] for i in range(min(len(head), len(row)))}
    L, S, vol = h['lwl0'], h['sc0'], h['volc0']
    app = {}
    for r in hyd['Appendages']:
        cells = [c for c in r if c is not None]
        if cells and isinstance(cells[0], float):
            app[cells[1]] = dict(zip(['S', 'Vol', 'ct', 'cr', 'b', 'tct', 'tcr', 'Zcb', 'sweep'], cells[2:11]))
    keel, rudder = app['DSYHS Standard Keel'], app['DSYHS Standard Rudder']
    parts = [(S, L), (keel['S'], 0.5 * (keel['cr'] + keel['ct'])), (rudder['S'], 0.5 * (rudder['cr'] + rudder['ct']))]

    sheet = xlsx_read.sheets(os.path.join(folder, 'DSYHS_all_measurements_modelscale.xlsx'))[f'Sys {number}']
    dF, dA = info(sheet, 'Distance Ff to CoG'), info(sheet, 'Distance Fa to CoG')
    lek, ler, lce = (info(sheet, k) / 1000.0 for k in ('Longitudinal position leading edge keel', 'Longitudinal position leading edge rudder',
                                                       'Longitudinal position FH'))
    tow = info(sheet, 'Vertical center of towing point above waterline with appendages') / 1000.0

    def friction(rho, nu, V):
        return sum(0.5 * rho * V * V * s * cf(V * c / nu) for s, c in parts)

    k, ru = keel, rudder
    lines = [f'# Delft Systematic Yacht Hull Series, Sysser {number}, with the DSYHS standard keel and rudder, model scale.',
             '# Source: TU Delft, 4TU.ResearchData: measurements doi 10.4121/21501402, hydrostatics doi 10.4121/21501375 (CC0).',
             f'# Canoe body at rest: Lwl {L} m, wetted area {S} m2, displaced volume {vol} m3.',
             f'# Keel: root chord {k["cr"]} m, tip chord {k["ct"]} m, span {k["b"]} m, sweep {k["sweep"]} deg, thickness {k["tcr"]} of the chord, '
             f'wetted area {k["S"]} m2, volume {k["Vol"]} m3.',
             f'# Rudder: root chord {ru["cr"]} m, tip chord {ru["ct"]} m, span {ru["b"]} m, sweep {ru["sweep"]} deg, thickness {ru["tcr"]} of the chord, '
             f'wetted area {ru["S"]} m2.',
             f'# Leading edges forward of ordinate 0 (the aft end of the waterline): keel {lek} m, rudder {ler} m; the extra weight at {lce} m; '
             f'tow point {tow} m above the waterline.',
             f'# Side force guides from the centre of gravity (+ forward): fore {dF} m, aft {dA} m.',
             '# Measured: Rt along the tank, Ff and Fa across it; M_theta trimming moment applied (weight shifted forward, N m);',
             '# FHsinphi extra weight for the sail force (N); heel and yaw fixed, free to heave and pitch.',
             '# The sheet gives heel and yaw both "positive to starboard"; read here as a sailing pair (the hull slides to the',
             '# low side and the side force points to the high side). Side force and clr_m: tools/dsyhs_appended.py.',
             '# Converted to sea water (1025 kg/m3, nu 1.19e-6), ITTC 1957 friction on hull, keel and rudder, no form factor.',
             'condition,heel_deg,V_m_s,Fn,leeway_deg,water_C,Rt_tank_N,Ff_tank_N,Fa_tank_N,Mtheta_tank_Nm,FHsinphi_tank_N,'
             'Rf_fresh_N,Rt_sea_N,side_sea_N,clr_m_fwd_of_cog,Mtheta_sea_Nm,FHsinphi_sea_N']
    cond, heel, temp = None, 0.0, 20.0
    for r in sheet:
        cells = [c for c in r if c is not None]
        if not cells: continue
        first = cells[0]
        if isinstance(first, str):
            low = first.lower()
            if first.startswith('V ['):
                if '[°C]' in cells and isinstance(cells[cells.index('[°C]') + 1], float): temp = cells[cells.index('[°C]') + 1]
                continue
            if low.startswith('upright with appendages'): cond, heel = 'upright', 0.0
            elif low.startswith('yawed & heeled with appendages'):
                cond = 'yawed'; heel = float(low.split('appendages')[1].strip().split('°')[0])
            else: cond = None
            if '[°C]' in cells and isinstance(cells[cells.index('[°C]') + 1], float): temp = cells[cells.index('[°C]') + 1]
            continue
        if cond is None or not isinstance(first, float): continue
        nums = [c for c in cells if isinstance(c, float)]
        if cond == 'upright':
            V, Rt = nums[0], nums[1]
            ff = fa = mt = fh = beta = 0.0
            t = temp
        else:
            V, Rt, ff, fa, mt, fh, beta = nums[:7]
            t = nums[7] if len(nums) > 7 else temp
        rho_f, nu_f = fresh_water(t)
        rf_f = friction(rho_f, nu_f, V)
        rt_sea = (Rt - rf_f) * RHO_SEA / rho_f + friction(RHO_SEA, NU_SEA, V)
        side = ff + fa
        clr = f'{(ff * dF + fa * dA) / side:.4f}' if side > 0.5 else ''
        g = RHO_SEA / rho_f
        lines.append(','.join([cond, f'{heel:g}', f'{V:.3f}', f'{V / math.sqrt(9.81 * L):.3f}', f'{beta:.3f}', f'{t:g}',
                               f'{Rt:.4f}', f'{ff:.4f}', f'{fa:.4f}', f'{mt:.4f}', f'{fh:.4f}', f'{rf_f:.4f}',
                               f'{rt_sea:.4f}', f'{side * g:.4f}', clr, f'{mt * g:.4f}', f'{fh * g:.4f}']))
    with open(out, 'w') as f: f.write('\n'.join(lines) + '\n')
    print('\n'.join(lines))


if __name__ == '__main__':
    main(sys.argv[1], int(sys.argv[2]), sys.argv[3])
