# Level: Nagu archipelago (free sail)

Added 2026-12-19. A 10 km x 10 km square of the Turku archipelago around Nagu (60.18 N, 21.90 E in the middle) as a seabed
and shores, for free sailing and trying the boat near land. Start menu: ILCA 7 > Free Sail > Nagu archipelago.
Code: `Simulation/Levels/NaguLevel.cs`. Data: `Resources/Nagu/nagu_height.bytes`, made by `tools/nagu_terrain.py` from the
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

## The course

Laid out when the level starts, along the scene's wind (default from about 236 degrees): the start line (80 m) across the wind, the windward mark 400 m up it, a wing mark
130 m to the right and 260 m up, and the finish at the line's middle. The line is in the open channel in the north of the square (215 m east, 4375 m north of the middle),
chosen as the spot with the most clear water for that wind: every point of the course is at least 300 m from land for winds from 226 to 246 degrees (computed from the height file).
A wind from another side can put marks on land. The boat starts 90 m below the line, close-hauled on starboard tack. Gusts are on, as in the sample island.

## The tight channel

A second start (Free Sail > Nagu, tight channel): the boat in the middle of the square (586 m east, 781 m south of the centre), in a channel 130 to 190 m wide, about 60 m from the nearest shore and 9 m deep there,
heading 15 degrees up the channel; the start line across it and one mark 400 m up. The spot is the longest straight run of water (at least 3 m deep, 30 m from land) near the middle for a wind from 236 degrees,
found from the height file. If the wind puts the channel heading within 45 degrees of it, the boat starts on the nearer close-hauled tack. Checked by eye in the editor: the boat lies in the channel with land on both sides on the minimap, the pins either side of it and the mark 429 m ahead.

## Checked (2026-12-19, editor, by eye)

Start menu entry works; the boat lies in 19 m of water with the course around it, hills on the horizon, and the minimap at 6 km range shows the islands. Not checked: sailing to the
shore and aground there, the other tools (Tools > Race and the tests ignore this level), a build.
Known: Unity logs "It is not allowed to set DontSaveEditor ..." once when the level starts (from raising the water clipmap's levels; the Altea races do the same).
