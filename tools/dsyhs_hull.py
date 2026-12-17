"""Make a physics hull mesh (OBJ) from a Delft Systematic Yacht Hull Series hull and check its hydrostatics.

The DSYHS geometry (TU Delft, 4TU.ResearchData, doi 10.4121/21501330, CC0) gives each hull as half a canoe body
surface in IGES (model scale, millimetres): sheer to centreline, bow to transom, plus a flat transom. This samples the
surface on a grid, mirrors it, closes the transom and a flat deck at the sheer, and writes an OBJ in Unity's axes:
+z to the bow, +y up, +x to starboard; the origin on the design waterline at the middle of its length.

It then cuts the mesh at the design waterline and compares volume, LCB, waterplane, beam, draft and wetted area with
the DSYHS hydrostatics table (model scale), so the mesh is checked before Unity sees it.

    python3 tools/dsyhs_hull.py ResearchMaterial/dsyhs/igs/SYSSER01_surface.igs \
        ResearchMaterial/dsyhs/download/DSYHS_hydrostatics_modelscale.xlsx 1 Assets/Graphics/Models/DSYHS/Sysser01.obj
Pure Python.
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import iges_nurbs, xlsx_read

ALONG, ROUND = 36, 10      # samples bow to transom, sheer to centreline (per side): within 2 % of the DSYHS hydrostatics


def cosine(n):
    """n+1 values 0..1, closer together at both ends (bow and transom shapes change fastest there)."""
    return [0.5 - 0.5 * math.cos(math.pi * i / n) for i in range(n + 1)]


def build(surf):
    # Which surface parameter runs along the hull differs by hull (v on Sysser 1, 24, 26; u on 28 and 33, found 2026-12-17: the
    # transom and deck came out missing there). Take the one that changes x more, then order the grid bow to transom (x rising)
    # with round 0 at the sheer (the largest |y|) and the last at the centreline.
    a = surf.at(surf.u0, surf.v0)
    along_is_v = abs(surf.at(surf.u0, surf.v1)[0] - a[0]) >= abs(surf.at(surf.u1, surf.v0)[0] - a[0])
    if along_is_v:
        us = [surf.u0 + t * (surf.u1 - surf.u0) for t in cosine(ROUND)]
        vs = [surf.v0 + t * (surf.v1 - surf.v0) for t in cosine(ALONG)]
        grid = [[surf.at(u, v) for u in us] for v in vs]       # grid[along][round]
    else:
        us = [surf.u0 + t * (surf.u1 - surf.u0) for t in cosine(ALONG)]
        vs = [surf.v0 + t * (surf.v1 - surf.v0) for t in cosine(ROUND)]
        grid = [[surf.at(u, v) for v in vs] for u in us]
    mid = grid[len(grid) // 2]
    if abs(mid[0][1]) < abs(mid[-1][1]): grid = [list(reversed(r)) for r in grid]      # round 0 = sheer
    if grid[0][-1][0] > grid[-1][-1][0]: grid = list(reversed(grid))                    # x rising along the grid
    return grid


def mesh(grid, z_wl, x_mid):
    """Vertices and triangles (Unity axes) of the closed hull."""
    verts, index = [], {}

    def vid(p, side):
        x_i, y_i, z_i = p
        y_i = 0.0 if abs(y_i) < 1e-6 else y_i
        q = (round(-side * y_i, 6), round(z_i - z_wl, 6), round(x_i - x_mid, 6))   # Unity (x, y, z)
        if q not in index:
            index[q] = len(verts); verts.append(q)
        return index[q]

    tris = []

    def tri(a, b, c):
        if a != b and b != c and a != c: tris.append((a, b, c))

    n_a, n_r = len(grid), len(grid[0])
    for side in (1, -1):
        for i in range(n_a - 1):
            for j in range(n_r - 1):
                a, b = vid(grid[i][j], side), vid(grid[i + 1][j], side)
                c, d = vid(grid[i + 1][j + 1], side), vid(grid[i][j + 1], side)
                if side == 1: tri(a, b, c); tri(a, c, d)
                else: tri(a, c, b); tri(a, d, c)
    # transom (last along row) and deck (sheer, round 0): strips between the two sides, facing out (aft and up; the
    # transom faced forward until 2026-12-11: culled from astern, though the closed volume hid it)
    last = grid[-1]
    for j in range(n_r - 1):
        a, b = vid(last[j], 1), vid(last[j + 1], 1)
        c, d = vid(last[j + 1], -1), vid(last[j], -1)
        tri(a, c, b); tri(a, d, c)
    for i in range(n_a - 1):
        a, b = vid(grid[i][0], 1), vid(grid[i + 1][0], 1)
        c, d = vid(grid[i + 1][0], -1), vid(grid[i][0], -1)
        tri(a, d, c); tri(a, c, b)
    # face the normals outwards: the signed volume must be positive
    vol = sum(signed_volume(verts, t) for t in tris)
    if vol < 0: tris = [(a, c, b) for a, b, c in tris]
    return verts, tris


def signed_volume(v, t):
    (ax, ay, az), (bx, by, bz), (cx, cy, cz) = v[t[0]], v[t[1]], v[t[2]]
    return (ax * (by * cz - bz * cy) - ay * (bx * cz - bz * cx) + az * (bx * cy - by * cx)) / 6.0


def clip_below(poly, y0=0.0):
    """Part of a polygon with y <= y0 (Sutherland-Hodgman against one plane)."""
    out = []
    for k in range(len(poly)):
        p, q = poly[k], poly[(k + 1) % len(poly)]
        pin, qin = p[1] <= y0, q[1] <= y0
        if pin: out.append(p)
        if pin != qin:
            s = (y0 - p[1]) / (q[1] - p[1])
            out.append(tuple(p[i] + s * (q[i] - p[i]) for i in range(3)))
    return out


def hydrostatics(verts, tris):
    """Below y = 0: volume, LCB (z), wetted area, waterline length, beam, draft, waterplane area."""
    vol = mz = area = 0.0
    zs, xs = [], []
    for t in tris:
        poly = clip_below([verts[i] for i in t])
        if len(poly) < 3: continue
        for k in range(1, len(poly) - 1):
            a, b, c = poly[0], poly[k], poly[k + 1]
            # volume of the prism down from the waterplane: divergence theorem with the y component
            n = ((b[1] - a[1]) * (c[2] - a[2]) - (b[2] - a[2]) * (c[1] - a[1]),
                 (b[2] - a[2]) * (c[0] - a[0]) - (b[0] - a[0]) * (c[2] - a[2]),
                 (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]))
            ar = 0.5 * math.sqrt(n[0] ** 2 + n[1] ** 2 + n[2] ** 2)
            cy = (a[1] + b[1] + c[1]) / 3.0; cz = (a[2] + b[2] + c[2]) / 3.0
            dv = 0.5 * n[1] * cy                     # integral of y dA_y over the closed (cut) surface (outward normals)
            vol += dv; mz += dv * cz
            area += ar
        for p in poly:
            if abs(p[1]) < 1e-9: zs.append(p[2]); xs.append(abs(p[0]))
    # the cut lid closes the volume at y = 0 and adds nothing to the y-integral; the wetted area excludes it
    # waterplane: |sum of the lid| from the hull's waterline points, by strips along z
    zs_sorted = sorted(set(round(z, 4) for z in zs))
    aw = 0.0
    if zs:
        lo, hi = min(zs), max(zs)
        n = 200
        for k in range(n):
            z = lo + (k + 0.5) * (hi - lo) / n
            half = 0.0
            # half breadth at z: largest |x| of the cut where y = 0 near this z (from the hull faces)
            for t in tris:
                pts = [verts[i] for i in t]
                half = max(half, waterline_halfbreadth(pts, z))
            aw += 2.0 * half * (hi - lo) / n
    draft = -min(v[1] for v in verts)
    return dict(vol=vol, lcb=mz / vol if vol else 0.0, wetted=area, lwl=(max(zs) - min(zs)) if zs else 0.0,
                bwl=2.0 * max(xs) if xs else 0.0, draft=draft, aw=aw, lwl_mid=0.5 * (max(zs) + min(zs)) if zs else 0.0)


def waterline_halfbreadth(pts, z):
    """|x| where the triangle's y = 0 line crosses this z (0 if not)."""
    seg = []
    for k in range(3):
        p, q = pts[k], pts[(k + 1) % 3]
        if (p[1] <= 0) != (q[1] <= 0):
            s = -p[1] / (q[1] - p[1])
            seg.append((p[0] + s * (q[0] - p[0]), p[2] + s * (q[2] - p[2])))
    if len(seg) < 2: return 0.0
    (x0, z0), (x1, z1) = seg[0], seg[1]
    if (z0 - z) * (z1 - z) > 0 or z0 == z1: return 0.0
    return abs(x0 + (z - z0) / (z1 - z0) * (x1 - x0))


