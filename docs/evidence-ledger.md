# Evidence ledger

What each boat's physics rests on and what each check can and cannot say. Started 2026-12-17 at the author's request: a well
rounded sim of the ILCA 7 and the SMS, built with as little patching as possible, with tests that mean something. It adds to
[`physics-overview.md`](physics-overview.md) (every model, its basis and its check) **which kind each check is**, and a list
of the patches.

Read from the docs and spot-checked in the code on 2026-12-17; baselines are from headless runs the same day.

## Two kinds of check

The author's split (2026-12-17). Two categories, no more.

| Kind | The expected answer comes from | Should score | A fail means |
| --- | --- | --- | --- |
| **Assertive** | A spec, a definition, a symmetry, or two ways of computing one thing | 100 %: pass or fail, the tolerance is the spec's | A bug, or an asset or setting was changed |
| **Derivative** | Nature (a tank, a tunnel, a study, a race), through a chain of modelled steps | Whatever it honestly is | Some link in the chain is off; deeper chains say less about which |

Examples. Assertive: the all-up mass is the specified 167 kg, the sail area is 8.35 m², a boat heeled either way mirrors,
two ways of computing GM agree, the automatic sailor holds its course. Derivative: heel, speed, a tow force, a sail's lift
coefficient.

**Comparing with data while building does not make a check non-derivative.** The sim was not built *from* the data; the
data was feedback. So there is no "fitted" category. Instead each derivative check carries a note, in its report line, of
what we did with the data:

| Note | Meaning | Example |
| --- | --- | --- |
| **untouched** | Never used to adjust anything; the limit was fixed before the first run | Taylor's restoring moment (the Delft series tows, removed 2026-12-19, were listed here, but their limits were tightened after the first run) |
| **iterated against** | Looked at while developing, and the model or the test sailor changed after seeing it | Speed against Day, the tack comparison |
| **tuned to** | A parameter or the geometry was set to match it | The sail law against the tunnel and ORC table, the hull lines against Day's form numbers, towing against the tank |
| **replays** | The model looks the data up. A check against it is really assertive (it should be 100 %) | none today; the ILCA hull table's upright drag is the nearest |

