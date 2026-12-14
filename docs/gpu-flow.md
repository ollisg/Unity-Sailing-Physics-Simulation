# GPU water flow (experiment)

A water-flow solver that runs on the graphics chip inside the Unity Editor, built 2026-12-14 to see how far a fast,
rough method gets on a hull. **It is not part of the sailing sim**: the boat's numbers still come from the tank, theory
and OpenFOAM ([openfoam-method.md](openfoam-method.md)). Code: `Assets/Experiments/GpuFlow/`.

## Run it

`Tools > Boat > GPU Flow (experiment)`, outside Play: still water with the ILCA at rest, or a 6 kn tow on 10 cm or 5 cm
cells. A window shows the water surface from above and the flow along the centre plane while it runs. Outputs go to
`TestResults/gpu_flow/` (`NAME.csv` over time, `NAME_report.txt`, two pictures, `NAME_profile.csv` along the middle).
Other cases: write lines such as `name=try stl=path.stl kn=4 dx=0.05 seconds=20 cs=0.25` to
`TestResults/gpu_flow/run.flag` with the Editor open; the keys are those read in `Editor/GpuFlowRunner.cs`. Keep the
Editor in front, or the run may crawl.

## How it works

- The tank is a box of cube cells. The hull stands still and the water flows past. Half the hull is computed, the other
  half is its mirror image.
- **Lattice Boltzmann:** each cell holds how much water is heading in each of 19 directions. A step passes these to
  the neighbours and then evens them out inside each cell. Nothing is solved across the whole tank at once, which is
  why a graphics chip is fast at it.
- **Water surface:** cells are water, air or surface; a surface cell knows how full it is. The air is not simulated,
  it only presses on the surface.
- **Hull walls:** the walls lie between cell centres where the mesh really is (interpolated bounce-back), not on the
  cube faces.
- **Turbulence:** smaller than a cell, stood in for by extra stickiness (Smagorinsky constant 0.25, chosen for
  stability, not measured).
- **Forces:** water pressure read just outside each triangle of the hull mesh. **Pressure only: no friction** (cells of
  centimetres cannot resolve the skin layer).

## Results (ILCA half hull from the OpenFOAM 6 kn case: 160 kg tank trim and sinkage, held fixed)

Final runs of 2026-12-14, reports and pictures in `TestResults/gpu_flow/`:

| Case (`NAME`) | Cells | Drag (N) | Upward force (N) |
|---|---|---|---|
| ILCA at rest (`still`) | 5 cm, 2.8 million | 0.0 ± 0.2 | 1814 ± 4 (its buoyancy is 1813) |
| Empty tank, 6 kn (`empty6`) | 10 cm | none | none |
| Tow 6 kn (`tow6_10cm`) | 10 cm, 0.36 million | 59 ± 40 | 1009 ± 218 |
| Tow 6 kn (`tow6_5cm`) | 5 cm, 2.8 million | 61 ± 14 | 1093 ± 137 |
| Tow 6 kn, more damping (`tow6_5cm_cs040`: constant 0.4, 0.08 cell a step) | 5 cm | 56 ± 6 | 1022 ± 57 |

The empty tank should flow evenly at 3.09 m/s; it reaches 3.13 and loses 14 kg of water, so a ripple of about 1 %
remains.

Speed on an M1 Max: 150 to 420 million cell updates a second (the reason for the spread was not looked into). 20 s of
water on 5 cm cells took 3 to 7.5 minutes, so 8 to 22 times slower than real time; on 10 cm cells it is about real
time.

Comparison values at 6 kn: tank residuary resistance 72.5 N (the measured part that pressure drag should match),
OpenFOAM pressure drag 74 to 79 N on 31k to 59k cells, weight 1570 N.

How to read it:

- Still water is a check of the method and it passes: the water stays at rest (6 cm/s at most) and the upward force
  on the hull is its buoyancy within 1 %.
- The tow drag is **below** both references (16 to 23 % under the tank on 5 cm cells) and shifts with the settings:
  43 to 61 N over the damping settings and cell sizes tried. Do not use these numbers in the sim.
- The upward force under way is well under the weight. OpenFOAM's is also low (11 to 27 %), this is lower still; the
  cause is not known.
- The 6 kn values are time means. Single moments swing by tens of newtons in drag and more than a hundred in the
  upward force.
- Two cell sizes are not a grid study.

## Limits

- Pressure only, no friction, no hull motion (no sinkage or trim of its own), flat incoming water, no fins.
- The tank edges soak up waves in "sponge" layers. At 6 kn the waves are about 6 m long, so the layers must be metres
  wide; with 1 to 2.5 m they bounced back.
- Halving the cell size costs about 16 times the work (8 times the cells, twice the steps).

## Faults met while building it (2026-12-14)

| Seen | Cause | Fix |
|---|---|---|
| Still water moved and gained 20 t | only half of gravity reached the cells | full half-force term with regularised collision |
| 1 % of the water drained, buoyancy 15 % short | pressure with depth taken as a straight line; this slightly compressible water needs an exponential | `Hydrostatic()` |
| Buoyancy 727 N of 1813 N at rest | hull above the waterline read the water below it and was sucked down | no suction above the still level |
| Empty tank at 6 kn grew waves out of nothing after 2 s | surface cells unstable with little damping and long steps | Smagorinsky 0.25, flow 0.05 cell per step |

The last fix is damping, not a cure: the surface treatment is the weak part. Ideas not tried: a fuller reconstruction
of the populations at the surface, a collision rule that stays stable with less damping (cumulant), finer cells near
the hull only, friction from a formula added to the pressure drag.
