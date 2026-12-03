# Boat test suite

Run: **Tools > Boat > Tests > Run All Tests** (or one category). About 5½ min (669 s before the cuts below, 331 s after), with the boat visible in the
Game view throughout. Results: `suite_report.txt`, `suite_history.csv`
(plus the detail files `report.txt`, `sail_wind_report.txt`, ...). Do not use any other way to start the tests:
the suite is what sets and checks the wind and sea.

## Environments (enforced by BoatTestSuite, checked and reported every run)

| Category | Wind | Sea | Hull | Boat | Runs |
|---|---|---|---|---|---|
| Hydrostatics | 0 m/s, locked (any change is undone and reported) | flat, 0 m waves | flat-water sampling | free | BuoyancyTest |
| Sail aerodynamics | set by each test case, uniform over height (except test C) | flat, 0 m waves | flat-water sampling | held still | SailWindTest |
| Hydrodynamics, calm | 0 m/s | flat, 0 m waves | flat-water sampling | towed, foils and sail force off | HydroTest |
| Hydrodynamics, waves | 8 m/s | built by the wind | waves | pushed with a steady force, foils and sail force off | HydroTest |
| Speed (own menu item) | set by each leg | flat, 0 m waves | flat-water sampling | free, automatic sailor | SpeedTest |

## Sail aerodynamics category

The sail force comes from the wing model ([`sail-model.md`](sail-model.md)) unless **Use Wing Sail** in `Resources/SimulationSettings` is
off; the report says which. Besides the sail and boom dynamics checks:

- **Test W**, ILCA 7 wind tunnel (apparent wind 150 to 190°): drive and side coefficients, 22 values.
- **Test D**, upwind and reaching, at apparent wind 28 / 60 / 90 / 120°: at the sheet angle where the wing model gives
  most drive, lift (±0.12) and drive (±0.08) against the ORC mainsail table quoted by Day (2017). The model was fitted to
  this table, so this is a calibration check. With the wing model off these checks fail (the earlier model is much weaker
  upwind).

## Wind over height in the tests

The sail aerodynamics tests switch **Weather Controller > Wind Gradient** off: the wind tunnel and the theory they compare with use the same speed at every height. Test C switches it on for one case and checks that the sail force falls as the wind at the centre of effort squared (±0.06). The setting is put back afterwards.

## Hydrodynamics category

- **Towing, 2, 4, 5, 6, 7 and 9 kn** against Day & Nixon (2014): tow force (limit 6 %, 4 to 9 kn), dynamic trim (limit
  0.35°), no porpoising or bouncing in flat water. A calibration check: the model is built from these data.
- **Free decay** of heave, pitch and roll against the periods and damping ratios implied by added mass, stiffness and the
  set damping.
- **Steady push into a head sea** (8 m/s wind, 40 s): the boat is pushed with the force that gives 5 kn in flat water.
  Graded: it never nearly stops (lowest speed above 35 % of that) and the mean stays at least 70 % of it. These are
  limits against something being badly broken, not a comparison with measurements. The report also splits the force along
  the course into the wave slope and everything else.
- **Old model comparison** (tows and towed waves): off by default, **Compare Old Model** on `HydroTest` turns it on.
  `hydro_waves.csv` is only written then.
- While tuning, a file `BuoyancyTests/hydro_waves_only.flag` skips to the wave runs.
- Output: `hydro_report.txt`, `hydro_tow.csv`, `hydro_push.csv`. The history file has no hydrodynamics columns.

The model itself is explained in [`hydrodynamics.md`](hydrodynamics.md).

## Speed test

**Tools > Boat > Tests > Run Speed Test** (or write 6 into `run_suite.flag`, then press Play). About 3 min. Not part of
Run All. The whole boat sails on flat water with an automatic sailor that holds the course, hikes, sheets for most drive
and eases to hold 8° of heel. Each leg settles, then averages 10 s. Graded against the flat-water prediction of Day (2017)
for a Laser with an 80 kg sailor (limit 10 % upwind, 15 % downwind); on-water measurements (Binns et al. 2002) are shown
but not graded. Reference rows: `reference/ilca_speed_reference.csv` (values read from the paper's figures, about ±0.1 kn,
±0.2 kn for the measured reaching points). Output: `speed_report.txt`, `speed.csv`, `speed_series.csv`,
`speed_history.csv`.

Results of 2026-12-03 (speeds in knots; wind at 10 m in knots and m/s):

| Wind | Course to the wind | Sim | Sim, uniform wind | Day (2017) | Measured |
| --- | --- | --- | --- | --- | --- |
| 6 kn (3.1 m/s) | 45° | 3.56 | 3.93 | 3.70 | |
| 9 kn (4.6 m/s) | 45° | 4.76 | 5.14 | 4.90 | 4.88 |
| 9 kn | 150° | **3.73** | 4.14 | 4.42 | 5.97 |
| 12 kn (6.2 m/s) | 45° | 5.44 | 5.54 | 5.25 | 5.31 |
| 12 kn | 90° | 6.46 | 7.48 | | 7.35 |
| 12 kn | 150° | 4.71 | 5.17 | 5.44 | 7.36 |
| 15 kn (7.7 m/s) | 45° | 5.56 | 5.57 | 5.25 | |

