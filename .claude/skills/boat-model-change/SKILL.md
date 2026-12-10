---
name: boat-model-change
description: Guides changes to and investigations of the ILCA 7 physics models and benchmarks. Use when changing sail, hull, foil, mass, wind, wave or control physics, adding a force script, refitting the sail wing, correcting reference data, or explaining a gap between the simulation and a benchmark.
---

# Change or investigate a model

The author is learning the physics. Explain a model in plain words and label every number you introduce as
**measured**, **fitted**, **assumed** or **chosen**.

## 1. Read first

| Topic | Document |
|---|---|
| The aims: general physics before a Laser match, forces per hull face | `docs/design-principles.md` |
| Components, script order | `docs/architecture.md` |
| Sail force | `docs/sail-model.md` |
| Hull, water forces | `docs/hydrodynamics.md` |
| Benchmarks, probes | `docs/test-suite.md` |

Open issues are listed in `CLAUDE.md`. Search `CHANGELOG.md` for the part you are touching: several effects have
already been investigated and ruled out.

Prefer a change that follows from geometry and theory and would carry to another boat over one fitted to the Laser's
data; if a fitted version is kept, keep it behind a switch for comparison (`docs/design-principles.md`).

## 2. Change

- Put new behaviour behind a switch or a neutral default where practical, so the earlier result can be reproduced.
  Then reproduce it.
- Two things override new code defaults: values already saved in `SampleScene`, and
  `Assets/Resources/SimulationSettings.asset` (sail model switch, buoyancy mode and grid counts, applied at Play).
  A new default that "does nothing" is usually one of these.
- A new script that applies forces needs `[DefaultExecutionOrder]` in the code so that `AddedMass` (10000) still runs
  after it. Orders live only in attributes; do not set them in the Editor's Script Execution Order window. The helm
  probe reads moments between scripts (`Diagnostics/HelmTapAfter*.cs`), so check those taps too.
- A mass or mesh change spreads: added mass, planing-force calibration, the Laser hull references (interpolated at
  displaced volume), and foil area and chord (measured from the meshes).
- Keep `.meta` files with their assets. Never edit under `Assets/` while Unity is in Play.

## 3. Sail force law and offline Python

`Assets/Simulation/Air/SailWing.cs` and `tools/fit_sail_wing.py` hold the same law and constants,
matched by hand. Nothing checks this automatically. That includes the areas: the Python's `SAIL_AREA` and `TUNNEL_AREA`
are `BoomRig.ClothArea` and `SailWing.tunnelArea` (since 2026-12-10), and `tools/speed_gap_balance.py` imports the law. Change both, then:

1. Run the sail aerodynamics tests (skill `boat-tests`, flag 3). They write `TestResults/sail_wind_benchmark.csv`.
2. Compare the offline copy against it:

```bash
python3 -B tools/fit_sail_wing.py
```

`--refit` repeats the upwind fit and only prints. On 2026-12-05 the script reported 22 / 22 tunnel values within
tolerance. Running it before step 1 compares against the previous Unity run.

`tools/yaw_balance.py` (same way to run) reads the last `helm.csv` and `helm_series.csv`. Its first
part shares the sim's forces, so it checks arithmetic, not physics. Its tunnel part needs an untracked file in
`ResearchMaterial/` and is skipped without it.

`-B` stops Python leaving a `__pycache__` in the repo. Both scripts need only the standard library.

## 4. Investigating a gap

- Change one assumption at a time and report a range, as the speed variants and helm sweeps do.
- Suspect the diagnostic too. Past errors: a sailing probe rudder controller with the wrong sign, a helm probe using
  the wrong centre of mass, reference points read off the wrong curve.
- Check the setup before the physics: which sail model, which buoyancy mode.
- If nothing in the model changed, say so in the changelog. Remove temporary code.
- If a setting was chosen after seeing a result, say that, and report what got worse.
- Reference data go in `ReferenceData/` as CSV with the source and reading uncertainty. Paper files stay in
  `ResearchMaterial/` (ignored; the repo is public).

Refitting the hull mesh to the hydrostatics checks: [references/hull-refit.md](references/hull-refit.md).

## 5. Finish

Run the affected tests with `boat-tests`, then record with `boat-record-change`.
