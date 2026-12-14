---
name: boat-gpu-flow
description: Runs and checks the experimental GPU water-flow solver (Assets/Experiments/GpuFlow) in the Unity Editor. Use when asked to run, change, test or visualise the GPU fluid simulation, its tows or its known-answer checks. Not for the OpenFOAM runs or the boat tests.
---

# GPU water flow

Method, settings, results and limits: `docs/gpu-flow.md`. It is not part of the sailing sim.

## Run (verified 2026-12-14, Editor open, outside Play)

- By hand: `Tools > Boat > GPU Flow (experiment)`; a window shows the run.
- From a shell: `python3 tools/run_gpu_flow.py "name=... stl=... kn=6 dx=0.05 seconds=20"`; keys are read in
  `Editor/GpuFlowRunner.cs`. A relative `stl` path is taken from the project; paths may not hold spaces.
- After editing the C# or the compute shader, put `refresh` first, then check
  `Library/ScriptAssemblies/Sailing.GpuFlow*.dll` are new and the Editor log has no `error CS` or `Shader error` lines
  (grep only those; never print the log, it holds a token).
- Long sets: run in the background. About 1 min per 5 s of water on 5 cm cells; 10 cm runs take under a minute.

## Judge a change on known answers first

1. `kn=0` with the ILCA: upward force equals "buoyancy of the mesh at rest".
2. `kn=6` with no `stl`: surface rms and max speed (a flat, even flow).
3. `Hulls/spheroid_4m.stl kn=6 lower=2.5 depth=5`: pressure drag 0.

Only then tow the ILCA, and read the `.csv` too: single moments swing widely, and a `max speed` far above the flow's
means a cell has run away (the report names it under "fastest cell").

## Pitfalls met (2026-12-14)

- Recompiling while a run is going loses the run: do not edit under `Assets/` until it ends.
- Drag on 10 cm cells is noise for the ILCA (about one cell deep).
- One change to the settings was first judged on noisy tow numbers and had to be undone: see check 2 before check tow.
