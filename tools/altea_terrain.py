#!/usr/bin/env python3
"""The seabed and shores around the Altea race area as one height grid, for Unity (Levels/RaceDay).

Land: IGN Spain MDT25 (25 m, (c) Instituto Geografico Nacional, CC BY 4.0). Sea floor: EMODnet Bathymetry mean depth
(about 115 m grid, EMODnet Bathymetry Consortium, CC BY 4.0). The depth near the shore is not resolved by either: it is
shaped from 0.3 m at the coast to the EMODnet depth 150 m out, as (d / 150 m)^(2/3) (assumed, a sandy beach's profile).
Download commands: docs/race-altea.md. Pure Python, no packages.

    python3 -I tools/altea_terrain.py <mdt.asc> <emod.txt> Assets/Resources/Race/altea_height.bytes
"""

import array
import math
import sys

LAT0, LON0 = 38.59, -0.03     # the origin of tools/race_conditions.py
HALF = 5000.0                 # the square reaches this far east, west, north and south of the origin, m
N = 1025                      # samples per side
LOW, HIGH = -100.0, 900.0     # height range of the 16 bit file, m (RaceDay uses the same)
SHELF = 150.0                 # distance from the shore over which the depth builds up, m
SHORE_DEPTH = 0.3             # depth at the water's edge, m


def read_mdt(path):
    """ArcGrid inside the service's multipart reply. Rows from the north, cells given by their corner."""
    text = open(path, "rb").read().decode("latin1")
    lines = text[text.index("ncols"):].split("\n")
    head, k = {}, 0
    while lines[k].split()[0][0].isalpha():
        head[lines[k].split()[0]] = float(lines[k].split()[1])
        k += 1
    rows = []
    for line in lines[k:]:
        if line.startswith("--"):
            break
        if line.strip():
            rows.append([float(v) for v in line.split()])
    cs = head["cellsize"]
    return rows, head["xllcorner"] + 0.5 * cs, head["yllcorner"] + (len(rows) - 0.5) * cs, cs


def read_emod(path):
    """GeoServer's text/plain grid: the affine transform gives the first cell's centre."""
    text = open(path, encoding="utf-8").read()

    def param(name):
        i = text.index('PARAMETER["%s"' % name)
        return float(text[i:text.index("]", i)].split(",")[1])

    body = text[text.index("Band 0:") + len("Band 0:"):]
    rows = [[float(v) for v in line.split()] for line in body.strip().split("\n") if line.strip()]
    return rows, param("elt_0_2"), param("elt_1_2"), param("elt_0_0")


def corners(grid, lon, lat):
    rows, lon0, lat0, cs = grid
    fx = min(max((lon - lon0) / cs, 0.0), len(rows[0]) - 1.001)
    fy = min(max((lat0 - lat) / cs, 0.0), len(rows) - 1.001)
    i, j = int(fx), int(fy)
    tx, ty = fx - i, fy - j
    return [(rows[j][i], (1 - tx) * (1 - ty)), (rows[j][i + 1], tx * (1 - ty)),
            (rows[j + 1][i], (1 - tx) * ty), (rows[j + 1][i + 1], tx * ty)], i, j


def sea_depth(grid, lon, lat):
    """Depth (positive) from the EMODnet cells that are sea; the nearest sea cells where all four are land."""
    c, i, j = corners(grid, lon, lat)
    wet = [(-v, w + 1e-6) for v, w in c if v < 0]
    if wet:
        return sum(v * w for v, w in wet) / sum(w for _, w in wet)
    rows = grid[0]
    for r in range(1, 12):
        near = [-rows[y][x] for y in range(max(j - r, 0), min(j + r + 2, len(rows)))
                for x in range(max(i - r, 0), min(i + r + 2, len(rows[0]))) if rows[y][x] < 0]
        if near:
            return min(near)
    return 1.0


def main(mdt_path, emod_path, out):
    mdt, emod = read_mdt(mdt_path), read_emod(emod_path)
    k = math.radians(1) * 6371000.0
    step = 2 * HALF / (N - 1)
    lons = [LON0 + (-HALF + i * step) / (k * math.cos(math.radians(LAT0))) for i in range(N)]
    lats = [LAT0 + (-HALF + j * step) / k for j in range(N)]       # row 0 in the south, as Unity's terrain

    land = [[sum(v * w for v, w in corners(mdt, lon, lat)[0]) for lon in lons] for lat in lats]
    # Distance to the nearest land sample (two-pass chamfer).
    far = 1e9
    dist = [[0.0 if land[j][i] > 0.3 else far for i in range(N)] for j in range(N)]
    diag = step * math.sqrt(2)
    for rows, cols, dj, di in ((range(N), range(N), -1, -1), (range(N - 1, -1, -1), range(N - 1, -1, -1), 1, 1)):
        for j in rows:
            for i in cols:
                d = dist[j][i]
                if 0 <= i + di < N:
                    d = min(d, dist[j][i + di] + step)
                if 0 <= j + dj < N:
                    d = min(d, dist[j + dj][i] + step)
                    if 0 <= i + di < N:
                        d = min(d, dist[j + dj][i + di] + diag)
                    if 0 <= i - di < N:
                        d = min(d, dist[j + dj][i - di] + diag)
                dist[j][i] = d

    values = array.array("H")
    deepest, highest = 0.0, 0.0
    for j in range(N):
        for i in range(N):
            if land[j][i] > 0.3:
                y = land[j][i]
            else:
                full = sea_depth(emod, lons[i], lats[j])
                y = -max(SHORE_DEPTH, full * min(1.0, dist[j][i] / SHELF) ** (2.0 / 3.0))
            deepest, highest = min(deepest, y), max(highest, y)
            values.append(int(round((min(max(y, LOW), HIGH) - LOW) / (HIGH - LOW) * 65535)))
    if sys.byteorder == "big":
        values.byteswap()
    with open(out, "wb") as f:
        f.write(values.tobytes())
    print("%d x %d samples, %.1f m apart, deepest %.1f m, highest %.1f m" % (N, N, step, -deepest, highest))


if __name__ == "__main__":
    main(*sys.argv[1:4])
