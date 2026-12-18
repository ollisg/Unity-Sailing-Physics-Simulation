# Open questions

This file lists what is not yet understood or not yet checked, with what is known so far.
- It was moved here from `CLAUDE.md` on 2026-12-08.
- It was reorganised on 2026-12-18: answered questions were removed, the numbers updated to the latest runs, and new questions added.
- The findings behind each item are in [`results-log.md`](results-log.md); model changes are in [`../CHANGELOG.md`](../CHANGELOG.md).
- What each check proves is in [`evidence-ledger.md`](evidence-ledger.md).

**Answered and removed on 2026-12-18 (kept here as a record):**
- *The 12 kn 120° reach (−22 % against Binns).* The reference was sailed in surfing conditions, so flat water cannot reach it. The check is ungraded (`results-log.md` 2026-12-18).
- *The 0.3 m forward seat in 6 kn.* The 6 kn leg is now −2 %, within its limit.
- *The SMS sail force ceiling and raised keel.* Both were fixed on 2026-12-16.
- *Old grade numbers for the tack test.* These were from before the 5 % rule and can't be compared with today's grades.
- *The sideways slide in the tack.* The test sailor now roll-tacks (see Tacking).

## Speed (ILCA 7)

The latest graded run is 2026-12-18, headless, flat water. In the speed test, 8 of 12 checks are within 5 %.

**Against Day.** Upwind the legs are 6 kn −2 %, 9 kn −1 %, 12 kn −7 % and 15 kn +1 %. Downwind (150°) they are −2 to −3 %. 15 kn dead downwind (added 2026-12-18, limit fixed before the first run): −4.4 %, within. Still nothing graded above 15 kn, and no planing leg is graded.

- **12 kn upwind** is the only leg outside its limit against Day. It is also −8 % against Binns. What has been tried (2026-12-17, `results-log.md`):
  - the Tank hull model closes a third of the gap;
  - waves do not close it;
  - a 10° or 12° heel limit does not close it;
  - scaling the sail's plate force does not close it.
  
  The gap is about the size of the chain's accumulated uncertainty: sail law, mast bend, hull drag and the test sailor. Two things are left:
  - the General hull's extra drag at the hump. The offline balance of 2026-12-10 showed +11 to 16 % over the tank while sailing upwind;
  - the 8° heel limit, which is chosen, not measured.
- **12 kn reach at 90°: 8.37 kn against Binns's 7.36 kn (+14 %)** (2026-12-18).
  - The leg is fully powered: 54° apparent wind, full hike, 2° of heel.
  - Ruled out:
    - The hiking moment: 782 N·m against 762 N·m measured.
    - The sail area: 8.35 m², and Day uses 8.31 m².
    - A flatter boat: a 1° heel limit gives 8.06 kn.
    - The sailor 0.45 m aft: +0.04 kn.
    - Waves, the Tank model and the heel limit (2026-12-17).
  - Two causes are left:
    1. **The wing's drive at 50 to 60° apparent wind.** It was fitted to the ORC table, and no data for a single-sail rig at reaching angles exist to check it. About −10 % drive would close the gap. ORC shrinks the sail's effective span as the sail is eased; the wing does not.
    2. **Binns's point.** It comes from one faired curve sailed in waves, with no method given.
  - Possible tests:
    - a cat-rig sail measured at reaching angles (wind tunnel or full scale);
    - a second documented Laser speed at 90°.
- **Which ORC table should the wing follow?** It was fitted to the 2013 "low lift" main table. The 2023 table (last changed 2016) has 9 to 13 % more lift on a reach. That would make 90° faster still and 120° about 2 % faster.
- **The wind's height** (new 2026-12-18).
  - The sim's wind is the same at every height, by the author's choice of 2026-12-05.
  - The references give the wind at 10 m (Semb, the tack study) or don't say at what height (Binns, Day).
  - In 2026-12-03's log profile the sail saw 88 % of the 10 m speed, which is 77 % of the force.
  - The legs most affected are the fully powered ones (the reaches, light wind upwind). The heel-limited upwind legs are affected least.
  - This bears on the 90° gap and on the strong-wind doubt below. It has not been separated.
- **Surfing and pumping are not modelled.**
  - In Binns's data, 150° is 35 % above Day's flat-water prediction. In the sim's waves, 150° gains only 11 %.
  - The test sailor neither steers for waves nor pumps. ILCA allows one pump per wave to start surfing (Rule 42), not free pumping.
  - So no downwind or broad-reach on-water figure can be graded until there is a wave-riding sailor.
- **The author doubts the speeds in 14 kn of wind and more** (10 kn and more of boat speed). The cause has not been separated.
  - Latest speeds: 15 kn at 90° gives 9.03 kn; 15 kn at 120° gives 8.59 kn; 18 kn at 120° gives 11.62 kn.
  - On 2026-12-10 the planing legs trimmed the bow only −0.5 to 1.0° up, against the tank's 2.9 to 3.2° at 8 to 9 kn.
  - Planing lift and the sail's bow-down moment were the suspects then. They have not been rechecked since the hull force table.
