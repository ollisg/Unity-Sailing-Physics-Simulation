# Refitting the hull shape to the hydrostatics checks

Run on 2026-12-07 (second hull-lines fit). Scripts: `Blender/archive/hull_lines_2026-12-07b/`. Result and numbers:
`CHANGELOG.md`, `docs/test-suite.md` (hydrostatics, hull lines).

## Steps that were run

1. Back up `Blender/ILCA7.blend` and `Assets/Graphics/Models/ILCA7.fbx` to `Blender/backup/` with a dated name.
2. `dump.py` in Blender (background run, geometry only) writes Hull1's world vertices and triangles to `hull.npz`.
3. `now.py` grades the current hull offline and saves G in the hull frame. Check that it reproduces the misses Unity
   reports before fitting (it matched Unity to 3 to 4 decimals).
4. `fit.py` (about 30 min, run in the background; `--from-fit` restarts from `fit.json`) fits the strengths in
   `deform.py` to `grade.py`.
5. Restore the backup `.blend` over `Blender/ILCA7.blend` first: `apply_export.py` deforms whatever file it opens and
   saves it. Then run it in Blender with the FBX path after `--`; it exports the FBX as before.
6. `compare.py` checks only Hull1 moved; `render.py -- <prefix>` writes before / after pictures. Look at them.
7. In Unity (edit mode) cmd+R, then run hydrostatics (flag 2) and the other categories with `boat-tests`.

## Pitfalls met

- The system `python3` has no numpy: use Blender's own Python (`Blender.app/Contents/Resources/<version>/python/bin/`).
- A check the grader leaves out can be pushed out of its limit by the fit: round 1 left out the 7.5° heel moment and
  Unity then read 167 N·m (limit 170). `heel.py` now copies it; it reads 2 to 3 % high, so it is scaled by 0.968.
  Before a new fit, compare `grade.py` with every hull-dependent line in `report.txt`.
- The fit sits close to every limit it is given (penalty from 0.9 of a limit), so expect thin margins.
