# Changelog

Modelling and benchmark changes, in the order they were made. Repository housekeeping is listed at the end.

## Model and test suite

- 2026-12-01 hull midship widened +6% peak (35-80% Lwl, waterline only) via Blender/_hull_widen.py; pre-change backups in Blender/_to_delete/ILCA7_before_midship.*
- 2026-12-01 sailor (Character) moved +0.10 m forward in the boat (local z 0 -> 0.10) so the boat floats 0.39° bow-up instead of 0.58° (limit 0.5°). Report now has a MASS block (each mass along the hull vs B). Scene backup before: ~/bak/SampleScene.unity.bak_before_sailor_shift. Flat-water probe plane: trim 0.42 -> 0.22°, speed 1.21 -> 1.22 kn, heel rms 1.5 -> 1.0°.
- 2026-12-01 Laser hull form at the paper's own displacements and trims (Day & Nixon 2014 Tables 1-2), group "Laser hull form ..." in the scorecard, detail in laser_form.csv: the hull is compared at 0.150 / 0.160 / 0.170 m³ displaced (level) and, at 0.160 m³, pitched until its waterline length equals the paper's bow-down / extreme bow-down / stern-down rows (the paper gives no angle). Includes wetted area (new: HullBuoyancy.Hydro.wettedArea, plane mode only) and how the hull grows 150 -> 170 L. Cp and Cm of the trimmed rows are shown but not graded (the paper's values disagree with its own Bwl, Tc, Lwl).
- 2026-12-01 The existing "Real Laser" references are now interpolated at the displaced VOLUME, not the boat's mass: the tank was fresh water (about 999 kg/m³), the sim floats in sea water (1025), so the same mass displaces 2.5 % less volume here.

## Repository

- 2026-12-02 Sail aerodynamics test made repeatable: each steady case starts from a neutral boom and cloth, the boat is placed and checked before the run (and the run stops if it cannot be placed), the tunnel's CFy is measured towards the sail's side, and the standalone test menu items set a flat sea and no wind. Two runs now agree to 0.1 N. Sail aerodynamics 39/49, wind tunnel 16/26 (93.6 %); hydrostatics unchanged at 57/67. Open: the boat goes NaN on the first physics step in some runs (see `docs/performance.md`).

- 2026-12-02 Performance pass at 120 fps (details and numbers in `docs/performance.md`): `PerfProbe` / `PerfMarkers` / `Tools > Boat > Perf > Build Probe Player` for measuring in a fullscreen player; `RigWaterContact` skips water lookups above the highest wave; wave sampling on a packed wave list; sail cloth solver and drawn mesh on Burst (`SailCloth.useBurst`, `SailClothNative`); foam map advanced at `foamUpdateRate` (60 Hz) instead of every frame; HUD text and styles cached. Physics step 4.4 to 1.9 ms, cloth mesh 1.0 to 0.06 ms per frame, no more dropped frames at a 120 fps cap.

- 2026-12-02 Repository tidy-up: README, `docs/`, `CITATION.cff`; ignore rules for `.DS_Store`, `.idea/`, `*.blend1` and `ResearchMaterial/` (third-party papers stay out of the public repo); one-off Blender scripts moved to `Blender/archive/`; `TEST_SUITE.md` moved to `docs/test-suite.md`; seven loose scripts moved from `Assets/` into `Simulation/Environment` and `Simulation/Utility`, and the test implementations and menus into `Simulation/Tests` (GUIDs unchanged).
