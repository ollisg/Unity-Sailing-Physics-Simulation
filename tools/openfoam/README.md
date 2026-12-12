# OpenFOAM runs for hull forces (offline, not in the sim)

Flow past a fixed half hull with OpenFOAM's `interFoam` (water and air, k-omega SST, steady by local time stepping), to
read the pressure force, vertical force and pitch moment a hull gets at a speed and pose. Tried first on the ILCA at
6 kn, 2026-12-12 (`docs/results-log.md`). Nothing here is used by the simulation yet.

OpenFOAM: the community macOS build `OpenFOAM-v2606.app` (github.com/gerlero/openfoam-app, release v2.3.0), unpacked
into `~/Applications`. Commands run through its launcher:

    OF=~/Applications/OpenFOAM-v2606.app/Contents/Resources/etc/openfoam
    "$OF" -c 'blockMesh && snappyHexMesh -overwrite'

Steps (about 12 minutes on 8 cores of an M1 Max):

1. Hull: `tools/blender_export_obj.py` (physics hull to OBJ), then with Blender's Python
   `python3.13 -B tools/openfoam/make_hull_stl.py hull.obj RUN/constant/triSurface/ilca.stl SINK_MM TRIM_DEG`.
2. Case: copy `ilca_case/` to a run folder outside the repository (about 220 MB with fields).
   The speed is `Umean` and `mUmean` (m/s) at the top of `0.orig/U`.
3. In the run folder: `blockMesh`, `snappyHexMesh -overwrite` (321,549 cells), `checkMesh`, `cp -r 0.orig 0`, `setFields`,
   `decomposePar`, `mpirun -np 8 interFoam -parallel`.
4. `python3 tools/openfoam/read_forces.py RUN`: forces averaged over the last 20 % of the 1500 iterations, whole boat.

Notes: the free surface is at z = 0 (`constant/hRef` 0); the model is half (symmetry planes `midPlane`, `side`,
`bottom`), so only x and z forces and the pitch moment are read as whole-boat values; the wall treatment is
`nutUSpaldingWallFunction` on a mesh with no boundary layer cells, and it gives about 40 % of the ITTC friction.
Take the pressure force from here, friction from the sim.
