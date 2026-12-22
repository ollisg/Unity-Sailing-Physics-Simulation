# OpenFOAM hull forces: method, run budget and the correction idea

Offline CFD that gives a hull's water forces from its mesh, as a table the sim could read. Aim (author, 2026-12-12): the
**coarsest grid and fewest runs** that give usable numbers, corrected by patterns learned against tank data, and carried
to speeds and hulls the tank did not measure where that can be shown to work. Written 2026-12-12 from the first runs;
anything not run is marked **untried**. Setup commands and files: `tools/openfoam/README.md`. Dated results:
`results-log.md` (2026-12-12 entries). Terms: **grid** = the flow cells, **mesh** = the hull's triangle surface.

## 1. What a run gives

One steady flow past a **fixed** half hull at one speed and pose, flat deep water, `interFoam` (water and air, k-omega
SST, wall functions, no boundary-layer cells), whole boat = half × 2. Read from OpenFOAM's `forces` output:

| Quantity | Use in the sim | State |
| --- | --- | --- |
| Pressure force along the hull | The "water pushing" part: wave making and viscous pressure together (not separable without a flat-wall run, untried) | Used |
| Vertical pressure force | Sinkage (with buoyancy, which the sim computes itself) | Used as a check |
| Pitch moment about the waterline at mid length | Trim | Not checked |
| Friction (viscous force) | Not used: the sim has its own per-face ITTC friction. CFD gives about half of it (no thin cells at the wall) | Rejected |

The table would be indexed by speed (Froude number), and later by trim, heel and leeway. Sinkage and trim are never
solved for in the sim: the boat settles where forces balance. CFD only has to give the vertical force and moment at the
pose the boat has reached, which is why the pose axes matter (stage 2 below).

## 2. Run recipe (all of it ran 2026-12-12)

1. Hull mesh to STL at the pose of the tank run: `make_hull_stl.py` (ILCA), `make_delft_stl.py` (Delft). Closed hull,
   cut at the centreline, flow along +x, bow at the low end, waterline at z = 0.
2. Grid: `blockMesh` (waterline z = 0 is a block face) and `snappyHexMesh`. Cell sizes are refinement levels: hull zone,
   wake, surface band, far field. The ILCA coarse grid is 73k cells (5 cm at the hull); the Delft grid 77k cells
   (15 cm at the hull, 0.8 m draught).
3. Fields: `setFields` (water below z = 0), `decomposePar` (4 cores for 75k cells, 8 for 300k).
4. `run_case.py`: steady solver with local time stepping, stopped when the 200-iteration means of the pressure drag and
   vertical force change by under 1 % and 2 %, not before iteration 4000. **Until 2026-12-14 the minimum was 1000, which was
   wrong:** on the ILCA grids the drag dips to 55 to 70 N around iteration 1000 to 2000 and climbs until about 3000.
5. `read_forces.py`: means over the last 20 % of the run; the window noise is the error bar.

Measured cost on an M1 Max: 75k cells, 4 cores, 140 to 190 s (Froude 0.5: 481 s); 308k cells, 8 cores, 832 s. The laptop
did not slow down over 10 minutes.

**Pitfalls met, in order:** a grid whose cells do not put the waterline on a face starts the water up to 6 cm off and the
run drifts for thousands of iterations (a no-hull run lost 64 mm); the first outlet condition let the level float;
the solver's step cap of 1 s diverges at 0.1 m/s (surface waves); the forces file is a half model, so every force is
doubled once, and one report doubled it twice; a stale `stopAt writeNow` in a copied controlDict stops a new run at once.
Added 2026-12-14: background block counts can put `locationInMesh` on a cell face, and `snappyHexMesh` then fails (80 x 24
x 16 did); rebuilding in a folder that already has `processor*` pieces can leave the old pieces in place (a chained
rebuild crashed part way, step not identified, and the solver ran on the old grid), so build in a fresh folder and compare
the pieces' cell count with the grid's. The default stop (1 % / 2 %) can stop a few percent early: the 308k run read
71.2 N there and 69.4 N when continued with `--tol-x 0.003 --tol-z 0.006` (342 s more).

## 3. Run budget per hull

Estimates from the measured times; the full-model stages double the cells and time.

| Stage | Adds | Runs | Time | State |
| --- | --- | --- | --- | --- |
| 1 Upright, straight, at the tank's pose | Drag, vertical force and moment against Froude number 0.1 to 0.6 | 8 | 40 min | 5 of 8 run (Delft) |
| 2 Pose sensitivity | The same at other trims, so the table works while the boat pitches | 9 (3 speeds x 3 trims) | 1 h | untried |
| 3 Heel | Drag of a heeled hull at 15° and 30° (Michell ignores heel; the tank shows it matters) | 10, full model | 2 h | untried |
| 4 Heel and leeway | Side force, its centre, extra drag when sliding; checkable against the DSYHS heel and leeway data | 18, full model | 4 h | untried |