The note changes nothing in the score by default. The report shows the derivative grade split by note, so a grade built on
tuned checks is visible as such. A note may lower a check's weight (only Taylor's restoring moment, 0.5, a rounded figure
with no conditions). A cross-model reference (Day's VPP, CFD) is likewise a remark on the check, not a category.

**Not tested at all:** what cannot fail because it holds by definition (displaced volume = mass / density, heave period from
the formula the model is written from).

Rules:
1. Every check says its kind and, if derivative, its note in the report line. A derivative check's limit is fixed before
   its first run.
2. A check marked untouched that is later used to adjust the model becomes iterated against, from that date; record it in
   `results-log.md`.
3. Assertive and derivative are never averaged together. Assertive below 100 % means something is broken.
4. Say "validation" only for derivative checks marked untouched; the others are calibration.
5. The chain behind a derivative check matters. Heel is far more of a chain than weight (sail force, its height, mast bend,
   righting moment, hiking). Test each link alone, then the whole, so a fail points somewhere: see the heel ladder below.
   Limits should come from an uncertainty budget (the reference's scatter and the inputs'), not be chosen by hand. Not done yet.

## One limit for every derivative check: 5 % (author's rule, 2026-12-17, after the runs below were first made)

Until now each derivative check had a limit chosen by hand (3 to 15 %, an absolute number, a study's standard deviation). The author's rule: **every
derivative check is within 5 % of its reference value** (`TestGrade.DerivativeLimit`). Assertive checks keep their own tolerances (they are exact or
near exact). Where the reference passes through zero or is a percentage or ratio, 5 % is read as follows, since 5 % of zero is nothing:
trim (hydrodynamics): 5 % of the tank's largest trim in the range (1° since 2026-12-22, next section); hydrostatics checks in per cent points ("pp"): 5 % of the reference;
tunnel and ORC force coefficients: 5 % of the force coefficient's size (the drive and side coefficients share it); the side force centre: 0.5 m, which is 5 % of Lwl 10 m;
the side force ratio: ±0.05. Because the limits changed after the first runs, the grades before and after are **not comparable**, and the old "limits fixed before the first run"
notes in the sections below describe the old limits, which no longer apply.

## Degrees: 1° (author's rule, 2026-12-22, after the results were seen)

A derivative check measured in degrees is within **1°** of its reference (`TestGrade.DerivativeLimitDegrees`) instead of 5 % of it. The references are 0 to 3.3°, so 5 %
was 0.03 to 0.17°. 1° is chosen, not from an uncertainty budget. It touches three checks and no physics: the floating trim (0.12° off, now within), the tow's
dynamic trim (1.05° off, still outside, by 0.05°) and the weather helm before the tack (4.21° against 3.30°, now within). Headless, same physics before and after: hydrostatics 81.4 → 83.8 %,
hydrodynamics 35.1 → 72.0 % (still 0/2), tack comparison 46.6 → 57.6 %; every other grade the same. The rise is the limit, not a better model.

## The exception: Clark's settling time (author's choice, 2026-12-22, after the results were seen)

It is graded within the standard deviation of his 12 tacks, ±2.18 s, not 5 % (±0.29 s): his own tacks differ far more than 5 %. This was the check's limit when it was
written, before its first run (below). It is wide (3.6 to 7.9 s passes), so it says only that the tack's length is about right. His other check, the time until the bow is within
10° of the new course, is shown and not graded: it measures the turn alone, not what he timed. Tack comparison 57.6 % (3/7) → 72.1 % (4/6), same physics.

## Baseline, 2026-12-22 (headless), 5 % and 1° limits

| Test | Assertive | Derivative, by note (before the 5 % rule in brackets) |
| --- | --- | --- |
| Hydrostatics | 100 % (8/8: mass 167 kg, Rigidbody mass, sail area, 5 self-checks) | **83.8 % (49/57)** (81.4 %, 48/57 before the 1° limit) [90.9 %, 54/57]: tuned to 84.4 % (47/54), iterated against 88.8 % (2/2), untouched 24.5 % (0/1: Taylor's restoring moment 170 against about 200 N·m, 15 % off) |
| Sail aerodynamics | 100 % (22/22: boom, symmetry, luffing, ceiling) | **88.5 % (27/30)** [90.6 %, 29/30], tuned to: the misses are the ORC table at 90° (lift and drive 1.05 against 1.13) and the drive at 120° (1.09 against 1.24) |
| Hydrodynamics | 100 % (9/9: decay, no porpoising or bouncing, head-sea push) | **85.7 % (1/2)** (2026-12-22, the hull table moved to meet the tank's total; 72.0 %, 0/2 before it; 35.1 % before the 1° limit) [49.9 %], tuned to: tow force 0.5 % off, trim 1.05° off against 1° allowed |
| Speed | 100 % (12/12 course held) | **81.0 % (8/13)** (2026-12-22, hull table as above: 12 kn 90° +10 %, 12 kn upwind −6 and −7 %, 15 kn downwind −4.9 %, the 6 kn race VMG +5.4 % now out; the rest of this cell is from before it: 79.6 %, 9/13, 2026-12-18: 120° Binns ungraded, 15 kn downwind added, untouched, 6.02 against 6.30 kn, −4.4 %, within; was 73.5 %, 8/13) [88.0 %, 11/13], iterated against; out: 12 kn upwind (Day −7 %, Binns −8 %), the 12 kn reach at 90° (+14 %), the 10 kn race VMG (+7 %) |
| Tack comparison | none | **71.7 % (4/6)** (2026-12-22 with the new hull table; 72.1 % before it: Semb 3/5, Clark 1/1: settling time 6.14 s within his ±2.18 s, the turn alone no longer graded; 57.6 %, 3/7 before that, helm within the 1° limit; 46.6 %, 2/7 before it: 2026-12-18, footing 20°, Semb entry and mean speed within, exit 0.85, time to 80 % 8.48 s, Clark settling 6.14 s; 29.4 % with footing 10° and ducking; 30.0 % before ducking, with the test sailor's bow at 40° to the wind, author's choice; 53.0 %, 3/7 with the bow at 35°, roll tack; 36.0 %, 2/7 before) [81.5 %, 5/7]: Semb 1/5 iterated against (entry speed within, +4.5 %; exit 0.81 vs 0.92, mean 0.82 vs 0.87, time to 80 % 9.0 vs 7.6 s and the helm 4.21° vs 3.30 out); Clark 0/2 at the 5 % limit (settling 4.54 s, duration 1.52 s vs 5.75). |
| ~~Delft series tow (own run)~~ | none | Removed 2026-12-19 (last run 9.5 %, 0/13; the sim does not take general hulls) |
| SMS hull, keel and rudder (appended tow) | none | **66.7 % (3/7)** (2026-12-22, zero-lift leeway on and the hull's CFD heel side force 0; 40.1 %, 1/7 before) [80.5 %, 5/7]: iterated against 3/6 (side force 1.00 / 1.03 / 0.93 / 1.05 at 0 / 10 / 20 / 30°; centre 0.57 m against 0.5 m), tuned to 0/1 (tow force with leeway 14.2 % rms) |

What it shows: the assertive side is 100 % everywhere, as it should be. At 5 % the model is inside its reference on about 4 checks in 5 where
the geometry was fitted (hydrostatics 84 %, sail tunnel 90 %) and on far fewer where the physics had to carry it: nothing in the water or the tack is
within 5 %, and the speed legs are within 5 % in 8 of 13 places. The untouched checks are 25 % (Taylor), 76 % (15 kn downwind) and 95 % (Clark, at his own spread); the Delft series (10 %) was removed 2026-12-19.
Treat the old limits' 82 to 94 % as the figure for what a person would call "close", and these as the figure for "agrees with the data".

Before this date the suite's "91.9 %" (64/67) was about 50 mesh-against-published-numbers checks, 10 identities and
consistency checks, and 1 untouched check, averaged together. Old history: `TestResults/suite_history_before_2026-12-17.csv`, `history.csv`.

## Is each reference good enough for its limit? (2026-12-22, ILCA checks; a review; the grading changed the same day)

Of the 108 derivative checks 18 compare with something weak, doubled or not a measurement, and 12 of the 19 misses are among them. Made after the results were seen.

**Done the same day (author's go-ahead):** 13 of the 18 are now shown, not graded (`TestGrade.Shown`): the race VMGs, the growth and area-change rows, Cp, the drive at 90°, Taylor and Binns at 90°. The exit speed and the helm
are graded within two standard errors of the study's mean (±0.067 and ±2.2°) where that is wider than 5 % or 1°; for Semb's other three it is about 5 % already, so they stay. Day's downwind legs stay graded.
**The grades rise because of the grading, not the model** (every simulated number is the same):

| Test | Before | After |
| --- | --- | --- |
| Hydrostatics | 83.8 % (49/57) | **91.9 % (48/49)** |
| Sail aerodynamics | 88.5 % (27/30) | **89.3 % (27/29)** |
| Hydrodynamics | 85.7 % (1/2) | 85.7 % (1/2) |
| Speed | 81.0 % (8/13) | **86.6 % (7/9)** |
| Tack comparison | 71.7 % (4/6) | **75.8 % (4/6)** |

Later the same day the test sailor's depowering was calmed (`AutoSailor.DepowerGain`): speed 89.8 % (9/9), tack comparison 81.5 % (5/6), so 90 of 95 are within; 12 kn upwind and the exit speed no longer miss.

Before that change: 95 checks are graded, 87 within. The 8 outside: the 7 listed under the table and the exit speed, which misses its new limit narrowly (0.85 against 0.92 ± 0.067). The older baseline table and sections below give the grades before this.

| Check | Problem | Miss now? | Proposed |
| --- | --- | --- | --- |
| Race upwind VMG, 6, 10, 15 kn (Pan and Sun) | The fleet's average includes 14 to 18 tacks, shifts and waves, the sim's leg none, so the sim should be **above** it; 5 % both ways fails it for that. The wind is a band (below 8, 8 to 12, above 12 kn), its middle chosen here. Spread 12 to 16 % | 2 of 3 | Show only |
| Hull growth 150 to 170 L (3 checks) and wetted area change with trim (3) | A small difference of two large numbers: 5 % of the length's growth is 2.4 mm on a 3.8 m waterline. The same lengths and areas are graded directly and are within 0.3 to 3 % | 5 of 6 | Show only |
| Prismatic coefficient Cp | The reference is rebuilt from Cm (`BuoyancyTest`), so Cp and Cm are one miss counted twice with opposite signs (+8 %, −9 %) | yes | Keep Cm |
| Sail at 90° apparent: lift and drive | At 90° lift **is** drive: one number twice | yes | Keep one |
| Taylor's restoring moment | "About 200 N·m", conditions not stated; already half weight | yes | Show only |
| 12 kn, 90° (Binns) | One curve read from a figure, waves present, wind instrument, height and spread not given; half a knot of wind is half a knot of speed there | yes | Show, or a wider limit |
| Tack: exit / entry speed (Semb) | One sailor, 12 tacks, 0.81 to 1.13, sd 13 %; the 5 % limit is 1.4 standard errors of the mean. An elite sailor's roll and sheet pumping are in it. The sim's 0.85 is 0.6 sd from the mean | yes | Limit from the scatter |
| Tack: weather helm (Semb) | Sensor zero uncertain, standard error about 1.1° against a 1° limit | no | Limit from the scatter |
| 9 and 12 kn at 150°, 15 kn at 179° (Day) | A calculation, not a measurement, sharing the tank and sail data with the sim. Binns measured 28 to 35 % more downwind (surfing). It checks the assembly in flat water. So 15 kn downwind, though untouched, is **not** validation against nature | none | Keep, say what it is |

**Misses that stand** (7): 12 kn upwind against both Day and Binns (5.25 and 5.31 kn: a calculation and a measurement agree within about 1 %, the sim is 6 to 7 % under), the tow's trim (1.05°, tank),
time back to 80 % (8.48 s against 7.59, 4.7 standard errors, though inside the 6.5 to 8.7 s range), Cm, and the sail at 90° and 120° (ORC's general mainsail table, not an ILCA measurement).
**Solid references:** the tank tow, the hull form at each displacement and trim, the ILCA 7 wind tunnel; all of them tuned to. So the best data test the fit, and nothing strong and untouched is left for the ILCA.
Semb's entry speed, mean speed and Clark's settling time are usable but wide: one sailor each.

## On-water checks: limits fixed 2026-12-17, before the first run

Written before the checks were coded or run. Three datasets, all derivative. All three notes are **iterated against**
except Clark, because the Binns and Pan and Sun numbers were compared by hand against the sim on 2026-12-09 and 2026-12-10
(`results-log.md`), and the sim has been changed since; their limits are therefore *not* blind. Clark's was never looked at
against the sim.

| Check | Data | Sim | Limit (why) | Note |
| --- | --- | --- | --- | --- |
| Upwind speed, 9 kn and 12 kn | Binns et al. 2002, measured with waves, read from Day's plots, interpolated to 45° | Speed test legs 9 and 12 kn at 45° | ±8 % (plot reading ±0.2 kn is 4 %; the wind bin and waves the rest) | iterated against |
| Reach speed, 12 kn at 90° | Binns, as above (7.36 kn, read again 2026-12-18 from Binns's own figure) | Speed test leg | ±12 % as written; graded at the 5 % rule like every derivative check. **Seen before: 90° was +12 to +14 %, expected to fail** | iterated against |
| ~~Reach speed, 12 kn at 120°~~ | Binns (8.10 kn) | Speed test leg | **Not graded since 2026-12-18** (author's decision): Binns's runs were made in surfing conditions; a steady flat-water boat would need a drive coefficient of about 1.5 there, against 1.1 to 1.26 in the ORC tables (`results-log.md` 2026-12-18) | shown only |
| Upwind VMG at 6, 10 and 15 kn | Pan and Sun 2022, fleet average of 63 races by wind band (below 8, 8 to 12, above 12 kn: mid-band used) | Speed test legs at 45° (10 kn: the 9 and 12 kn legs interpolated) | One standard deviation across the races and sailors, from the data: 0.4, 0.4, 0.6 kn. The race average includes 14 to 18 tacks, so the steady sim should come out at or above it | iterated against |
| Downwind speed, 15 kn | Day 2017 flat-water VPP, best downwind VMG 6.30 kn at 179.4° (the only 15 kn downwind number Day gives), already in `ilca_speed_reference.csv` | New speed test leg, 15 kn at 179.4°, board half up | **5 % rule** (written 2026-12-18 before the leg was coded or run; no 15 kn downwind sim speed has been compared with it before). First run: 6.02 kn, −4.4 %, within | untouched |
| Tack duration | Clark 2014, 12 upwind tacks, wind 12.5 kn, flat lake: tack initiation to steady heading 5.75 s | Tack comparison, rudder 49° (his mean maximum), wind 12.5 kn, close-hauled 40° (his course change is not given; the study's convention) | One standard deviation of his 12 tacks: ±2.18 s | untouched |

**Added 2026-12-17 (afternoon), before coding:** a second Clark check with his definition, because the first one measures something
else (the sim stops at the bow within 10° of the new course; he stops at a steady heading). **Settling time** = from the rudder
moving until the bow's angle to the true wind stays within ±5° of the value it has at the end of the run (mean of the last
2 s, 10 s after the turn); target 5.75 s, limit ±2.18 s (his sd), untouched. The ±5° is chosen: his "steady desired heading"
was read from the rudder trace and has no stated tolerance. The sim's footing after the tack (bearing away up to 10° while
slow) is part of its sailor and counts. The earlier check (time to the bow within 10° of the new course) stays, as a measure
of the turn alone (shown, not graded, since 2026-12-22).

Not graded, and why: downwind VMG (the races sail the deeper angle with surfing and pumping; the speed test sails 150° in flat
water), reaching VMG (the race's course angle is not given), Binns from 120° on (surfing; 120° dropped 2026-12-18), Clark's speeds (one subject of unknown
skill, an upper envelope from a 0.5 Hz GPS).

## Strong-wind reaches: limits fixed 2026-12-19, before the hull fix above 9 kn

**Draft, author to confirm.** Written before any change to the hull drag above 9 kn (open question 3), from the race data only;
no sim output was read for it. Not blind: the 18 and 20 kn sim reaches were compared by hand with the race legs on 2026-12-18
(+4 to +15 %, 20 kn 120° +48 %, and the `dragsq` switch's effect), so the note is **seen before**, not untouched. What it can still
show: whether a hull fix lands inside limits that were set before the fix.

Data: `ReferenceData/sap_ilca7_race_legs.csv` (SAP race legs, ILCA 7 fleets, GPS speed over ground). Limits:
`ReferenceData/strong_reach_limits.csv`, made by `tools/strong_reach_limits.py`. Sim: the speed test's `-speedopt strong` legs.

| Leg | Legs (races) | Fleet median SOG | Limit | Graded |
| --- | --- | --- | --- | --- |
| 18 kn, 90° | 6 (6) | 9.58 kn | 9.18 to 10.06 | yes |
| 18 kn, 105° | 20 (17) | 10.22 | 9.39 to 10.74 | yes |
| 18 kn, 120° | 17 (15) | 10.47 | 9.36 to 10.99 | yes |
| 20 kn, 90° | 2 (2) | 9.73 | 9.24 to 10.22 | shown only |
| 20 kn, 105° | 8 (8) | 10.14 | 9.64 to 10.65 | yes |
| 20 kn, 120° | 4 (4) | 10.70 | 9.71 to 11.23 | shown only |

Rules (chosen): a leg counts when its course angle is within ±10° of the sim leg and its wind (mean of the server's min and max) within
±1 kn; typed-in winds are left out. Reference = median of the legs' fleet medians. **Upper limit +5 %** (the 5 % rule): a flat-water
boat with no surfing or pumping should not beat a fleet that has both. **Lower limit one standard deviation** of the leg medians: waves,
legal pumping and the wind bin make the fleet faster than a steady boat, by an amount the data cannot split. Bins with fewer than 6 races
are shown, not graded.

Weak points: speed over ground includes current, mark roundings and gybes; the wind is three fixes of unknown source and height; the
course angle is the leg's bearing, not the sailed angle; the lower limit rests on the spread between races, not a measured wave gain.

## SMS checks: limits fixed 2026-12-17, before coding

The SMS is the sailing Delft Sysser 1: no real boat exists, so its derivative checks are the Delft tank's own appended runs (hull, standard keel and
rudder, heel 0 to 30°, leeway sweep, 10 m size, Froude-scaled; the existing `DsyhsTowTest` appended run, full size, hull force table on). **All are
noted iterated against, one tuned to: the numbers of these runs were seen on 2026-12-11 and 2026-12-16, and the keel's carry-over span, the CFD hull
side-force and couple were set after seeing them. None can be called validation.** Limits (chosen, the same 15 % as the Delft series for forces):

| Check | Measure | Limit | Note |
| --- | --- | --- | --- |
| Upright tow force, no leeway | Worst difference, 1.25 to 3.75 m/s (Fn 0.13 to 0.38) | 15 % | iterated against |
| Tow force with heel and leeway | Root mean square of the difference over all heeled and yawed runs | 15 % | tuned to (carry-over span) |
| Side force, heel 0°, 10°, 20°, 30° (four checks) | Mean sim / tank over runs with more than 2 λ³ N in the tank, against 1 | ±20 % | iterated against |
| Centre of the side force | Mean absolute difference of the centre, all runs with a tank value | 0.5 m (5 % of the waterline) | iterated against |

**Result, headless 2026-12-17, first run:** 73.3 % (3/7 within limit). After the table change below (hull net side force 0): 80.5 % (5/7), side force 1.00 / 1.18 / 1.16 / 1.21, centre 0.54 m, tow force rms 12.5 %, mean −10.1 %. First-run numbers: Upright tow force worst −12.0 % (within), tow force with heel and leeway 12.2 % rms (within),
side force sim / tank 1.10 upright (within), 1.29, 1.25 and 1.31 at 10, 20 and 30° heel (outside), centre of the side force 0.56 m mean absolute
difference (outside, by 0.06 m). The heeled hull and keel push about 25 to 30 % too much side force; the sail's heeling moment on the SMS is
therefore balanced against too much water side force.

Not graded: the offline polar (`tools/sysser_vpp.py`) comparison stays a by-hand check; it shares the tank data and the assumed mass and rig with the
sim, so it checks the assembly, not the inputs. Assumed masses and rig, crew weight and reefing have nothing to be checked against.

## The heel ladder (an example of testing a long chain)

Steady heel is the sail's heeling moment against the hull's righting moment and the sailor's hiking. Links, each a derivative
check on its own:

1. Hull righting moment alone: Taylor's 7.5° figure (weak, untouched). Still missing: a righting curve with a better source.
2. Sail force alone: the tunnel (tuned to).
3. Where the sail force acts (centre of effort height, mast bend, assumed 300 N): **nothing checks this**.
4. Hiking moment: Taylor (iterated against).
5. The whole: heel predicted from the wind. **No test does this**: the speed test and helm probe hold a heel the sailor sets.

If 1, 2 and 4 pass and 5 fails, link 3 is the suspect. The same idea works backward: if a measurement gives wind, speed and sail
force, the drag is known and the hull's alone can be compared.

## ILCA 7

| Part | Basis | Check (where) | Kind and note | What it can say |
| --- | --- | --- | --- | --- |
| All-up mass, sail area | Specified | Hydrostatics | Assertive | The boat is as specified |
| Hull lines, volume, form coefficients, trim at rest | Measured (Day 2017); the hull shape was fitted to every number, each near 0.95 of its limit | Hydrostatics, 54 checks | Derivative, tuned to | The mesh reproduces Day's numbers; nothing about the water |
| Hull restoring moment at 7.5° | Buoyancy on the fitted mesh | Hydrostatics against Taylor's rounded 200 N·m | Derivative, untouched, weight 0.5 | 170 N·m, 15 % low, just outside its limit; a weak reference |
| Sailor's hiking moment and crew arm | Winter and Dempster; seat assumed | Hydrostatics against Taylor and Day | Derivative, iterated against | Not recorded whether the seat was adjusted to these |
| Upright resistance, trim and rise, 2 to 9 kn | Tank data; the hull table's upright drag is the tank's | Hydrodynamics towing | Derivative, tuned to | Tow force within 0.5 % since 2026-12-22 (the table was moved to meet it; 6.0 % before); trim 1.05° off |
| Heel and leeway forces on the hull | OpenFOAM, no tank data | Held-boat forces (ungraded) | none | CFD with unknown grid convergence |
| General hull model with no table | Theory | Delft series, 4 hulls (test removed 2026-12-19; limits tightened after the first run) | Derivative, once | 3 of 13 at 15 %; bow up 1.7 to 2.1° too early on three hulls, hump drag +14 to +51 % on deep hulls |
| Foil lift, drag, stall | Theory; sizes measured; stall peak assumed | Rudder force within 2 to 4 % of Finn tank data (one-off) | Derivative, untouched, once | The rudder's size is right |
| Sail force law | Fitted (ORC table via Day; the ILCA 7 tunnel) | Sail aerodynamics | Derivative, tuned to | 29 of 30; the wing law reproduces its own data |
| Speed upwind and reaching | The sum of the above | Speed against Day (a calculation from the same tank and tunnel data) | Derivative, iterated against | The assembly agrees with Day's VPP |
| Speed on the water | - | Binns 2002, measured, in waves, graded since 2026-12-17: 9 kn upwind 0 %, 12 kn upwind −8 % (limit 8 %), 12 kn 90° +14 % (5 % rule); 120° −21 % shown, not graded since 2026-12-18 (surfing) | Derivative, iterated against | Upwind right; 90° faster than measured, an open question (sail fully powered at 55° apparent wind?) |
| Race upwind VMG | - | Pan and Sun 2022, by wind band, limit one race sd: +3, +7, +1 % | Derivative, iterated against | Upwind VMG matches the fleet (the steady sim sits at or above it, as expected) |
| Tack | Added mass in turns, dynamic stall, cross-flow; test sailor | Tack comparison against Semb 2025 | Derivative, iterated against | The grade moves about 30 points with the sailor's gains |
| Tack duration | - | Clark 2014, 12 tacks, 12.5 kn. Settling time to a steady heading (his definition, ±5° chosen): sim 5.6 s against 5.75 ± 2.18 s (98 %, within); 4.98 s with the roll tack (2026-12-18), 6.14 s since the sailor foots 20°, within his sd (the limit again since 2026-12-22). Time to the bow within 10° of the new course: 1.52 s, not graded since 2026-12-22 | Derivative, untouched | The tack as a whole is right in length. The tolerance matters: read off the series, ±2° gives 6.5 s, ±3° 6.2 s, ±5° 5.7 s, ±8° 2.7 s, so 2 to 5° agree and 8° is the turn alone. Clark's "steady desired heading" includes the rudder coming back and the heading settling, which the time to within 10° leaves out |
| Motions in waves, above 9 kn, heeled and yawed hull | Theory | none | - | Unvalidated |

## SMS

| Part | Basis | Check | Kind and note | What it can say |
| --- | --- | --- | --- | --- |
| Hull geometry | Measured (DSYHS Sysser 1, CC0) | Sysser 1 mesh volume 1.7 % under the hydrostatics | Derivative, tuned to (the mesh is built to match) | The mesh is the hull |
| Hull resistance, lift, pitch, 10 m | The hull force table: Delft tank and OpenFOAM pressure drag. Without it +18 to 175 % | Tows of Sysser 1 (ungraded) | Would be assertive: the table replays | Reproduces what the table holds |
| Keel (series' standard) | Measured geometry, lofted blades | Delft tow with keel and rudder, heel 0 to 30°, leeway (ungraded) | Derivative, untouched until 2026-12-16, then iterated against | Side force upright -5 to +7 %, heeled +25 to 29 % |
| Keel carry-over span | Theory (lifting line); chosen after seeing the leeway drag (+16 %, up to 2.4×) | The same Delft tow | Derivative, tuned to | The leeway drag is right where it was chosen to be (-8 %, rms 12 %) |
| Masses, centre of gravity, rig | **Assumed**; displacement is the DSYHS one | Stability (ungraded) | none | No real boat to check |
| Sail force | The dinghy's wing law on the yacht's area | Speed legs against the offline polar | Derivative, with a note: the polar is another model sharing inputs | The assembly agrees with an offline solver |
| Speed | The sum of the above | `tools/sysser_vpp.py` polar, sim 97 to 101 % (ungraded) | Derivative, weak | As above |

The polar shares inputs with the sim (tank forces, the ORC method the sail law was fitted to, the same assumed mass and rig:
to verify in `tools/sysser_vpp.py`), so it checks the assembly, not the inputs. The SMS has no real boat to compare with; its
honest derivative checks are the Delft tank's heel and leeway forces on its hull and keel, which the span choice already touched.

## Gaps, in the order proposed

1. ~~ILCA derivative checks from on-water data~~ done 2026-12-17 (Binns, Pan and Sun, Clark; downwind and reaching VMG
   still ungraded). Next in this line: Clark's settling time with a matching definition.
2. **SMS derivative checks:** the Delft tow with keel and rudder (heel and leeway), the polar with a low weight.
3. **The heel ladder:** link 3 (where the sail force acts) and link 5 (heel from wind).
4. **Uncertainty budgets** for the limits of the derivative checks.
5. **Patch audit** (below): decide each item.
6. ~~The early bow-up and hump drag in the General hull model~~ investigated 2026-12-17 and **accepted as a limit** (author): thin-ship theory
   out of its range (beam over length 0.22 to 0.25); the boats' hull forces come from measured tables. Unseen hulls 3, 23, 27, 39 for any later fix.

## Patch audit

Everything that was added to make a result come out, or that stands in for physics not yet in the sim. "Proposed" is my
suggestion for the author to decide. All entries are from the docs and a few code lookups on 2026-12-17.

### Stand-ins for hull physics (the big ones)

| Patch | Where | Why it exists | Proposed |
| --- | --- | --- | --- |
| ILCA hull force table (heel and leeway from OpenFOAM, upright drag = tank) | `Resources/HullTables/ILCA7_hull_cfd.csv`, `BoatSettings` | The General model's hump drag, bow-up and slender-body couple are wrong on a Laser | **Keep and label**: say in every report that it is on. Removing it needs step 4 first. A table switch pair is already in the report header since 2026-12-17 |
| Delft hull force table (SMS and the towed hull) | `Sysser1_full_size_pressure_drag.csv` | The same, +18 to 175 % without it | **Keep and label** |
| Table side and yaw factors | `BoatSettings.hullTableSideFactor` / `...YawFactor` | A tuning knob on the CFD | Both are 1 on ILCA 7 and SMS (checked 2026-12-17): **keep at 1**, remove if never used |
| Tank hull model | `SimulationSettings > Hull Model` | The fitted comparison | **Keep as a switch** (the design principle) |
| GPU hull table | `ILCA7_hull_gpu.csv` | Tried and set back by the author 2026-12-15 | **Keep, off** |
| Carry-over span | `FoilForces.carryOverSpan` (default on) | Fixed the Delft leeway drag, +16 % to -8 % | **Keep, noted as tuned to**; find whether lifting-line theory fixes the span without the Delft data |
| Slender-body vertical lift | `HullFaceForces` | Destabilising | Off already; **remove the code if it stays unused** |
| Michell wave drag, thin-ship sinkage and trim | `ThinShipHull` | The theory | Not a patch. This is the model to **fix** (gap 4) |

### Chosen and assumed constants

| Item | Value | Basis | Proposed |
| --- | --- | --- | --- |
| Suction coefficient | 0.5 | Chosen | Keep; the only chosen number in the General model |
| Planing lift factor, added-mass factor | judgement factors | Assumed | Keep; test against held-out data when there is some (planing is unchecked above 9 kn) |
| Damping ratios (bobbing) | - | Assumed | Keep; free decay checks consistency only |
| Stall limit 1.1, dynamic stall 2 × peak | - | Assumed | Keep; checked by the tack comparison (S) |
| Mast bend, 300 N for full bend | - | Assumed | Keep; helm sweeps |
| Luff range 10° to 0°, refill 0.3 s | - | Chosen, assumed | Keep; label |
| Sailor speed 2.5 hike per s, seat position | - | Assumed | Keep; label |
| Hand-steering stall limit (10° always allowed) | 10° | Chosen | Keep |
| One wind over the sail's height; log profile on hull, mast, sailor | - | The author's choices (2026-12-05, 2026-12-23); roughness 0.0002 m textbook | State it; ORC uses 0.005 m |
| Waves fitted to the Beaufort table | - | Fitted | Keep; motions in waves stay unvalidated |
| Sail force ceiling `SailCloth.maxBoatForce` 3000 N, scaled by area since 2026-12-16 | 3000 N × area | A safety cap; it starved SMS when it did not scale | **Investigate**: is the cap ever reached on the ILCA? If not, remove it |
| `Windage` mast sizes | - | Per boat | **Investigate**: the same trap as the cap (SMS's mast drag differs) |

### The test sailor

These move the tack grade by about 30 points, so they are part of what is graded and must be reported.

| Item | Value | Proposed |
| --- | --- | --- |
| AutoSailor gains | chosen | Keep; report them in every sailing test |
| Tack: sail flat 0.60, steer by the wind, footing 10°, stiff hiking before the tack | chosen after seeing results (2026-12-10) | **Keep; the tack comparison is noted as iterated against** (rule 2). These settings move the grade about 30 points, so they are reported with it |
| Yacht test helm (yaw damping 3, steer by heading) | chosen 2026-12-16 | Keep; it fixed the test, not the physics (`results-log.md`) |
| Yacht heel limit 28 | a run option | Keep as an option; say which value a number used |

### Off by default

Sailor Reaction (more sideways slide when on), foil lift lag (off since 2026-12-10), the Tank hull model (comparison).
Keep, each with its result in the docs.

### Still to look up

- Whether the sailor's seat position and the hiking moment were adjusted to Taylor's data.
- Whether the Finn rudder-force check is a suite check or a one-off.
- Which of the sail model's inputs the VPP polar shares (sail lift and drag, mast, windage).
- Whether the carry-over span has a theory value that does not depend on the Delft data.
