# Open questions

What is not yet understood or checked. Findings: [`results-log.md`](results-log.md); model changes:
[`../CHANGELOG.md`](../CHANGELOG.md); what each check proves: [`evidence-ledger.md`](evidence-ledger.md).
Moved from `CLAUDE.md` 2026-12-08; reorganised 2026-12-18 (answered items dropped: 120° reach now ungraded, 6 kn
forward seat within, SMS force ceiling and keel fixed, old tack grades, tack slide fixed by the roll tack).

## List

**Speed**
1. 12 kn upwind too slow (−7 %)
2. 12 kn reach too fast (+14 %)
3. Which ORC sail table
4. No surfing or pumping
5. Reaches run away above 16 kn
6. Sinkage maybe counted twice
7. Wind drag share unsure

**Test sailor**
8. Sail and drag values not logged
9. Depowering stuck at 0° heel
10. Heel limit and hiking chosen

**Tacking**
11. Exit speed low (−12 %)
12. Slow recovery after the tack
13. Settles too fast (Clark)
14. Roll amount unmeasured
15. Hand auto-tack checked lightly
16. Foil dynamic stall assumed
17. Tack conditions unknown
18. Hand tacks stick in irons

**Helm**
19. Weather helm too strong
20. Hard-heeled round-up
21. Sail keeps side force luffing
22. Low-speed helm too strong
23. Downwind sail yaw large

**Sail**
24. Luffing range chosen
25. Sailor reaction off
26. Plate extrapolated below 30°

**General hull model** (accepted limits)
27. Pitch moment too big
28. Wave drag hump too big
29. Planing lift dives bow

**Keel and side force (Delft, SMS)**
30. Heeled side force high
31. Side force centre off
32. Foil drag low

**SMS**
33. No crew weight or reefing
34. Mast drag assumed
35. Tow report wording
36. Big sail misbehaves (old)
37. Dinghy-sized limits in code

**Offline CFD and GPU**
38. OpenFOAM ILCA lift short
39. OpenFOAM Delft drag off at Fn 0.2
40. GPU hull sinks, no balance

**Waves, shallows, visuals, assumptions**
41. Knockdowns in strong wind
42. Speed swings in waves
43. Waves ignore depth
44. Deep-water hull and foils
45. Grounding values chosen
46. White band behind stern
47. Foam map coarse
48. Spray unchecked
49. Bow heap by eye
50. Heel-speed stiffness, chosen constants

## Speed (ILCA 7)

Latest graded run 2026-12-18, headless, flat water: 9 of 13 within 5 %. Against Day: upwind 6 kn −2 %, 9 kn −1 %,
12 kn −7 %, 15 kn +1 %; 150° −2 to −3 %; 15 kn dead downwind −4.4 % (untouched). Nothing graded above 15 kn or planing.

1. **12 kn upwind** (−7 % Day, −8 % Binns). Tank hull closes a third; waves, a 10–12° heel limit and scaling the plate
   force do not (2026-12-17). Gap ≈ the chain's uncertainty. Left: General hull's hump drag (+11–16 % over tank
   upwind, 2026-12-10) and the chosen 8° heel limit.
2. **12 kn reach at 90°**: 8.37 kn vs Binns 7.36 kn (+14 %), fully powered (54° apparent, full hike, 2° heel). Ruled
   out: hiking moment (782 vs 762 N·m), sail area, flatter boat (1° limit: 8.06 kn), sailor aft (+0.04 kn), waves, Tank
   model, heel limit. Left: the wing's drive at 50–60° apparent (fitted to ORC, unchecked; −10 % would close it; ORC
   shrinks span as the sail eases, the wing does not), or Binns's point (one faired curve in waves). Would settle it:
   a cat-rig sail measured at reaching angles. Race tracking (2026-12-18, `results-log.md`) backs Binns: ILCA 7 fleets at
   12 ± 1 kn on 80–100° legs average 7.54 kn (top ten 8.07), so the sim is +11 % over the median.
3. **ORC table**: wing fits the 2013 "low lift" table; the 2023 one has 9–13 % more reaching lift (90° faster still,
   120° +2 %).
4. **Surfing and pumping**: Binns's 150° is 35 % above Day; sim waves give +11 %. The sailor neither steers for waves nor
   pumps (Rule 42 allows one pump per wave; free pumping is often allowed in a breeze). Race fleets average 7.7 kn on
   downwind legs at 15 kn and 9.2 kn at 18 kn. No downwind on-water figure can be graded until the sailor does both.
