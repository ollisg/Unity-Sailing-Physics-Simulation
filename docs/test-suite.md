# Boat test suite

How each test and probe works, what it grades and where its output goes. Dated results and findings are in
[`results-log.md`](results-log.md); the current baseline grades are in `../CLAUDE.md`. Running procedure (preflight,
timings, pitfalls): `.claude/skills/boat-tests/SKILL.md`.

All outputs go to `TestResults/` (until 2026-12-08: `BuoyancyTests/`). Measured reference data are in `ReferenceData/`,
offline Python checks in `tools/`.

## How to start

Through the start menu (Play, choose the boat, **Tests**), **Tools > Boat > Tests**, or by writing a number into
`TestResults/run_suite.flag` and pressing Play: the suite sets the wind and sea for each category and checks that
nothing changed them. A run asked for by the Tools menu or a flag skips the start menu. From the menu the suite starts
after the boat has floated, held on its spot, for as long as the menu was open; the boat is put back at its start pose
and at rest first. The menu's runs sail the boat chosen there (a copied boat too, [boats.md](boats.md)); the Tools
menu and flags use the scene's boat. Esc pauses a run (time stops); Back to start menu ends it, before its report (not tried).

| Flag | Run | Graded | Main output |
| --- | --- | --- | --- |
| 1 | All: hydrostatics, sail aerodynamics, hydrodynamics (about 6 min) | yes | `suite_report.txt`, `suite_history.csv` |
| 2 | Hydrostatics | yes | `report.txt`, `scorecard.csv`, `history.csv` |
| 3 | Sail aerodynamics | yes | `sail_wind_report.txt`, `sail_wind_benchmark.csv` |
| 4 | Hydrostatics in both buoyancy modes | yes | `mode_comparison.csv`, `report_<mode>.txt` |
| 5 | Hydrodynamics | yes | `hydro_report.txt`, `hydro_tow.csv`, `hydro_push.csv` |
| 6 | Speed test (about 5 min) | yes | `speed_report.txt`, `speed.csv`, `speed_series.csv` |
| 7 | Tack test | no | `tack_report.txt`, `tack.csv`, `tack_series.csv` |
| 8 | Speed variants | no | `speed_variants.txt` |
| 9 | Tack comparison with an ILCA 7 study (about 2 min) | yes | `tack_paper_report.txt`, `tack_paper.csv`, `tack_paper_series.csv` |
| 10 | Video tack, London 2012 (2.5 min) | no | `tack_video_report.txt`, `tack_video.csv`, `tack_video_series.csv`, `tack_video_compare.csv`; stills in `Logs/tack_video/` |
| 11 | Video gybe, London 2012 leeward mark (2 min) | no | `gybe_video_report.txt`, `gybe_video_series.csv`, `gybe_video_summary.csv`; stills in `Logs/gybe_video/` |
| 12 | GPS test, ILCA 7 fleets on four courses (20 min) | no | `speed_gps_report.txt`, `speed_gps.csv`, `speed_gps_summary.csv`, `speed_gps_legs.csv` (each real leg) |

Probes have their own menu items and flag files in `TestResults/`: `run_helm.flag` (1 steady cases and manoeuvres,
2 slow-boat variants, 3 assumption sweeps), `run_probe.flag` (sailing probe), `run_captive.flag` (held-boat forces),
`run_accel.flag` (acceleration probe), `run_com.flag` (centre of mass check); the frame-time probe uses `Temp/run_perf.flag`. `hydro_waves_only.flag` makes every
hydrodynamics run skip the calm-water part; it is not deleted by itself.

## Grades

One rule for every check (`Assets/Simulation/Tests/TestGrade.cs`):

| Kind of check | Grade |
| --- | --- |
| A target with an allowed error | 100 % on target, 75 % at the edge of the allowed error, 0 % at four times it (linear) |
| A requirement with no target (stays upright, speed floor in waves) | 100 % if met, 0 % if not |

