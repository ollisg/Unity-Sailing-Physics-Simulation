# Open questions

What is not yet understood or not yet checked, with what is known so far. Moved here from `CLAUDE.md` on 2026-12-08.
Findings behind each item are in [`results-log.md`](results-log.md); model changes in [`../CHANGELOG.md`](../CHANGELOG.md).

## Speed against Day (2017)

- Every graded leg is still slower than Day's prediction, by 1 to 7 % since the sail force moved to its cloth area
  (2026-12-10: upwind 6 and 9 kn −3 %, 12 kn −7 %, 15 kn −1 %; downwind −3 to −4 %). Before: upwind 8 to 13 %.
- Left from the offline force balance (2026-12-10, `results-log.md`): the General hull drags 11 to 16 % more than the
  tank while sailing upwind (Michell's hump, no longer offset by trim as in the tow); with tank drag the balance reaches
  Day at 6 and 9 kn. 12 kn upwind is held by its heel (8.6°, flattened to 0.72), so the hull and the test sailor's 8°
  heel limit are what is left there. Downwind the ILCA tunnel gives 9 to 13 % less sail force than the ORC table Day
  used, on the same area.
- Wind drag on hull, mast and sailor is a third to half of the sail's drive upwind. It follows Day's own method, so it
  is not the gap to Day by itself. Hull topsides are half of it. Hull wind drag by cross flow (a diagnostic variant)
  gives +0.16 kn at 9 kn and +0.45 kn at 15 kn: the two laws bracket the hull's share.
- Reaching in 12 kn (2026-12-10): at 90° the sim is 12 % above the measured 7.35 kn, at 120° 22 % below the measured
  8.2 kn (the measurement had waves, which make reaches faster), and it is faster at 90° than at 120°. At 90° the sail
  is an attached wing (+18 % with the cloth area), at 120° mostly the tunnel's plate. Before the area change: 90° −2 %,
  120° −25 %. The sailor sitting aft gives +0.22 kn (2026-12-09), not the gap.
- Planing legs (15 and 18 kn of wind) reach 8.4 to 11.4 kn with the bow up −0.5 to 1.0° (2026-12-10; tank: 2.9 to 3.2°
  at 8 to 9 kn; 7.9 to 10.3 kn before the sail area change). Moving the test sailor 0.45 m aft (speed variant, 2026-12-09) raises it to 1.1 to 1.2° and changes the speed by
  less than 0.1 kn, so the seat is not the main cause; planing lift and the sail's bow-down moment are left.
- Sitting 0.3 m forward in 6 and 9 kn upwind makes the boat 0.05 and 0.10 kn slower (2026-12-09), so it does not
  explain the 6 kn gap (then −13 %, −3 % since the sail area change).
- The author doubts the speeds in 14 kn of wind and more (10 kn and more of boat speed); the cause is not separated.
  The sail area change made the 18 kn reach faster still (10.30 to 11.39 kn).

## The General hull on other hulls

- **Four dinghy-like hulls** (2026-12-17, `results-log.md`, graded 3 of 13 within limits chosen beforehand): bow up 1.7 to 2.1° too early on
  hulls 26, 24, 28 at Fn 0.45 to 0.75 (so it is the model, not the ILCA's reference), force +14 to +51 % at the hump on the deeper hulls,
  heeled 20° +19 to +65 %, within limits above Fn 0.76. **Accepted as a limit of the model (author, 2026-12-17):** the thin-ship pitch moment is
  about 1.7 times the tank's and the trim overshoots, probably because beam over length is 0.22 to 0.25 (thin-ship theory assumes much less);
  Trim Feedback and Dry Transom make it worse (`results-log.md`). The ILCA and SMS get their hull forces from measured tables, not from this part;
  the thesis says so. Only a panel method would change it (a large piece of work, not planned). Hulls 3, 23, 27, 39 are an unseen hold-out for
  any such change. Keel-and-rudder runs on these hulls are not done.
- DSYHS Sysser 1 towed (2026-12-10, `results-log.md`): Michell's wave-making 1.3 to 5 times the tank's residuary
  resistance, hump at Fn 0.35 to 0.45 instead of 0.45 to 0.55, bow up early, too little sinkage past the hump. The
  Laser shows the same (+11 to 16 % at its hump while sailing). Full size (10 m, 2026-12-10): the same, +18 to +175 %. Unchecked: the heeled 20° run, other series hulls,
  a remedy. Offline on six hulls (2026-12-10): the overshoot grows as B/T falls (deep hulls 2.3 to 4×, the shallow
  hull 26 and the Laser 1.0 to 1.6×); side sources, a weaker stern wave and a faster depth decay do not fix its shape.
- Offline panel method (`tools/panel_wave.py`, 2026-12-11, `results-log.md`): total-resistance error on six Delft hulls
  0.14 (level) against Michell's 0.46, and its sinkage and trim on Sysser 1 are near the tank's. On the ILCA it is worse
  than Michell (0.29 against 0.16) and blows up from 6 kn with sinkage and trim (shallow hull, submerged transom).
- Sysser 1 with keel and rudder (2026-12-11, `results-log.md`): upright side force right, heeled 20 to 24 % high
  (keel attack from heel and the early bow-up trim?); centre of the side force 0.2 m too far forward upright: most
  likely the bare hull's Munk couple added in full on top of the keel's, though the keel should shed most of it (theory, untried; does
  it also make the ILCA's weather helm 4.3° against 3.3°?); drag from leeway 2.4× (carry-over induced drag on the
  keel's own span); foil drag upright half the tank's appendage share (no thickness form factor, no wave or
  interference drag). Nothing changed yet.

## Tacking

- The graded tack (Semb et al. 2025) is slow after head to wind: the boat nearly stops, slides sideways with the board
  stalled, and changes course over the ground by 113° (study 80°; 133° with the shared gentle sailor, 2026-12-08). It is not a steering overshoot: the bow peaks
  4 to 5° past the new course.
- Wind drag and the centreboard each cost about 1 kn up to head to wind. With no wind drag in the turn the exit / entry
  ratio is 0.69 (0.50 with it; study 0.92). Momentum balances within 2 %.
- The study's sailor roll-tacks; the test sailor does not. A scripted roll tack was tried and not kept: the test
  sailor crosses too slowly.
- The tack grade swings by about 30 points with the test sailor's gains alone, so it grades the test sailor too
  (2026-12-08: 56.0 % with the stiff sailor before the turn, kept by the author's choice; 49.4 % with the gentle one).
  And with its sail trim: after the sail force moved to its cloth area (2026-12-10) the trim of before (flat 0.70)
  gave 64.0 % (overpowered after the turn), flat 0.60 79.0 % (kept, chosen after seeing it; 85.4 % before the change).
- From 0.5 kn at 25° off the wind the boat slides sideways (leeway 49°, board stalled) and needs 10.3 s to reach 80 %
  of its speed (7.1 s from 1 kn at 45°); with the shared gentle sailor 11.1 s and 8.7 s (2026-12-08). Luffing, foil
  stall angle and the sheet are not the cause.
- Dynamic stall on the foils (2026-12-10) took the low-speed weather helm after the tack from 5 to 11° of rudder to
  about 0, but the boat is 0.2 to 0.3 kn slower 4.5 to 6 s after the turn and the grade fell 84.3 -> 77.3 %. The
  2 × peak lift cap is assumed; no dinghy data check it.
- After the tack the test sailor lets the boat roll 5 to 7° to windward and point about 6° above its heading 6 to 8 s
  after the rudder moves; with the foils' lift lag on, that holds the speed under 80 % of entry (2026-12-10). The lift
  lag stays off until the sailor's swing is fixed. Steering by the wind (2026-12-10) removed the approach's slide into
  a stall that steering over the ground had.
- The test sailor's hiking gains choose between two approach states: stiff (0.04 per degree) keeps 2.4° of leeward heel
  and 4.1 kn before the tack; gentle (0.015) sits flat and falls to 3.5 kn, pointing higher. Which a real sailor is
  closer to is not known.
- Hand tacks at 16 kn can stick in irons. The moment resisting at head to wind is the sail's (it refills with the sheet
  in and turns the bow back up at no speed), not the hull's. Backing the sail (J / L) gets out, going backwards fast.
  Rudder at 50 to 60° barely turned the boat (limit now 35°).

- The test's conditions (2026-12-11, `results-log.md`): 15 kn with the sheet at 10° gives 89.0 %, 5/5, against 79.0 %
  at 17.9 kn and 20°; either change alone gives 77 to 80 %. Which matches the study's day is not known (wind height
  unstated, no sheet angle logged). Not adopted.

## SMS (2026-12-16)

- The sail force ceiling and the raised keel found in the test overview are fixed (`results-log.md`).
- Its mast drag uses the bare mast's drag coefficient behind the sail too (assumed, no wind-tunnel data for this rig).
- No crew weight and no reefing; in free sail the sheet is the helm's to ease in a breeze.
- `DsyhsTowTest`'s bare-hull report calls itself independent, but the hull force table it uses is corrected to the tank.

## Helm

- Weather helm at 14 kn and 12° of heel is 4.3° with the General hull (2026-12-09, after heel stopped tipping the
  thin-ship trim moment; it was −0.3°, lee helm, before). The sweep range (1.3 to 4.6°, Tank model, 2026-12-04) was not
  repeated. The only on-water target is weak (3.3° ± 1.1).
- At 20° and 30° of heel close-hauled (45°) the helm probe's boat rounds up and stalls with full rudder; at 70° and 22°
  it holds with 5.9° of helm (2026-12-09). The probe's sailor settles there with the sheet at 10 to 11° and
  hike 0.6 while still heading up; whether a real sailor would ease first is not separated.
- The wing keeps its side force as the boat heads up with the sheet held, which follows from the chosen luffing range.
- Low-speed helm felt too strong (author, 2026-12-09). Two foil fixes since (wake geometry, section stall): the slow
  boat slides less and recovers sooner. Not yet judged by hand; no low-wind helm probe exists.
- Downwind, the sail's yaw moment is 2 to 4 times the wind tunnel's, but the tunnel's yaw moment disagrees with its own
  roll and pitch moments, so it is not a target.

## Sail

- Luffing range: 0 to 15° and 0 to 20° were tried (with the gradient) and the tack comparison fell to 67 % and 20 %.
- Sailor Reaction (momentum of the moving sailor) is off: with it on, speed holds but the tack comparison falls
  (more sideways slide).

## Strong wind and waves

- Knockdowns in 16 kn and more, and tacking by hand there.
- Large speed swings in waves (wave Height Scale = 1). Motions in waves are unvalidated.

## Shallow water (2026-12-09, `seabed.md`)

- The waves ignore the depth (shoaling, breaking and refraction removed 2026-12-09: they drew odd waves running back off
  the shore, cause not found). Open-sea waves run up to the beach.
- The hull's own wave-making and the foils assume deep water; grounding stiffness and friction are chosen, not measured.

## Visual wake and spray (2026-12-16, picture only)

- The scene's foam and wave map is 128 texels over 80 m (0.625 m): a 5 kn hull wave (4 m long) gets about 6 texels and the
  hull's beam less than two. A finer map costs GPU time not measured yet.
- Spray rates, jet speed and angle are not compared with anything; spray in waves at speed not looked at.
- The wave picture is linear: no breaking bow wave, no wave from the hull's heave and pitch, no wake on the CPU water the
  physics samples (by design: picture only).
- Since 2026-12-17 the hull also shapes the water in the picture (`HullWake.GetHullShape`): a bow heap, a shallow trough
  beside it, the sea calmed to the hull's plane near and behind it, and contact foam along the waterline. Sizes are
  chosen by eye, not compared with a hull's real bow wave or with the OpenFOAM free surface. The heap and calm zone are
  ellipses through the waterline's ends, so they are blunter than the dinghy's bow; the calm zone does not follow heel,
  and the contact line is taken at the resting waterline (it does not move out with heel). Not looked at: SMS, planing,
  several boats close together, the Scene view.

## General hull model

- Trim: with thin-ship sinkage and trim the bow comes up about 1° too early at 5 to 7 kn (right at 9 kn); resistance is
  10 to 12 % low at 6 and 7 kn. Thin-hull assumption (a Laser is beamy) and no feedback of trim into the flow are the
  likely causes; not separated. Feeding the trim back through thin-ship tables at several trims made it far worse
  (2026-12-08; the wide transom), and so did it with a dry-transom hollow: at 4 to 5 kn the bow-up moment grows with
  trim, so the hull trims itself up. A method that does not treat the hull as thin (a panel method) is the next step.
- Planing lift: the slender-body vertical term dives the bow (destabilising pitch moment with a rigid-wall surface);
  needs a free-surface version.
- Michell alone over-predicts the 5 kn hump by about 60 % against the tank's residuary resistance; with the trim the
  towed total is within −12 to +3 %.

## Assumed and not checked

- Hull-shape heel stiffness changes with speed; heel lowers friction only, so its gain is an upper bound.
- The sailor's seat position, the trim-at-rest target's definition, damping ratios, refill time, mast bend load.

- Sailing Delft yacht (2026-12-14, `results-log.md`): heavy weather helm with the 75 m2 sail; on flat water the 120 and 150 degree legs sail at 93 and 85 degrees and 45 degrees in 15 kn fails (the helm's trim
  only builds within 15 degrees of the course); the turning runs start at different speeds; the boat once blew up about 20 s after a turning test ended in the Editor (cause not found).

## Moved out of CLAUDE.md (2026-12-17)

These two long entries were in CLAUDE.md's "Open" section; moved here unchanged so that file can stay short.

- Speed 0 to 7 % below Day (table off: 1 to 7 %, General hull +11 to 16 % drag at the hump); 12 kn beam reach
  14 % above its measured point; the tack grade moves with the test sailor's trim and its roll after the tack (foil lift lag off for that); one ungraded flat tack still nearly
  stops and slides sideways; weather helm 4.3° at 12° heel against a weak 3.3°; irons and knockdowns by hand; motions in
  waves unvalidated; the author doubts the 14 kn+ wind results. General hull on DSYHS Sysser 1 (independent, `DsyhsTowTest`,
  2026-12-10): Michell wave drag 1.3 to 5× the tank's, hump early. With keel and rudder (2026-12-11): side force right
  upright, +20 to 24 % heeled, its centre: the hull's slender-body couple is the cause; with CFD hull numbers (couple x0.54, net side force) the full-size Delft is 0.54 m forward upright and 0.1 to 0.35 m aft heeled (with the CFD heel yaw moment too), side force 1.00 of the tank's upright and 16 to 21 % high heeled since the hull's own net side force was set to 0 (2026-12-17; the keel carry-over already holds the hull's lift; the slender-body side lift is not the cause); tow force with leeway −8 % (rms 12 %) since the carry-over span (2026-12-16; was +16 %, up to 2.4×).
  Wave drag: `tools/panel_wave.py` (offline panels, 2026-12-11) beats Michell on six Delft hulls, worse on the ILCA, unusable planing; not in the sim.
  OpenFOAM (`tools/openfoam`, 2026-12-14): ILCA 6 kn pressure drag 74 to 79 N on even 31k to 59k grids run 6000 iterations (tank residuary 72.5); vertical force 11 to 27 % under the weight (unexplained). Fine grids stopped too early, grid convergence unknown (`openfoam-method.md` §5).
  OpenFOAM on Delft Sysser 1 at 10 m (2026-12-12, 77k-cell grid, tank pose): pressure drag -15 / -9 / +11 / +11 % at Froude 0.3 / 0.4 / 0.5 / 0.6, vertical force within 8 % of the weight; Froude 0.2 +223 N too high (cause not found); at Froude 0.4 drag 1345 / 1466 / 1402 N on 24k / 77k / 188k cells (tank 1619).

- GPU water solver (`Assets/Experiments/GpuFlow/`, `docs/gpu-flow.md`, skill `boat-gpu-flow`): the author wants it
  developed (2026-12-14). Passes known-answer checks; hulls float (`free=1`); `hold=1` keeps one at a tank's measured pose for the data set (author, 2026-12-15; ILCA held 3 to 9 kn: drag 0.6 to 1.5 of the tank, lift half the weight from 6 kn; `IlcaHeldFactor` corrects its drag, rms 15.5 N). `full=1` (whole hull) allows `heel=` and `leeway=`, for a hull force matrix (author's plan). Drag is corrected by cell size (`DragFactor`) and speed (`SpeedFactor`, one formula with Lwl/vol^(1/3), 2026-12-15): Delft Fn 0.3 to 0.6 within 4 %, ILCA only 5.5 to 6 kn (no balance point above 6 kn, author's limit; wave drag below the noise under 5.5 kn). The free ILCA, also in the real tank's 1:1 box, sinks 21 to 23 mm and trims 3.6° bow up (tank 5 mm, 1.86°; drag 90 to 170 N; the centre of mass is the paper's, the detailed hull gives the same, the stern lacks lift; the water behind the transom is a wet pool, but forcing an air pocket there makes trim worse, 5.9°) while the free Delft Sysser 1 floats
  within 10 to 30 % of the tank's sinkage and trim, drag within 10 % of the tank at Froude 0.3, 0.4, 0.5 on 15 cm cells; nothing feeds the sim.
