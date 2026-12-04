# Boat test suite

Run: **Tools > Boat > Tests > Run All Tests** (or one category). About 5½ min (669 s before the cuts below, 331 s after), with the boat visible in the
Game view throughout. Results: `suite_report.txt`, `suite_history.csv`
(plus the detail files `report.txt`, `sail_wind_report.txt`, ...). Do not use any other way to start the tests:
the suite is what sets and checks the wind and sea.

## Grades

Every check is graded in per cent (`Assets/Simulation/Tests/TestGrade.cs`, one rule for all categories):

| Kind of check | Grade |
| --- | --- |
| Has a target and an allowed error | 100 % exactly on target, 75 % at the edge of the allowed error, 0 % at four times it (linear) |
| A requirement with no target (stays upright, crosses within 4 s, speed floor in waves) | 100 % if met, 0 % if not |

- Under 75 % is outside the limit; the report line also says **OUTSIDE LIMIT**.
- Example: 9 kn at 150° is 13 % slower than Day with 15 % allowed: 1 − 13 / (4 × 15) = 78 %. It is not "78 % of Day's speed".
- A category's grade is the mean of its checks (hydrostatics: weighted 0.5, 1 or 2, as before). The environment checks are
  shown but not counted. The count of checks within limit is still printed beside the grade.
- Requirements pull a mean up. In the speed test the 7 "course held" checks are all 100 %; the 6 speed checks alone
  average 86 %.
- A grade measures how much of a hand-chosen limit is used up, mostly against data the models were built or fitted from.
  It is not validation.

Run of 2026-12-03, except hydrodynamics and speed, which are of 2026-12-04 (after the sinkage fix):

| Category | Grade | Within limit | Lowest graded checks |
| --- | --- | --- | --- |
| Hydrostatics | 86.5 % | 57 / 67 | prismatic coefficient 53 %, midship coefficient 66 %, 170 L centre of buoyancy 67 % |
| Sail aerodynamics (wind tunnel part 93.8 %) | 96.0 % | 53 / 53 | tunnel drive at AWA 170°, sheet 90°: 77 % |
| Hydrodynamics | 96.9 % | 11 / 11 | pitch damping ratio 89 % |
| Speed | 93.2 % | 13 / 13 | 150° at 9 kn 78 %, 150° at 12 kn and 45° at 15 kn 81 % |

Before this, hydrostatics and the wind tunnel gave 100 % to anything inside its limit, so their overall figures read
higher (98.8 % and 100 %) from the same measurements. `history.csv` (`overall_pct` and the group columns) and the
hydrostatics and tunnel columns of `suite_history.csv` mix the two rules: compare grades only from 2026-12-03 19:04 on.

## Environments (enforced by BoatTestSuite, checked and reported every run)

| Category | Wind | Sea | Hull | Boat | Runs |
|---|---|---|---|---|---|
| Hydrostatics | 0 m/s, locked (any change is undone and reported) | flat, 0 m waves | flat-water sampling | free | BuoyancyTest |
| Sail aerodynamics | set by each test case, uniform over height (except test C) | flat, 0 m waves | flat-water sampling | held still | SailWindTest |
| Hydrodynamics, calm | 0 m/s | flat, 0 m waves | flat-water sampling | towed, foils and sail force off | HydroTest |
| Hydrodynamics, waves | 8 m/s | built by the wind | waves | pushed with a steady force, foils and sail force off | HydroTest |
| Speed (own menu item) | set by each leg | flat, 0 m waves | flat-water sampling | free, automatic sailor | SpeedTest |
| Tack (own menu item) | 16 kn | flat first, then built by the wind | flat-water sampling, then waves | free, automatic sailor | TackTest |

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
  Required (100 % or 0 %): it never nearly stops (lowest speed above 35 % of that) and the mean stays at least 70 % of it. These are
  limits against something being badly broken, not a comparison with measurements. The report also splits the force along
  the course into the wave slope and everything else.
