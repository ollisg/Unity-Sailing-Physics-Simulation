# GPU water flow (experiment)

A water-flow solver that runs on the graphics chip inside the Unity Editor, built 2026-12-14 to see how far a fast,
rough method gets on a hull. **It is not part of the sailing sim**: the boat's numbers still come from the tank, theory
and OpenFOAM ([openfoam-method.md](openfoam-method.md)). Code: `Assets/Experiments/GpuFlow/`.

**Rule (author, 2026-12-15): a towed boat floats,** so every hull run is `free=1` (heave and pitch found by the water, `rest=`
the hull) and the runner refuses a hull without it. **Exception (author, later the same day):** `hold=1` keeps the hull at a
tank's measured pose, to get both boats into a data set (`tools/held_gpu_flow.py`); it is labelled in every report. The only held bodies left are
two numerical checks with a known answer (`check=1`: still water, a body far under water), which are not tows. Tables below
that say "held at the tank's pose" are 2026-12-14 history from before this rule: read them as the record of what was
learned, not as numbers to compare a floating run with.

## Run it

`Tools > Boat > GPU Flow (experiment)`, outside Play: a floating ILCA tow at 6 kn on 5 cm cells (10 stages), still water
with the ILCA at rest, and the sunk-body check. A window shows the water surface from above
and the flow along the centre plane while it runs. Outputs go to `TestResults/gpu_flow/` (`NAME.csv` over time,
`NAME_report.txt`, two pictures, `NAME_profile.csv` along the middle). Other cases: write lines such as
`name=try stl=path.stl kn=4 dx=0.05 seconds=20 cs=0.25` to `TestResults/gpu_flow/run.flag` with the Editor open; the
keys are those read in `Editor/GpuFlowRunner.cs`.

## How it works

- The tank is a box of cube cells. The hull stands still and the water flows past. Half the hull is computed, the other
  half is its mirror image.
- **Lattice Boltzmann:** each cell holds how much water is heading in each of 19 directions. A step passes these to
  the neighbours and then evens them out inside each cell. Nothing is solved across the whole tank at once, which is
  why a graphics chip is fast at it.
- **Water surface:** cells are water, air or surface; a surface cell knows how full it is. The air is not simulated,
  it only presses on the surface, at the height the fill says.
- **Hull walls:** the walls lie between cell centres where the mesh really is (interpolated bounce-back), not on the
  cube faces. The water **slides** along them (`slip=1`; `slip=0` makes it stick).
- **Turbulence:** smaller than a cell, stood in for by extra stickiness (Smagorinsky constant 0.25, chosen for
  stability, not measured).
- **Forces:** water pressure read 1.2 and 2.4 cells out from each piece of the hull mesh and carried on to its surface
  (`drag_n`, `vertical_n`; the plain 1.2-cell reading is `near_drag_n`). **Pressure only: no friction** (cells of
  centimetres cannot resolve the skin layer).

## Checks with a known answer

Final runs of 2026-12-14, reports and pictures in `TestResults/gpu_flow/`. All on 5 cm cells.

| Check (`NAME`) | Should give | Gives |
|---|---|---|
| ILCA at rest (`still`): upward force | its buoyancy, 1813 N | 1810 ± 5 N |
| Smooth 4 m body 2.5 m under water, 6 kn (`sunk_body`): pressure drag | 0 N | -3 ± 5 N |
| The same: upward force | its buoyancy, 7335 N | 7489 ± 24 N (2 % high) |
| Empty tank, 6 kn (`empty6`) | flat, even 3.09 m/s | 0.6 mm ripple, 3.16 m/s at most, 13 kg of water lost |

## The 6 kn tow (2026-12-14 history: held fixed at the tank's pose, no longer allowed)

| Case (`NAME`) | Cells | Drag (N) | Upward force (N) |
|---|---|---|---|
| `tow6_10cm` | 10 cm, 0.36 million | 25 ± 112 | 1005 ± 430 |
| `tow6_5cm` | 5 cm, 2.8 million | 64 ± 29 | 1053 ± 166 |
| `tow6_5cm_stick` (walls the water sticks to) | 5 cm | 87 ± 20 | 1617 ± 207 |

The values are means over the last third of 20 s, with the spread of single moments. 10 cm cells are too coarse: the
ILCA reaches only about 11 cm below the water, one such cell.

Comparison values: tank residuary resistance 72.5 N (the measured part that pressure drag should match), OpenFOAM
pressure drag 74 to 79 N on 31k to 59k cells, boat weight 1570 N.

**The tow is not yet accurate enough to use.** It has no answer of its own that is known exactly, the values swing with
time, the cell sizes do not agree and the upward force is well under the weight. A finer run (3.3 cm, 9.2 million
cells, sliding walls, made before the last two fixes and not repeated) read 96 ± 14 N drag and 1151 N upward, against
83 N on 5 cm cells with that same code: the drag was still rising as the cells shrank.

## Coarse to fine, with a floating hull (2026-12-14, one quick run)

The hull was let sink and trim until the water carried its weight (1570 N), and the flow was handed from 10 cm cells to
5 cm and then 3.3 cm. Between short stages the hull is moved by how far lift and pitching moment are off (pressure only,
taken at the centre of mass of the hull at rest; the sailor does not move; no sail or tow line). A new stage takes the
water height, speed and pressure of the one before. This refines the **whole tank**, not only near the hull.

| Stage (reports `f0` to `f12`) | Cells | Upward force (N) | Drag (N) | Hull against rest: down, bow up |
|---|---|---|---|---|
| `f0`, held at the tank's pose, 8 s | 10 cm | 908 ± 376 | -8 ± 73 | 1.4 mm, 1.86° |
| `f1`, held at the tank's pose, 4 s | 5 cm | 1036 ± 184 | 50 ± 19 | 1.4 mm, 1.86° |
| `f5` to `f10`, floating, 3 s each | 5 cm | 1570 to 1750 | 98 to 115 | 16 to 26 mm, 3.3 to 3.5° |
| `f11`, `f12`, floating, 3 s each | 3.3 cm | 1585, 1497 | 130 ± 11, 120 ± 17 | 14 mm, 3.5° |

