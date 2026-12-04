# AI context

ILCA 7 dinghy sailing physics simulation. Unity 6000.6.10f1, URP, macOS. Code in `Assets/Simulation/`.
Details: `docs/` (`architecture`, `test-suite`, `hydrodynamics`, `sail-model`), `CHANGELOG.md`.

## Physics
- One boat Rigidbody, 0.02 s step. Script order matters: BoomRig -200, SailCloth -150, BoatMassModel -100,
  HullBuoyancy -50, FoilForces -40, Windage -35, HullHydrodynamics -30, AddedMass 10000 (solves added mass last).
- All-up 167 kg (80 kg sailor, 5 kg clothing). Depowering: sheet, Flat (E / Q), Twist (C / Z). Windage is modelled.
- `Assets/Resources/SimulationSettings.asset` (wing/cloth sail, buoyancy mode) overrides the components at Play.
- Wind Speed is at 10 m, shown in knots (`[Knots]` attribute, HUD) but stored and used in m/s; the sail gets less
  (height profile). Benchmarks are mostly in knots.
- `SailWing.cs` and `BuoyancyTests/reference/fit_sail_wing.py` hold the same force law: change both.

## Testing
- Always run tests in the foreground: Unity in front on screen where the author can watch (take full-screen control;
  no background app control, no headless or batch runs).
- Start tests only through `Tools > Boat > Tests`, or write a number to `BuoyancyTests/run_suite.flag` and press Play:
  1 all, 2 hydrostatics, 3 sail aero, 4 both buoyancy modes, 5 hydrodynamics, 6 speed, 7 tack, 8 speed variants
  (7 and 8 ungraded). Sailing and helm probes (own menu items): `docs/test-suite.md`.
- Do not edit files under `Assets/` while a run is in Play.
- Outputs in `BuoyancyTests/` are tracked and overwritten; compare with `git diff` and the `*_history.csv` files.
- Checks are graded in % (`Tests/TestGrade.cs`): 100 on target, 75 at the limit, 0 at 4x; requirements 100 or 0.
- Baseline 2026-12-04, grade (within limit): hydrostatics 86.6 % (57/67), sail aero 96.0 % (53/53; tunnel 93.8 %),
  hydrodynamics 97.1 % (11/11), speed 91.5 % (11/13).
- Most checks are calibration (models were built or fitted from the same data). Do not call it validation.
- Open: knockdowns in 16 kn and more and tacking, by hand (not retried since Flat and Twist were added).
- Open: overpowered at 14 kn (20° heel, sheet in) the boat rounds up and stalls; mast bend now scales with sail force.
- Open: against Day (2017) 6 and 9 kn upwind are 14 and 11 % slow (outside the limit), 150° 11 to 13 % slow. With the
  same wind at every height (one-off) 13/13 are within limit, 2 to 9 % slow; Day does not state theirs (`docs/test-suite.md`).
- Assumed: hull-shape heel stiffness changes with speed; heel lowers friction only (its gain is an upper bound).
- Open: large speed swings in waves (wave slope, wave Height Scale = 1). Motions in waves are unvalidated.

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
