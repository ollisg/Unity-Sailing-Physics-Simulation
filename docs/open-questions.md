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
4. Wind height ignored
5. No surfing or pumping
6. Strong-wind speeds doubted
7. Sinkage maybe counted twice
8. Wind drag share unsure

**Test sailor**
9. Sail and drag values not logged
10. Depowering stuck at 0° heel
11. Heel limit and hiking chosen

**Tacking**
12. Entry speed low (−15 %)
13. Exit speed low (−9 %)
14. Settles too fast (Clark)
15. Roll amount unmeasured
16. Hand auto-tack checked lightly
17. Foil dynamic stall assumed
18. Tack conditions unknown
19. Hand tacks stick in irons

**Helm**
20. Weather helm too strong
21. Hard-heeled round-up
22. Sail keeps side force luffing
23. Low-speed helm too strong
24. Downwind sail yaw large

**Sail**
25. Luffing range chosen
26. Sailor reaction off
27. Plate extrapolated below 30°

**General hull model** (accepted limits)
28. Pitch moment too big
29. Wave drag hump too big
30. Planing lift dives bow

**Keel and side force (Delft, SMS)**
31. Heeled side force high
32. Side force centre off
33. Foil drag low

**SMS**
34. No crew weight or reefing
35. Mast drag assumed
36. Tow report wording
37. Big sail misbehaves (old)
38. Dinghy-sized limits in code

**Offline CFD and GPU**
39. OpenFOAM ILCA lift short
40. OpenFOAM Delft drag off at Fn 0.2
41. GPU hull sinks, no balance

**Waves, shallows, visuals, assumptions**
42. Knockdowns in strong wind
43. Speed swings in waves
44. Waves ignore depth
45. Deep-water hull and foils
46. Grounding values chosen
47. White band behind stern
48. Foam map coarse
49. Spray unchecked
50. Bow heap by eye
51. Heel-speed stiffness, chosen constants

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
   a cat-rig sail measured at reaching angles, or a second Laser 90° speed.
3. **ORC table**: wing fits the 2013 "low lift" table; the 2023 one has 9–13 % more reaching lift (90° faster still,
   120° +2 %).
4. **Wind height**: the sim's wind is uniform (author, 2026-12-05); Semb and the tack study give 10 m, Binns and Day
   don't say. The 2026-12-03 log profile gave the sail 88 % of the 10 m speed (77 % force). Hits powered legs most;
   bears on items 2 and 6. Not separated.
5. **Surfing and pumping**: Binns's 150° is 35 % above Day; sim waves give +11 %. The sailor neither steers for waves nor
   pumps (Rule 42 allows one pump per wave). No downwind on-water figure can be graded until it does.
6. **14 kn+ wind** (10 kn+ boat speed) doubted by the author: 15 kn 90° 9.03 kn, 15 kn 120° 8.59 kn, 18 kn 120° 11.62 kn.
   2026-12-10 planing trim was −0.5 to 1.0° vs tank 2.9–3.2°; planing lift and the sail's bow-down moment suspected,
   not rechecked since the hull table.
7. **Sinkage double count** (code audit 2026-12-18): with the drag-only hull table on, thin-ship sinkage suction stays
   on (−31 % of weight at Fn 0.54); the tank's resistance already includes sinkage. Tank model moves 120° by 0.04 kn, so
   likely small. Not checked.
8. **Wind drag** (hull, mast, sailor) is a third to half of upwind sail drive; follows Day, so not the gap to Day. Hull
   topsides are half; cross flow vs Day's blend brackets it (+0.16 kn at 9 kn, +0.45 kn at 15 kn).

## Test sailor

9. **Not logged per leg**: sail angle of attack, plate share, foil drag, hull friction (recomputed offline 2026-12-18).
10. **Depowering at a 0° limit** never winds back (`-speedopt heel=0` ends fully flat and twisted); use ≥ 1°.
11. **Heel limit (8°) and hiking gains are chosen.** Whether a real sailor approaches a tack stiff (2.4°, 4.1 kn) or
    gentle (flat, 3.5 kn) is unknown.

## Tacking

Tack comparison 53.0 % (3/7, 2026-12-18, roll tack): Semb 3/5 (mean speed, time to 80 %, helm within), Clark 0/1,
tack turn 0/1. The grade moves with the test sailor, so it grades the sailor too. Track turns 59–90° (study 80°).

12. **Entry speed** 2.07 vs 2.43 m/s (−15 %): set before the tack, same question as item 1 (17.9 kn, flat 0.60).
13. **Exit speed** 0.84 vs 0.92 of entry (−9 %).
14. **Clark settling** 4.98 vs 5.75 s: the roll tack settles sooner; his measure includes the rudder coming back.
15. **Roll chosen**: 10° windward limit and flatten gain; rolls to 33° leeward mid-turn. No real roll data in the repo.
16. **Hand auto-sailor (H)** roll-tacks since 2026-12-18; checked in two tacks in 7.9 kn only. Wind drag and board each
    cost ~1 kn up to head to wind.
17. **Foil dynamic stall** cap (2 × peak lift) assumed, no dinghy data.
18. **Conditions**: the study gives neither wind height nor sheet angle.
19. **Irons at 16 kn** by hand: the sail's moment holds the boat; backing (J / L) gets out.

## Helm