- **The missing lift is still there.** At the tank's pose the water carries about two thirds of the boat, although the
  same solver reads buoyancy right in still water.
- **Floating moves the drag away from the tank** (72.5 N): to carry its weight the hull sits about 1.5 cm lower and
  1.5° further bow up than in the tank, and pushes more water. Finer cells did not bring it back.
- The water level ahead of the boat stayed within about 1 mm of the still level, so a drained tank is not the cause.
- The handover ran without blowing up. The stages are short (the means are over their last half), so read the values
  as rough. (`f2` to `f4`, the hull still on its way, are left out; `f1` to `f12` label their means "last third" by mistake.)
- **10 cm cells are very sensitive:** a change of 0.002 % in speed moved the mean upward force of a 20 s tow by 100 N,
  and another start, probably different only in rounding, by 300 N. The runs start alike and drift apart after about 2 s.

To repeat: `python3 tools/run_gpu_flow.py` with `free=1` (a floating hull, from `Hulls/ilca_rest.stl`), `rise=` (mm) and
`trim=` (deg) for the first pose, `from=last` to carry on from the case before.

## The Delft Sysser 1 hull, floating (2026-12-15)

A 10 m yacht hull with tank data for sinkage, trim and resistance at every speed (`ReferenceData/dsyhs_sysser01_full_scale.csv`,
sea water; forces below are converted to the solver's fresh water, x 0.975). Hull `Hulls/delft_rest.stl` (made by
`tools/openfoam/make_delft_stl.py`, 9.0 m3 against the tank's 9.18), floated with `tools/float_gpu_flow.py` from the
tank's pose: a 25 s stage, then 12 stages of 12 s, the hull moved after each until lift equals weight and the pitching
moment is zero. Tank 13 m wide at 12 m, 5 to 6 m deep; 20 cm cells are 0.57 million cells and 12 s of water take
about 6 s. Means over the last half of the stages (`delft_*_summary.csv`):

| Speed | Cells | Sinkage mm (tank) | Trim, bow up (tank) | Drag N (tank) |
|---|---|---|---|---|
| Fn 0.3 | 20 cm | 55 (41) | 0.10° (0.03°) | 100 (270) |
| Fn 0.3 | 15 cm | 55 | 0.20° | **297** |
| Fn 0.4 | 40 cm | 122 (93) | 0.18° (0.56°) | 409 (1578) |
| Fn 0.4 | 30 cm | 116 | 0.49° | 1044 |
| Fn 0.4 | 25 cm | 125 | 0.53° | 960 |
| Fn 0.4 | 20 cm | 117 | 0.72° | 1182 |
| Fn 0.4 | 15 cm | 110 | 0.91° | **1601** |
| Fn 0.5 | 20 cm | 166 (192) | 3.65° (3.19°) | 5889 (6657) |
| Fn 0.5 | 15 cm | 151 | 4.11° (still creeping up) | **7033** |

- **A displacement hull floats about right:** sinkage within 10 to 30 % of the tank's and trim within 0.3 to 0.5°, at
  three speeds. The ILCA, floated the same way, sat four times too deep. So this solver can float a hull, and the
  ILCA's error comes from its hull mesh (fitted to the hydrostatics only) or its being a light dinghy at its hump, not from
  the method.
- The drag rises as cells shrink (409, 1044, 960, 1182, 1601 N) and reaches the tank's 1578 N at 15 cm. OpenFOAM on the
  same hull at a fixed pose: 1345, 1466, 1402 N on 24k, 77k, 188k cells. It is noisy: stage means swing by 20 to 30 %.
  At 15 cm all three speeds are within 10 % of the tank's drag (Fn 0.3 297 against 270 N, Fn 0.4 1601 against 1578 N,
  Fn 0.5 7033 against 6657 N; OpenFOAM at Fn 0.5: 7592 N). At 20 cm Fn 0.3 was far low (100 N): its waves are 5.7 m long,
  28 cells, and its drag is small beside the stage noise (300 N). At Fn 0.5 the hull was still rising and trimming at
  the last stage (142 mm, 4.28°), so its 15 cm equilibrium (151 mm, 4.11°) is not settled; sinkage fell and trim rose
  from 20 to 15 cm, away from the tank's 192 mm and 3.19°.
- The ILCA's shallow draught is not the cause: with the Delft coarsened to 2 and 2.6 cells of draught (40 and 30 cm) it
  still sinks only 116 to 122 mm.

## The ILCA floated in four boxes of water (2026-12-15)

