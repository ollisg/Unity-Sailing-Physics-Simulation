# OpenFOAM runs for hull forces (offline, not in the sim)

Method, run budget and the error-correction plan: `docs/openfoam-method.md`.

Flow past a fixed half hull with OpenFOAM's `interFoam` (water and air, k-omega SST, steady by local time stepping), to
read the pressure force, vertical force and pitch moment a hull gets at a speed and pose. Tried first on the ILCA at
6 kn, 2026-12-12 (`docs/results-log.md`). Nothing here is used by the simulation yet.

OpenFOAM: the community macOS build `OpenFOAM-v2606.app` (github.com/gerlero/openfoam-app, release v2.3.0), unpacked
into `~/Applications`. Commands run through its launcher:

    OF=~/Applications/OpenFOAM-v2606.app/Contents/Resources/etc/openfoam
    "$OF" -c 'blockMesh && snappyHexMesh -overwrite'

Steps (the 308k-cell grid settled in 14 minutes on 8 cores of an M1 Max, the 73k-cell one in 3 minutes on 4):

1. Hull: `tools/blender_export_obj.py` (physics hull to OBJ), then with Blender's Python
   `python3.13 -B tools/openfoam/make_hull_stl.py hull.obj RUN/constant/triSurface/ilca.stl SINK_MM TRIM_DEG`.
2. Case: copy `ilca_case/` to a run folder outside the repository (about 220 MB with fields).
   The speed is `Umean` and `mUmean` (m/s) at the top of `0.orig/U`.
3. In the run folder: `blockMesh`, `snappyHexMesh -overwrite` (about 308,000 cells; the cell sizes are the refinement levels in `snappyHexMeshDict`, one level lower for a 73k grid), `checkMesh`, `cp -r 0.orig 0`, `setFields`,
   `decomposePar`, then `python3 tools/openfoam/run_case.py RUN --np 8`, which runs the solver and stops it when the pressure
   drag and vertical force have settled (200-iteration means change under 1 % and 2 %, not before iteration 4000). Run the steps one by one in a
   fresh folder (pitfalls: `docs/openfoam-method.md` section 2). Grid sizes and their results: section 5 there.
4. `python3 tools/openfoam/read_forces.py RUN`: forces averaged over the last 20 % of the run, whole boat.

Notes: the waterline z = 0 must be a block face of the background grid, or the water starts at the wrong level; the free surface is at z = 0 (`constant/hRef` 0); the model is half (symmetry planes `midPlane`, `side`,
`bottom`), so only x and z forces and the pitch moment are read as whole-boat values; the wall treatment is
`nutUSpaldingWallFunction` on a mesh with no boundary layer cells, and it gives about 40 % of the ITTC friction.
Take the pressure force from here, friction from the sim.

## Delft Sysser 1 (10 m)

`run_delft_speed.sh RUN FROUDE SINK_MM TRIM_DEG` builds and runs one speed from `delft_case/` (the grid is the ILCA
case's, scaled to 10 m, about 77k cells); `make_delft_stl.py` makes the hull STL from the DSYHS hull OBJ at the tank's
pose. Results and caveats: `docs/results-log.md`, 2026-12-12.
