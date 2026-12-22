# Open questions

What is not yet understood or checked. Findings: [`results-log.md`](results-log.md); model changes:
[`../CHANGELOG.md`](../CHANGELOG.md); what each check proves: [`evidence-ledger.md`](evidence-ledger.md).
Moved from `CLAUDE.md` 2026-12-08. Shortened 2026-12-18 from 50 items to 22 (see the end for what went where).

## High priority (2026-12-21)

From a literature search, read against the docs, not run against the code. Detail is in the Speed items.

1. **Reaching drive (Speed 2)** (looked at 2026-12-22: the tables differ by 0.55 kn on the 12 kn reach, 8.05 to 8.60, and the sim is inside; the midpoint would make it faster): take the mean of the two ORC "low lift" tables as the benchmark lift. They differ only at
   60 to 150° (2013 and 2015 = Day's table; 2023 is higher): CL at 60, 90, 120, 150° is 1.239, 1.125, 0.838, 0.296 (2013),
   1.353, 1.267, 0.931, 0.388 (2023), mean 1.296, 1.196, 0.885, 0.342; drag is the same in both. A midpoint, not a
   measurement: also run the speed legs with each table alone and report the spread as uncertainty. ORC's CL is the
   maximum lift; Flat scales it down.
2. **Strong wind too fast (Speed 2 and 3)**: depowering (Flat, Twist) exists and the hiking moment is checked; Day's third step,
   spilling wind (a smaller angle of attack upwind), is not modelled (`sail-model.md`, Not modelled). Day's model starts
   depowering at about 9 kn of wind. Check that the strong legs depower, with `flat=` A/B at 18 to 20 kn.
3. **Hull above 9 kn (Speed 3)**: no public ILCA drag above the tank's 9 kn, and the Delft series is fitted only up to about 8.8 kn, so calibrate
   instead of borrowing: a virtual tow at 2 to 15 kn with 150, 160 and 170 kg against the tank curve (drag area peaks near 6.5 kn),
   then the balance of sail drive and drag on the strong legs.
4. **Centre of mass drift: checked 2026-12-21** (`CentreOfMassCheck`, `results-log.md`). The forum report (setting
   `Rigidbody.centerOfMass` every step makes the position drift, Unity 2020.3) does not apply here: no speed, a creep of
   0.1 to 8.8 mm in 10 s at 300 m height. With Sailor Reaction on, a slow sailor movement keeps the world centre of mass
   on its line. Left: whether the creep is float rounding from the lift height (not varied), and the angular momentum of a turning boat.

## List

**Speed**
1. 12 kn upwind too slow (−7 %)
2. Beam reach too steep in wind (−9 % at 9 kn, +10 % at 12 kn)
3. Hull runs away above 9 kn
4. No surfing or pumping

**Tacking and hand sailing**
5. Tack exit and recovery slow
6. Clark's tack timing: closed 2026-12-22
7. Strong wind by hand: irons, knockdowns

**Helm**
8. Weather helm too strong
9. Hard-heeled round-up
10. Low-speed helm too strong
11. Luffing sail keeps side force

**Hull and foils**
12. Thin-ship limits (accepted)
13. Heeled keel side force off
14. Foil drag low

**SMS**
15. No crew weight or reefing
16. Dinghy-sized limits in code

**Offline CFD and GPU**
17. OpenFOAM numbers unexplained
18. GPU hull sinks, no balance

**Waves, shallows, visuals**
19. Wave motions unvalidated
20. No shallow-water physics
21. Wake and spray by eye

**Assumptions**
22. Chosen constants

## Speed (ILCA 7)

Latest graded run 2026-12-22, headless, flat water: 8 of 13 within 5 % (the per-leg figures here are from 2026-12-18; now 12 kn upwind −6 %, 15 kn downwind −4.9 %). Against Day: upwind 6 kn −2 %, 9 kn −1 %,
12 kn −7 %, 15 kn +1 %; 150° −2 to −3 %; 15 kn dead downwind −4.4 % (untouched). Nothing graded above 15 kn or planing.
Wind drag (hull, mast, sailor) is a third to half of upwind drive but follows Day, so it is not the gap to Day.

1. **12 kn upwind** (−6 % Day, −7 % Binns; cause found 2026-12-22, `results-log.md`): the test sailor weaves, because it depowers too eagerly. With `EaseFor`'s gain 0.6 instead of 1.2 the boat is steady
   and makes 5.09 kn (−3 %, −4 %). Not adopted yet: the tack tests, the SMS tests and Boat Controls' sailor share the gain. The rest is within the chosen 8° heel limit (12° gives 5.21). The test should also check that the course is steady, not only its mean.
2. **Beam reach, state 2026-12-22** (`results-log.md`): the sail sits on its ORC table at the leg's operating point, and the sim is about 9 % slow at 9 kn of wind but 10 % fast at 12 kn, so it is not simply too
   strong. Half a knot of wind is half a knot of boat speed there (the hull's hump), more than the reference can resolve. Gusts do not explain it (tested the same day, at most 0.1 kn). Left: the reference itself,
   and whether 9 kn 90° should be graded beside 12 kn. Earlier work, from before that and the hull table change: 12 kn at 90° makes 8.37 kn vs Binns 7.36 (+14 %) fully powered (54° apparent, full hike, 2° heel);
   race fleets at 12 ± 1 kn on 80–100° legs average 7.54 (top ten 8.07), so +11 % over the median. Ruled out: hiking
   moment, sail area, flatter boat, sailor aft, waves, Tank model, heel limit. The same +5 to +17 % is left at 18–20 kn
   once the hull is fixed (item 3). Suspect: the wing's drive at 50–80° apparent, fitted to ORC's 2013 "low lift" table
   (the 2023 table has 9–13 % more reaching lift); ORC shrinks span as the sail eases, the wing does not. Would settle it:
   a cat-rig sail measured at reaching angles.
   Data search 2026-12-19 (`docs/research/sail-reaching-data-search-2026-12-19.md`): no usable Laser data between 60 and 150°; Flay 1992 has 60°;
   the ORC span loss is explained by jib and hull sealing, so it has no evidence for a cat rig; our own static sail test is at or below the 2013 table
   at 60 to 120°, so check the sail at the speed test's operating point before changing it.
   Depowering sweep 2026-12-19 (12 kn, 90°, `-speedopt w=12,a=90,flat=F`): 8.37 kn at flat 1.00, 8.09 at 0.95, 7.73 at 0.90, 7.27 at 0.85 (measured 7.36). About 13 % less sail power matches; the sim boat heels only 2° fully hiked, so check the heeling and righting moments next.
   Heel check 2026-12-19: at 12 kn, 90° the sail's heeling moment (606 N·m about the CoM, side force 257 N) sits at the full-hike moment (783 N·m, Taylor 762 scaled), so heel and righting are consistent and not the cause; waves take only 0.22 kn (8.15 kn), leaving about 11 % of the gap open.
   Hull drag 2026-12-22: the hull tows 4 to 5 % light at 7 to 9 kn (friction on the smaller wet area at speed, a table made for 160 kg in fresh water). With the table
   moved to meet the tank (the default since that day) the leg makes 8.12 kn (+10 %), so about a quarter of the gap (`results-log.md`); the figures above are from before it.
3. **Hull above 9 kn** (2026-12-19: drag above the table now grows with the speed squared, default; 2 of 4 graded strong legs inside the
   limits fixed that morning, 20 kn 120° 14.93 → 12.07 kn, still +13 % over the fleet; dropping the thin-ship lift and moment as well gives 3 of 4 but
   wrecks the 20 kn 90° leg, so it is off; `CHANGELOG.md`). Earlier finding (2026-12-18 against ILCA 7 race legs, `results-log.md`): reaches +4 to +15 % over the
   fleet median at 18–20 kn; 20 kn 120° runs away (14.93 kn, +48 %). Mostly the drag above the tank's 9 kn, which follows
   Michell's nearly flat curve (speed squared instead: 14.93 → 12.07 kn), then the thin-ship lift (a third of the weight;
   off: −1.35 kn). The bow-down trim is a result. Also unchecked: with the drag-only table on, thin-ship sinkage suction
   stays on (−31 % of weight at Fn 0.54) though the tank's resistance includes sinkage. Needs Laser drag above 9 kn
   (tank or CFD) and a free-surface lift.
4. **Surfing and pumping**: Binns's 150° is 35 % above Day; sim waves give +11 %; race fleets average 7.7 kn downwind at
   15 kn and 9.2 at 18 kn. The sailor neither steers for waves nor pumps, so no downwind on-water figure can be graded.

## Tacking and hand sailing

Tack comparison 71.7 % (4/6, 2026-12-22: bow at 40°, ducking, footing 20°). Semb 3/5 (entry, mean speed and helm within),
Clark 1/1. The grade moves with the test sailor, so it grades the sailor too. The study gives no sheet angle.

5. **Exit and recovery**: exit 0.85 vs 0.92 of entry (2.15 vs 2.24 m/s); back to 80 % of entry after 8.5 s vs 7.6 s.
   Wind drag is the biggest loss over the tack (twice the hull's); the heel swing after the roll is not the loss and the
   test sailor's hiking does not explain the last −4 % (2026-12-18, `results-log.md`). Left: wind drag while sailing out,
   the sail while slow, or the study sailor's kinetics.
6. **Clark**: closed 2026-12-22. Settling 6.18 vs 5.75 ± 2.18 s, within; the turn alone (1.52 s) is not what he timed and is no
   longer graded (`evidence-ledger.md`).
7. **Strong wind by hand**: at 16 kn the sail's moment holds the boat in irons (backing, J / L, gets out); knockdowns in
   16 kn and more. The hand auto-sailor (H) roll-tacks since 2026-12-18, checked in two tacks in 7.9 kn only.

## Helm

8. **Weather helm** at 14 kn, 12° heel: 4.3° (General hull) vs a weak on-water 3.3° ± 1.1; before the tack comparison's
   tack (17.9 kn, bow 40°) 4.21° vs Semb's 3.30 ± 0.17. The Munk couple on top of the board's was tried 2026-12-19 and is
   NOT the cause: `-hullopt nosidelift` (hull side force and its couple off) left the tack comparison's helm at 4.21° and moved
   the bare hull's moment by 1 to 3 N·m (held-boat test, section B; its Munk column is 0 to -3 N·m of 25 to 105). The bare
   hull's yaw moment is mostly "rest": 24, 46, 70 N·m at 10, 20, 30° heel with no leeway (Day: 0), and 81 against Day's 26
   at 20° heel, 4° leeway. That is about 1.3 to 1.5° of rudder, the size of the 0.9° excess. Hypothesis, not tested: that
   heel-induced yaw comes from the per-face friction and wave-drag forces acting off-centre on the heeled hull. Next check:
   split "rest" by force (friction, wave, buoyancy) in the held-boat test. Results: `TestResults/archive/held_boat_*_2026-12-19.txt`.
9. **20–30° heel close-hauled**: the probe's boat rounds up and stalls with full rudder; would a sailor ease first?
10. **Low-speed helm** felt too strong (author, 2026-12-09); two foil fixes since, not judged by hand; no low-wind probe.
11. **Luffing with the sheet held** keeps the wing's side force, from the chosen 10–0° luffing range (0–15° and 0–20°
    tried with the old wind gradient: the tack grade fell).

## Hull and foils

12. **Thin-ship theory** (accepted limits, author 2026-12-17; ILCA and SMS use force tables; only a panel method would
    change it). Pitch ≈ 1.7 × tank (three Delft hulls bow up 1.7–2.1° early, ILCA ~1° early at 5–7 kn; likely root B/L
    0.22–0.25). Michell's hump early, +14 to +51 % on deeper hulls (`tools/panel_wave.py` better on six Delft hulls, worse
    on the ILCA). The slender-body planing lift dives the bow (off). Hold-out hulls for any change: 3, 23, 27, 39.