20. **Weather helm** at 14 kn, 12° heel: 4.3° (General hull) vs a weak on-water 3.3° ± 1.1. The 2026-12-04 sweep
    (1.3–4.6°, Tank) not repeated. Untried cause: the bare hull's Munk couple added in full on top of the board's
    (also suspected for the Delft keel, item 32).
21. **20–30° heel close-hauled**: the probe's boat rounds up and stalls with full rudder; would a sailor ease first?
22. **Luffing with sheet held** keeps the wing's side force (from the chosen 10–0° luffing range).
23. **Low-speed helm** felt too strong (author, 2026-12-09); two foil fixes since, not judged by hand; no low-wind probe.
24. **Downwind sail yaw** 2–4 × the tunnel's, but the tunnel's yaw disagrees with its own roll and pitch: not a target.

## Sail

25. **Luffing range**: 0–15° and 0–20° tried (old wind gradient); the tack grade fell.
26. **Sailor Reaction** off: speed holds with it on, the tack grade falls.
27. **Plate below 30° attack** is extrapolated: the tunnel covers 30° up and apparent wind 150–190° only.

## General hull model (thin-ship theory)

Accepted limits (author, 2026-12-17): ILCA and SMS use force tables; only a panel method would change this (large, not
planned). Hold-out hulls for any change: 3, 23, 27, 39 (24, 26, 28, 33 have been looked at). Not done: keel-and-rudder
runs on the four series hulls.

28. **Pitch** ≈ 1.7 × tank: Delft 26, 24, 28 bow up 1.7–2.1° early (Fn 0.45–0.75) and overshoot; ILCA ~1° early at
    5–7 kn. Likely root: B/L 0.22–0.25. Trim Feedback and Dry Transom make it worse.
29. **Wave drag**: Michell's hump early, +14 to +51 % on deeper hulls (heeled 20°: +19 to +65 %), growing as B/T falls.
    Side sources, weaker stern wave, faster depth decay don't fix it. `tools/panel_wave.py` (offline): better on six
    Delft hulls (error 0.14 vs 0.46), worse on the ILCA, unusable planing.
30. **Planing lift**: the slender-body vertical term dives the bow; needs a free-surface version.

## Keel, board and side force (Delft Sysser 1, SMS)

31. **Heeled side force** 16–21 % high (2026-12-17); upright 1.00. Tank loses 10–38 % with heel, sim 5–27 %. Hull
    slender-body lift ruled out; no bare-hull heeled tank run to split hull from keel.
32. **Side force centre** 0.56 m mean error: upright too far forward (likely the hull Munk couple on top of the keel's),
    heeled 0.1–0.35 m aft.
33. **Upright foil drag** 20–30 % low: no thickness form factor, wave or interference drag.

## SMS (the sailing Delft Sysser 1)

34. **No crew weight or reefing**; in free sail the helm eases the sheet in a breeze.
35. **Mast drag** behind the sail uses the bare mast's coefficient (assumed; no tunnel data).
36. **`DsyhsTowTest`'s full-size report** should not call itself independent: its hull table is corrected to the same tank.
37. **75 m² sail** (2026-12-14, before the 2026-12-16 rebuild, not rechecked): heavy weather helm; flat-water 120 and
    150° legs sailed at 93 and 85°; 45° in 15 kn failed; once blew up ~20 s after a turning test.
38. **Dinghy-sized limits** cut or starve bigger boats: found in `SailCloth.maxBoatForce` and `Windage`'s mast sizes.

## Offline CFD (OpenFOAM) and the GPU solver

39. **OpenFOAM ILCA 6 kn**: pressure drag 74–79 N on 31k–59k cells (tank residuary 72.5 N); vertical force 11–27 %
    under the weight (unexplained); fine grids stopped early, so grid convergence unknown (`openfoam-method.md` §5).
40. **OpenFOAM Delft Sysser 1, 10 m**: pressure drag −15 to +11 % at Fn 0.3–0.6; at Fn 0.2, 223 N too high (unknown).
41. **GPU solver** (`gpu-flow.md`, developed on the author's wish, feeds nothing): free ILCA sinks 21–23 mm and trims
    3.6° bow up vs tank 5 mm and 1.86° (stern lacks lift); no balance point above 6 kn.

## Strong wind, waves, shallows

42. **Knockdowns** in 16 kn+, and tacking by hand there.
43. **Speed swings in waves** (Height Scale 1); wave motions unvalidated.
44. **Waves ignore depth** (`seabed.md`): shoaling, breaking, refraction removed 2026-12-09 (odd waves running off shore).
45. **Hull wave-making and foils** assume deep water.
46. **Grounding** stiffness and friction chosen.

## Visual wake and spray (picture only)

47. **White band behind the stern** (2026-12-17) from splash or spray foam; not seen since the splash foam was scaled.
48. **Foam and wave map** 0.625 m per texel (~6 texels on a 5 kn hull wave); cost of a finer map not measured.
49. **Spray** rates, jet speed and angle compared with nothing; not looked at in waves at speed.
50. **Bow heap and calm zone** sized by eye: blunter than the bow, ignore heel, contact line at the resting waterline.
    Not looked at: SMS, planing, several boats, the Scene view.

## Assumed and not checked

51. **Heel stiffness** changes with speed; heel lowers friction only, so its gain is an upper bound. **Chosen values**:
    sailor's seat, trim-at-rest target, damping ratios, sail refill time (0.3 s), mast bend load.
