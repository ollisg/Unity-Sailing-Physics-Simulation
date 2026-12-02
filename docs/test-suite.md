# Boat test suite

Run: **Tools > Boat > Tests > Run All Tests** (or one category). ~4 min. Results: `suite_report.txt`, `suite_history.csv`
(plus the detail files `report.txt`, `sail_wind_report.txt`, ...). Do not use any other way to start the tests:
the suite is what sets and checks the wind and sea.

## Environments (enforced by BoatTestSuite, checked and reported every run)

| Category | Wind | Sea | Hull | Boat | Runs |
|---|---|---|---|---|---|
| Hydrostatics | 0 m/s, locked (any change is undone and reported) | flat, 0 m waves | flat-water sampling | free | BuoyancyTest |
| Sail aerodynamics | set by each test case | flat, 0 m waves | flat-water sampling | held still | SailWindTest |

The editor's WeatherController wind, flat-water flag, sheet, hike, inertia and boat controls are saved first and restored after.
While a run is active the boat controls (keyboard, wind dial) are off.

## Starting conditions of the sail aerodynamics tests

- Every steady case (A, B1 and the wind tunnel cases) starts from the same state: boom on the centreline, cloth at rest
  (`BoomRig.ResetState`, `SailCloth.ResetShape`). A luffing sail has more than one resting state, and before this the case before
  decided which one the next case ended in, so the same code gave different numbers on different runs. The boom still has to
  find its lee side by itself, so A2 and B1 still test something.
- The boat is placed upright on the water (`HullBuoyancy.PlaceAtWaterline`), checked (within 3° of upright, steady height) and held.
  If it cannot be placed the run reports a failed check and stops. A second check at the end confirms it stayed upright and at its
  height while held (up to 0.5° and 0.5 m; a held body creeps a few cm sideways, reported but not used).
- The wind tunnel's side coefficient CFy is negative towards the lee side, so it is measured towards the side the sail is on
  (`-side * sign(lateral) / q`). The raw hull side only fits a boat on starboard tack, which made AWA 190 and 180 deg depend on
  which side the boom happened to rest on.
- Run on their own (menu items on the component), the hydrostatics and sail tests now also set a flat sea and no wind and restore
  them afterwards, as the suite does. Before, the sea stayed rough in the picture.

## What was cut or merged, and why

| Test | Decision | Reason |
|---|---|---|
| Capsize drill (video) | out of the suite | comparison with a video, no pass/fail; own menu item remains |
| Heave, 10 cm drop | cut | nearly the whole draft, so non-linear; never graded (damping is a placeholder) |
| Heel at 50 / 75 / 100 % hike, dynamic | static only | without sail force the boat capsizes (about 94 deg); the static righting curve gives the same answer and is the one that is scored |
| Symmetry at 10 % and 40 % hike | cut, 25 % kept | 40 % capsizes (heel check skipped); the mass-symmetry check passed at every size, one size is enough |
| Sail wind: "90 deg, 6 m/s" | merged | identical to the 90 deg case of the angle sweep, now reused |
| Everything else | kept | each is graded against theory or published Laser data |

Known soft spots (not hidden): B1/B2 test BoomRig's placeholder flat-plate torque, not the cloth; the Laser checks with
"single figure, boat condition not stated" are weak references.

Buoyancy model comparison: write 4 into run_suite.flag (or Tools > Boat > Tests > Run Hydrostatics In Both Buoyancy Modes) to run the hydrostatics checks once with columns and once with plane buoyancy. Output: mode_comparison.csv, report_columns.txt, report_plane.txt, scorecard_columns.csv, scorecard_plane.csv. The mode is set in Assets/Resources/BuoyancySettings.asset (or on HullBuoyancy); the suite puts it back afterwards.

Laser form checks (waterline length and beam, centre of buoyancy, Cp, Cm, LCB/LCF, waterplane area, draft) are measured on the hull at LEVEL trim, like the published data (Day 2017). The line "at the boat's own floating trim" in report.txt shows the centre of buoyancy at the pose the boat floats in; it follows the centre of mass and is not a hull property.
- Reference data for the resistance benchmarks that need a hull drag model (drag area / resistance vs speed, weight and trim effects, dynamic trim and sinkage): BuoyancyTests/reference/day_nixon_2014_reference.csv.

Modelling and benchmark changes are logged in [`../CHANGELOG.md`](../CHANGELOG.md).
