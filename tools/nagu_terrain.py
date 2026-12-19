#!/usr/bin/env python3
"""The seabed and islands around Nagu (Turku archipelago) as one height grid, for Unity (Levels/NaguLevel).

Shores: OpenStreetMap coastline ways (c) OpenStreetMap contributors, ODbL. Sea floor: EMODnet Bathymetry mean depth
(about 115 m grid, EMODnet Bathymetry Consortium, CC BY 4.0). Both are downloaded by tools/fetch_nagu_data.sh.
Which cells are land comes from the coastline alone (about 10 m); the depth is the EMODnet one, so channels and
shallows narrower than about 115 m are not in it. Two things are assumed, not measured:
  - the depth near a shore builds up from 0.5 m at the coast to the EMODnet depth 60 m out, as (d / 60 m)^(2/3);
  - the land is EMODnet's own land height (coarse, 115 m) with a floor of 2 m and a gentle rise from the shore.
Needs numpy and scipy.

    python3 tools/nagu_terrain.py ResearchMaterial/nagu Assets/Resources/Nagu/nagu_height.bytes [preview.png]
"""

import json
import math
import sys

import numpy as np
from scipy import ndimage

LAT0, LON0 = 60.18, 21.90      # the origin of the level: middle of the downloaded box
HALF = 5000.0                  # the square reaches this far east, west, north and south of the origin, m
N = 1025                       # samples per side (the height file's size)
LOW, HIGH = -100.0, 900.0      # height range of the 16 bit file, m
SHELF = 60.0                   # distance from the shore over which the depth builds up, m
SHORE_DEPTH = 0.5              # depth at the water's edge, m
MIN_LAND = 2.0                 # lowest land height inland, m
RISE = 40.0                    # distance inland over which the land rises from the shore to its height, m
K = math.radians(1) * 6371000.0


def to_xy(lon, lat):
    return (np.asarray(lon) - LON0) * K * math.cos(math.radians(LAT0)), (np.asarray(lat) - LAT0) * K


def read_emod(path):
    text = open(path, encoding="utf-8").read()

    def param(name):
        i = text.index('PARAMETER["%s"' % name)
        return float(text[i:text.index("]", i)].split(",")[1])

    body = text[text.index("Band 0:") + len("Band 0:"):]
    rows = np.array([[float(v) for v in line.split()] for line in body.strip().split("\n") if line.strip()])
    return rows, param("elt_0_2"), param("elt_1_2"), param("elt_0_0")   # rows from the north


def land_mask(coast, step, origin):
    """True where land. Rasterise the coastline as walls, label what they separate, and decide each region by the
    side OSM puts land on: left of the way's direction, water on its right."""
    wall = np.zeros((N, N), bool)
    seeds_sea, seeds_land = [], []
    for way in coast:
        pts = np.array([to_xy(p["lon"], p["lat"]) for p in way["geometry"]])        # (n, 2) east, north
        for a, b in zip(pts[:-1], pts[1:]):
            d = b - a
            length = float(np.hypot(*d))
            if length < 1e-6:
                continue
            m = max(2, int(length / (step * 0.4)) + 1)
            t = np.linspace(0, 1, m)[:, None]
            p = a + t * d
            ij = np.floor((p - origin) / step).astype(int)
            ok = (ij >= 0).all(axis=1) & (ij < N).all(axis=1)
            wall[ij[ok, 1], ij[ok, 0]] = True
            mid = 0.5 * (a + b)
            right = np.array([d[1], -d[0]]) / length
            for sign, seeds in ((1, seeds_sea), (-1, seeds_land)):
                q = np.floor((mid + sign * 1.6 * step * right - origin) / step).astype(int)
                if 0 <= q[0] < N and 0 <= q[1] < N:
                    seeds.append((q[1], q[0]))
    labels, count = ndimage.label(~wall)
    votes = np.zeros((count + 1, 2))
    for k, seeds in enumerate((seeds_sea, seeds_land)):
        for j, i in seeds:
            if not wall[j, i]:
                votes[labels[j, i], k] += 1
    sea_region = votes[:, 0] > votes[:, 1]
    land = ~sea_region[labels]
    land[wall] = False
    # a region with no seed at all (no coastline in it): decided by the caller from the depth data
    unknown = (votes[:, 0] + votes[:, 1] == 0)
    unknown[0] = False
    unknown_mask = unknown[labels]
    # the wall cells themselves take the nearest region's value
    idx = ndimage.distance_transform_edt(wall, return_distances=False, return_indices=True)
    land = land[idx[0], idx[1]]
    unknown_mask = unknown_mask[idx[0], idx[1]]
    return land, unknown_mask