- **Possible double count of sinkage** (new 2026-12-18, from the code audit).
  - With the drag-only hull force table on, the thin-ship sinkage suction stays on. At Froude 0.54 (the 120° leg) it is −31 % of the weight.
  - The tank's resistance already includes the hull's sinkage.
  - The Tank hull model moves the 120° leg by only 0.04 kn, so the effect looks small. Not checked.
- **Wind drag** on hull, mast and sailor is a third to half of the sail's drive upwind.
  - It follows Day's own method, so on its own it is not the gap to Day.
  - The hull topsides are half of it.
  - Cross flow and Day's blend bracket the hull's share (+0.16 kn at 9 kn, +0.45 kn at 15 kn).

## Test sailor

- **Not logged per leg** (new 2026-12-18): the sail's angle of attack, the plate's share of the sail force, foil drag and hull friction. The 2026-12-18 force balances had to recompute them offline.
- **Depowering below its limit** (new 2026-12-18). The depowering effort only winds back when the heel falls below the limit. So with a limit of 0° (`-speedopt heel=0`) it never winds back, and every leg ends fully flattened and twisted. Use a limit of 1° or more.
- **The heel limit (8°) and the hiking gains are chosen.** Which approach state a real sailor is closer to before a tack, stiff (2.4° of heel, 4.1 kn) or gentle (flat, 3.5 kn), is not known.

## Tacking

The latest tack comparison is 53.0 % (3/7, 2026-12-18, with the roll tack):
- Semb: 3/5 (the mean speed, the time to 80 % and the helm are within);
- Clark settling time: 0/1;
- tack turn: 0/1.

The grade moves with the test sailor's gains, sail trim and technique, so it grades the test sailor too.

- **Answered 2026-12-18: the sideways slide after head to wind.** The sailor came in early, crossed slowly and sheeted in at 1 kn, which stalled the board. The roll tack fixes it: the track turns 59 to 90° (study 80°).
- **Entry speed is 15 % low** (2.07 against 2.43 m/s). It is set before the tack, so it is the same question as 12 kn upwind being slow in the speed test. The tack is sailed in 17.9 kn with the sail flat 0.60.
- **Exit speed is still 9 % low** (0.84 against 0.92 of entry).
- **Clark's settling time is now 4.98 s against 5.75 s**, outside the 5 % rule. With the roll tack the boat settles sooner than Clark's sailors did; his measure includes the rudder coming back.
- **The roll is chosen, not measured:** the 10° windward roll limit and the flatten gain. The boat rolls up to 33° to the new leeward side mid-turn. No roll angle or rate from a real Laser tack is in the repo to check this against.
- **Wind drag** and the centreboard each cost about 1 kn up to head to wind.
- **The hand-sailing auto-sailor** (H) roll-tacks since 2026-12-18. It was checked in two hand tacks in 7.9 kn only, not in a breeze.
- **Dynamic stall on the foils:** its cap of 2 × peak lift is assumed. No dinghy data check it.
- **The test's conditions.** The study gives neither the wind's height nor the sheet angle, so which conditions match its day is not known.
- **Hand tacks at 16 kn can stick in irons.** What holds the boat at head to wind is the sail's moment. Backing the sail (J / L) gets out.

## Helm

- **Weather helm at 14 kn and 12° of heel** is 4.3° with the General hull, against a weak on-water 3.3° ± 1.1.
  - The sweep range (1.3 to 4.6°, Tank model, 2026-12-04) has not been repeated.
  - Possible cause, untried: the bare hull's Munk couple is added in full on top of the board's, where the board should shed most of it. The same is suspected for the Delft keel's side-force centre (below).
- **Heeled hard close-hauled** (20° and 30° of heel at 45°), the helm probe's boat rounds up and stalls with full rudder. Whether a real sailor would ease the sheet first is not separated.
- **The wing keeps its side force as the boat heads up with the sheet held.** This follows from the chosen luffing range (10 to 0° of attack).
- **Low-speed helm felt too strong** (author, 2026-12-09).
  - Two foil fixes since then.
  - It has not been judged by hand since.
  - No low-wind helm probe exists.
- **Downwind, the sail's yaw moment is 2 to 4 times the tunnel's.** The tunnel's yaw moment disagrees with its own roll and pitch moments, so it is not a target.

## Sail

- **Luffing range:** 0 to 15° and 0 to 20° were tried (with the old wind gradient); the tack comparison fell.
- **Sailor Reaction** (the momentum of the moving sailor) is off. With it on, speed holds but the tack comparison falls.
- **The plate below 30° of attack is an extrapolation.** The tunnel's smallest angle is 30°, and it covers only apparent wind 150 to 190°. Wherever the separated-flow plate acts on a reach, the plate is extrapolated.

## General hull model (thin-ship theory)

These are accepted as limits of the model (author, 2026-12-17).
- The ILCA and SMS take their hull forces from measured or CFD tables, not from this part.
- Only a panel method would change them. That is a large piece of work and not planned.
- Hulls 3, 23, 27 and 39 are an unseen hold-out for any such change. Hulls 24, 26, 28 and 33 have been looked at, so they are not.

