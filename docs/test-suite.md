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
