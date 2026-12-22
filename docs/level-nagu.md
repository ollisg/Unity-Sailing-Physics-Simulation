# Level: Nagu archipelago (free sail)

Added 2026-12-19; one random start and trees since 2026-12-22. A 10 km x 10 km square of the Turku archipelago around Nagu (60.18 N, 21.90 E in the middle) as a seabed
and shores, for free sailing and trying the boat near land. Start menu: ILCA 7 > Free Sail > Nagu archipelago.
Code: `Simulation/Levels/NaguLevel.cs` (map, start, course), `LevelTrees.cs` and `TreeModels.cs` (trees), `Resources/LevelTrees*.shader`. Data: `Resources/Nagu/nagu_height.bytes`, made by `tools/nagu_terrain.py` from the
files that `tools/fetch_nagu_data.sh` downloads into `ResearchMaterial/nagu/` (not in git: run the script).

## Sources

- Coastline: OpenStreetMap ways tagged `natural=coastline` (c) OpenStreetMap contributors, ODbL (Overpass, 2026-12-19). Land is on the way's left, water on its right.
- Depth: EMODnet Bathymetry mean depth, EMODnet Bathymetry Consortium, CC BY 4.0, a grid of 0.00104 degrees (about 115 m north-south, 58 m east-west).

## How the height file is made

1. The coastline is drawn as walls on a 1025 x 1025 grid (9.8 m apart). The regions the walls cut off are land or sea by the side OSM puts land on. This gives the shores to about 10 m.
2. Sea: the EMODnet depth, interpolated. EMODnet cells that are not sea take the nearest sea cell's depth.
3. Land: EMODnet's own land height where it has any, smoothed, with a floor of 2 m inland and a rise from 0.3 m at the shore over 40 m.
4. Near a shore the depth builds up from 0.5 m at the coast to the EMODnet depth 60 m out, as (d / 60 m)^(2/3).

Result: 61 % land, deepest 44 m, highest 48 m (the highest is EMODnet's coarse land height, not checked).

## What is assumed or missing

- **Assumed, not measured:** the shore profile in item 4 (a rock shore is often steeper, a bay's mud shore flatter) and the land heights (a floor of 2 m, EMODnet's coarse land otherwise).
- **Too coarse:** EMODnet's 115 m grid has no channel, shallow or rock narrower than that. Skerries and shoals that the sea chart shows are missing unless OSM draws them as islands. Do not use the level to judge where it is safe to sail in real life.
- **Not checked against a chart:** the depths in the channels. The land and sea outline was compared with the OSM picture only.
- The terrain ends at the square's edge; outside it the sea is deep (`Seabed` rule).

## The start and the course

Every start is at a new random place in the middle 4 km x 4 km of the square (`PickStart`). All limits are chosen:

- At the start at least 5 m of water and 80 m to land, in a water at least 2 m deep all over and 0.3 km² large, so not in a pond.
- Ahead of the boat a short course: a 50 m start line 30 m ahead and one mark 400 m on (finish at the line), with at least 4 m of water and 40 m to land
  all the way to 40 m past the mark. The course takes the clear direction nearest to straight upwind, in steps of 10°.
- If the course is within 45° of the wind the boat starts close-hauled on a tack with 150 m of clear water ahead, otherwise along the course. Gusts are on.

In the depth data the middle's waters are joined only by sounds shallower than 2 m, so the start is in one of three: the long basin in the middle (about
0.8 km² of possible starts), the one in the south-west corner (0.3) or the channel in the north-east corner (0.2). The console says where each start is.

Checked 2026-12-22: 4000 picks (half with the scene's wind from 236°, half with any wind) gave at least 5.0 m and 80 m to land, in 630 different 50 m
squares, the bow never closer than 45° to the wind. Ten starts through the menu, measured from the seabed the physics uses: 5.8 to 12.5 m under the boat,
land 130 m away or more, the mark in at least 4.7 m.

Until 2026-12-22 there were two entries: a start in the channel at the north edge with a windward-leeward course (removed), and a fixed start in the tight
channel in the middle. That spot (578 m east, 810 m south of the middle) is now used only if no random place is found, which has not happened.

## The trees

334 000 trees: 55 % Scots pine, 24 % Norway spruce, 21 % silver birch, three shapes of each. A picture only: no colliders, nothing in the simulation reads
them, the wind blows through them. Meshes and textures are made in code at start (`TreeModels`), nothing is downloaded. **Everything about them is chosen by
eye**: where the real woods, fields and houses are is not in the data.

- Where: on land at least 15 m from the water and 0.8 m above it, in woods with clearings (smooth noise), one place per 8.5 m, 40 % of that farther than
  160 m inland. Pine and birch near the shore and lower there, more spruce inland. The same trees every time. Checked: the lowest ground under a tree is
  0.83 m above the water.
- Distance steps, dithered: near mesh (about 850 to 2000 triangles) to 70 m, mid mesh (140 to 560) to 230 m, then an upright card with the tree's picture.
  From 900 m on fewer and slightly wider cards, down to a fifth; none beyond 7 km. Shadows from the near trees, within the project's 50 m shadow distance.
- One buffer holds all trees. Cells of 200 m outside the view are skipped; all cards are one draw, the meshes one instanced draw per shape and step.
- The land turns from sand to grass at 0.6 to 1.5 m above the water (was 2.5 to 4 m), so the trees stand on grass.

Frame cost, trees off → on (2026-12-22, M1 Max, built player, 1728 x 1080 window, uncapped, 3 s each, twice, means of the two medians):

| View | CPU main thread, ms | GPU, ms |
|---|---|---|
| Boat to the shore | 1.8 → 2.3 | 4.0 → 4.1 |
| 40 m off the shore | 2.1 → 2.6 | 3.1 → 4.0 |
| 400 m off | 2.3 → 2.7 | 4.2 → 4.9 |
| From 200 m up | 2.1 → 2.6 | 3.2 → 3.7 |
| In the thickest woods | 2.2 → 2.6 | 3.2 → 3.6 |

At 60 fps a frame has 16.7 ms. Starting the level takes about 0.9 s in the player and 1.3 s in the Editor; about 0.5 s of it is the trees.

## Checked and not checked

By eye, in pictures from Play in the Editor and from a built player: trees from 17 m to over 700 m and from the air, and the three steps side by side at
110 m (hard to tell apart). Not checked: sailing by hand among the trees, how the steps look in motion, the Editor's own frame rate, other computers,
sailing aground, `Tools > Race` and the tests (they ignore this level).
Known: Unity logs "It is not allowed to set DontSaveEditor ..." once when the level starts (from raising the water clipmap's levels; the Altea races do the same).