(The solver's `width` is the half width, the hull being mirrored: the first version of this table gave half widths.)
The ILCA's tank pose is 5.4 mm sinkage (mm down, at the centre of buoyancy about 1.4 mm) and 1.86° bow up at 6 kn.
Floated freely on 5 cm cells (4 cm where noted), mean of the last half of 10 stages of 6 s (`ilca_float_*`, `ilca_tank_*`):

| Water box (long x full width x deep) | Sinkage mm | Trim, bow up | Drag N |
|---|---|---|---|
| 18 x 12 x 2.5 m (the 2026-12-15 `float_slide` runs, sliding walls) | about 22 | 3.0 to 3.5° | about 100 |
| 13 x 6.4 x 1.6 m, 0.3 m of air | 4.8 | 5.1° | 123 |
| same, 4 cm cells | 2.8 | 4.9° | 167 |
| 13 x 6.4 x 2.5 m, 0.5 m of air | 15 | 4.0° | 120 |
| 13 x 12 x 1.6 m, 0.5 m of air | 21 | 3.9° | 129 |
| **1:1** 12 x 9.6 x 4.48 m, 5.4 cm cells (1.9 M), reflecting side wall, tow at the waterline | **23** | **3.6°** | 88 |
| same, tow 0.3 m above the waterline | 21 | 3.6° | 95 |

- Cell size (5 against 4 cm) moves the sinkage by about 2 mm and the trim by 0.2°, less than the stage-to-stage scatter (up to
  10 mm in sinkage), so sinkage is not spoiled by finer cells the way drag is.
- The box matters by 10 to 17 mm, about two scatter widths, and neither the width nor the depth alone brings the small
  box's 5 mm (the 0.3 m of air above the water also differs). The trim stays 1.3 to 3.2° above the tank's in every box.
- **The real tank** (Day and Nixon 2014, section 3): 76 x 4.6 m, water 2.15 m deep, a 0.48 scale model in fresh water at 15 °C,
  resistance scaled to full size with the ITTC 1957 friction line at the static wetted area. At full scale that is a box about 9.6 m
  wide and 4.5 m deep: deeper than every box above and between the two widths. The 1:1 box (last two rows; hull volume in the
  cells within 0.5 % of the mesh, which needed 5.4 cm cells: at 6 cm it was 5 % too big, enough to lift the hull by about
  the whole sinkage) gives 21 to 23 mm and 3.6°, like the big boxes; the small box's 5 mm was a box effect. Matching a box
  to the sinkage would tune the test to the answer and is not done. The 0.3 m tow height changed nothing (within 2 mm and 0.1°).
- The model was free in heave, pitch and roll; the tow point sits at the benchmark centre of gravity (lengthwise) and pulls
  only horizontally; its height is not stated. A tow point above the centre of gravity pitches the bow down: from the
  hull's static pitch stiffness about 275 N m per degree, so 0.3 m at 110 N is about 0.12° (an estimate; run in the 1:1 box,
  0 and 0.3 m gave 3.55° and 3.62°).