- With the sim's normal wind (weaker towards the water) 12 of 13 checks pass; the miss is 9 kn at 150°, 16 % slow.
- **Uniform wind** is a one-off run for comparison (`speed_report_uniform_wind.txt`, made by switching Wind Gradient off
  in code): all 13 pass, within 6 %. The downwind gap is therefore about what "9 knots of wind" means at the sail. A text
  search of Day's paper found no statement of how the wind varies with height.
- The measured downwind speeds are far above both the sim and Day's calculation; Day suggests surfing and measurement
  error among the causes. The sim's speed test is on flat water.
- The sail model was fitted upwind to the ORC table that Day also uses, so the upwind agreement is not an independent
  test of the sail.

**Sailing probe** (diagnostic, menu or `BuoyancyTests/run_probe.flag`, then press Play):
`<1 waves | 2 flat> [verticalDrag, -1 = keep] [columns|plane] [wind m/s] [from deg] [sheet deg] [old|new] [gradient|uniform] [wing|cloth] [hold|trim]`.
`old|new` picks the hydrodynamics, `wing|cloth` the sail force, and `trim` eases the sheet by 1.5° per degree of heel above
10° (at most 60°, at 30°/s) where `hold` keeps it fixed. The report gives the mean sail side force, the largest heel and
whether the boat capsized. File names carry the options, the wind speed and the wind angle but not the sheet angle, so a
new case with another sheet overwrites the last one.

The editor's WeatherController wind, flat-water flag, sheet, hike, inertia and boat controls are saved first and restored after.
While a run is active the boat controls (keyboard, wind dial) are off.

## Starting conditions of the sail aerodynamics tests

- Every steady case (A, B1 and the wind tunnel cases) starts from the same state: boom on the centreline, cloth at rest
  (`BoomRig.ResetState`, `SailCloth.ResetShape`). A luffing sail has more than one resting state, and before this the case before
  decided which one the next case ended in, so the same code gave different numbers on different runs. The boom still has to
  find its lee side by itself, so A2 and B1 still test something. Cases with the wind from dead astern settle 3 s longer: the
  boom is slow to leave the centreline there.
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
| Heave, 10 cm drop | cut | nearly the whole draft, so non-linear; never graded |
| Heel at 50 / 75 / 100 % hike, dynamic | static only | without sail force the boat capsizes (about 94 deg); the static righting curve gives the same answer and is the one that is scored |
| Symmetry at 10 % and 40 % hike | cut, 25 % kept | 40 % capsizes (heel check skipped); the mass-symmetry check passed at every size, one size is enough |
| Sail wind: "90 deg, 6 m/s" | merged | identical to the 90 deg case of the angle sweep, now reused |
| Old-model tows and towed waves | off by default | comparison with the earlier model, never graded |
| Tow speeds 3 and 8 kn | cut | their neighbours cover the same resistance curve |
| Sail wind: mirrored case at 120°, wind tunnel at AWA 190° | cut | the 60° mirror and the 150 to 180° cases remain |
| Settling, averaging and trace times | shortened | hydrostatic scores nearly unchanged; the sail cases in both runs read the same |
| Repeated heel cases and hull cutting | reused | the static heel at 0 hike, and the 25 % heel for the symmetry check; one mesh cut per heel angle |
| Everything else | kept | each is graded against theory or published Laser data |

The 2 cm heave drop is compared with `2π√((m + added mass) / ρgA) / √(1 − ζ²)` when Use Hydrodynamics is on (limit 6 %),
and with the old `2π√(m / ρgA)` (limit 3 %) when it is off. The benchmark changed with the model.

Known soft spots (not hidden): with the wing model off, B1/B2 test BoomRig's placeholder flat-plate torque, not the cloth; the Laser checks with
"single figure, boat condition not stated" are weak references.

Buoyancy model comparison: write 4 into run_suite.flag (or Tools > Boat > Tests > Run Hydrostatics In Both Buoyancy Modes) to run the hydrostatics checks once with columns and once with plane buoyancy. Output: mode_comparison.csv, report_columns.txt, report_plane.txt, scorecard_columns.csv, scorecard_plane.csv. The mode is set in Assets/Resources/SimulationSettings.asset (or on HullBuoyancy); the suite puts it back afterwards.

Laser form checks (waterline length and beam, centre of buoyancy, Cp, Cm, LCB/LCF, waterplane area, draft) are measured on the hull at LEVEL trim, like the published data (Day 2017). The line "at the boat's own floating trim" in report.txt shows the centre of buoyancy at the pose the boat floats in; it follows the centre of mass and is not a hull property.
- Reference data for resistance, trim and sinkage: BuoyancyTests/reference/day_nixon_2014_reference.csv. Upright resistance and dynamic trim are used; the weight and trim effects are not graded yet. See the note on the sinkage signs in `hydrodynamics.md`.

Modelling and benchmark changes are logged in [`../CHANGELOG.md`](../CHANGELOG.md).
