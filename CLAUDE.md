# AI context

ILCA 7 dinghy sailing physics simulation. Unity 6000.6.10f1, URP, macOS. Code in `Assets/Simulation/`.
Details: `docs/` (`architecture`, `test-suite`, `hydrodynamics`, `sail-model`), `CHANGELOG.md`.

## Physics
- One boat Rigidbody, 0.02 s step. Script order matters: BoomRig -200, SailCloth -150, BoatMassModel -100,
  HullBuoyancy -50, FoilForces -40, HullHydrodynamics -30, AddedMass 10000 (solves added mass after all forces).
- `Assets/Resources/SimulationSettings.asset` (wing/cloth sail, buoyancy mode) overrides the components at Play.
- Wind Speed is at 10 m, shown in knots (`[Knots]` attribute, HUD) but stored and used in m/s; the sail gets less
  (height profile). Benchmarks are mostly in knots.
- `SailWing.cs` and `BuoyancyTests/reference/fit_sail_wing.py` hold the same force law: change both.

## Testing
- Always run tests in the foreground: Unity in front on screen where the author can watch (take full-screen control;
  no background app control, no headless or batch runs).
- Start tests only through `Tools > Boat > Tests`, or write a number to `BuoyancyTests/run_suite.flag` and press Play:
  1 all, 2 hydrostatics, 3 sail aero, 4 both buoyancy modes, 5 hydrodynamics, 6 speed, 7 tack (ungraded). Probe: `docs/test-suite.md`.
- Do not edit files under `Assets/` while a run is in Play.
- Outputs in `BuoyancyTests/` are tracked and overwritten; compare with `git diff` and the `*_history.csv` files.
- Checks are graded in % (`Tests/TestGrade.cs`): 100 on target, 75 at the limit, 0 at 4x; requirements 100 or 0.
- Baseline, grade (within limit): hydrostatics 86.5 % (57/67) and sail aero 96.0 % (53/53; tunnel 93.8 %) of 2026-12-03;
  hydrodynamics 96.9 % (11/11) and speed 93.2 % (13/13; 150° is 12 to 13 % slow, grades 78 and 81 %) of 2026-12-04.
- Most checks are calibration (models were built or fitted from the same data). Do not call it validation.
- Open: knockdowns in 16 kn and more by hand, and tacking by hand (scripted tacks in 16 kn get through; weight timing
  decides capsizes). The sheet is the only depowering control, with a narrow usable range; no vang or twist
  (`docs/sail-model.md`). Hull-shape heel stiffness changes with speed through sinkage / planing (assumed).
- Open: slow off the wind (race pace table, measurements); upwind agrees. Against Day's setup it is mostly wind
  over height, then board position (R/F) and unmodelled hull and crew windage (`docs/test-suite.md`).
- Sailor fore-aft (W/S) changes drag from the trim tows; the starting spot counts as level trim.
- Open: large speed swings in waves, mainly from wave slope in a fully developed sea (wave Height Scale = 1).
  Motions in waves are unvalidated.

## Working rules
- The author is learning the physics: explain models plainly and say what is measured, fitted or assumed.
- Speed up tests by cutting or reusing steps, keeping the boat visible in real time.
- Modelling or benchmark changes: update `CHANGELOG.md` and the matching doc.
- Commit or push only when asked. Keep `.meta` files with their assets.
- The repo is public: no third-party papers or media (`ResearchMaterial/` stays ignored), no personal data or tokens.
  Unity's process arguments contain an access token, so do not print them.

## Keeping this file current
- Update it as part of the same change when a line here turns out wrong or goes stale (versions, script order, test
  flags, baseline results with their date, open issues), or when a later session needs a new fact or the author states
  a lasting preference. Mention the edit in your reply.
- Only write what was checked. Replace or delete old lines instead of appending; keep it under about 45 lines and put
  detail in `docs/`.