5. **Reaches too fast in strong wind** (author's doubt since 2026-12-04, confirmed and split 2026-12-18, `results-log.md`):
   against ILCA 7 race legs the reaches are +4 to +15 % over the fleet median at 18–20 kn; 20 kn 120° runs away (14.93 kn,
   +48 %). Split by switches: mostly the hull above the tank's 9 kn, where the drag follows Michell's nearly flat curve
   (growing it with speed squared: 14.93 → 12.07 kn), then the thin-ship lift (a third of the weight; off: −1.35 kn). The
   bow-down trim is a result, not a cause; the sail's plate force is not it. Both hull fixes leave +5 to +17 %, the same
   excess as item 2: the wing's drive at 55–80° apparent. Needs Laser drag above 9 kn (tank or CFD) and a free-surface lift.
6. **Sinkage double count** (code audit 2026-12-18): with the drag-only hull table on, thin-ship sinkage suction stays
   on (−31 % of weight at Fn 0.54); the tank's resistance already includes sinkage. Tank model moves 120° by 0.04 kn, so
   likely small. Not checked.
7. **Wind drag** (hull, mast, sailor) is a third to half of upwind sail drive; follows Day, so not the gap to Day. Hull
   topsides are half; cross flow vs Day's blend brackets it (+0.16 kn at 9 kn, +0.45 kn at 15 kn).

## Test sailor

8. **Not logged per leg**: sail angle of attack, plate share, foil drag, hull friction (recomputed offline 2026-12-18).
9. **Depowering at a 0° limit** never winds back (`-speedopt heel=0` ends fully flat and twisted); use ≥ 1°.
10. **Heel limit (8°) and hiking gains are chosen.** Whether a real sailor approaches a tack stiff (2.4°, 4.1 kn) or
    gentle (flat, 3.5 kn) is unknown.

## Tacking

Tack comparison 46.6 % (2/7, 2026-12-18: footing 20° and ducking; bow at 40° since that day: the entry speed is within and the course change
84° against the study's 80 ± 7; 53.0 % with the old 35° bow, whose slow entry the other checks had been iterated against).
Semb 2/5 (entry and mean speed within), Clark 0/2. The grade moves with the test sailor, so it grades the sailor too.

11. **Exit speed** 0.85 vs 0.92 of entry (2.15 vs 2.24 m/s, footing 20° and ducking since 2026-12-18). Wind drag is the
    biggest loss over the tack (twice the hull's); after the roll the slow boat swings 11° to windward then 12.6° to
    leeward and eases the sheet at the heel limit, but removing that swing gains nothing (2026-12-18, `results-log.md`).
    The last −4 % is not in the sailor's hiking: wind drag, the sail while slow, or the study sailor's kinetics.
12. **Recovery**: back to 80 % of entry after 8.5 s vs 7.6 s.
13. **Clark settling** 6.14 vs 5.75 s with footing 20° (4.54 before; tack duration 1.52 s): the roll tack settles sooner; his measure includes the rudder coming back.
14. **Roll chosen**: 10° windward limit and flatten gain; rolls to 33° leeward mid-turn. No real roll data in the repo.
15. **Hand auto-sailor (H)** roll-tacks since 2026-12-18; checked in two tacks in 7.9 kn only. Wind drag and board each
    cost ~1 kn up to head to wind.
16. **Foil dynamic stall** cap (2 × peak lift) assumed, no dinghy data.
17. **Conditions**: the study gives no sheet angle.
18. **Irons at 16 kn** by hand: the sail's moment holds the boat; backing (J / L) gets out.

## Helm

19. **Weather helm** at 14 kn, 12° heel: 4.3° (General hull) vs a weak on-water 3.3° ± 1.1; before the tack comparison's
    tack (17.9 kn, bow 40°) 4.21° vs Semb's 3.30 ± 0.17. The 2026-12-04 sweep
    (1.3–4.6°, Tank) not repeated. Untried cause: the bare hull's Munk couple added in full on top of the board's
    (also suspected for the Delft keel, item 31).
20. **20–30° heel close-hauled**: the probe's boat rounds up and stalls with full rudder; would a sailor ease first?
21. **Luffing with sheet held** keeps the wing's side force (from the chosen 10–0° luffing range).
22. **Low-speed helm** felt too strong (author, 2026-12-09); two foil fixes since, not judged by hand; no low-wind probe.
23. **Downwind sail yaw** 2–4 × the tunnel's, but the tunnel's yaw disagrees with its own roll and pitch: not a target.

## Sail

24. **Luffing range**: 0–15° and 0–20° tried (old wind gradient); the tack grade fell.
25. **Sailor Reaction** off: speed holds with it on, the tack grade falls.
26. **Plate below 30° attack** is extrapolated: the tunnel covers 30° up and apparent wind 150–190° only.

## General hull model (thin-ship theory)

Accepted limits (author, 2026-12-17): ILCA and SMS use force tables; only a panel method would change this (large, not
planned). Hold-out hulls for any change: 3, 23, 27, 39 (24, 26, 28, 33 have been looked at). Not done: keel-and-rudder
runs on the four series hulls.

27. **Pitch** ≈ 1.7 × tank: Delft 26, 24, 28 bow up 1.7–2.1° early (Fn 0.45–0.75) and overshoot; ILCA ~1° early at
    5–7 kn. Likely root: B/L 0.22–0.25. Trim Feedback and Dry Transom make it worse.
28. **Wave drag**: Michell's hump early, +14 to +51 % on deeper hulls (heeled 20°: +19 to +65 %), growing as B/T falls.
    Side sources, weaker stern wave, faster depth decay don't fix it. `tools/panel_wave.py` (offline): better on six
    Delft hulls (error 0.14 vs 0.46), worse on the ILCA, unusable planing.
29. **Planing lift**: the slender-body vertical term dives the bow; needs a free-surface version.

## Keel, board and side force (Delft Sysser 1, SMS)

30. **Heeled side force** 16–21 % high (2026-12-17); upright 1.00. Tank loses 10–38 % with heel, sim 5–27 %. Hull
    slender-body lift ruled out; no bare-hull heeled tank run to split hull from keel.
31. **Side force centre** 0.56 m mean error: upright too far forward (likely the hull Munk couple on top of the keel's),
    heeled 0.1–0.35 m aft.
32. **Upright foil drag** 20–30 % low: no thickness form factor, wave or interference drag.

## SMS (the sailing Delft Sysser 1)

33. **No crew weight or reefing**; in free sail the helm eases the sheet in a breeze.
34. **Mast drag** behind the sail uses the bare mast's coefficient (assumed; no tunnel data).
35. **`DsyhsTowTest`'s full-size report** should not call itself independent: its hull table is corrected to the same tank.
36. **75 m² sail** (2026-12-14, before the 2026-12-16 rebuild, not rechecked): heavy weather helm; flat-water 120 and
    150° legs sailed at 93 and 85°; 45° in 15 kn failed; once blew up ~20 s after a turning test.
37. **Dinghy-sized limits** cut or starve bigger boats: found in `SailCloth.maxBoatForce` and `Windage`'s mast sizes.

## Offline CFD (OpenFOAM) and the GPU solver

38. **OpenFOAM ILCA 6 kn**: pressure drag 74–79 N on 31k–59k cells (tank residuary 72.5 N); vertical force 11–27 %
    under the weight (unexplained); fine grids stopped early, so grid convergence unknown (`openfoam-method.md` §5).
39. **OpenFOAM Delft Sysser 1, 10 m**: pressure drag −15 to +11 % at Fn 0.3–0.6; at Fn 0.2, 223 N too high (unknown).
40. **GPU solver** (`gpu-flow.md`, developed on the author's wish, feeds nothing): free ILCA sinks 21–23 mm and trims
    3.6° bow up vs tank 5 mm and 1.86° (stern lacks lift); no balance point above 6 kn.

## Strong wind, waves, shallows

41. **Knockdowns** in 16 kn+, and tacking by hand there.
42. **Speed swings in waves** (Height Scale 1); wave motions unvalidated.
43. **Waves ignore depth** (`seabed.md`): shoaling, breaking, refraction removed 2026-12-09 (odd waves running off shore).
44. **Hull wave-making and foils** assume deep water.
45. **Grounding** stiffness and friction chosen.

## Visual wake and spray (picture only)

46. **White band behind the stern** (2026-12-17) from splash or spray foam; not seen since the splash foam was scaled.
47. **Foam and wave map** 0.625 m per texel (~6 texels on a 5 kn hull wave); cost of a finer map not measured.
48. **Spray** rates, jet speed and angle compared with nothing; not looked at in waves at speed.
49. **Bow heap and calm zone** sized by eye: blunter than the bow, ignore heel, contact line at the resting waterline.
    Not looked at: SMS, planing, several boats, the Scene view.

## Assumed and not checked

50. **Heel stiffness** changes with speed; heel lowers friction only, so its gain is an upper bound. **Chosen values**:
    sailor's seat, trim-at-rest target, damping ratios, sail refill time (0.3 s), mast bend load.
