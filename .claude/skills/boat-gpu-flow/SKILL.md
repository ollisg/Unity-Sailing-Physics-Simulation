---
name: boat-gpu-flow
description: Runs and checks the experimental GPU water-flow solver (Assets/Experiments/GpuFlow) in the Unity Editor. Use when asked to run, change, test or visualise the GPU fluid simulation, its tows or its known-answer checks. Not for the OpenFOAM runs or the boat tests.
---

# GPU water flow

Method, settings, results and limits: `docs/gpu-flow.md`. It is not part of the sailing sim.

**Hulls float** (author's rule, 2026-12-15): hull runs use `free=1` with `rest=`; the runner throws on a hull without it. `hold=1`
keeps the hull at a given pose: only for the data set at a tank's measured poses (author's choice later that day,
`tools/held_gpu_flow.py`). `check=1` is only for the two known-answer checks below.

## Run (verified 2026-12-14, Editor open, outside Play)

- By hand: `Tools > Boat > GPU Flow (experiment)`; a window shows the run.
- Floating hull and coarse to fine (keys and results: `docs/gpu-flow.md`): `free=1`, then `from=last` on each following
  case of the same Editor session. A recompile forgets the last flow and pose.
- From a shell: `python3 tools/run_gpu_flow.py "name=... stl=... kn=6 dx=0.05 seconds=20"`; keys are read in
  `Editor/GpuFlowRunner.cs`. A relative `stl` path is taken from the project; paths may not hold spaces.
- After editing the C# or the compute shader, put `refresh` first, then check
  `Library/ScriptAssemblies/Sailing.GpuFlow*.dll` are both new and the project's `Logs/Editor.log` has no `error CS` or
  `Shader error` lines (grep only those; never print the log, it holds a token). With an error Unity keeps running the
  old code, and a new compute shader under old C# gives nonsense.
- A smaller tank is enough and 2.5 times faster: `xmin=-5 xmax=8 width=4 depth=2 air=0.4 sin=2 sout=4 sside=1.5`
  (1.1 million cells at 5 cm; same drag and lift within the noise, 2026-12-15). Avoid 3.3 cm (9 million cells).
- Diagnostics: `volume=1` (hull in cells only), `shiftx=` (cube-grid sensitivity), `blocky=1` (plain cube walls),
  `NAME_hullforce.csv` (force per 0.25 m of hull; compare a `kn=0` run with a `kn=6` one).
- Float a hull (verified 2026-12-15): `python3 tools/float_gpu_flow.py TAG rest=hull.stl kn=... rise=MM trim=DEG dx=0.2
  stages=12 ...` (example and keys at the top of the tool; Delft at 20 cm needs 0.57 million cells). The weight is the mesh's
  buoyancy at rest unless `weight=` is given. It keeps a summary CSV and the first and last stage's files.
- Hull force table for the sim (run 2026-12-15, about 70 min): `python3 tools/matrix_gpu_flow.py TAG` (whole ILCA, 5/6/7 kn x heel
  0/15 x leeway 0/4/8, 30 s each), then `python3 tools/make_ilca_gpu_table.py TestResults/gpu_flow/TAG_matrix.csv
  Assets/Resources/HullTables/ILCA7_hull_gpu.csv`, Build Headless Player, `tools/run_headless.sh RunAll`, `Speed`,
  `TackComparison` and compare with CLAUDE.md's baseline. Pitfall: single runs swing ±30 to ±70 N in side force.
- Keep the Unity Editor in front while it runs: in the background macOS slows it about tenfold (2026-12-15: 77 s against over
  10 min for one 12 s case). A script reload drops the run in hand; if status.txt stops moving, look at the GPU Flow window.
- Whole hull (2026-12-15): `full=1` (the half and its mirror, tank across both sides, `width=` the half-width, cells x2, about 2x
  slower), then `heel=` (+ starboard down) and `leeway=` (+ slides to starboard); reports side force, yaw, roll. `docs/gpu-flow.md`.
- Keys for tow and mass (2026-12-15): `towz=` (m, horizontal tow at that height above the waterline, no friction), `towdeg=` and `towx=` (a line angled down from a point that far forward of the pivot; 2026-12-15), `cgfwd=` (m,
  mass forward of the rest buoyancy). `width=` is the HALF width (the hull is mirrored). Check the hull in the cells with
  `volume=1` first and pick a cell size where it is within 1 % of the mesh (5.4 cm for the 1:1 ILCA box, 6 cm gave +5 %).
- Another hull: `blender_export_obj.py src.fbx out.obj [ObjectName]` (Blender's own Python), then `tools/openfoam/make_hull_stl.py out.obj
  hull.stl 0 0` (needs Blender's Python for numpy); pass `weight=` with `rest=`. `stern=1` adds `_stern.csv` (water against the underside
  near the stern; `sternfrom`, `sternto`). When a launcher ends with `&`, its completion notice is not the job's: wait on the output file.
- `vent=1` holds a box behind the transom's bottom edge as air (`ventlen`, `ventwidth`, `ventdz`): a probe for a dry transom, not a model.
- Drag correction (2026-12-15): `python3 tools/sweep_float_gpu_flow.py TAG "6" "8,6.5,5,4"` floats the ILCA over cell sizes; `python3 tools/fit_gpu_flow_drag.py` refits `DragX0`/`DragPower` in `GpuFlowSim.cs` from every sweep and Delft summary (change both).
- Speed correction (2026-12-15): `python3 tools/sweep_float_gpu_flow.py TAG "5.5,6" "5" 12 6` (ILCA, 6 kn at most) and
  `tools/float_gpu_flow.py` for the Delft (keys in the report headers of `delft_fn0*_15cm_0_report.txt`); `python3 tools/fit_gpu_flow_speed.py`
  refits `Speed*` in `GpuFlowSim.cs` (change both). Pitfall: a lift or moment correction to hold the ILCA at the tank's pose is the
  "rope" the author rejected.
- Long sets: run in the background. About 1 min per 5 s of water on 5 cm cells; 10 cm runs take under a minute.

## Judge a change on known answers first

1. `kn=0 check=1` with the ILCA `stl=`: upward force equals "buoyancy of the mesh at rest".
2. `kn=6` with no `stl`: surface rms and max speed (a flat, even flow).
3. `Hulls/spheroid_4m.stl check=1 kn=6 lower=2.5 depth=5`: pressure drag 0.

Only then tow the ILCA, and read the `.csv` too: single moments swing widely, and a `max speed` far above the flow's
means a cell has run away (the report names it under "fastest cell").

## Pitfalls met (2026-12-14)

- Recompiling while a run is going loses the run: do not edit under `Assets/` until it ends.
- Drag on 10 cm cells is noise for the ILCA (about one cell deep), and its means move by hundreds of newtons with a
  change in the last decimals: never judge a code change by comparing two 10 cm tows.
- One change to the settings was first judged on noisy tow numbers and had to be undone: see check 2 before check tow.