def main(folder, out, preview=None):
    coast = json.load(open(folder + "/coast.json"))["elements"]
    coast = [w for w in coast if w.get("geometry") and len(w["geometry"]) > 1]
    step = 2 * HALF / (N - 1)
    origin = np.array([-HALF, -HALF])
    land, unknown = land_mask(coast, step, origin)

    emod, elon0, elat0, ecs = read_emod(folder + "/emod.txt")
    # EMODnet row r (from the north), column c: centre (elon0 + c*ecs, elat0 - r*ecs) with the transform's corner/centre
    # convention treated as the cell centre, as in tools/altea_terrain.py
    xs = (np.arange(N) * step - HALF)
    lon = LON0 + xs / (K * math.cos(math.radians(LAT0)))
    lat = LAT0 + xs / K
    fx = (lon - elon0) / ecs
    fy = (elat0 - lat) / ecs
    valid = emod < -0.05
    # an EMODnet cell that is not sea takes the nearest sea cell's depth, so the shallows near land are not 0
    idx = ndimage.distance_transform_edt(~valid, return_distances=False, return_indices=True)
    depth_grid = np.where(valid, -emod, -emod[idx[0], idx[1]])
    depth_grid = np.maximum(depth_grid, 0.3)
    land_grid = np.where(emod > 0, emod, 0.0)
    J, I = np.meshgrid(fy, fx, indexing="ij")            # rows by latitude, columns by longitude; row 0 is the south
    depth = ndimage.map_coordinates(depth_grid, [J, I], order=1, mode="nearest")
    height = ndimage.map_coordinates(land_grid, [J, I], order=1, mode="nearest")
    height = ndimage.gaussian_filter(height, 6.0)

    # a region the coastline did not decide is land where EMODnet says it is, sea otherwise
    emod_land = ndimage.map_coordinates((emod > 0.3).astype(float), [J, I], order=1, mode="nearest") > 0.5
    land = np.where(unknown, emod_land, land)
    # the coast's row 0 was the south, as here (index j = (north - origin) / step)

    dist_sea = ndimage.distance_transform_edt(land) * step      # inland: distance to the water
    dist_land = ndimage.distance_transform_edt(~land) * step    # at sea: distance to the shore
    inland = np.clip(dist_sea / RISE, 0, 1)
    inland = inland * inland * (3 - 2 * inland)
    top = np.clip(height, MIN_LAND, 80.0)
    y_land = 0.3 + inland * (top - 0.3)
    y_sea = -np.maximum(SHORE_DEPTH, depth * np.clip(dist_land / SHELF, 0, 1) ** (2.0 / 3.0))
    y = np.where(land, y_land, y_sea)

    values = np.round((np.clip(y, LOW, HIGH) - LOW) / (HIGH - LOW) * 65535).astype("<u2")
    with open(out, "wb") as f:
        f.write(values.tobytes())
    print("%d x %d samples, %.1f m apart, deepest %.1f m, highest %.1f m, %.0f %% land" %
          (N, N, step, -y.min(), y.max(), 100 * land.mean()))

    if preview:
        from PIL import Image
        sea = np.clip(-y / 30.0, 0, 1)
        img = np.zeros((N, N, 3))
        img[..., 0] = np.where(land, 0.78, 0.55 * (1 - sea) + 0.05)
        img[..., 1] = np.where(land, 0.7, 0.8 * (1 - sea) + 0.2 * sea)
        img[..., 2] = np.where(land, 0.45, 0.95 * (1 - 0.6 * sea))
        im = Image.fromarray((img[::-1] * 255).astype("uint8"))
        im.save(preview)


if __name__ == "__main__":
    main(*sys.argv[1:4])