- **Old model comparison** (tows and towed waves): off by default, **Compare Old Model** on `HydroTest` turns it on.
  `hydro_waves.csv` is only written then.
- While tuning, a file `BuoyancyTests/hydro_waves_only.flag` skips to the wave runs.
- Output: `hydro_report.txt`, `hydro_tow.csv`, `hydro_push.csv`. `suite_history.csv` keeps its grade.

The model itself is explained in [`hydrodynamics.md`](hydrodynamics.md).

## Speed test

**Tools > Boat > Tests > Run Speed Test** (or write 6 into `run_suite.flag`, then press Play). About 3 min. Not part of
Run All. The whole boat sails on flat water with an automatic sailor that holds the course, hikes, sheets for most drive,
eases to hold 8° of heel and raises the centreboard off the wind (25 % from 60°, 50 % from 120°; the second is Day's
assumption, the first a guess). Each leg settles, then averages 10 s. Graded against the flat-water prediction of Day (2017)
for a Laser with an 80 kg sailor (limit 10 % upwind, 15 % downwind); on-water measurements (Binns et al. 2002) are shown
but not graded. Reference rows: `reference/ilca_speed_reference.csv` (values read from the paper's figures, about ±0.1 kn,
±0.2 kn for the measured reaching points). Output: `speed_report.txt`, `speed.csv`, `speed_series.csv`,
`speed_history.csv`.

Results of 2026-12-04, after the sinkage fix (speeds in knots; wind at 10 m in knots and m/s). The two "board down"
columns are earlier runs of 2026-12-03:

| Wind | Course to the wind | Sim | Sim, board down | Sim, board down, uniform wind | Day (2017) | Measured |
| --- | --- | --- | --- | --- | --- | --- |
| 6 kn (3.1 m/s) | 45° | 3.55 | 3.56 | 3.93 | 3.70 | |
| 9 kn (4.6 m/s) | 45° | 4.75 | 4.76 | 5.14 | 4.90 | 4.88 |
| 9 kn | 150° | 3.84 | 3.73 | 4.14 | 4.42 | 5.97 |
| 12 kn (6.2 m/s) | 45° | 5.48 | 5.44 | 5.54 | 5.25 | 5.31 |
| 12 kn | 90° | 6.59 | 6.46 | 7.48 | | 7.35 |
| 12 kn | 150° | 4.81 | 4.71 | 5.17 | 5.44 | 7.36 |
| 15 kn (7.7 m/s) | 45° | 5.64 | 5.56 | 5.57 | 5.25 | |

- With the sim's normal wind (weaker towards the water) all 13 checks are within limit, but 150° only just: 13 and 12 % slow
  against a limit of 15 % (grades 78 and 81 %). The middle two columns are earlier runs, before the board could be raised.
- **Uniform wind** was a one-off run for comparison (`speed_report_uniform_wind.txt`, Wind Gradient switched off in
  code). A text search of Day's paper found no statement of how the wind varies with height.
- The measured downwind speeds are far above both the sim and Day's calculation; Day suggests surfing and measurement
  error among the causes. The sim's speed test is on flat water.
- The sail model was fitted upwind to the ORC table that Day also uses, so the upwind agreement is not an independent
  test of the sail.
- A one-off run against a race-course planning table (pace in minutes per mile, no source or sea state given;
  `BuoyancyTests/pace_table_report.txt`): speed made good upwind -11 to +14 %, 120° reach 24 to 32 % slower than the
  table, run 13 to 29 % slower. That run had the board down.