About 45 runs, 8 to 9 h per hull, and 2 to 3 days with the author's 5x allowance for failures. Stages 1 and 3 carry
most of the value for sailing.

**Fewest speeds:** run Froude 0.3, 0.4, 0.5 first; add 0.2 and 0.6; then add speeds only where the interpolated curve is
least certain, and stop when leaving any one speed out changes the interpolated drag there by under 5 % (untried).

## 4. Errors: where they come from and how to correct them (theory; the fits are untried)

A coarse grid mixes two errors that must not be fitted as one.

**Grid error** shrinks with cell size h roughly as R(h) = R0 + C h^p, p about 1 to 2. Observed: ILCA at 6 kn, pressure
drag 57.7 N (5 cm cells at the hull) and 71.2 N (2.5 cm); tank 72.5 N. Two grids cannot give p; three can. Procedure
(untried): at one speed per hull family, run three grids (h, h/1.5, h/2.25), fit R0 and p, and keep the ratio R(h)/R0 as
the grid factor; check that it holds at a second speed before using it at others. This needs no tank data, so it also
applies to hulls with none.

**Method error** is what is wrong even with a perfect grid (turbulence at the hull, stern flow, spray). Only tank data
show it. Model it as a smooth factor in Froude number, q(Fn) = R_CFD / R_tank, fitted on the speeds that have tank data.
Because wave pressure scales with the boat's size at equal Froude number, q learned at model scale carries to full size;
it does not carry to friction, which scales with Reynolds number (the sim's friction is separate).

**Grid error does not behave the same on both hulls (2026-12-12).** The ILCA's pressure drag rose 23 % from 5 to 2.5 cm
cells; the Delft hull's at Froude 0.4 fell 4 % (1466 to 1402 N, 15 to 10.6 cm cells), about the size of the run-to-run
noise, which moves it away from the tank (-9.5 to -13.4 %). The third grid (620k cells) was stopped as too slow. With
two grids the converged value is only bounded (about 1220 to 1320 N for orders 1 and 2).

On the Delft hull at Froude 0.4 a third, coarser grid (24k cells, 20 cm) gave 1345 N: the drag runs 1345, 1466, 1402 N
for 24k, 77k, 188k cells, not monotone and within the noise, so the grid error there is under about 5 %.

**The error is not a straight line.** On the Delft hull at full size (coarse grid): -15, -9, +11 % at Froude 0.3, 0.4,
0.5 suggested +13 points per 0.1; the line predicted -30 % at 0.2 and +22 % at 0.6, and the runs gave **+460 %** and
**+11 %**. A pattern needs at least five speeds before it is fitted, and a stated theory for its shape: a smooth
polynomial in Fn for the factor at 0.3 and above; at Froude 0.2 and below the pressure drag is mostly friction and form
drag, not waves, so no wave-based factor applies there (cause of the +223 N not found).

**Carrying a correction to hulls and speeds without tank data**, in order of risk (all untried):
1. Between run speeds: interpolate ln(R) against Fn with a monotone curve. Safe.
2. Beyond the last tested speed: hold the factor constant; do not extend a trend.
3. To another hull of the same kind: fit q on Delft Sysser 1, apply it to Sysser 3, 23, 27 (their IGES files and tank
   data are in `ResearchMaterial/`), and count it as transferable only if it lowers their error. Predictors if it
   does not transfer as a constant: beam / draught, length / beam, transom immersion.
4. To another physical quantity (turning, side force): not allowed without data for that quantity. A straight-line
   drag factor does not describe cross-flow, added mass or slender-body lift. Offer it only as a labelled switch.
5. To another hull type (planing): not allowed. The ILCA's vertical force is 33 % short at 6 kn on both grids,
   the Delft's is within 8 %; until that is explained the ILCA table is not trusted.

## 5. Results so far

| Delft Sysser 1, 10 m, 77k cells | Fn 0.2 | 0.3 | 0.4 | 0.5 | 0.6 |
| --- | --- | --- | --- | --- | --- |
| Pressure drag, CFD / tank residuary (N) | 271 / 48 | 236 / 277 | 1466 / 1619 | 7592 / 6830 | 12029 / 10883 |
| Vertical force against the weight | -1.4 % | -2.2 % | +0.6 % | +7.7 % | +5.6 % |

ILCA at 6 kn, tank pose: pressure drag 57.7 N (73k cells) and 71.2 N (308k) against 72.5 N; vertical force 1111 and
1056 N against a 1570 N weight (a still-water run at the same pose gave 1867 to 1887 N against 1805 N buoyancy, so
the file's size and the force reading are right). The sim's Michell wave drag, for comparison: 98 N at 6 kn on the ILCA,
1.3 to 5 times the tank's on the Delft hull.

**ILCA grid study at 6 kn (2026-12-14)**, tank pose, half hull, tank residuary 72.5 N, weight 1570 N.
**Its conclusions are withdrawn:** every run below stopped between iteration 1400 and 2800, before the drag had finished
climbing (see the 6000-iteration runs further down). The numbers are kept as what those early stops read.

| Grid cells | Cell height at the water | Cell size at the hull | Pressure drag N | Vertical force N | Run time |
| --- | --- | --- | --- | --- | --- |
| 23k | 27 cm | 6.8 cm | 60.1 | 1439 | 2.3 min, 4 cores |
| 53k | 21 cm | 5.3 cm | 59.2 | 1168 | 2.8 min, 4 cores |
| 73k (12-12) | 20 cm | 5.0 cm | 57.7 | 1111 | 3 min, 4 cores |
| 138k, finer water band only | 10 cm | 5.0 cm | 58.3 | 1126 | 4 min, 8 cores |
| 140k | 16 cm | 3.9 cm | 57.9 | 1118 | 4.4 min, 8 cores |
| 263k | 12 cm | 3.1 cm | 62.0 | 1108 | 8 min, 8 cores |
| 308k (12-12) | 10 cm | 2.5 cm | 71.2 | 1056 | 14 min, 8 cores |
| 308k, continued to a tighter stop | 10 cm | 2.5 cm | 69.4 | 1041 | 20 min in all |
| 503k (12-14), started from the 308k flow | 9 cm | 2.2 cm | 77 +- 4 | 1126 | 19 min, 8 cores |

So it is **not known** whether the drag rises with finer cells, which grid is enough, or what the fine grids' settled
vertical force is. To redo: the 140k and 263k grids run out to 6000 iterations (**untried**).

Starting a finer grid from a coarser run (`reconstructPar -latestTime` on the source, `0.orig` copied to `0`,
`mapFields ../SOURCE -sourceTime latestTime -consistent`, no `setFields`, then `decomposePar`) ran without trouble; it
took 1916 iterations, so no large saving was seen (no cold 503k run to compare).

**Same budget, spent differently (2026-12-14)**: five grids of 27k to 31k cells (`make_grid_variants.py`), 6000
iterations each, means over the last 3000 (the range is of 500-iteration means). About 9 min each on 2 cores, four at once.

| Grid | What gets the cells | Cells | Pressure drag N | Vertical force N | Friction N |
| --- | --- | --- | --- | --- | --- |
| even | the usual recipe | 31k | 79 (76 to 81) | 1398 | 19.5 |
| thin | background graded 5 : 1, thin at the waterline | 27k | 65 (64 to 67) | 1142 | 19.4 |
| hull | a tight box round the hull, one level finer | 28k | 69 (64 to 72) | 1239 | 16.1 |
| wake | the wake box one level finer | 30k | 62 (59 to 64) | 1520 | 20.9 |
| layers | 3 layers on the hull (2.4 formed on average) | 31k | 54 (52 to 57) | 1404 | 28.9 |

- **Wall layers raise the friction** from about 20 to 29 N (the sim's own friction is still the one used).
- Each variant also coarsens the rest to pay for its change, so these are not one-change comparisons.

**The same at 57k to 62k cells**, 6000 iterations, means over the last 3000; `curve` is `thin` with one more level where
the hull turns by more than 15 degrees. Percent against the tank's 72.5 N, the 1570 N weight and ITTC friction 42.1 N.

| Grid | Drag 30k | Drag 60k | Vertical 30k | Vertical 60k | Friction 30k | Friction 60k |
| --- | --- | --- | --- | --- | --- | --- |
| even | +9 % | +4 % | -11 % | -23 % | -54 % | -54 % |
| even, nudged layout | | +2 % | | -19 % | | -55 % |
| thin | -10 % | -23 % | -27 % | -24 % | -54 % | -55 % |
| hull | -4 % | -18 % | -21 % | -25 % | -62 % | -59 % |
| wake | -15 % | +3 % | -3 % | -15 % | -50 % | -48 % |
| curve | | -12 % | | -26 % | | -54 % |
| layers | -25 % | | -11 % | | -31 % | |

- The two even 60k grids differ by 2 N of drag and 68 N of vertical force: differences that size are layout, not recipe.
- The even recipe gives 74 to 79 N at 31k to 59k cells, within 9 % of the tank. `curve` gave no clear gain over it.
- Thin water cells read 56 to 65 N, below the even grids; which is nearer a fine grid's value is not known.
- Vertical force stays 11 to 27 % under the weight (3 % in the coarse-water `wake` 30k), unexplained.

## 5a. Where the solver's time goes (2026-12-14)

An 8 s `sample` of one of 8 processes on the 308k grid: linear solvers 23 %, smoothing of the local time step
(`fvc::smooth`) 18 %, water surface (MULES, curvature, surface tension) 18 %, k-omega SST 15 %, the rest 26 %; about 20 %
of all samples are waiting for the other processes (inside those shares). The app is built with `-O2` and no tuning for
Apple chips. Speed-ups, all **untried**: start a run from a finished one (next speed or pose); cells flat at the water
surface rather than small in all directions; `rDeltaTSmoothingCoeff` 0.05 -> 0.2 (may be less stable); small grids two at
a time on 4 cores each. Changing or rebuilding OpenFOAM's code is not worth it before these.

## 5c. The ILCA table: speed, heel and leeway (2026-12-14)

`run_ilca_suite.py` (60k-cell half hull upright, 123k whole hull heeled or slanted), then `make_ilca_table.py`. Upright,
pressure drag against the tank's residuary: +646, +108, +41, +16, +4, -13 % at 2 to 7 kn, which is a nearly steady
+3 to +6 N up to 6 kn; vertical force +12 % of the weight at 2 kn to -34 % at 7 kn (not used). The table therefore takes
upright drag from the tank (since 2026-12-22 moved so that the sim's tow meets the tank's total, `results-log.md`), and from the CFD only what heel and leeway change (side and yaw less the zero run):

| 5 kn | added drag | side force to port | yaw moment, bow to port |
|---|---|---|---|
| 15° heel | +8 N | 9 N | 30 N·m |
| 4° leeway | -1 N | 13 N | 21 N·m |
| 8° leeway | +5 N | 28 N | 55 N·m |
| 15° heel + 4° leeway | +7 N | 22 N | 63 N·m |

- Side force does not grow with speed squared: at 4° leeway 14, 13, 13 N at 3, 5, 7 kn. The zero run (whole hull, upright,
  straight, 3 kn) shows only -2 N, so grid asymmetry does not explain it; unexplained.
- 7 kn, heel with leeway: 55 N against 18 + 13 N for the two alone. Steady in the run, one grid, unexplained.
- Added drag below about 2 N is noise (the two grids' upright drag differ by 1 N at 3 kn); negative values are used as 0.
- Heeled to windward, more than 15° of heel or 8° of leeway, and astern are assumptions or left to the theory
  (`HullFaceForces.AttitudeAt`).

## 5b. Turning: drift runs (2026-12-12)

A turn is handled as the hull at a slant: the sim gives every face its own flow, so forces measured at several slants set the coefficients and carry to a turn
(quasi-steady; the water dragged along with the boat and steady rotation are not covered, assumed). `run_delft_drift.sh` runs the whole hull at a slant
(about 155k cells, 5 to 7 minutes). Bare Delft hull, Froude 0.3: results and the comparison with the sim's slender-body side force and couple in `results-log.md`.
Heeled (20, 30 degrees): the slant couple is unchanged, but a heeled hull has its own yaw moment and side force at zero slant (results-log). Next (untried): put the heel moment in the sim, other speeds, keel and rudder in the grid.

## 6. Open

- ILCA grid convergence: unknown; the 2026-12-14 study stopped its runs too early (section 5) and needs redoing on the fine grids.
- Delft Froude 0.2: +223 N, not explained (candidates: the stern on a coarse grid, 4 cells per wavelength, the pose).
- ILCA vertical force 33 % short at 6 kn (planing?), pitch moment unchecked on both hulls.
- Delft has two grids at Froude 0.4 only (a third was stopped: the 188k-cell grid took 13 min); Froude 0.5 is noisy (+-6 %) and took 8 minutes to settle.
- Wave making and viscous pressure are one number; a flat-wall run would split them.
- **In the sim since 2026-12-12 for the Delft boat:** a CSV (speed, drag, lift, pitch moment; `Resources/HullTables`) read by
  `HullFaceForces` in place of Michell and the thin-ship lift and moment, friction left per face, empty setting = Michell. Its drag is
  the tank-corrected CFD; lift and moment are the values that hold the tank's pose (the CFD's own are beside them as a check and
  agree within 1 to 14 % at Froude 0.4 to 0.6). Full-size tow: tow force within 5 % at 11 speeds (a calibration). The ILCA
  has heel and leeway rows too (section 5c). Not yet: trimmed tables, a boat without tank data (use the CFD columns).
- The ILCA hull file (604 triangles) has small holes at its bow and stern tips, above the water; the Delft hull is clean.