- **Pitch:** about 1.7 times the tank's moment.
  - On Delft hulls 26, 24 and 28 the bow comes up 1.7 to 2.1° too early (Fn 0.45 to 0.75), and the trim overshoots.
  - On the ILCA the bow comes up about 1° early at 5 to 7 kn.
  - The likely root: beam over length is 0.22 to 0.25, and thin-ship theory assumes much less.
  - Trim Feedback and Dry Transom make it worse.
- **Wave drag:** Michell's hump is early, and +14 to +51 % on the deeper hulls. Heeled 20°: +19 to +65 %.
  - The overshoot grows as B/T falls.
  - Side sources, a weaker stern wave and a faster depth decay don't fix its shape.
  - `tools/panel_wave.py` (offline): better on six Delft hulls (error 0.14 against Michell's 0.46). Worse on the ILCA, and unusable planing.
- **Planing lift:** the slender-body vertical term dives the bow. It needs a free-surface version.
- **Not done:** keel-and-rudder runs on the four series hulls.

## Keel, board and side force (Delft Sysser 1, SMS)

- **Heeled side force is 16 to 21 % high** (2026-12-17).
  - Upright it is right (1.00 since the hull's net side force was set to 0).
  - The tank loses 10 to 38 % of side force with heel; the sim loses 5 to 27 %.
  - Ruled out: the hull's slender-body side lift.
  - The tank has no bare-hull heeled run to split hull from keel.
- **Centre of the side force:** 0.56 m mean difference.
  - Upright it is too far forward, likely the bare hull's Munk couple added on top of the keel's.
  - Heeled it is 0.1 to 0.35 m aft.
- **Upright foil drag is 20 to 30 % low.** There is no thickness form factor, wave drag or interference drag.

## SMS (the sailing Delft Sysser 1)

- **No crew weight and no reefing.** In free sail the sheet is the helm's to ease in a breeze.
- **Mast drag:** behind the sail it uses the bare mast's drag coefficient. That is assumed; there are no tunnel data for this rig.
- **Report wording:** `DsyhsTowTest`'s full-size bare-hull report should not call itself independent. The hull force table it uses is corrected to the same tank data.
- **The 75 m² sail** (seen 2026-12-14, before the SMS rebuild of 2026-12-16; not rechecked since):
  - heavy weather helm;
  - on flat water the 120 and 150° legs sailed at 93 and 85°, and 45° in 15 kn failed;
  - the boat once blew up about 20 s after a turning test (cause not found).
- **Force ceilings and sizes meant for the dinghy** can cut or starve a bigger boat. Found twice so far, in `SailCloth.maxBoatForce` and in `Windage`'s mast sizes.

## Offline CFD (OpenFOAM) and the GPU solver

**OpenFOAM, ILCA at 6 kn:**
- Pressure drag is 74 to 79 N on 31k to 59k cells (tank residuary 72.5 N).
- The vertical force is 11 to 27 % under the weight (unexplained).
- The fine grids stopped too early, so grid convergence is unknown (`openfoam-method.md` §5).

**OpenFOAM, Delft Sysser 1 at 10 m:**
- Pressure drag −15 to +11 % against the tank at Froude 0.3 to 0.6.
- At Froude 0.2 the drag is 223 N too high (cause not found).

**GPU solver** (`docs/gpu-flow.md`): the author wants it developed. It feeds nothing in the sim.
- The free ILCA sinks 21 to 23 mm and trims 3.6° bow up, against the tank's 5 mm and 1.86°. The stern lacks lift.
- Above 6 kn there is no balance point.

## Strong wind and waves

- **Knockdowns** in 16 kn and more, and tacking by hand there.
- **Large speed swings in waves** (wave Height Scale = 1). Motions in waves are unvalidated.

## Shallow water (`seabed.md`)

- **The waves ignore the depth.** Shoaling, breaking and refraction were removed on 2026-12-09: they drew odd waves running back off the shore, cause not found.
- **The hull's wave-making and the foils assume deep water.**
- **Grounding stiffness and friction are chosen, not measured.**

## Visual wake and spray (picture only)

- **A solid white band behind the stern** was seen on 2026-12-17 and not traced to one emitter. It stayed with the wake and contact foam at 0, so it came from the splash or spray foam. It was not seen again after the splash foam was scaled.
- **The foam and wave map is coarse:** 0.625 m per texel, so a 5 kn hull wave gets about 6 texels. The GPU cost of a finer map has not been measured.
- **Spray rates, jet speed and angle** are not compared with anything. Spray in waves at speed has not been looked at.
- **The bow heap and calm zone are sized by eye.**
  - They are blunter than the dinghy's bow and don't follow heel.
  - The contact line stays at the resting waterline.
  - Not looked at: SMS, planing, several boats close together, the Scene view.

## Assumed and not checked

- **Heel and speed:** the hull's heel stiffness changes with speed. Heel lowers friction only, so its gain is an upper bound.
- **Chosen values:** the sailor's seat, the trim-at-rest target, damping ratios, the sail's refill time (0.3 s) and the mast bend load.