def write_obj(path, verts, tris, name):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, 'w') as f:
        f.write(f'# {name}: Delft Systematic Yacht Hull Series canoe body, model scale (metres).\n')
        f.write('# Geometry: TU Delft, 4TU.ResearchData, doi 10.4121/21501330 (CC0). Made by tools/dsyhs_hull.py.\n')
        f.write('# Axes: +z bow, +y up, +x starboard; origin on the design waterline at the middle of its length.\n')
        f.write(f'o {name}\n')
        # OBJ is right-handed: Unity's importer flips x, so write -x to keep starboard at +x in Unity
        for x, y, z in verts: f.write(f'v {-x:.6f} {y:.6f} {z:.6f}\n')
        for a, b, c in tris: f.write(f'f {a + 1} {c + 1} {b + 1}\n')


def main(igs, hydro_xlsx, number, out):
    surfs = iges_nurbs.read_surfaces(igs)
    hull = max(surfs, key=lambda s: (s.k1 + 1) * (s.k2 + 1))
    table = xlsx_read.sheets(hydro_xlsx)['Canoe body hydrostatics']
    head = table[0]
    row = next(r for r in table[1:] if r and r[0] == number)
    ref = {head[i]: row[i] for i in range(min(len(head), len(row)))}
    grid = build(hull)
    z_keel = min(p[2] for r in grid for p in r)
    z_wl = z_keel + ref['tc0']
    # the waterline's ends: where the centreline profile crosses the design waterline
    prof = [r[-1] for r in grid]
    cross = []
    for a, b in zip(prof, prof[1:]):
        if (a[2] - z_wl) * (b[2] - z_wl) < 0:
            s = (z_wl - a[2]) / (b[2] - a[2]); cross.append(a[0] + s * (b[0] - a[0]))
    x_mid = 0.5 * (max(cross) + min(cross)) if len(cross) >= 2 else 0.5 * (max(p[0] for p in prof) + min(p[0] for p in prof))
    verts, tris = mesh(grid, z_wl, x_mid)
    h = hydrostatics(verts, tris)
    print(f'Sysser {number}: {len(verts)} vertices, {len(tris)} triangles; length {max(v[2] for v in verts) - min(v[2] for v in verts):.3f} m, '
          f'depth {max(v[1] for v in verts) - min(v[1] for v in verts):.3f} m')
    rows = [('volume m3', h['vol'], ref['volc0']), ('LCB m (from mid waterline, + fwd)', h['lcb'] - h['lwl_mid'], ref['lcb0']),
            ('waterline length m', h['lwl'], ref['lwl0']), ('waterline beam m', h['bwl'], ref['bwl0']),
            ('canoe body draft m', h['draft'], ref['tc0']), ('waterplane area m2', h['aw'], ref['aw0']),
            ('wetted area m2', h['wetted'], ref['sc0'])]
    print(f'{"":36s}{"mesh":>10s}{"DSYHS":>10s}{"diff":>8s}')
    for name, a, b in rows:
        print(f'{name:36s}{a:10.5f}{b:10.5f}{(a - b) / abs(b) * 100 if b else 0:7.1f} %')
    write_obj(out, verts, tris, f'Sysser{number:02d}')
    print('written', out)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], int(sys.argv[3]), sys.argv[4])