- **The centre of mass.** The pivot is the centre of buoyancy of the level hull (`ilca_rest.stl`: waterline 3.793 m against the
  paper's 3.791 m, centre of buoyancy 0.533 of it from the bow against 0.532, 160.7 litres against 160), which is the paper's
  benchmark LCG. Held at the tank pose, the water's lift is 730 to 1120 N of the 1570 N and acts 0.3 to 0.6 m forward of it
  (bow-up moment 290 to 650 N m), so the missing 450 to 800 N is about 1 m aft, at the stern. Moving the mass forward in the
  13 x 6.4 x 1.6 m box (`cgfwd=`, `ilca_cg*`): 0 m 5.1° / 5 mm, 0.2 m 2.9° / 27 mm, 0.4 m 1.3° / 33 mm, 0.6 m 0.5° / 42 mm. The
  tank's 1.86° would need the mass about 0.33 m (9 % of the waterline) forward of the paper's, and then the hull sits about 30 mm
  deep: no mass position gives the tank's trim and sinkage together, so the water is short of lift overall, most of it aft.

## The detailed hull and the water behind the stern (2026-12-15)

**The hull mesh is not the cause.** The solver's `ilca_rest.stl` is the 600-triangle simplified physics hull
(`ILCA7simplifiedhull.fbx`, 286 vertices, committed 2026-12-08, the day after the 2026-12-07 hull-line refit; its hydrostatics
are worse than the refit hull's: prismatic coefficient 0.58 against 0.54, midship 0.69 against 0.76). The detailed `Hull1` of
`ILCA7.fbx` (6,477 vertices) gives the same underwater volume along the hull to within 1 litre per half metre at level trim
(160.7 and 161.4 litres in total). Made with `tools/blender_export_obj.py ... Hull1` and `tools/openfoam/make_hull_stl.py` (this
pipeline reproduces `ilca_rest.stl` exactly), floated in the 13 x 6.4 x 1.6 m box at 5 cm:

| Hull | Held at the tank pose: lift, bow-up moment | Floated: sinkage, trim, drag |
|---|---|---|
| Simplified (`ilca_phys_5cm`, a repeat; the run is repeatable to the digit) | 996 N, 578 N m | 4.8 mm, 5.1°, 123 N |
| Detailed `Hull1` (`ilca_hull1_5cm`, `Hulls/ilca_hull1_rest.stl`) | 960 N, 618 N m | 4.4 mm, 5.5°, 173 N |

**The water behind the stern** (new `stern=1`: `_stern.csv`, per column the hull's lowest edge, the water under it and its extra
pressure, at 0.02, 0.15 and 0.3 m from the centre line). The author's thought: a real dinghy at speed leaves a hollow behind
the transom, the flow leaving the bottom edge clean, so the water does not touch the transom face.
- In the solver it is the opposite. On the centre line, behind the transom (x 1.93 to 2.6 m), the water stands 10 to 70 mm
  above the still level and is nearly still against the hull (0.04 to 0.5 m/s of a 3.09 m/s stream): a wet, raised pool, in
  the held tank pose and in the floated pose, with both hulls.
- Transom draught: about 3.5 cm at the tank pose, 13 to 14 cm at the floated pose (trim 5°). The transom Froude number
  U/√(g T) is 5.3 and 2.6. Ship literature puts the dry-transom threshold near 2.5 (model and full scale; older work 4 to 5), so at the
  tank pose a real transom should be dry. No source on the ILCA's own wake was found; this is ship and catamaran work.
- Where the lift goes (the earlier still, 3 kn and 6 kn runs): the water takes 485 N from x 0.25 to 1.25 m and 383 N from 1.25 to
  2 m, so the deficit is spread over the aft 1.7 m, not only the transom end. A dry transom changes the stern wave, and the hollow acts as
  a longer hull, so it could still matter; not shown.
- Why the solver may not leave a hollow: the transom draught is about one cell at 5 cm, and the slip wall lets the flow round the
  sharp bottom edge and on to the transom face, so nothing makes it separate. The Delft hull's transom is high, which fits
  it floating correctly.
- **Tested: a forced air pocket** (`vent=1`, `ventlen=`, `ventwidth=`, `ventdz=`; a box of cells behind the transom's bottom edge,
  0.8 m long and 0.45 m wide, held as air each step, so the water there is at atmospheric pressure; a probe, not a model: it
  removes the water that flows in, 23 kg in the first 6 s). Same box, `ilca_vent_5cm` against `ilca_phys_5cm`: floated 11.5 mm up
  (4.8 mm down) and trim 5.9° (5.1°), drag 172 N (123); held at the tank pose, 917 N against 996 N, and the aft 0.7 m of the
  hull carries -234 N instead of -105 N. So the dry transom does not return the lift, it takes a little more away: the pressure
  at the bottom edge falls to the air's. The wet pool is not what is costing the stern its lift (the pocket is crude, the stages
  short and the scatter 0.4°, so this rules out little more than that).

## Why the drag and the sinking look wrong (2026-12-15 study)

**The problem is better put for a floating hull.** With the hull held at the tank's pose, "the lift is a third short" is a
state no boat can be in. Freed, it reads: **the hull sinks and trims too much.** Tank (Day and Nixon, 80 kg): 5 mm
down, 1.86° bow up at 6 kn. The sim's own thin-ship theory: 2.9° and about 1 cm down. This solver, 5 cm cells, final
code, ten 4 s stages (`float_slide_*`): settles about **2 cm lower and 3.0 to 3.5° bow up** (it dithers by 3 mm and 0.3°
from stage to stage), lift 1350 to 1650 N around the 1570 N weight, drag 70 to 113 N, about 100 N on average. A 3.3 cm stage at that pose
carried 1830 N (drag 134 N), so finer cells lift more and the hull would sit higher. So that pose is not the tank's.

**At the tank's pose, held fixed (history; not a legal run now), the drag was right** (6 kn, `lift_kn6`, `tow6_3p3cm`, `small_tank_5cm`):

| Cells | Drag (N) | Upward force (N) |
|---|---|---|
| 5 cm, 2.8 million | 58.8 ± 25 | 992 ± 186 |
| 5 cm, smaller tank, 1.1 million | 68.3 ± 22 | 939 ± 140 |
| 3.3 cm, 9.2 million, 12 s | **74.0 ± 19** | 1072 ± 107 |
| 10 cm to 5 cm to 3.3 cm, handed over | 57.5 then 68.8 ± 20 | 969 then 1057 |
| tank residuary / OpenFOAM, same hull and pose | 72.5 / 58 (5 cm), 71 (2.5 cm), 77 (2.2 cm) | 1111 (5 cm), 1056 (2.5 cm), 1126 (2.2 cm) |

OpenFOAM's drag also rose as its cells shrank, and its lift is 33 % short too: the shortfall is shared by two very
different solvers (and the sim's own theory squats too far), so it points at the hull mesh or the stern, not at this
solver. The earlier "drag keeps rising: 64, 83, 96 N" was the code before the stranded-drop fix.

**Why finer cells raise the drag, and what was ruled out**

- Coarse cells smooth the bow wave and the pressure peaks, and the drag is those pressures: it should rise toward the
  true value as cells shrink (as OpenFOAM's did). The doubling seen with a floating hull is the *pose*, not the cells:
  a hull 2 cm lower and 1.5° more bow up pushes more water.
- The coarse-to-fine handover is not to blame: chain 68.8 ± 20 N against 74.0 ± 19 N direct.
- Eddy damping is not to blame: Smagorinsky 0.18 instead of 0.25 read 58.4 N, lift 1003 N (0.25: 58.8, 992).
- Friction by sticking walls is not the answer: floating with `slip=0` (`float_stick_*`) the hull rises 4 to 60 mm and
  trims 2.5 to 5° without settling. Sticking walls give about 40 times the shear of real friction (estimate), so a
  correct wall-friction model would be close to sliding walls.

**Where the lift goes** (`lift_kn0`, `lift_kn3`, `lift_kn6`, columns of `_hullforce.csv`; the hull's x runs bow at the low
end): still water 1818 N, 3 kn 1691 N, 6 kn 992 N. Against still water at 6 kn: bow (x below -0.9 m) +174 N, middle -133 N,
**aft 1.6 m (x above 0.3 m) -867 N**. At 6 kn the boat's wave is about 6 m long, so the stern sits in its trough: less
water under it. Real hulls do too, and a transom stern's wide flat bottom may carry dynamic lift that this mesh,
"fitted to the hydrostatics checks", does not. Not tested: the real hull lines.

**Blockiness (the cube grid), measured**

| Cells | Hull volume below the water, in cells against the mesh |
|---|---|
| 10 cm | 157 against 185 litres (-15 %) |
| 5 cm | 180.6 (-2.4 %); sliding the hull by 1/4, 1/2 and 3/4 of a cell: +1.6, +2.7, +1.3 % |
| 3.3 cm / 2.5 cm | 185.5 / 184.7 (+0.3 / -0.2 %) |

- No part of the wet hull skin is thinner than a cell (0 % by the report's count), so thin features do not vanish at 5 cm
  or finer; at 10 cm the hull is too small and the 10 cm tows are not worth reading.
- Sliding the hull by fractions of a cell along the tank (`shift_x*`) changed the 6 kn drag by 59, 55, 47, 63 N and the
  lift by 992, 1019, 1088, 1025 N: a spread of 16 N and 96 N, the size of the swings in time. At 5 cm blockiness is at
  most about as big as the noise.
- What the true wall position buys (`cubes_*`, every wall snapped half way between cells, switch `blocky=1`): drag
  72.1 N against 58.8 N at 5 cm and 92.4 N against 74.0 N at 3.3 cm (+25 %), lift +110 and +190 N. The cube error does
  not fall with cell size, so plain cubes would be wrong at any size; the interpolated walls are what keeps it small.

**A smaller tank gives the same answer with fewer cells:** `xmin=-5 xmax=8 width=4 depth=2 air=0.4 sin=2 sout=4 sside=1.5`,
1.06 million cells at 5 cm, 12 s of water in 41 s, drag and lift within the noise of the big tank (`small_tank_5cm`).

New report lines and keys: `hull in cells` (volume against the mesh, thin skin share), `_hullforce.csv` (force on each
0.25 m of the hull), `shiftx=` (m), `volume=1` (set-up only), `blocky=1`, `free=1` with `from=last`.

## Drag correction for the cell size (2026-12-15)

The pressure drag this solver reads depends on the cell size, so it is multiplied by one global factor of the cell size
measured against the hull's waterline length: **factor = (dx / Lwl / 0.01756) ^ 0.888** (`GpuFlowSim.DragFactor`; the runner
report prints it and the corrected drag; it feeds nothing). Fitted by `tools/fit_gpu_flow_drag.py` (it also prints the table)
on floating hulls only, against the tank's residuary resistance: ILCA 7 at 6 kn on 8, 6.5, 5 and 4 cm cells
(`tools/sweep_float_gpu_flow.py`, small tank, 9 stages of 6 s, Day and Nixon 72.5 N) and the Delft Sysser 1 at Froude 0.3, 0.4,
0.5 (wave making, speed over the square root of g times length) on 12 to 40 cm cells (DSYHS Rr x 0.975). A case whose stage-to-stage scatter
exceeds half its drag is left out as not measured (Delft Fn 0.3 at 20, 25, 30 cm, Fn 0.4 at 40 cm).

- **Second round** (same day) added Delft Fn 0.3 at 12, 25, 30 cm and Fn 0.5 at 12, 25, 30 cm. Below about 1.5 % (15 cm) the
  Delft's drag stops rising: 285 N (tank 270) at Fn 0.3 and 7505 N (6659, only 8 stages, still creeping) at Fn 0.5 on 12 cm.
  That flattened the first fit (exponent 1.43, X0 1.70 %, which pulled the factor to 0.5 at 1 %) to 0.89 and 1.76 %: 21 % rms
  over 15 cases. The Fn 0.5 chain on 12 cm hung after stage 7 (the Editor sat idle for an hour; cause not found) and was
  stopped, so its mean is over the last 4 of 8 stages.
- Corrected drag over tank: Delft 0.75 to 1.17 in the 11 fitted cases (Fn 0.3, 0.4, 0.5 alike, no sign of a speed trend);
  ILCA 6 kn 1.05 to 1.49 (high; worst at the finest cells). The new Fn 0.3 cases show drag of 270 N is below the solver's
  scatter (200 N) once the waves are under about 25 cells long.
- **It does not fix the ILCA's pose.** The floated ILCA trims 3.8 to 4.5° at 6 kn (tank 1.86°), 0.6° at 5 kn (tank 0.0°) and 7.2°
  at 7 kn, and its drag follows that: 8 to 14 N at 5 kn (tank 38 N), 199 to 228 N at 7 kn (102 N). Those two speeds are not in
  the fit (corrected 0.2 to 0.4 and 1.7 to 1.9 times the tank).
- **ILCA at 9 kn, the tank's top speed** (tank drag 132.5 N, pose 3.17° bow up, 30 mm up; `ilca_sweep3`, 10 stages of 6 s, box 19 m
  long): 229 N on 6.5 cm and 199 N on 5 cm cells (1.7 and 1.5 times the tank; corrected 1.62 and 1.11). Not fitted. The floated hull
  rises 110 to 145 mm and trims 6.9 to 7.5° and never settles; the water carries only 703 to 986 N of the 1570 N weight (mean of
  the last half), so about half the weight is not held by anything: the solver has no vertical tow force (`towz` is horizontal
  only), so this is a missing-lift failure of the pose, the same shortfall as at the tank's pose, larger at speed.

## Speed correction, one formula for any hull (2026-12-15)

Goal (author): measure the ILCA 7 and the Delft Sysser 1 floating at several speeds against the tank, fit a practical
correction, and later apply it to the ILCA's leeway and heel runs by speed. Drag is the main quantity.

**corrected drag = solver pressure drag x cell factor x speed factor**
- cell factor = (dx / Lwl / 0.01756)^0.888 (above; `GpuFlowSim.DragFactor`)
- speed factor S = 1.098 exp(-6.497 max(0, lam - 4.826) (Fn - 0.4812)), lam = Lwl / volume^(1/3) (`GpuFlowSim.SpeedFactor`;
  fitted by `tools/fit_gpu_flow_speed.py`, which also fits each boat alone). A heavy hull (Delft, lam 4.83) gets a flat x1.10; a light
  slender one (ILCA, lam 6.97) gets a factor that falls with speed: x1.40 at 5.5 kn, x0.78 at 6 kn. **Two hulls fix this exactly**:
  the lam term (and the max(0, ...) for hulls heavier than the Delft) is a guess at a third hull, not a finding.

Floating runs at the production cell size (ILCA 5 cm, small tank, 12 stages of 6 s; Delft 15 cm, 12 stages of 12 s), against the
tank's residuary resistance (Day and Nixon 2014; DSYHS Rr x 0.975):

| Boat, speed | Solver N | Tank N | Corrected N | Pose (tank) |
|---|---|---|---|---|
| Delft Fn 0.30 / 0.35 / 0.40 / 0.45 | 297 / 574 / 1601 / 3889 | 270 / 539 / 1579 / 3690 | 1.05 / 1.01 / 0.96 / 1.00 of tank | |
| Delft Fn 0.50 / 0.55 / 0.60 | 7033 / 9420 / 11206 | 6659 / 9270 / 10611 | 1.00 / 0.97 / 1.00 of tank | Fn 0.55: 5.9° (4.7°) |
| ILCA 4.5 kn | -2 ± 8 | 22.6 | not measured (drag below scatter) | 0.14° (0.29°) |
| ILCA 5 kn | 8.5 ± 15 | 38.3 | not measured | 0.56° (0.74°) |
| ILCA 5.5 kn | 51.5 ± 7 | 55.8 | 55.8 | 1.75° (1.31°) |
| ILCA 6 kn | 120.5 ± 10 | 72.5 | 72.5 | 4.0° (1.86°) |
| ILCA 6.5 kn (not fitted) | 203.5 | 88.5 | 68 | 6.2° (2.32°) |

- **The Delft needs almost nothing:** the solver alone is within 2 to 10 % of the tank from Fn 0.3 to 0.6 on 15 cm cells.
- **The ILCA is limited to 6 kn** (author, 2026-12-15). Above that it has no balance point in this solver: the water's bow-up
  moment never goes away, so the trim runs off (9 kn: 3.2° to 13.6° in 14 stages) and the lift is never the weight. That was the
  "hanging from a rope" look. A correction to lift and moment, adjusted until the hull sat at the tank's pose, was tried and dropped:
  it needed about 1000 N of lift added at 9 kn, two thirds of the boat (the rope again).
- **Trim alone barely moves the drag** (6 kn, centre of mass moved forward, `ilca_cg*`): 5.1°, 2.9°, 1.3°, 0.5° read 124, 129, 119,
  128 N. Every pose the solver can balance the ILCA in at 6 kn sits too low or too tilted (stern lift missing) and costs about 50 N
  over the tank's. At 5.5 kn the pose is close and so is the drag; that is the most trustworthy speed for side-force runs.
- At 5 kn and below the ILCA's wave drag is smaller than the solver's stage-to-stage scatter, and the solver reads well under the
  tank (8.5 N against 38 N at 5 kn). The correction is not defined there: use the tank or theory drag directly.
- **Pose step changed:** the hull is now moved by heave and pitch separately, each through the hull's stiffness at rest
  (`newton=1` keeps the old coupled step). Same balance point where one exists; the old step ran away at 9 kn.
- `tools/run_gpu_flow.py` now hands a case over again if the Editor took it and did not start it in 3 minutes (the hang seen once).
- **Tow at the deck, 7 kn** (`tow7_wl`, `tow7_deck`, 6 short stages from the tank's pose, tow at the waterline against 0.353 m up,
  the hull's top): the pitching moment differs by drag x height (44 N m at 124 N) and the trim climbs alike, 2.7° to 6.88° and
  6.78°; with the line at the bow (2.0 m forward of the pivot, 0.353 m up) angled 5° down (`towx=`, `towdeg=`, `tow7_bow`), 6.31° by
  stage 6 (the reported lift and moment there include the line's pull). The tow height is worth about 0.1°, a downward bow line about 0.5°; the solver's extra bow-up moment is 430 N m at 6 kn and 1800 N m at 9 kn.
- **Why the trim runs off** (tank pose, still-water lift and moment of the mesh against what the water must add for the tank's
  balance): at 5 kn the solver adds what the real water must (-463 against -428 N, +438 against +373 N m); at 6, 7, 9 kn the real
  water turns from pulling the hull down to lifting it (-236, +99, +495 N) with its bow-up moment levelling at 780 to 920 N m, while
  the solver keeps pulling down (-840, -671, -172 N) and its bow-up moment grows (1210, 1777, 2633 N m): the stern is pulled down.
  The likely cause is the flow leaving the transom (1 to 3.5 cm deep, under one cell), not the tow, the mass or the method.
- Not tried: a smaller `ulat` (more steps a second) for the ILCA's stern; its compressibility error is under 1 %, so it is not
  expected to matter.

## The ILCA held at the tank's pose, every upright tank point (2026-12-15)

The author's choice, to get the ILCA into a data set although it cannot float right above 6 kn: `python3 tools/held_gpu_flow.py
held ilca` (5 cm cells, small tank, one 12 s run per speed, means of the last 6 s; `held_ilca.csv`). At the tank's own pose the
water should carry the weight (1575 N) with no pitching moment.

| Speed kn | 3 | 4 | 4.5 | 5 | 5.5 | 6 | 6.5 | 7 | 8 | 9 |
|---|---|---|---|---|---|---|---|---|---|---|
| Solver drag N | 6 | -4 | 2 | 13 | 35 | 59 | 112 | 140 | 122 | 200 |
| Tank drag N | 4 | 13 | 23 | 38 | 56 | 73 | 88 | 102 | 115 | 133 |
| Lift N (weight 1575) | 1773 | 1682 | 1693 | 1557 | 1169 | 958 | 920 | 754 | 781 | 883 |
| Bow-up moment N m | 41 | -34 | -39 | 61 | 324 | 308 | 581 | 841 | 989 | 1713 |

- Spread over time ±12 to ±73 N in drag, ±140 to ±360 N in lift: single 12 s runs, so read the drag below 5 kn as noise.
- Drag: below the tank up to 6 kn (0.6 to 0.8 of it at 5.5 and 6 kn), above it from 6.5 kn (1.06 to 1.5 times).
- Lift: within 13 % of the weight up to 5 kn, then falling to 48 to 61 % of it from 6 kn, with a bow-up moment growing to 1700 N m:
  the stern-lift shortfall, now at the tank's pose rather than through the trim. A held hull's numbers are only the drag at the
  right pose; the lift and moment say this solver would not hold the boat there.
- **8 kn repeated:** the same setup gives the same numbers to the digit (the solver is deterministic). Run for 18 s instead of 12
  (`held8_18s`): 136 N over the last 9 s, 148 N over the last 6 s, against 122 N: the 12 s mean caught a low patch (that run swung
  ±72 N, twice the others). The fit uses 136 N.
- **The ILCA's own drag factor** (`GpuFlowSim.IlcaHeldFactor`, printed for ILCA runs on 5 cm cells): S = exp(0.01 - 2.6 (Fn - 0.5)
  + 4 (Fn - 0.5)^2), corrected drag = S x solver drag, fitted in newtons on all ten speeds: rms 15.5 N. Corrected minus tank:
  +10, -19, -20, -22, -16, -14, +13, +13, -17, +2 N at 3, 4, 4.5, 5, 5.5, 6, 6.5, 7, 8, 9 kn. Below 5 kn the solver's drag is near
  zero and no multiplier lifts it. Next (author's plan): heel and leeway runs with this factor, written as a hull force table for
  the sim, as the OpenFOAM one is.

## Full width: the whole hull, for heel and leeway (2026-12-15)

The author's plan: heel and leeway runs, corrected with the ILCA factor, become a hull force matrix for the sim. The half model
cannot do it (it is mirrored at the centre plane, so the flow is symmetric), so `full=1` puts the whole hull (the half and its
mirror image) in a tank spanning both sides: `width=` is then the half-width, so the cells double. Keys: `heel=` (deg, + starboard
down, about the rest waterline's centre line; the hull is then raised or lowered so that in still water it displaces what the
upright one does at the same rise and trim, printed as "heel rise") and `leeway=` (deg, + the bow turned to port, so the hull
slides to starboard, about a vertical line through the pivot). The report adds side force (+ to starboard), yaw (+ bow to port)
and roll (+ starboard up) about the pivot. +y is starboard (the bow is at low x).

First runs, ILCA held at the 6 kn tank pose, the same box as the half runs (2.1 M cells, 12 s, means of the last 6 s, about
80 s each with the Editor in front). Side and yaw less the upright run's (its error), yaw about a point 0.09 m from OpenFOAM's
reference, so comparable with `ILCA7_hull_cfd.csv` (OpenFOAM at 5 and 7 kn, hull fixed, unchecked by any measurement):

| Case | Drag N | Lift N | Side N (+ starboard) | Yaw N m (+ bow to port) | Roll N m (+ starboard up) | OpenFOAM: drag added, side, yaw |
|---|---|---|---|---|---|---|
| upright (half model 59 N, 958 N) | 67 ± 21 | 998 | 11 ± 32 (error) | 5 ± 43 (error) | -14 | |
| leeway 4° | 79 | 879 | -48 ± 26 | -9 ± 31 | -4 | -1 to -3 N; 13 N to port; +12 to +21 |
| heel 15° (rise 28 mm) | 106 | 1427 | +56 ± 38 | +118 ± 41 | +251 | +8 to +11 N; 9 to 18 N to port; +12 to +30 |
| heel 15°, leeway 4° | 127 | 1360 | -17 ± 50 | +133 ± 52 | +270 | +3 to +7 N; 22 to 55 N to port; +22 to +63 |

- Signs: sliding to starboard, the water pushes to port; heeled to starboard, the water rights the hull and turns its bow to port
  (weather helm), as a real heeled dinghy does.
- Against OpenFOAM: leeway side force the same way, 3.7 times as big; heeled side force the opposite way; heeled yaw 4 to 10 times
  as big; added drag from heel 3.5 times. Both solvers are unchecked here, and single 12 s runs swing ±25 to ±50 N in side
  force, which is the size of the leeway effect at 4°: longer runs and bigger angles next.
- Speed: with the Editor in front a 12 s run of 2.1 M cells took 77 s (408 million cell updates a second). In the background
  macOS slows the Editor to about a tenth: the same case had reached 8.8 s after 10 minutes. And a script reload in the Editor
  drops the run in hand (`No run yet` in the GPU Flow window): start it again.

## The heel and leeway matrix, and the table the sim uses (2026-12-15)

`python3 tools/matrix_gpu_flow.py mx` (author's request): the whole ILCA held at Day and Nixon's upright pose at 5, 6, 7 kn,
heel 0 and 15°, leeway 0, 4, 8°, 30 s runs, means of the last 15 s (`mx_matrix.csv`, about 70 min with the Editor in front).
`python3 tools/make_ilca_gpu_table.py TestResults/gpu_flow/mx_matrix.csv Assets/Resources/HullTables/ILCA7_hull_gpu.csv` takes
each run less the same speed's upright straight one and multiplies by the ILCA speed factor S(Fn) (fitted on upright drag only;
using it on side force and yaw too is the author's one-correction-by-speed choice, unchecked). The table (rows the sim reads):

| Speed | Heel | Leeway | Drag added N | Side N to port | Yaw N m bow to port | Roll N m starboard up (raw) |
|---|---|---|---|---|---|---|
| 5 kn (S 1.27) | 0 | 4° | +12 | 48 | 39 | |
| | 0 | 8° | +16 | 43 | 24 | |
| | 15° | 0 | +26 | 63 | 35 | 420 |
| | 15° | 4° | +28 | 54 | 110 | 428 |
| 6 kn (S 0.99) | 0 | 4° | +6 | 49 | -11 | |
| | 0 | 8° | +14 | 90 | 2 | |
| | 15° | 0 | +34 | -64 | 128 | 264 |
| | 15° | 4° | +52 | -16 | 128 | 255 |
| 7 kn (S 0.82) | 0 | 4° | +1 | 21 | 19 | |
| | 0 | 8° | +12 | 90 | -3 | |
| | 15° | 0 | +25 | -78 | 201 | 288 |
| | 15° | 4° | +36 | -10 | 180 | 325 |

- Spread over time ±30 to ±70 N in side force, ±35 to ±60 N m in yaw: the leeway side force at 4° is the size of the noise, and
  5 kn gives less at 8° than at 4°. Leeway 8° and heel 15° with leeway 8° were run but the sim reads only these rows.
- Consistent: heel gives a weather-helm yaw growing with speed (35, 128, 201 N m), a righting roll, and 25 to 34 N more drag.
  Leeway 8° gives 90 N to port at 6 and 7 kn. The heeled side force changes side between 5 and 6 kn.
- Against OpenFOAM (`ILCA7_hull_cfd.csv`, same format): leeway side force 2 to 7 times, heeled yaw 4 to 10 times, heel drag
  about 3 times. Neither is measured.

In the sim (ILCA 7 asset, Hull Force Table = `ILCA7_hull_gpu.csv`; set back to the OpenFOAM one the same day by the author's
choice, which gives the baseline grades again; the GPU table stays as the switch), headless 2026-12-15: hydrostatics, sail aero, hydrodynamics unchanged (91.9, 94.1, 87.7 %); speed 95.0 % (16/17) against 97.8 % with
OpenFOAM's: upwind 4 to 6 % slower (12 kn 45° 4.60 kn, -12 %, outside the limit); tack comparison 77.6 % against 78.8 %, weather
helm before the tack 4.25° against 3.52° (study 3.3 ± 3.0).

## Speed

On an M1 Max: 160 to 420 million cell updates a second. The spread was not looked into (the slowest runs came after a
long stretch of load, so heat is a guess). 20 s of water on 5 cm cells (2.8 million) took 3 to 7 minutes.

Against OpenFOAM on the same 6 kn case (59k cells, 4060 iterations, 15 minutes on 2 cores, four such runs at once):
per cell update this solver is 600 to 1400 times faster, but it needs about 50 times the cells and many more steps, so
one answer comes 2 to 5 times sooner, and a batch of four no sooner. OpenFOAM packs its cells near the
hull and jumps to the steady state; here the cells are all the same size and 20 s of water are played out.

## What the accuracy work found (2026-12-14)

The first version read 61 N on 5 cm cells.

| Finding | How it was seen | Now |
|---|---|---|
| Reading the pressure 1.2 cells out loses drag | carried to the skin, the same run read about 20 N more | read at two distances |
| Sticking walls invent pressure drag | smooth body far under water: 58 to 65 N where the truth is 0; sliding: 0 ± 5 N | walls slide |
| Momentum handed to the walls is no usable drag reading | 366 N on that sliding body with no pressure drag | dropped |
| Dry hull in a wave trough was sucked down | upward force rose when stopped | no suction with air beside the reading |
| A drop stranded on the hull ran away to 21 m/s | fastest cell: 25 cm above the water, only air and hull round it | a surface cell with no water beside it becomes air |
| Less damping is unstable | Smagorinsky 0.1: empty tank ripples 12 mm and reaches 5 m/s | stays 0.25 |
| Air pressing at the cell centre instead of the fill height | empty tank ripples 8 mm instead of 0.6 mm | not taken |

Sticking walls against sliding ones in the tow: they read more drag (87 against 64 N, the tank's 72.5 N lies between)
and an upward force near the weight (1617 against 1053 N). Part of that drag is the invented one above, so the check
with a known answer decided for sliding; the upward force is the strongest sign that something is still missing.

## Limits

- Pressure only, no friction, no hull motion within a run (a floating hull is moved between runs, with 3 mm and 0.3° of
  dither), flat incoming water, no fins. Runs are 12 s or less, and the means over their last third carry about ±20 N.
- The tank edges soak up waves in "sponge" layers. At 6 kn the waves are about 6 m long, so the layers must be metres
  wide; with 1 to 2.5 m they bounced back.
- The fine stripes in the picture from above are numerical noise, not ripples.
- Halving the cell size costs about 16 times the work (8 times the cells, twice the steps).

## Faults met while building it (2026-12-14)

| Seen | Cause | Fix |
|---|---|---|
| Still water moved and gained 20 t | only half of gravity reached the cells | full half-force term with regularised collision |
| 1 % of the water drained, buoyancy 15 % short | pressure with depth taken as a straight line; this slightly compressible water needs an exponential | `Hydrostatic()` |
| Buoyancy 727 N of 1813 N at rest | hull above the waterline read the water below it and was sucked down | no suction above the still level |
| Empty tank at 6 kn grew waves out of nothing after 2 s | surface cells unstable with little damping and long steps | Smagorinsky 0.25, flow 0.05 cell per step |

## Next

1. Why the ILCA sits 2 cm too low and 1.5° too far bow up when the Delft does not: the real hull's stern lines (the
   mesh is fitted to hydrostatics only), or a light dinghy near its speed hump needing something this solver lacks
   (the stern's dynamic lift, transom flow); the Delft's other speeds and its drag on finer cells.
2. A wave check with a known answer (a body just under the surface, or a standard test hull with measured resistance).
3. Small cells only where they matter (the author's idea, 2026-12-14): run coarse until settled, split blocks of cells
   near the hull, the water surface by it and steep pressure, carry on from the coarse flow, repeat down to about
   1.25 cm. Record the drag at each stage once it has settled (a running mean that has stopped moving): every run is
   then its own cell-size study. On paper 2.5 cm at the hull needs about 0.5 million cells against 21 million even.
   Cell sizes go in halves, small cells take more steps, and the joins between sizes are the hard part (waves bounce,
   water gets lost). No saving or loading of flows. Tried so far: the handover, with the whole tank refined.
4. A collision rule that stays stable with less damping (hybrid or cumulant).
5. Friction from a formula added to the pressure drag.