**Why it is slower off the wind.** An offline one-dimensional balance (sail drive = hull resistance + foil drag, using
the sim's own sail model and tank table; it reproduces the board-down runs within 0.07 kn) puts these sizes on the
differences from Day's setup, downwind and reaching:

| Change | Speed off the wind | In the sim now |
| --- | --- | --- |
| Uniform wind instead of weaker towards the water | +8 to +17 % | no (switch Weather Controller > Wind Gradient) |
| Centreboard half up | +2 to +5 % | yes, R / F |
| Wind pushing on hull and sailor (rough areas) | +1 to +2 % running, 0 to -5 % reaching | no; it would also slow the boat upwind |

With all three, 12 kn at 150° comes to 5.37 kn against Day's 5.44, and Day's dead-run speeds (6 to 15 kn) are matched
within 3 to 6 %. So no unexplained loss shows up against Day. What is left against the race table and the measurements
(about 7 % on a 17 kn reach even with all three) is likely waves, surfing and pumping, which Day also leaves out, and
possibly a different height for "the wind". Windward heel in light air ("kiting", in Day's prediction) is not in the
sim's resistance either.

**Sailing probe** (diagnostic, menu or `BuoyancyTests/run_probe.flag`, then press Play):
`<1 waves | 2 flat> [verticalDrag, -1 = keep] [columns|plane] [wind m/s] [from deg] [sheet deg] [old|new] [gradient|uniform] [wing|cloth] [hold|trim]`.
`old|new` picks the hydrodynamics, `wing|cloth` the sail force, and `trim` eases the sheet by 1.5° per degree of heel above
10° (at most 60°, at 30°/s) where `hold` keeps it fixed. The report gives the mean sail side force, the largest heel and
whether the boat capsized. File names carry the options, the wind speed and the wind angle but not the sheet angle, so a
new case with another sheet overwrites the last one.

The editor's WeatherController wind, flat-water flag, sheet, hike, sailor fore-aft position, inertia and boat controls are saved first and restored after.
While a run is active the boat controls (keyboard, wind dial) are off.

## Tack test

**Tools > Boat > Tests > Run Tack Test** (or write 7 into `run_suite.flag`, then press Play). About 4½ min. Not part of
Run All. A **diagnostic, not graded**: the project has no measured tack to compare with. An automatic sailor sails
close-hauled (45° to the wind) in 16 kn, board down, then puts the rudder over at the keyboard's rate and holds it until
the bow is nearly on the new course. On the way up it moves the weight in to keep the boat level; past head to wind it
crosses and hikes only as far as the heel asks for, easing the sheet if the heel gets large. The weight moves no faster
than with the A / D keys, but the sailor reads heel and heel rate exactly, which a person at the keyboard cannot.
"Clean" means the bow got onto the new course with no heel past 60° up to 8 s after. Output: `tack_report.txt`,
`tack.csv`, `tack_series.csv` (speeds, angles, forces and turning moments over time).

Results of 2026-12-04 (speed in kn: when the rudder moves, head to wind, 8 s after the turn):

| Case | Sea | Rudder | Sailor | Head to wind after | New course after | Speed | Largest heel | Outcome |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | flat | 30° | sheet held | 1.4 s | 2.7 s | 5.6, 4.0, 5.7 | 19° | clean |
| 2 | flat | 20° | sheet held | 2.1 s | 4.2 s | 5.6, 3.4, 5.6 | 17° | clean |
| 3 | flat | 15° | sheet held | 2.8 s | 6.3 s | 5.6, 3.2, 5.6 | 18° | clean |
| 4 | flat | 15° | sheet pulled in while turning up | 2.2 s | 4.7 s | 5.6, 4.3, 5.5 | 18° | clean |
| 5 | flat | 30° | weight left hiked out until head to wind | 1.3 s | 2.1 s | 5.6, 4.0, 2.1 | 96° | capsized to windward |
| 6 | waves | 30° | sheet held | 1.4 s | 2.4 s | 6.0, 4.2, 4.9 | 25° | clean |
| 7 | waves | 15° | sheet held | 2.7 s | 6.1 s | 6.0, 2.9, 6.8 | 14° | clean |
| 8 | other waves | 30° | sheet held | 1.3 s | 2.4 s | 5.7, 4.7, 6.0 | 24° | clean |
| 9 | other waves | 15° | sheet held | 11.0 s | 15.0 s | 5.1, 1.3, 4.4 | 24° | stopped, went backwards, got round |

Speed lost between the rudder moving and head to wind, flat water (kn; negative = that force pushed the boat on):

| Case | Hull resistance | Centreboard | Rudder | Sail | Other | Total |
| --- | --- | --- | --- | --- | --- | --- |
| 1: rudder 30° | 1.07 | 0.43 | 0.25 | 0.06 | -0.18 | 1.64 |
| 2: rudder 20° | 1.35 | 0.52 | 0.10 | 0.29 | -0.04 | 2.22 |
| 3: rudder 15° | 1.57 | 0.17 | 0.00 | 0.57 | 0.13 | 2.45 |
| 4: rudder 15°, sheet pulled in | 1.88 | 0.96 | -0.09 | -1.34 | -0.05 | 1.37 |

What it shows, for this sim:

- **Getting the bow through the wind is not the hard part.** All nine runs got through; only case 9 stalled there.
- **Full rudder does not stall it.** The boat starts turning as the rudder goes over, so the stern moves sideways and the
  rudder meets the water at only 4 to 8° at most in the first 2 s (stall is 14°). With the sheet held, 30° got round
  sooner and with more speed head to wind than 15° or 20°.
- **Pulling the sheet in while turning up** kept the sail drawing: 4.3 kn head to wind instead of 3.2 (rudder 15°).
- **The weight is the delicate part.** Left hiked out (case 5), the boat rolled onto that side, to 31° before head to
  wind and 58° once it had become the leeward side, then capsized to windward after the late crossing (how it ends also
  depends on the scripted recovery). A first version of the sailor hiked 80 % out as soon as the bow crossed, before the
  sail had filled: 6 of its 8 tacks capsized to windward.

How far to trust it: one wind strength, a scripted sailor, and four tacks in waves are a small sample. How fast a real
ILCA turns and what it loses are not known here; the added yaw inertia (about 19 kg·m²) is an estimate, and nothing in
yawed motion is validated. Going backwards at up to 4 kn over the ground in case 9 is doubtful (motions in waves are
unvalidated). Roll tacking was not tried, and the sim has no way to back the sail by hand.

## Starting conditions of the sail aerodynamics tests

- Every steady case (A, B1 and the wind tunnel cases) starts from the same state: boom on the centreline, cloth at rest
  (`BoomRig.ResetState`, `SailCloth.ResetShape`). A luffing sail has more than one resting state, and before this the case before
  decided which one the next case ended in, so the same code gave different numbers on different runs. The boom still has to
  find its lee side by itself, so A2 and B1 still test something. Cases with the wind from dead astern settle 3 s longer: the
  boom is slow to leave the centreline there.
- The boat is placed upright on the water (`HullBuoyancy.PlaceAtWaterline`), checked (within 3° of upright, steady height) and held.
  If it cannot be placed the run reports a 0 % check and stops. A second check at the end confirms it stayed upright and at its
  height while held (up to 0.5° and 0.5 m; a held body creeps a few cm sideways, reported but not used).
- The wind tunnel's side coefficient CFy is negative towards the lee side, so it is measured towards the side the sail is on
  (`-side * sign(lateral) / q`). The raw hull side only fits a boat on starboard tack, which made AWA 190 and 180 deg depend on
  which side the boom happened to rest on.
- Run on their own (menu items on the component), the hydrostatics and sail tests now also set a flat sea and no wind and restore
  them afterwards, as the suite does. Before, the sea stayed rough in the picture.

## What was cut or merged, and why

| Test | Decision | Reason |
|---|---|---|
| Capsize drill (video) | out of the suite | comparison with a video, not graded; own menu item remains |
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
- Reference data for resistance, trim and sinkage: BuoyancyTests/reference/day_nixon_2014_reference.csv. Upright resistance, dynamic trim and sinkage are used; sinkage and the weight and trim effects are not graded yet. The sinkage rows were corrected on 2026-12-04 (`hydrodynamics.md`).

Modelling and benchmark changes are logged in [`../CHANGELOG.md`](../CHANGELOG.md).
