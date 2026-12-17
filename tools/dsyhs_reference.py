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
    python3 tools/dsyhs_reference.py ResearchMaterial/dsyhs/download 1 ReferenceData/dsyhs_sysser01_full_scale.csv full

'full': the same runs Froude-scaled to the series' full size (10 m waterline, scale lam = 10 / Lwl): V x sqrt(lam),
sinkage x lam, the residuary part x lam^3 (and sea over fresh density), friction recomputed at full-size Reynolds
number on the full-size wetted area. Delft's own full-scale values are added for comparison (their water and friction
line are not stated; they come out 2 to 4 % below these).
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
    table = {15: 1.1386e-6, 16: 1.1092e-6, 17: 1.0811e-6, 18: 1.0542e-6, 19: 1.0284e-6, 20: 1.0037e-6,
             21: 0.9799e-6}   # 21 C from the ITTC formula ((0.585e-3 (T-12) - 0.03361)(T-12) + 1.235) e-6
    lo = int(math.floor(t_c)); hi = lo + 1
    nu = table[lo] + (t_c - lo) * (table[hi] - table[lo])
    return rho, nu


def cf(re):
    return 0.075 / (math.log10(re) - 2.0) ** 2


def main(folder, number, out, full=False):
    hyd = xlsx_read.sheets(os.path.join(folder, 'DSYHS_hydrostatics_modelscale.xlsx'))['Canoe body hydrostatics']
    head = hyd[0]
    row = next(r for r in hyd[1:] if r and r[0] == number)
    h = {head[i]: row[i] for i in range(min(len(head), len(row)))}
    L, S, vol = h['lwl0'], h['sc0'], h['volc0']
    lam = 10.0 / L if full else 1.0
    delft = []
    if full:
        for r in xlsx_read.sheets(os.path.join(folder, 'DSYHS_all_measurement_fullscale.xlsx'))[f'Sys {number}']:
            cells = [c for c in r if c is not None]
            if cells and isinstance(cells[0], str) and not cells[0].startswith('V ['): delft.append(('title', cells[0].lower()))
            elif cells and isinstance(cells[0], float) and len(cells) >= 4: delft.append(('row', cells[1]))
    sheet = xlsx_read.sheets(os.path.join(folder, 'DSYHS_all_measurements_modelscale.xlsx'))[f'Sys {number}']
    # the tank's towing point above the waterline, bare hull (differs by hull: 0.255 m on Sysser 1, 0.225 m on 24)
    tow = next((c_[-1] / 1000.0 for r_ in sheet for c_ in [[x for x in r_ if x is not None]]
                if c_ and isinstance(c_[0], str) and c_[0].startswith('Vertical center of towing point above waterline bare hull')), 0.255)
    lines = [f'# Delft Systematic Yacht Hull Series, Sysser {number}, bare hull (no keel or rudder), model scale.',
             '# Source: TU Delft, 4TU.ResearchData: measurements doi 10.4121/21501402, hydrostatics doi 10.4121/21501375 (CC0).',
             f'# Hull at rest: Lwl {L} m, wetted area {S} m2, displaced volume {vol} m3 (canoe body).',
             f'# spec: lwl={L},bwl={h["bwl0"]},volume={vol},lcb={h["lcb0"]},wetted={S},draft={h["tc0"]},towheight={tow}   (read by DsyhsTowTest; lcb from mid waterline, + forward)',
             '# Measured: V, Rt (towed, free to heave and pitch), sinkage z (+down, mm), pitch theta (+bow down, deg).',
             '# Converted to sea water (1025 kg/m3, nu 1.19e-6) with ITTC 1957 friction, no form factor: tools/dsyhs_reference.py.',
             'condition,heel_deg,V_m_s,Fn,water_C,Rt_tank_N,z_tank_mm_down,theta_tank_deg_bow_down,Rf_fresh_N,Rr_N,Rt_sea_N']
    if full:
        lines[0] = lines[0].replace('model scale.', f'Froude-scaled to full size (x{lam:g}: Lwl 10 m).')
        lines[2] = f'# Full size: Lwl {L * lam:g} m, wetted area {S * lam * lam:.3f} m2, displaced volume {vol * lam ** 3:.4f} m3.'
        lines[-1] = ('condition,heel_deg,V_m_s,Fn,water_C,Rt_tank_x_lam3_N,z_mm_down,theta_tank_deg_bow_down,Rf_fresh_x_lam3_N,Rr_N,'
                     'Rt_sea_N,Rt_delft_full_N')
    full_rows = [v for k, v in delft if k == 'row']
    full_cond = []
    c = None
    for k, v in delft:
        if k == 'title': c = 'upright' if v.startswith('bare hull upright') else 'heeled' if v.startswith('bare hull heeled') else None
        else: full_cond.append(c)
    picks = {'upright': [v for v, c in zip(full_rows, full_cond) if c == 'upright'],
             'heeled': [v for v, c in zip(full_rows, full_cond) if c == 'heeled']}
    used = {'upright': 0, 'heeled': 0}
    cond, temp, heel, tcol = None, None, 0.0, None
    for r in sheet:
        cells = [c for c in r if c is not None]
        if not cells: continue
        first = cells[0]
        if isinstance(first, str):
            if first.startswith('V ['):                   # the column names under a section title
                tcol = cells.index('T [°C]') if 'T [°C]' in cells else None   # some sheets give the water temperature per row
                continue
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
        if tcol is not None and isinstance(cells[tcol], float): temp = cells[tcol]
        rho_f, nu_f = fresh_water(temp)
        rf_f = 0.5 * rho_f * V * V * S * cf(V * L / nu_f)
        rr = Rt - rf_f
        Vs, Ls, Ss = V * math.sqrt(lam), L * lam, S * lam * lam
        rr_s = rr * lam ** 3
        rt_sea = rr_s * RHO_SEA / rho_f + 0.5 * RHO_SEA * Vs * Vs * Ss * cf(Vs * Ls / NU_SEA)
        cols = [cond, f'{heel:g}', f'{Vs:.3f}', f'{V / math.sqrt(9.81 * L):.3f}', f'{temp:g}', f'{Rt * lam ** 3:.4f}',
                f'{z * lam:.3f}', f'{th:.4f}', f'{rf_f * lam ** 3:.4f}', f'{rr_s:.4f}', f'{rt_sea:.4f}']
        if full:
            i = used[cond]; used[cond] += 1
            cols.append(f'{picks[cond][i]:g}' if i < len(picks[cond]) else '')
        lines.append(','.join(cols))
    with open(out, 'w') as f: f.write('\n'.join(lines) + '\n')
    print('\n'.join(lines))


if __name__ == '__main__':
    main(sys.argv[1], int(sys.argv[2]), sys.argv[3], len(sys.argv) > 4 and sys.argv[4] == 'full')
