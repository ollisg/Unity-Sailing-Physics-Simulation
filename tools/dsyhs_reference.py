"""Write a DSYHS hull's bare-hull towing results as a reference CSV, in the tank's fresh water and converted to the
sim's sea water.

Source: Delft Systematic Yacht Hull Series measurement data, model scale (TU Delft, 4TU.ResearchData,
doi 10.4121/21501402, CC0) and hydrostatics (doi 10.4121/21501375, CC0).

Conversion (the usual towing-tank practice, ITTC 1957): the residuary part Rr = Rt - Rf(fresh) scales with density,
the friction is recomputed for sea water: Rt_sea = Rr * rho_sea / rho_fresh + 1/2 rho_sea V^2 S Cf(V L / nu_sea),
Cf = 0.075 / (log10 Re - 2)^2, no form factor, S the wetted area at rest and L the waterline length (both from the
hydrostatics). Fresh water at the test temperature from the ITTC 2011 tables (rho 998.7, nu 1.074e-6 at 17.3 C);
sea water as Utility/Physical.cs (1025, 1.19e-6).

    python3 tools/dsyhs_reference.py ResearchMaterial/dsyhs/download 1 ReferenceData/dsyhs_sysser01_bare_hull.csv
Pure Python.
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import xlsx_read

RHO_SEA, NU_SEA = 1025.0, 1.19e-6


def fresh_water(t_c):
    """Density and kinematic viscosity of fresh water (ITTC 7.5-02-01-03, 2011)."""
    rho = 1000.1 + 0.0552 * t_c - 0.0077 * t_c ** 2 + 0.00004 * t_c ** 3
    # ITTC table values around 17 C (m2/s): 16 C 1.1092e-6, 17 C 1.0811e-6, 18 C 1.0542e-6
    table = {15: 1.1386e-6, 16: 1.1092e-6, 17: 1.0811e-6, 18: 1.0542e-6, 19: 1.0284e-6, 20: 1.0037e-6}
    lo = int(math.floor(t_c)); hi = lo + 1
    nu = table[lo] + (t_c - lo) * (table[hi] - table[lo])
    return rho, nu


def cf(re):
    return 0.075 / (math.log10(re) - 2.0) ** 2


def main(folder, number, out):
    hyd = xlsx_read.sheets(os.path.join(folder, 'DSYHS_hydrostatics_modelscale.xlsx'))['Canoe body hydrostatics']
    head = hyd[0]
    row = next(r for r in hyd[1:] if r and r[0] == number)
    h = {head[i]: row[i] for i in range(min(len(head), len(row)))}
    L, S, vol = h['lwl0'], h['sc0'], h['volc0']
    sheet = xlsx_read.sheets(os.path.join(folder, 'DSYHS_all_measurements_modelscale.xlsx'))[f'Sys {number}']
    lines = [f'# Delft Systematic Yacht Hull Series, Sysser {number}, bare hull (no keel or rudder), model scale.',
             '# Source: TU Delft, 4TU.ResearchData: measurements doi 10.4121/21501402, hydrostatics doi 10.4121/21501375 (CC0).',
             f'# Hull at rest: Lwl {L} m, wetted area {S} m2, displaced volume {vol} m3 (canoe body).',
             '# Measured: V, Rt (towed, free to heave and pitch), sinkage z (+down, mm), pitch theta (+bow down, deg).',
             '# Converted to sea water (1025 kg/m3, nu 1.19e-6) with ITTC 1957 friction, no form factor: tools/dsyhs_reference.py.',
             'condition,heel_deg,V_m_s,Fn,water_C,Rt_tank_N,z_tank_mm_down,theta_tank_deg_bow_down,Rf_fresh_N,Rr_N,Rt_sea_N']
    cond, temp, heel = None, None, 0.0
    for r in sheet:
        cells = [c for c in r if c is not None]
        if not cells: continue
        first = cells[0]
        if isinstance(first, str):
            if first.startswith('V ['): continue          # the column names under a section title
            low = first.lower()
            cond = None
            if low.startswith('bare hull upright'): cond, heel = 'upright', 0.0
            elif low.startswith('bare hull heeled'):
                cond = 'heeled'; heel = float(low.split('heeled')[1].strip().rstrip('°').strip())
            if cond and 'T' in cells:
                temp = float(cells[cells.index('[°C]') + 1]) if '[°C]' in cells else temp
            continue
        if cond is None or not isinstance(first, float) or len(cells) < 4: continue
        V, Rt, z, th = cells[0], cells[1], cells[2], cells[3]
        rho_f, nu_f = fresh_water(temp)
        rf_f = 0.5 * rho_f * V * V * S * cf(V * L / nu_f)
        rr = Rt - rf_f
        rt_sea = rr * RHO_SEA / rho_f + 0.5 * RHO_SEA * V * V * S * cf(V * L / NU_SEA)
        lines.append(','.join([cond, f'{heel:g}', f'{V:.3f}', f'{V / math.sqrt(9.81 * L):.3f}', f'{temp:g}', f'{Rt:.4f}',
                               f'{z:.3f}', f'{th:.4f}', f'{rf_f:.4f}', f'{rr:.4f}', f'{rt_sea:.4f}']))
    with open(out, 'w') as f: f.write('\n'.join(lines) + '\n')
    print('\n'.join(lines))


if __name__ == '__main__':
    main(sys.argv[1], int(sys.argv[2]), sys.argv[3])
