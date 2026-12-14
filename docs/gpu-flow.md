# GPU water flow (experiment)

A water-flow solver that runs on the graphics chip inside the Unity Editor, built 2026-12-14 to see how far a fast,
rough method gets on a hull. **It is not part of the sailing sim**: the boat's numbers still come from the tank, theory
and OpenFOAM ([openfoam-method.md](openfoam-method.md)). Code: `Assets/Experiments/GpuFlow/`.

## Run it

`Tools > Boat > GPU Flow (experiment)`, outside Play: still water with the ILCA at rest, a 6 kn tow on 10 cm cells (a
quick look, too coarse for numbers) or 5 cm cells, and the sunk-body check. A window shows the water surface from above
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

## The 6 kn tow (ILCA half hull from the OpenFOAM 6 kn case: tank trim and sinkage, held fixed)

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
`trim=` (deg) for the first pose, `update=0` to hold it, `from=last` to carry on from the case before.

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

- Pressure only, no friction, no hull motion within a run (a floating hull is moved between runs), flat incoming water,
  no fins.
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

1. Find the missing lift of the moving hull before refining further (not tried).
2. A wave check with a known answer (a body just under the surface, or a standard test hull with measured resistance).
3. Small cells only where they matter (the author's idea, 2026-12-14): run coarse until settled, split blocks of cells
   near the hull, the water surface by it and steep pressure, carry on from the coarse flow, repeat down to about
   1.25 cm. Record the drag at each stage once it has settled (a running mean that has stopped moving): every run is
   then its own cell-size study. On paper 2.5 cm at the hull needs about 0.5 million cells against 21 million even.
   Cell sizes go in halves, small cells take more steps, and the joins between sizes are the hard part (waves bounce,
   water gets lost). No saving or loading of flows. Tried so far: the handover, with the whole tank refined.
4. A collision rule that stays stable with less damping (hybrid or cumulant).
5. Friction from a formula added to the pressure drag.