13. **Delft keel heeled**: side force 1.03 / 0.93 / 1.05 of the tank's at 10 / 20 / 30° since 2026-12-22 (16–21 % high before; upright 1.00), with a speed trend left (20°: high at 3 m/s, low at 4.5); its centre 0.56 m off (upright too far forward, likely
    the hull Munk couple on top of the keel's, but item 8's test shows that couple is tiny, so look elsewhere; heeled 0.1–0.35 m aft). No bare-hull heeled tank run to split hull from keel.
    **Cause of the side force found 2026-12-22** (`results-log.md`): the slope with leeway is right, a constant part is not: the CFD heel side force on the hull (likely counted twice)
    and the missing zero-lift leeway of a heeled hull. Computed, both together give 1.03 / 0.93 / 1.05, confirmed in the sim the same day (40.1 → 66.7 %).
    On for the SMS and the Delft hull by the author's choice; the ILCA has neither and was not tried.
14. **Upright foil drag** 20–30 % low: no thickness form factor, wave or interference drag.

## SMS (the sailing Delft Sysser 1)

15. **No crew weight or reefing**; in free sail the helm eases the sheet in a breeze.
16. **Dinghy-sized limits** cut or starve bigger boats (found in `SailCloth.maxBoatForce` and `Windage`'s mast sizes); the
    75 m² sail misbehaved before the 2026-12-16 rebuild (heavy helm, broad legs sailed high), not rechecked since.
- **The turning test is sensitive to its start** (2026-12-22). It repeats exactly since the start height was fixed (`results-log.md`), but starting heights off by the
  height of a dying wave gave 5.2 to 6.9 s to turn 90° at 24° of rudder, and the boat is not quite steady after the settling time (6.80 to 6.95 kn before the rudder). Read small
  changes in the 16° and 24° cases with care; averaging a few starts would show the spread. Not done.

## Offline CFD (OpenFOAM) and the GPU solver

17. **OpenFOAM**: ILCA 6 kn pressure drag 74–79 N (tank residuary 72.5) but vertical force 11–27 % under the weight,
    grid convergence unknown (`openfoam-method.md` §5); Delft Sysser 1 at 10 m: −15 to +11 % at Fn 0.3–0.6, 223 N too
    high at Fn 0.2.
18. **GPU solver** (`gpu-flow.md`, developed on the author's wish, feeds nothing): free ILCA sinks 21–23 mm and trims
    3.6° bow up vs tank 5 mm and 1.86° (stern lacks lift); no balance point above 6 kn.

## Waves, shallows, visuals

19. **Waves**: speed swings at Height Scale 1; wave motions unvalidated.
20. **Shallow water**: only the wave height follows the depth (Hs ≤ 0.6 h, 2026-12-22, `seabed.md`; not yet sailed); no
    shoaling, slowing or refraction (removed 2026-12-09), no shelter from land upwind; hull
    wave-making and foils assume deep water.
21. **Wake and spray** (picture only): foam map 0.625 m per texel; spray rates, jet speed and angle compared with
    nothing; bow heap and calm zone sized by eye. Not looked at: waves at speed, SMS, planing, several boats.

## Assumptions

- **Weak references** (reviewed 2026-12-22, `evidence-ledger.md`): 13 of the ILCA's 108 derivative checks are now shown, not graded. Nothing strong and untouched is left to test the ILCA against: a new measurement would be worth more than another check.

22. **Chosen, not measured**: heel limit 8° and hiking gains (whether a sailor approaches a tack stiff or gentle is
    unknown); roll tack's 10° windward limit and gains; foil dynamic stall cap (2 × peak lift); sail luffing range and
    0.3 s refill; plate force below 30° attack (tunnel covers 30° up only); SMS mast drag behind the sail; grounding
    stiffness and friction; sailor's seat, trim-at-rest target, damping ratios, mast bend load. Heel lowers only
    friction, so its stiffness gain is an upper bound.

## Shortened 2026-12-18

- **Fixed**: depowering stuck at a 0° heel limit (`-speedopt heel` now at least 1°); the Delft full-size tow report
  called itself independent with a hull table corrected to the same tank (now says so).
- **Dropped, not problems**: wind drag share (follows Day; stated above the speed list); Sailor Reaction off (a switch,
  `CLAUDE.md`); downwind sail yaw (the tunnel's own yaw disagrees with its roll and pitch, not a target); the study's
  missing sheet angle (a data limit, stated above the tacking list); white band behind the stern (not seen since the
  splash foam was scaled); per-leg logging (a tooling wish).
- **Merged**: sinkage into 3; ORC table into 2; exit and recovery into 5; irons, knockdowns and the hand auto-tack into
  7; the luffing range into 11; pitch, hump and planing lift into 12; keel side force and its centre into 13; the old
  75 m² sail into 16; the two OpenFOAM items into 17; depth items into 20; wake items into 21; every chosen value into 22.