- Under 75 % is outside the limit, and the report line says **OUTSIDE LIMIT**.
- **Limits (2026-12-17, the author's rule): every derivative check is within 5 % of its reference** (`TestGrade.DerivativeLimit`); the per-check limits named in
  the sections below (6 %, 0.35°, 10 %, 15 %, one standard deviation ...) are the old ones, kept as history. **Checks in degrees (trim, helm): 1°** since 2026-12-22 (`DerivativeLimitDegrees`),
  per cent points against the reference, the sail coefficients against the force coefficient's size, the SMS side force centre is 0.5 m (5 % of Lwl).
  Assertive checks keep their own tolerances.
- Example: 13 % slower than Day with 15 % allowed gives 1 − 13 / (4 × 15) = 78 %. It is not "78 % of Day's speed".
- A category's grade is the mean of its checks (hydrostatics weighted 0.5, 1 or 2). Environment checks are shown, not
  counted. Requirements pull the mean up.
- Hydrostatics and tunnel grades can be compared only from 2026-12-03 19:04 on (the rule changed then).
- **Two kinds of check (2026-12-17, the author's split).** **Assertive**: the expected answer is known from a spec, a
  definition, a symmetry or two ways of computing one thing (all-up mass 167 kg, sail area 8.35 m², mirror symmetry, the sailor
  holds its course, no porpoising). Pass or fail, 100 % or a bug, never a measure of the physics. **Derivative**: the expected
  answer comes from published data through the model (towing, the sail tunnel, speed against Day, the tack study, Taylor, the Delft
  series); the grade says how good the physics is. Each derivative line carries a note of what we did with its data:
  **untouched**, **iterated against**, **tuned to** or **replays**; the report splits the derivative grade by note. Fitting is
  a note, not a category. The two kinds are never averaged. What cannot fail (displaced volume = mass / density) is not
  tested. Code: `TestGrade.Book`. Baseline and the reasoning: [`evidence-ledger.md`](evidence-ledger.md). The category grades
  before this date mixed everything (hydrostatics 91.9 % was about 50 mesh checks, 10 identities and 1 untouched check).

## Environments (enforced and reported every run)

| Category | Wind | Sea | Boat |
| --- | --- | --- | --- |
| Hydrostatics | 0, locked | flat | free |
| Sail aerodynamics | set by each case | flat | held still |
| Hydrodynamics, calm | 0 | flat | towed, foils and sail force off |
| Hydrodynamics, waves | 8 m/s | built by the wind | pushed with a steady force, foils and sail off |
| Speed, speed variants | set by each leg | flat | free, automatic sailor |
| Tack, tack comparison | 16 kn; comparison 17.9 kn | flat, then waves | free, automatic sailor |
| Video tack | 16 kn | the waves read from the video, 0.12 m, 2.1 m long, 20° right of the wind (`TackVideoWaves`) | free, automatic sailor |
| Video gybe | 16 kn | the video tack's waves; then moved half a wave; then flat | free; heading, sheet and crossing as in the video |

Wind drag on hull, mast and sailor (`Windage`) is off in hydrostatics, sail aerodynamics and hydrodynamics, which look at
the water or the sail alone. The sail meets one wind over its height; hull, mast and sailor the slower wind of their own (since 2026-12-23; `evenwind` for the same everywhere).

## Which hull model

`Assets/Resources/SimulationSettings.asset` > **Hull Model**: General (default since 2026-12-08; forces from the hull mesh,
`hydrodynamics.md` section 7) or Tank (the Laser's tank data, the baseline until then). Write `hullModel: 0` there, or set
it in the Inspector, before Play to run the tank model; put it back afterwards. The suite report's header says which model ran (since 2026-12-17); older outputs do not: name archived outputs after it.

## The automatic sailor

The speed test, tack tests and probes sail with one automatic sailor, `Assets/Simulation/Controls/AutoSailor.cs`
(merged from five copies on 2026-12-08). It steers for a course over the ground (a slow offset learns the leeway), hikes
against the heel error and the roll rate with a slowly built-up part, moves no faster than a person, and depowers in
Day's order (2017) as the heel passes a limit: flatten to 0.6, twist to 0.19, then ease the sheet. Its gains are chosen,
not measured. The tack comparison's grade moves by about 30 points between reasonable sets of gains, so it grades the
test sailor as much as the boat. The tack itself (rudder, crossing, sheet through the turn) stays in `TackTest`.

| Who | Hiking gains (per degree, per °/s, built-up, top rate) |
| --- | --- |
| Speed test, tack tests after the turn, acceleration probe | Gentle: 0.015, 0.005, 0.02, 1.8 per s (`AutoSailor.HikeGains.Gentle`) |
| Tack tests before the turn (`TackTest > Stiff Approach`, on by the author's choice; off = Gentle) | 0.04, 0, 0.02, at once |
| Helm probe | 0.04, 0, 0.02, at once: holds a set heel for a steady reading (kept on purpose) |
| Boat Controls' auto-sailor (H) | its own, through the keyboard's hike rate; shares the depowering (T); reacts slowly at low boat speed (`Slow Reaction`, 2026-12-17); roll-tacks when you put the helm over to tack (`Roll Tack`, 2026-12-18: rudder 15° or more and the bow turning up at 8°/s or more within 50° of the wind) |

## Graded categories

### Hydrostatics (`BuoyancyTest`)

**Mostly derivative, tuned to** (since 2026-12-17: 57 checks of the mesh and masses against published numbers, one of them untouched (Taylor); 8 assertive: mass, sail area, five self-checks; the identities were removed). The boat floating at rest, heeled and trimmed: trim at rest, righting
moments at heel and hike, and the hull's form coefficients (waterline length and beam, centre of buoyancy, Cp, Cm, LCB/LCF,
waterplane area, draft) against Day (2017) and published Laser figures. Form checks are measured at level trim, as the
published data are. The trim-at-rest target is the transom just touching the water (the definition of Day and Nixon's
"level trim"), about +0.25° bow up, ±0.5°. The static stage first stops the boat; its report line shows the drift, and
the vertical force at rest split by script (read by force taps between the scripts).

Since 2026-12-22 13 checks with weak references are printed as "not graded" and count in no grade (`TestGrade.Shown`, list in [`evidence-ledger.md`](evidence-ledger.md)); eight are here, so 49 are graded.
One of them is the hull's restoring moment at 7.5° of heel against Taylor's rounded 200 N·m (untouched, weight 0.5 before: "single
figure, boat condition not stated"). The 2 cm heave drop is still run and shown, no longer graded. The assertive self-checks (GM from the
curve slope against the waterplane, settled heel against the static curve, mirror symmetry) are pass or fail. Write 4 to run it once with columns and once with plane
buoyancy; the suite restores the mode from `Assets/Resources/SimulationSettings.asset`.

### Sail aerodynamics (`SailWindTest`)

The boat is held upright and still on flat water, so only the sail and boom react. Every steady case starts from the
same state (boom on the centreline, cloth at rest), because a luffing sail has more than one resting state.

- Sail and boom dynamics checks (boom finds its lee side, settles, sheet limit).
- **Test W**, the ILCA 7 wind tunnel (Magnander and Larsson 2023), apparent wind 150 to 190°: drive and side
  coefficients, 22 values. CFy is measured towards the side the sail is on.
- **Test D**, apparent wind 28 / 60 / 90 / 120°, at the sheet angle of most drive: lift (±0.12) and drive (±0.08) against
  the ORC mainsail table quoted by Day (2017). The wing was fitted to this table: derivative, tuned to.

`sail_wind_benchmark.csv` is what `tools/fit_sail_wing.py` compares against (`sail-model.md`).

### Hydrodynamics (`HydroTest`)

- **Towing** at 2, 4, 5, 6, 7 and 9 kn against Day and Nixon (2014): tow force (limit 6 %, 4 to 9 kn), dynamic trim
  (limit 0.35°), no porpoising or bouncing. Calibration: the model is built from these data.
- **Free decay** of heave, pitch and roll against the periods and damping implied by added mass, stiffness and the set
  damping.
- **Steady push into a head sea** (8 m/s wind, 40 s) with the force that gives 5 kn in flat water. Required: never below
  35 % of that, mean at least 70 %. A guard against something badly broken, not a comparison with measurements.
- **Compare Old Model** on `HydroTest` adds the earlier model's tows and towed waves (`hydro_waves.csv`).

The model: [`hydrodynamics.md`](hydrodynamics.md).

### Delft series tow (removed 2026-12-19)

The graded tow of four other Delft hulls (26, 33, 24, 28) against the tank is gone, with its menu items, start menu entry, `DelftSeries` headless
name and flag 7. The sim is not designed for general hulls: a hull gets its forces from tank data and CFD tables, and a hull without them is not
a supported boat, so grading the table-free General model on other shapes says nothing about the boats the sim does support. Last run
2026-12-19: 9.5 % (0/13); first run 42.2 % (3/13) at 15 % and 0.5°, limits tightened to 5 % after it, so it was never fully untouched. The code, reports
and history are in git and in `TestResults/archive/delft_series_retired_2026-12-19/`. The reference CSVs and meshes for hulls 24, 26, 28 and 33 are kept.

### Speed test (`SpeedTest`, flag 6)

Twelve legs on flat water, 6 to 18 kn of wind (15 kn at 179.4°, Day's best downwind angle, since 2026-12-18; untouched), with the automatic sailor holding 8° of heel. The centreboard goes 25 % up
from 60° (a guess) and 50 % from 120° (Day's assumption). Each leg settles 18 s (16 s after a turn), then averages 10 s.
Graded against Day's (2017) flat-water prediction for a Laser with an 80 kg sailor and 5 kg of clothing (limit 10 %
upwind, 15 % downwind), plus "course held" requirements (assertive). Since 2026-12-17 also graded, derivative and iterated
against (limits in `evidence-ledger.md`, written before the first run): Binns et al. (2002) on the water, upwind 9 and 12 kn
and 12 kn at 90°, at the 5 % rule (12 kn at 120° and downwind shown, not graded: surfing conditions; 120° dropped 2026-12-18); and Pan and Sun (2022) race VMG
upwind at 6, 10 and 15 kn, within one standard deviation of the 63 races (0.4, 0.4, 0.6 kn). Reference rows:
`ReferenceData/ilca_speed_reference.csv` (read from figures, about ±0.1 kn) and `ReferenceData/pan_sun_2022_race_vmg.csv`
(downwind and reaching shown by hand in `results-log.md`, not graded). Strong-wind race legs (ILCA 7 fleets, 10 kn+, per leg and
wind): `ReferenceData/sap_ilca7_race_legs.csv` from `tools/sap_leg_speeds.py`, compared by hand (`results-log.md` 2026-12-18), not graded. One leg in any wind: `-speedopt w=12,a=90`, `ease=0.6` for a calmer depowering sailor, `gust=1,shift=10,seed=2,avg=300` for gusts (2026-12-22; compare at the wind met, printed in the report, not the set wind). Since 2026-12-19 limits for the `-speedopt strong` reaches are fixed (18 kn at 90, 105, 120° and 20 kn at 105°; `ReferenceData/strong_reach_limits.csv`, `evidence-ledger.md`), not yet coded into the grade.

**Speed variants** (flag 8, ungraded): some legs again with one assumption changed at a time (no wind drag, hull
cross-flow wind drag, more heel, no yaw top-up, no mast bend, depowering with the sheet alone, the sailor 0.3 m forward
upwind in 6 and 9 kn, the sailor 0.45 m aft on the four reaches in 12 kn and more). A leg whose wind differs from the
last one sailed starts afresh in its own wind. About 12.5 min (748 s, 2026-12-09).

### Tack comparison (`TackTest`, flag 9)

The conditions of Semb et al. (2025, *Appl. Sci.* 15, 8629, CC BY 4.0): an elite ILCA 7 sailor, 12 tacks, 9.2 m/s from a
weather station, taken as 17.9 kn at 10 m (author's choice). Rudder to 42°, close-hauled 40° over the ground, measures
in a 10 s window centred on head to wind, as the study defines them. Only the flat-water 42° tack is graded: entry
speed, exit / entry speed, mean speed / entry, time back to 80 %, steady weather helm before the tack. Limits are about
two standard deviations of the study's tacks. The test sailor holds the sail flat 0.60, twist 0.19 through every case
(flat 0.70 before 2026-12-10, when the sail force moved to its cloth area). Sailing a course it steers the bow 35° off
the true wind (40° less 5° leeway; `Steer By Wind`, since 2026-12-10: steering the track over the ground could slide
into a stall) after a 24 s approach. After the tack it foots: up to 10° below that heading while slower than the entry
speed (`Foot Deg`, chosen, 2026-12-10). Since 2026-12-18 it roll-tacks (`Roll Tack`, chosen): it stays hiked on the old side until head to wind,
coming in as the windward roll passes 10° (`Roll Heel`), then crosses and hikes hard to flatten the boat on the new tack; that swings the rig to
windward through the air, which the sail feels as apparent wind. `Ease Until Speed` (off) keeps the sheet eased after the tack until the speed
returns. Either can be switched for one headless run: `-tackopt roll,ease,noroll,noease,sheet=N,lee=N,flat=N,twist=N,nowindturn,exitease=N,foot=N,noduck,stiffexit,presum=N,rollgain=N,crossflow,evenwind,randomsea,wind=N` (the last four since 2026-12-23: Windage's two switches, the video tack's old random sea, and the comparison in another wind; `-speedopt` takes `crossflow` and `evenwind` too). For the video tack `sweep` sails the copied crossing with one thing changed at a time, `sweep=034` only those variants (`TackTest.SweepNames`; about 34 s a case; `sweep=89ab` moves, raises and removes the waves). Course change over the ground is reported, not graded. The study's rows
and Clark's (2014) summary figures: `ReferenceData/ilca_manoeuvre_reference.csv`. Clark (lake, 12.5 kn, 12 tacks) is a fifth
flat-water case (rudder 49°) graded on the settling time to a steady heading, ±5° (his measure): 5.75 s, within his standard deviation, ±2.18 s, not the 5 % rule (untouched).
The time to the bow within 10° of the new course (the turn alone) is shown, not graded since 2026-12-22.

Read it with care: one sailor on one day; the study's wind height, waves, sail trim and rudder zero are not given; the
helm target is weak (standard error about 1.1°); and the grade depends strongly on the test sailor.

## Diagnostics (not graded)

| Probe | What it does |
| --- | --- |
| Tack test (flag 7) | Nine tacks in 16 kn, flat water and waves, rudder 15 to 30°, sheet held or trimmed, weight left out. "Clean" = on the new course with no heel past 60° within 8 s. The series logs every force's impulse along the motion |
| Video tack (flag 10, `TackTest.video`, `TackVideoView`, 2026-12-22) | One filmed tack (Slingsby, Laser medal race, London 2012), 16 kn, in the waves read from the video, held the same in every run (five random seeds with `randomsea`), seen from the helicopter's angle. The sailor is the tack comparison's (42° rudder, bow at 40°); the boat is put on its course 24 s before and left to the physics. The waves read a weather of their own, so they can run 25° off the wind. Reports when the sail, the sailor and the heading change against the video; nothing is tuned to it. Each sea is sailed four times: by the test sailor; with the sailor's crossing copied from the video (`VideoHike`, an input, so not compared then); and with that and the rudder as Semb measured it (`StudyRudder`), put over only or the whole movement. Speed is compared with a reading of the video and its margin of error (`VideoSpeed`; the report says what the margin is made of). The first case of the first two saves stills at the video's moments (Editor only; a headless run draws nothing and was not tried). Findings: `results-log.md` Ends with a summary of about four numbers and their accuracy in per cent (`tack_video_summary.csv`). With the film in `ResearchMaterial/videos/london2012_tack.mp4` (not in git; for a clip `london2012_tack.txt` with `turn_at_s = N`) it plays on the left of the Game view in step with the simulation. |
| Helm probe (`HelmProbe`) | 14 kn, flat water: the sailor holds a heading and a heel; then the rudder goes over, is let go, or the boat starts nearly stopped. Each part's yaw moment is read between the force scripts by `HelmTapAfter*` (execution order). Bear-away cases capsize to windward because the probe's sailor stays hiked |
| Helm assumption sweeps | Three steady cases, each with one assumption changed (sail force position, mast bend and rake, downwash, rudder inflow, wetted rudder). Quote weather helm with its sweep range |
| Held-boat forces (`HeldBoatTest`) | The boat held at a set speed, heel and leeway; forces read part by part: rudder, bare hull, hull with foils, sail against heel, steady turning (as on a rotating arm) |
| Sailing probe (`SailingProbe`) | Free sailing with options from `run_probe.flag`: `<1 waves / 2 flat> [verticalDrag] [columns / plane] [wind m/s] [from deg] [sheet deg] [old / new] [wing / cloth] [hold / trim]`. File names carry the options but not the sheet |
| Acceleration probe (`AccelProbe`) | Getting going close-hauled from nearly stopped, as after a slow tack, one assumption changed per case (including the rudder stall limit) |
| Centre of mass check (`CentreOfMassCheck`, 2026-12-21; findings in `results-log.md`) | Zero force: the boat is lifted 300 m with gravity and wind off, then one thing moves inside it per case (nothing for 10 s and for 5 s with scripts off, hike and sailor aft as a jump and as a 2 s ramp with Sailor Reaction off and on, the boom placed). Windage is off (its hull anchor is at the water level, 300 m below). Reads how far the world centre of mass moves and how fast: nothing for a boat nothing pushes. First case is the forum claim that setting `centerOfMass` every step drifts; menu Tools > Boat > Tests > Run Centre Of Mass Check, or `run_com.flag`; about 1 min; `com_report.txt`, `com.csv`, `com_series.csv`, `com_reaction_steps.csv`. Needs Unity in front (Run In Background is off, a background run pauses and never writes) |
| Capsize drill (`CapsizeDrill`) | Heel over time against a video of a capsize; not graded, nothing tuned to it |
| Rigidbody check (`RigidbodyCheck`) | Always on when the boat is dynamic: reports any force, torque or energy Unity adds beyond integrating the scripts' forces (`rigidbody_check.txt`) |
| DSYHS tow (`DsyhsTowTest`) | Since 2026-12-17 the full-size keel-and-rudder run (`DelftTowAppended`, Delft Sysser 1) also grades seven derivative checks of the SMS's hull, keel and rudder against the tank (`dsyhs_appended_full_report.txt`, `dsyhs_appended_full_history.csv`; limits in `evidence-ledger.md`): `tools/run_headless.sh DelftTowAppended "Delft Sysser 1"`, about 1 min. Start menu (Delft Sysser 1 > Tests: both runs at the boat's size, its prefab put on the water with the OBJ scaled to its length as the physics hull, the tank runs Froude-scaled to it in the test; since 2026-12-11), `Tools > Boat > Tests > Tow DSYHS Sysser 1, model scale` or `run_dsyhs.flag` (about 2 min). A Delft series yacht hull (model scale) built at run time from `Graphics/Models/DSYHS/Sysser01.obj`, the ILCA hidden, wind 0, flat water; towed upright at the tank's 11 speeds, yaw and sway held stiffly. Tow force, sinkage and trim against `ReferenceData/dsyhs_sysser01_bare_hull.csv`: an independent check of the General hull model (`dsyhs_tow_report.txt`, `dsyhs_tow.csv`). Full size (`Tow DSYHS Sysser 1, full size` or `2` in the flag, about 4.5 min): the hull × 6.25 (10 m waterline, 9.4 t) against `dsyhs_sysser01_full_scale.csv` (`dsyhs_tow_full_*`); since 2026-12-12 the Delft boat has a Hull Force Table (from this same tank data and OpenFOAM, `docs/openfoam-method.md`), so this run is a calibration check of the table, not independent (tow force within 5 %). With keel and rudder (`Tow DSYHS Sysser 1 with keel and rudder, model scale`, `3` in the flag, about 8 min; full size: the menu, the full-size item or `4`, about 20 min, `dsyhs_appended_full_*`): the series' standard keel and rudder as blades for `FoilForces` (the ILCA's foil settings), towed upright at 14 speeds and heeled 0 to 30° at the tank's 49 leeway runs, heel and yaw held, with the tank's trimming moment and extra weight; tow force, side force and its centre (from the sway and yaw holds, as the tank's two guides) against `dsyhs_sysser01_appended.csv` (`tools/dsyhs_appended.py`; `dsyhs_appended_report.txt`, `dsyhs_appended.csv`). Independent except the keel's hull carry-over, which Keuning and Verwerft fitted to Delft series keels |
| Yacht tests (`YachtTest`) | Start menu (SMS > Tests), ungraded: Stability (10 s, static righting curve from upright to capsized with the boat's masses, waterplane against DSYHS; `yacht_stability_report.txt`, `.csv`), Speed legs (about 14 min) and Turning (about 8 min) sailed by an automatic helm (`yacht_speed_report.txt`, `yacht_turning_report.txt`) |
| Hand tacks (`HandTackLogger`) | Sailing by hand, every approach within 15° of the wind is logged (10 s before to 15 s after) into `hand_tacks.csv` (not in git) |
| Weather helm by hand (`tools/yaw_balance.py`) | The yaw balance worked by hand from the helm probe's output; its first part checks arithmetic, not physics |
| Frame time (`PerfProbe`) | Frame and physics cost; see [`performance.md`](performance.md) |

## Headless runs

A start-menu test can also run with no window and no Editor, many times faster (2026-12-14; Run All 19 s against 310 s with identical grades). Build the player once in Unity
(`Tools > Boat > Tests > Build Headless Player`, about 3 min the first time, seconds after), and again after any change under `Assets/`. Then:

```bash
tools/run_headless.sh RunAll
tools/run_headless.sh YachtSpeed SMS
```

The first name is a `BoatTest` value, the second a boat asset in `Assets/Resources/Boats` (none: the scene's ILCA 7). Outputs go to `TestResults/` as usual (tracked files are overwritten), the log to
`Logs/headless_<test>.log`. Extra arguments reach the player: `-frames N` (drawn frames per physics step), `-interpolation off`, `-hullopt trimfeedback,drytransom,notrim,nowavelift,nowavepitch,draghold,dragsq` (diagnostic, since 2026-12-17: switches the General hull model's Trim Feedback, Dry Transom or Wave Trim for that run, or since 2026-12-18 leaves out the thin-ship lift or bow-up moment alone, or above the force table's last speed holds its drag or grows it with the speed squared instead of Michell's shape; outputs overwrite the tracked files, restore them with `git checkout` after a trial), and for the speed test `-speedopt waves,tank,strong,heel=N,plate=K` (the graded legs sailed in waves, with the Tank hull model, `strong`: only the ungraded 18 and 20 kn reaches at 90, 105 and 120° instead of the graded legs, with the test sailor's heel limit N degrees (at least 1) or the sail's plate force times K; diagnostic, restore the tracked `speed_*` outputs afterwards). YachtSpeed also takes `-steer ground|water`, `-yawdamping X`, `-startspeed X` (share of the wind speed) and `-heellimit X` (diagnostics, 2026-12-16; the report names any used), and `-hand yes`: the boat sailed as by the keys from rest and moving, a beam reach (`yacht_hand_report.txt`, `yacht_hand.csv`). Several runs can go at once, but two of the same test write the same
files (give the player another `-project` folder, with `Assets` and `ReferenceData` linked in). Probes and hand sailing are not covered.

## What was cut or merged, and why

| Test | Decision | Reason |
|---|---|---|
| Capsize drill | out of the suite | comparison with a video, not graded; own menu item remains |
| Heave, 10 cm drop | cut | nearly the whole draft, so non-linear; never graded |
| Heel at 50 / 75 / 100 % hike, dynamic | static only | without sail force the boat capsizes; the static righting curve gives the same answer and is scored |
| Symmetry at 10 % and 40 % hike | cut, 25 % kept | 40 % capsizes; one size is enough |
| Sail wind "90°, 6 m/s" | merged | identical to the 90° case of the angle sweep |
| Old-model tows and towed waves | off by default | comparison with the earlier model, never graded |
| Tow speeds 3 and 8 kn | cut | their neighbours cover the same curve |
| Sail wind mirrored 120°, tunnel AWA 190° | cut | the 60° mirror and the 150 to 180° cases remain |
| Settling, averaging and trace times | shortened | grades nearly unchanged |
| Wind gradient check (test C) | removed 2026-12-05 | the wind is the same at every height |
