# Test results log

Dated findings from the tests and probes, moved here from `test-suite.md` on 2026-12-08 (text unchanged apart from
headings). How each test works is in [`test-suite.md`](test-suite.md); the current baseline is in `../CLAUDE.md`; model
changes are in [`../CHANGELOG.md`](../CHANGELOG.md). Newest entries are not always last: each section keeps the order
it had. File names are the ones of the time (outputs were in `BuoyancyTests/` until 2026-12-08, now `TestResults/`).

## Why the boat is too slow on the run (2026-12-23, visible Editor, force balance offline)

Reference here: 282 downwind legs of 136 races on SAP with the wind measured on the course (10 to 20 kn, within 3 kn; `sap_ilca7_race_legs.csv`): 5.92, 6.91, 7.66, 8.73 and 9.04 kn in 11.2, 12.9, 14.9, 16.9 and 18.7 kn of wind. The sim on flat water is 16 to 23 % slower.

**Not the steady wake behind the sail** (the author's question). The downwind force is not a panel method's: it is the ILCA 7 wind tunnel's (Magnander and Larsson 2023), and a tunnel measures the low pressure of the swirling wake with the rest. The sim makes 1.40 to 1.44 of the wind pressure on
7.06 m²; the tunnel's best trim 1.45. To hold the fleets' speeds against the sim's own drag the sail would need 4.1, 4.4, 3.6, 3.3 and 2.5. An endless flat plate has about 2.0, which would close a third of the gap. Day (2017) found the same: 1.345 raised to 1.500 gave 0.1 kn.

| What if (offline balance, share of the gap closed, 11 to 17 kn) | |
| --- | --- |
| tunnel's best trim instead of the sim's | 2 % |
| hull drag 10 % less | 8 to 12 % |
| wind 10 % more than stated | 26 to 38 % |
| sail pull +47.5 % | 32 to 47 % |

| Sim, 168°, 60 s mean, kn | 8 kn | 12 kn | 15 kn | 18 kn |
| --- | --- | --- | --- | --- |
| flat water | 3.67 | 5.02 | 6.02 | 7.24 |
| the ocean's waves of that wind | 3.68 | 5.09 | 6.45 | 7.53 |
| short waves, 5 km of open water (0.15 to 0.33 m high, running at 5.0 to 6.7 kn) | 3.66 | 5.27 | 6.11 | 7.04 |
| short waves and sail pull x 1.475 | 3.99 | 5.77 | 6.89 | 8.24 |
| fleets (between the bands) | | 6.38 | 7.70 | 8.91 |

- **Waves with a passive sailor give little.** The boat surges but does not stay on a wave: its best speed at 15 kn is 6.7 kn in short and 8.9 in ocean waves; the fleets' median best on a run is 10.6.
- **The swirls a sailor makes by moving the sail may matter.** Schutt (Cornell, 2017) sailed an instrumented Laser: S-turns downwind raised the speed made good, and in the laboratory the sail gained from the vortices it had just shed (abstract; no figure given there). Brummer's calculation inspired by it has 45 to 50 %
  more pull (first runs, a web page, not reviewed). That pull, put in by hand, closes 52 to 60 % of the gap at 12 to 18 kn. It is a what-if: nothing in the sim makes it.
- Left after that: 8 to 11 %. Candidates: the sailor working each wave, the 3 to 6 % the sim is slower than Day, the wind's stated value (SAP does not give its height), trim and heel.
- Not explained: light races show the gap too, where rules limit body movement and waves are small.

## The GPS test: four courses against ILCA 7 fleets (2026-12-23, visible Editor)

One test in place of the Miami one below. The sim sails 42 legs (8 to 20 kn; 44°, 85 to 135°, 168°; flat water, a sailor who steers, hikes and trims); each real leg is compared at its own wind and angle, read between those runs. All 42 held their course.
Real legs: SAP Sailing Analytics, wind measured (not typed in), 10 to 20 kn, within 3 kn over the race. Margins: the spread between regattas, 10 % of wind and 5° of course, added as squares. Rules and margins were set before the run, but not blind: rough gaps at 90, 120 and 168° were known.

| | sim | fleets | gap | | wind 10 % lower / higher | wind that would close it |
| --- | --- | --- | --- | --- | --- | --- |
| upwind, 44° (12 legs, Miami, just before a tack) | 5.35 kn | 4.90 ± 0.30 | +9 % | outside | +9 / +9 % | none sensible (−38 %) |
| beam reach, 98° (61 legs) | 8.78 kn | 8.47 ± 0.66 | +4 % | within | −6 / +11 % | −4 % |
| broad reach, 118° (151 legs) | 7.71 kn | 8.66 ± 0.79 | −11 % | outside | −20 / −1 % | +12 % |
| downwind, 174° (282 legs) | 5.72 kn | 7.25 ± 0.66 | −21 % | outside | −28 / −14 % | +27 % |

By wind (10–13, 13–16, 16–20 kn): upwind +12, +11 (one leg), +6 %; beam reach 0, +6, +5 %; broad reach −15, −11, −6 %; downwind −21, −22, −20 %. Downwind / upwind without a wind reading: 0.84 against 1.10 ± 0.05, 1.00 against 1.26 ± 0.07, as before.

- **The gap grows as the course turns away from the wind.** One wrong wind cannot make this pattern: 27 % more wind would close the run but make the beam reach far too fast, and upwind speed hardly depends on the wind.
- **Beam reach: agrees**, though +4 % hides leg by leg errors of −6 to +12 % (the middle two thirds of the legs) and errors of the model that may cancel.
- **Broad reach: 12 % more wind closes it**, so the wind's unknown height or 5° of course (−7 to −15 %) could be much of it. It shrinks in fresh wind.
- **Downwind: more than the wind, angle and spread together** (margin 9 %, gap 21 %), the same in all winds, and the ratio that needs no wind says the same. Waves and the sailor's work are left as candidates (below); neither is shown.
- **Upwind: 9 % too fast**, the same direction as against Day (+3 to +8 %). Chop, gusts and other boats' wind, which the sim lacks, all slow the fleets; how much is not known. The Miami test's "upwind agrees" was at 7.6 kn with a margin of 0.50; here the wind is 14.5 kn and the margin 0.30.
- **How to read it (author, 2026-12-23): the more room a course gives the sailor to work boat and sail, the more real sailors beat the steady simulation.** Rocking, S-turns and riding waves are the player's to do in the sim, so no fixed extra force stands in for them. The pattern fits this; it does not prove it:
  Day's flat-water calculation is 3 to 6 % faster than the sim downwind with no such work, and upwind the sim is too fast for another reason. The sim's quasi-steady sail also gives nothing back from the swirls a moved sail sheds, so playing around may gain less in the sim than on the water (not tested).
- **What the sail would have to do** (14 kn, estimated with the sim's own resistance on the same course at the fleets' speed): force × 0.74 upwind, 0.96 on the beam reach, 1.17 on the broad reach, 2.4 downwind. The plate's share of the blend there: 5, 18, 29 and 100 %.
  So a third, baggier steady sail model is not the answer: no steady sail reaches 2.4 times the tunnel's force, and the two reaches use nearly the same angle of attack (32 and 36°) but ask for opposite corrections. A table fitted to these speeds would only repeat them.
- Limits: SAP does not give the wind's source or height. Speeds on reaches and runs are means over whole legs, turns included. Side and broad reach legs with more than one turn were left out. Legs at 80 to 84° are compared at 85°.

## Speeds against GPS of ILCA 7 fleets, Miami (2026-12-23, visible Editor; replaced by the four courses above)

SAP Sailing Analytics lists the speed and course before and after every tack and gybe: about 90 000 in 42 World Cup races on Biscayne Bay (January 2017, 2018, 2019). Its own wind readings need an account, so the wind comes from two NOAA stations: Virginia Key (11.9 m above the sea,
6 min means) and Fowey Rocks (43.9 m, hourly), brought to the sail's 2.9 m by a logarithmic profile. Kept: legs where both directions are within 15° of the one the tacks show and the two speeds within 20 % of each other. 20 of 170 legs pass; in north-easterlies Virginia Key lies in the lee
of land and reads well below Fowey Rocks. Rules, courses and margins were set before the sim sailed.

| | sim | fleets | accuracy | |
| --- | --- | --- | --- | --- |
| upwind, 7.6 kn at the sail (10 legs) | 4.46 kn | 4.44 ± 0.50 | 100 % | within |
| downwind, 7.8 kn (10 legs) | 3.57 kn | 5.19 ± 0.95 | 69 % | outside |
| downwind / upwind, mean speed 4.7 kn (17 races) | 0.84 | 1.10 ± 0.05 | 77 % | outside |
| downwind / upwind, mean speed 5.4 kn (10 races) | 1.00 | 1.26 ± 0.07 | 79 % | outside |

- The fourth row replaced the ratio at 7 to 8 kn (1.81, six races of 2018) after the first run: the sim does not reach those speeds. Its last point is 1.67 at 7.0 kn in 21 kn of wind; in 24 kn it lost control downwind (sailed 132° instead of 168°).
- **Downwind is too slow by about a fifth to a third**, by both ways. Day's flat-water calculation lies about halfway: at mean speeds of 4.1, 4.7 and 5.4 kn the ratio is 0.79, 0.84, 1.00 in the sim, 0.88, 0.97, 1.11 by Day and 1.01, 1.10, 1.26 in the fleets. So 40 to 50 % of the gap is the sim against theory
  (it runs slower and beats faster than Day), and the rest is something both lack. Candidates for that rest, not separated: riding waves and body movement;
  a sail that pulls more downwind than the ORC tables say (sailing by the lee included); a drag too high on the run (heeled to windward, board up). Light races show it as much as fresh ones (0.79 against 1.01 at 4.1 kn), where there is little to surf on.
- **Upwind agrees**, against the fleets' median sailor with chop and turns before and after; a wind 15 % off would move the sim by about 0.4 kn, so this cannot tell errors under 10 %. It does not repeat the +3 to +8 % against Day.
- Two runs gave the same speeds to 0.01 kn. A current adds to one direction and takes from the other: it mostly cancels in the mean of many races, and was not measured.

## The filmed leeward mark rounding with its gybe (2026-12-23, visible Editor)

Pavlos Kontides, London 2012 medal race, 36:37 to 36:51 (`GybeVideoTest`; readings and margins in `ReferenceData/london2012_gybe_video.csv`). Every assumption was fixed before the first run; two runs agree to 0.01 m/s.

| | sim | video | accuracy |
| --- | --- | --- | --- |
| speed on the run, before the turn | 3.25 m/s | 4.20 ± 0.35 | 77 % |
| sail comes across after | 2.68 s | 2.85 ± 0.15 | 94 % |
| distance sailed in the turn, 1.0 to 5.4 s | 11.8 m | 14.4 ± 0.9 | 82 % |
| speed upwind after it, 6.1 to 10.1 s | 2.40 m/s | 1.79 ± 0.2 | 66 % |

- All four are outside. The bow followed the video's heading within 2.6° rms, so the shorter way is the lower speed and not the steering: the simulated boat would have hit the mark (0.2 m between the middles; 2.7 m in the video).
- **The run.** The sim is 6 % slow against Day's flat-water calculation at 15 kn dead downwind; the video's boat is about a quarter faster than the sim. What the rest is cannot be told from the film: riding the waves (the sim's sea here has only the short ones, 2.1 m),
  a gust, or more wind than the assumed 16 kn. The sea in the sim changes little: 3.24 to 3.25 m/s with the waves moved half a wave or none.
- **After the rounding** the sim is a third fast. The same direction as the known fault upwind (open question 5), and larger; but the video's boat had just lost more than half of its speed in 5 s, and its sheet and trim after 5.4 s are the test sailor's, not read.
- The sail comes across 0.17 s early; in half-moved waves 2.74 s, which is within. The wind direction (± 10°) and the sheet read by eye both move it.
- Two readings of the speed after the turn are independent and agree: 1.92 ± 0.25 m/s from the helicopter against the mark, 1.79 from the shore camera. The broadcast's own waves were not read for this clip; the other clip's are used.

## The filmed tack in its own waves, and the slower wind near the water as the default (2026-12-23, visible Editor)

**Default changed (author's choice): Windage > Wind Slows Near Water is on.** The stated wind now belongs to each boat's own sail centre (2.90 m on the ILCA, worked out from boom and mast; 2.8 was typed in for the runs below in this file).
Tack comparison 84.9 %, 5/6 (81.5 %, 5/6): back to 80 % in 7.80 s (study 7.60), entry 2.78 m/s out (2.43). Speed test 80.4 %, 6/9 (89.8 %, 9/9): 6 kn 45° +5 %, 15 kn 45° +8 %, 15 kn 179° −6 % out, all against Day's calculation, which has one wind for
all heights; against Binns's measurements 9 kn +4 %, 12 kn +1 %. Race upwind VMG (shown) +10, +14, +8 %.

**The waves, read from the video.** 24 stills over 5.75 s, 0.25 s apart, laid on each other by some 200 points of wake foam a pair (1 px, 3 cm), turned to the water plane with the camera fitted on 2026-12-22. Waves that keep the deep-water law
(speed from length) are fitted to the brightness within about 10 m of the boat, 30 of them.

| Fit made on part of the stills, tested on the rest (correlation of brightness) | Right way round | Time reversed (what noise gives) |
| --- | --- | --- |
| Waves of 1.4 to 3.6 m, gaps of 0.75 s | **0.46** | −0.02 |
| The same, the last 1.5 s foreseen from the earlier | 0.34 | −0.09 |
| Waves of 4 to 14 m, gaps of 0.75 s (first fit) | 0.22 | 0.18 |

- The short waves are real; the long ones cannot be told from changes of light and are left out. **If there was a swell, it is missing.**
- Length 2.1 m, coming from 20° to the right of the wind (seen facing it), spread ± 10°. Yesterday's guess was 5 m and 0.25 m. Height 0.12 m is **theory**: the JONSWAP growth law gives it for 2.1 m waves in 16 kn (0.8 km of fetch).
- Crest and trough could be swapped: that slopes facing away from the camera look brighter is theory, and whitecaps back it only weakly.

**The foam drifts.** The short waves pass the foam slower than their law allows, by a drift of 0.39 ± 0.1 m/s to leeward (yesterday 0.2 assumed): the wind drags the surface along. The hull and board sit in the water below, so the drift comes off the speeds read from
the foam: before 5.2 → **5.0**, lowest 4.1 → **3.3**, after 4.7 → **3.9 kn**; margins as before (± 0.6, 1.0, 1.0). The change was made after results were seen and moves the video towards the sim; its basis is the waves' speed, not the sim.
Check: before the tack the course through the water is now 8 to 11° to leeward of the bow (0 to 3° over the foam), more than the 3 to 5° a Laser usually makes, so the drift may be somewhat too large.

**Held waves.** `GerstnerWaveController.HoldWaves` keeps a sea written down wave by wave; `TackVideoWaves` is this one. Its place is fixed to where the boat is when the turn is seen (it came 16 cm off). One sailing of each kind, 2.5 min instead of 11.5.
Two runs gave the same figures to 0.01 kn, which the random sea in the Editor did not. `-tackopt randomsea` brings the old five seeds back.

| kn (± is the video's margin) | Video | Test sailor | Crossing copied | + rudder put over as measured | + whole rudder movement |
| --- | --- | --- | --- | --- | --- |
| Before | 5.0 ± 0.6 | 5.2 | 5.2 | 5.2 | 5.2 |
| Lowest | 3.3 ± 1.0 | 3.0 | 2.9 | 2.7 | 2.7 |
| After | 3.9 ± 1.0 | 4.4 | 4.3 | 3.7 | 4.0 |
| Hull's angle in the picture, rms off | | 7.8° | 6.9° | **2.6°** | 2.9° |
| Heading steady | 3.3 s | 1.90 | 2.76 | 3.10 | 2.28 |

- **All 12 speeds are within the video's margin** (the lowest was outside in all 20 tacks before). Three things changed at once: about 0.8 kn from the foam's drift, 0.2 to 0.6 from the wind near the water, little from the waves.
- **The waves hardly matter**: moved half a wave, moved 1 m, 1.6 times as high or taken away, the lowest speed stays at 2.9 kn (within 0.1). The hull is twice as long as they are, so it averages them out. A sailor using these
  waves therefore does not explain a difference in the sim; a longer swell, not seen here, could.

## Where the speed goes in a tack (2026-12-23, visible Editor; diagnostics, default model unchanged)

Question (author): the boat loses too much speed in a tack. Runs: the video tack with the copied crossing and one thing changed at a time, three wave seeds (`-tackopt sweep`), then the tack comparison and the speed test
with the one candidate that has a basis. Reports: `TestResults/archive/*_2026-12-23.txt`.

**Nothing is lost in the calculation.** Speed change from the start to the lowest point against the sum of the logged impulses over the mass, five tacks: −2.57 / −2.62, −2.29 / −2.34, −2.43 / −2.47, −2.12 / −2.17, −2.29 / −2.35 kn.

| Video tack, kn, mean of three | Before | Lowest | 3 to 5 s after | After / before |
| --- | --- | --- | --- | --- |
| Video | 5.2 ± 0.6 | 4.1 ± 1.0 | 4.7 ± 1.0 | |
| As it is | 4.7 | 2.5 | 3.7 | 0.78 |
| No wind drag from the rudder moving to the new course (a bracket) | 4.7 | 2.8 | 3.9 | 0.83 |
| Hull Cross Flow | 5.1 | 2.8 | 4.2 | 0.83 |
| **Wind Slows Near Water** | 5.1 | 2.7 | 4.2 | 0.83 |
| Both | 5.3 | 3.0 | 4.6 | 0.86 |
| Sailor Reaction | 4.7 | 2.1 | 3.5 | 0.74 |
| Added mass without turning terms | 4.7 | 2.9 | 3.9 | 0.84 |
| Sheet left alone in the turn | 4.7 | 2.3 | 3.8 | 0.80 |

- **Wind near the water.** `Windage.windSlowsNearWater`: the true wind at each part's height on a logarithmic profile, W(h) = W ln(h/z0) / ln(2.8 m/z0), z0 = 0.0002 m (textbook, open sea). The hull gets about 0.71 of the sail's wind, the sailor 0.85.
  The boat's own speed is not scaled. (A first try multiplied the whole apparent wind by 0.72, too much; its rows in the first report are not used.)
- **Tack comparison** (wind at 17.9 kn / 15.8 kn, which is 17.9 kn at 10 m brought down to the sail): back to 80 % 7.80 / 7.88 s (default 8.24, study 7.60), exit / entry 0.93 / 0.93 (0.88; 0.92), entry 2.77 / 2.64 m/s (2.55; 2.43),
  helm 3.3 / 2.2° (4.2; 3.3), lowest 1.46 / 1.42 m/s (1.21; 0.96 to 1.39). Grade 85.0 / 86.3 % (81.5), 5/6 each. The recovery is now within and the entry speed out, the other way round from the default.
- **Speed test**: 80.5 %, 6/9 (89.8 %, 9/9). Upwind 6, 9, 12, 15 kn: 3.90, 5.06, 5.34, 5.65 kn (3.72, 4.90, 5.09, 5.30), against Day +5, +3, +2, +8 %, against Binns 9 kn +4 %, 12 kn +1 %. Race upwind VMG +10, +14, +8 % (+5, +10, +1). Downwind 15 kn −6 %.
- **Reading.** The profile is real physics and mends the part of the tack that is measured best, but shows that the boat is then too fast upwind. Off by default: the author chose one wind for all heights (2026-12-05), and Day's
  calculation, most of the speed test, makes the same simplification.
- **Added mass turning terms** checked against Kirchhoff's equations: form and sign are right, so they stay.
- One run of each. The visible Editor does not repeat exactly; the unchanged case gave the same three means in both runs.

### Older figures kept from `open-questions.md` (moved 2026-12-23)

- **Beam reach, 12 kn 90°, depowering sweep** (2026-12-19, `flat=`, before the hull table was moved): 8.37 kn at flat 1.00, 8.09 at 0.95, 7.73 at 0.90, 7.27 at 0.85; measured 7.36. Heeling moment of the sail 606 N·m, full hike 783. Waves take 0.22 kn.
- **ORC "low lift" lift coefficients** at 60, 90, 120, 150°: 1.239, 1.125, 0.838, 0.296 (2013, 2015); 1.353, 1.267, 0.931, 0.388 (2023). Drag is the same. The 12 kn reach makes 8.05 to 8.60 kn between them.
- **Held boat, bare hull yaw moment** (2026-12-19): 24, 46, 70 N·m at 10, 20, 30° of heel without leeway (Day 0); 81 against Day's 26 at 20° heel, 4° leeway. The Munk part is 0 to −3 N·m.
- **SMS turning test** (2026-12-22): starting heights off by the height of a dying wave gave 5.2 to 6.9 s to turn 90° at 24° of rudder.

## A filmed tack: Slingsby, London 2012 (2026-12-22, visible Editor, ungraded)

Video: Olympic channel, Laser medal race, 21:12 to 21:23 (`youtube.com/watch?v=MOFWQbZYK7s`), starboard to port. Times by eye from stills, ± 0.4 s. All assumptions were fixed before the first run and nothing was tuned afterwards;
only the picture's look was changed between the runs (three full runs; the last is given, the others are within 0.1 s for the first two rows; the heading's time moves more, up to 2.7 s for one seed). Five wave seeds, all clean tacks. Times count from the moment the turn can be seen (bow 3° round, 0.26 to 0.44 s after the rudder moves).

| | Video | Sim, scene's wave seed | Sim, five seeds |
| --- | --- | --- | --- |
| Sail changes side | 1.0 s (1.2 ± 0.2 on a second reading) | 1.26 s | 1.22 to 1.44 s |
| Sailor on the new side (half hiked) | 2.7 s | 1.70 s | 1.66 to 1.82 s |
| Heading steady (± 5° for good) | 3.3 s | 2.60 s | 1.88 to 4.30 s |
| Hull's angle in the picture at 0.7, 1.1, 1.7, 2.1 s | 35, 45, 52, 57° | 42, 52, 63, 71° | |

- **The sim's bow turns faster after the first half second** and its sailor is across about 1 s earlier. The rudder is held at 42° until the bow is nearly round and the sailor crosses at 1.8 hike a second, both the test sailor's; what Slingsby did
  with either cannot be seen, so this does not separate the sailor from the physics.
- "Heading steady" depends on the waves: in two seeds the bow leaves the ± 5° band once more after the turn. Heel 10 to 13° to windward, then 24 to 33° to leeward; the video's heel was not measured.
- Speed 4.6 to 4.9 kn before, 2.7 to 3.0 at the lowest. The video cannot give a speed.
- Not independent: the hull's angle before the tack and after 3.3 s, since the camera was fitted with a tack of about 84° assumed (the fits gave 68 to 83°). The camera (30° down, rolled 40°, wind from 82° on its left) fits hulls and masts of
  two boats in four stills to 1 to 2 pixels; a level camera misses by 25 to 37.
- Waves: the visible 1 to 4 m waves come from about 25° right of the wind (± 10°; which way along that line is assumed). Height 0.25 m and length 5 m are what 16 kn gives over about 3 km of fetch, not measured. The scene's
  open-sea setting would give 1.4 m and 56 m.

### The same tack with the sailor's crossing copied from the video (2026-12-22, visible Editor, ungraded)

Slingsby's place in the boat was read from enlarged stills every 0.2 to 0.4 s before the run (`TackTest.VideoHike`, ± 0.2 s): in the middle at 1.2 s, half hiked on the new side at 2.2, hiked out at 3.1. Before 0.5 s the sail hides him; hiked out is
assumed. The sim's sailor follows that until 3.1 s, then balances by itself. Rudder, sheet and seas as before; one run, both sailors in it. Share: 75 % at 0.4 s off, 0 % at 1.6 s, mean over the seeds.

| Five wave seeds | Video | Test sailor | Crossing copied |
| --- | --- | --- | --- |
| Sail changes side | 1.2 s | 1.31 s (1.22 to 1.46), 93 % | 1.14 s (1.06 to 1.22), 96 % |
| Heading steady | 3.3 s | 2.84 s (1.88 to 4.30), 26 % | **3.46 s (3.18 to 3.74), 87 %** |
| Sailor half hiked, new side | 2.2 s | 1.72 s, 70 % | 2.26 s, an input |
| Largest heel, windward / leeward | not measured | 11 / 28° | 2 / 11° |
| Hull's angle in the picture, rms off | | 8.0° | 6.6° |

- **The crossing explains most of the heading's scatter.** The test sailor stays out until head to wind, then throws the weight across, which rolls the boat 28° to leeward and swings the bow about. Coming in earlier and going out slowly keeps it at 11°.
- **It does not explain the fast turn.** At 1.7 s the hull is still 10 to 13° ahead of the video in the picture. The rudder (42°, held) is the first suspect; the video does not show it.
- One tack, read by eye, with the rudder, bow angle, waves and weight assumed: this says the timing is consistent, not that the physics is validated. The test sailor was not changed: other tests are fitted to it.
- **Corrects the entry above:** 2.7 s there is when Slingsby hikes out, while the sim's time was for half a hike. Like for like (2.2 s) the test sailor is about 0.5 s early, not 1.
- The visible Editor does not repeat: the first sea's heading time with the test sailor was 2.60 s in one run and 1.90 in the next.

### The same tack: speed, and the rudder as measured in another study (2026-12-22, visible Editor, ungraded)

**Speed from the video.** The camera pans and zooms, so the hull is timed against the foam of its own wake: 10 to 30 patches matched every 0.2 s, their common motion taken off the hull's, the water plane from the fitted camera, the hull's 4.23 m as scale.
Margin ± 0.3 m/s (0.6 kn) before the tack, ± 0.5 (1.0 kn) in and after it, set by judgement from its parts: chance 0.1, the hull's ends read 2 px off 0.1, near or far foam 0.15 to 0.8, the zoom in the turn (hull and foam disagree by 15 %),
the foam's own drift about 0.2 (assumed). Checks: the course over the foam is the hull's heading within 3° before the tack; hull and foam give the same zoom within 2 % from 1.3 s before it. After 5 s the caption covers the foam: not used.

**Rudder.** The mean of Semb's six starboard tacks (Figure 5): 23° at 0.8 s, about 40° from 1.4 to 2.2 s, back by 3.4 s, so it goes over in 1.4 s, not the test sailor's 0.7. Another sailor, 17.9 kn.

| Mean of five wave seeds | Video | Test sailor | Crossing copied | + rudder put over as measured | + whole rudder movement |
| --- | --- | --- | --- | --- | --- |
| Hull's angle in the picture, rms off | | 7.7° | 5.9° | 3.8° | **3.5°** |
| Sail changes side | 1.2 s | 1.32 | 1.18 | 1.44 | 1.41 |
| Heading steady | 3.3 s | 3.03 | 3.41 | 3.60 | 3.43 |
| Share for the times | | 65.8 % (3 rows) | **95.1 %** (2) | 81.4 % (2) | 83.0 % (2) |
| Speed before, -2 to 0 s | 5.2 ± 0.6 kn | 4.7 | 4.7 | 4.7 | 4.7 |
| Lowest speed | **4.1 ± 1.0 kn** | 2.5 | 2.4 | 2.1 | 2.0 |
| Speed after, 3 to 5 s | 4.7 ± 1.0 kn | 3.8 | 3.7 | 2.9 | 2.6 |

- **The fast turn was the rudder's.** Put over as slowly as measured, the hull follows the video through the turn (0 to 6° ahead at 1.7 s, was 11 to 13). The heading's times scatter more; the two rows are too few to rank the last three sailors by them.
- **The sim loses more speed than the video shows**, by 1.6 to 2.1 kn at the lowest, outside the margin in all 20 tacks. The better the turn matches, the more speed is lost.
- **But the measured tacks lose as much as the sim.** Semb's GPS lows are 1.0 to 1.4 m/s (1.9 to 2.7 kn, Figure 5; over the ground). So either Slingsby kept his speed far better than that sailor, or the foam method reads high in the turn. One video cannot tell. No change to the model from this.
- Possible causes to look at if a second source agrees with the video: the hull's and foils' drag at the turn's yaw rate and leeway, the sailor's push on the boat (Sailor Reaction, off), the sheet through the turn (a chosen angle).
- Weak points: 42° and 40° come from the same study, so this rudder is not independent of the other inputs; the speeds are one reading by one method.

## 12 kn upwind: the test sailor weaves (2026-12-22, headless; fixed the same day, end of this section)

The sim made 4.94 kn against Day's 5.25 and Binns's 5.31. The leg was never steady: the boat **swings between 37 and 54° off the wind and −1 and 17° of heel every 13 s or so**, for as long as it is run. The averages (45°, 8°) look right,
and the test checks only those. Data: `archive/speed_upwind_weaving_2026-12-22.csv`.

| 12 kn, 45°, 60 s mean | Speed | Heel | Course | Leeway |
| --- | --- | --- | --- | --- |
| As it is | 4.94 kn | −1 to 17° | 37 to 54° | 4.4° |
| Depowering gain (`AutoSailor.EaseFor`) 0.9 instead of 1.2 | 5.00 | 1 to 14° | 39 to 51° | 3.5° |
| Gain 0.6, 0.3 or 0.15 | **5.09** (all three) | 8° steady | 45° steady | 2.6° |
| Rudder damping × 4 or × 10 | 4.93, 4.90 | −1 to 17° | 37 to 54° | 4.4, 4.6° |
| Gain 0.6, General hull changed to Tank | 5.05 (still swings a little) | 3 to 13° | 41 to 49° | 3.0° |

- **Cause: the test sailor, not the physics.** It flattens and powers the sail up again faster than the boat answers, with the hike already at its end stop. It happens at 11 and 12 kn (a little at 10), where the flat sits in mid-range.
- **Half the gap** goes: −6 to −3 % against Day, −7 to −4 % against Binns. With gain 0.6 only this one of the 12 graded legs changes, and the speed test would read 9/9, 89.8 % (now 7/9, 86.6 %).
- **The rest is about the size of one chosen number**, the 8° heel limit: 10° gives 5.16 kn, 12° 5.21 (Day −1 %); at 15 kn 12° changes 5.30 to 5.27. What heel Day's sailor holds at 12 kn was not looked up (the paper could not be read here).
- **Corrects 2026-12-17:** "the heel limit does not matter" and "the Tank hull closes a third" came from runs of the weaving boat. Steady, the heel limit matters and the Tank hull does not help.
**Adopted the same day (author's go-ahead): `AutoSailor.DepowerGain` 0.4**, was 1.2; shared by the speed, tack, yacht tests and Boat Controls' auto-trim. The speed test now also requires a steady course (standard deviation under 2°, chosen);
at once it caught a second swinging leg, 15 kn 90°.

| Gain | 12 kn 45° | 15 kn 90°, course sd | 20 kn 90° (strong legs, 10 s mean) | Speed test | Tack comparison |
| --- | --- | --- | --- | --- | --- |
| 1.2 (before) | 4.94 kn, swings | 8.87 kn, 2.3° | 9.52 kn | 86.6 % (7/9) | 75.8 % (4/6) |
| 0.6 | 5.09, steady | 8.87, 2.4° | 10.2 | 89.8 % (9/9) | 79.8 % (5/6) |
| **0.4** | 5.09, steady | 9.00, 1.9° | 10.24 | **89.8 % (9/9)** | **81.5 % (5/6)** |
| 0.3 | 5.09, steady | 9.11, 0.8° | 8.77: rounds up at the start, 18 s are not enough to recover | 89.8 % (9/9) | 82.3 % (5/6) |

0.4 is chosen between the two failures (0.45 fails the steady check at 15 kn 90°), after seeing the results. The tack grade rises because the sail powers up more evenly after the turn: exit 0.85 → 0.88 of entry, time to 80 % 8.48 → 8.24 s (still outside).
SMS: speed legs the same within 1 N, turning a little slower (time to 90°: 12.4 → 12.8 s with 8° of rudder, 6.9 → 8.0 s with 16°, 5.2 → 5.6 s with 24°; ungraded, no measurement to compare). The ungraded tack test is identical. A slower hand means gusts are answered later: auto-trim in gusts was not tried by hand.
The helm probe keeps its own gain (1.0) and was not run.

- Not settled: at 15° of heel it swings again even with 0.6, and 15 kn 90° swings a little at 1.2 and 0.6 (steady-state speed 8.87, 9.11 with 0.3; ungraded).

## Gusts do not explain the beam reach (2026-12-22, headless; no model change)

The hypothesis of the section below, tested: free sail's gusts (chosen sizes, in time only) on the 90° legs, 300 s means, four gust patterns, each against the steady speed at **the wind it actually met**
(`archive/speed_beam_reach_gusts_2026-12-22.csv`; `-speedopt w=12,a=90,gust=1,seed=2,avg=300`).

| Set wind | Gusts | Mean speed less the steady speed at the same mean wind |
| --- | --- | --- |
| 9 kn | free sail's, wind sd 0.6 to 1.1 kn | +0.01 to +0.03 kn |
| 12 kn | the same, sd 0.8 to 1.4 kn | −0.10 to +0.05 kn, mean −0.01 |
| 12 kn | with ±10° shifts | −0.10 to +0.04 kn |
| 12 kn | 1.6 times as big, sd 1.3 to 2.3 kn | −0.06 to +0.19 kn |

- The gap to Binns is +0.76 kn at 12 kn and about −0.6 kn at 9 kn. Gusts give a tenth of that at most, and big ones the wrong way. **Hypothesis dropped.** The speed's steep part is nearly a straight line
  between its bends (10.5 and 13 kn), so a wind that wanders about 12 kn averages out.
- What is left is mainly the reference: one digitised curve with no wind instrument, height or spread, where half a knot of wind is half a knot of speed. No cause in the model is known.
- **Seen on the way:** the gusts average below the wind that is set, by 3 to 7 % in these four patterns (5 % on average), so free sail was on average a little lighter than the menu says. **Fixed the same day:** Unity's Perlin noise
  averages 0.465, not 0.5 (an offline copy repeats the sim's four patterns within 0.01 kn). Over 64 patterns of an hour the bias was −2.8 %, now −0.1 %; the rest of the 5 % was chance, and one hour still
  differs from the set wind by up to about 2 %, five minutes by more (the same four patterns now 11.50 to 11.98 kn for 12 set). The runs above were made before the fix. Compared by the set wind alone the gusts seem to slow the boat by 0.4 to 0.8 kn; that is this, not smearing.

## The sail on the 12 kn beam reach: on its table; the speed is very steep in the wind (2026-12-22, headless; no model change)

**The sail is where it was fitted.** At the leg's operating point (54.8° apparent, 7.45 m/s, sheet 25°, attack 30°) the drive coefficient is 0.93. The ORC tables there, with the wing's induced drag and
interpolated between 28 and 60°: 0.90 (2013, the one fitted to), 0.93 (midpoint), 0.97 (2023). To sail Binns's 7.36 kn it would have to be about 9 % weaker, below both tables.

**What each suspect is worth** (a force balance offline, calibrated on the sim's own flat sweep, which it repeats within 0.03 kn; not sim runs):

| Changed | 12 kn, 90° |
| --- | --- |
| nothing | 8.12 kn |
| ORC 2013 / midpoint / 2023 table read directly | 8.05 / 8.33 / 8.60 |
| aspect ratio 3.7 (luff² / area, no end plate) instead of 4.5, induced drag only / lift slope too | 8.01 / 7.93 |
| 10 N more drag anywhere | 7.81 |

**The wind matters far more.** Sim runs at 90°, flat water (`archive/speed_beam_reach_wind_sweep_2026-12-22.csv`):

| Wind kn | 9 | 10.5 | 11 | 11.5 | 12 | 13 |
| --- | --- | --- | --- | --- | --- | --- |
| Sim kn | 5.78 | 6.63 | 7.06 | 7.61 | 8.12 | 8.86 |
| Binns kn | 6.36 to 6.41 | | | | 7.36 | |

- Half a knot of wind is half a knot of boat speed at 11 to 12 kn: the hull is climbing over its hump, where the tank's drag area falls with speed. Binns's 7.36 kn is the sim's speed in about 11.3 kn of wind,
  and his wind's instrument, height and spread are not given. The 12 kn check cannot tell a good sail from a poor one within 5 %.
- **At 9 kn the sim is about 9 % too slow, at 12 kn 10 % too fast.** A weaker sail would mend one and worsen the other, so it is not one wrong sail coefficient: the sim's speed rises 2.3 kn from 9 to
  12 kn of wind, Binns's 1.0. The 9 kn reading was digitised with the 12 kn one and has not been compared with the sim before.
- Against the race fleets (12 ± 1 kn, median course 94°, 7.54 kn, top ten 8.07) the sim at 94° makes 7.93: +5 % over the median, below the top ten.
- In waves the 12 kn leg makes 8.04 kn. Hypothesis: gusts and lulls smear the hump in real averages; steady wind in the sim does not. Tested the same day and dropped (section above).

Conclusion: leave the sail as it is. `-speedopt w=N,a=M` now sails any wind and course. The graded run is unchanged by that.

## Why the ILCA tows light at 6 to 9 kn, and what it does to the reach (2026-12-22, headless; the trial table adopted the same day)

The hull table's upright drag is the tank's residuary resistance (total less friction), yet the tow comes out 2 to 5 % light (and 6 % heavy at 4 kn). Three parts, in N against the tank at the boat's
own displacement (0.1629 m³, sea water):

| kn | tank | sim tow | friction | wave row (table) | push on the trimmed hull | sum |
| --- | --- | --- | --- | --- | --- | --- |
| 5 | 71.2 | 73.1 | +2.8 | −1.9 | +0.9 | +1.9 |
| 6 | 119.6 | 117.3 | −1.8 | −3.8 | +3.2 | −2.3 |
| 7 | 164.2 | 157.0 | −7.2 | −4.9 | +4.9 | −7.2 |
| 9 | 228.3 | 216.5 | −14.0 | −4.7 | +6.9 | −11.8 |

- **Friction, the largest:** the residuary was split off with the friction of the wetted area at rest; the sim rubs only the faces that are wet at speed, fewer once the hull rises and trims. What the split
  took out is not put back.
- **The table is for 160 kg in fresh water**; the boat is 167 kg in sea water.
- The other way: at 3° of trim the cross-flow term pushes on the bottom, drag the tank's residuary already holds. That this is the "push" column is read from the code, not switched off to check.

**Trial:** the table's drag moved by the gap (N at 2 to 9 kn: −0.2, −1.0, −2.0, −1.9, +2.3, +7.2, +9.5, +11.8; 3 and 8 kn interpolated), so the tow meets the tank. A calibration, like the table itself.

| | as is | trial | reference |
| --- | --- | --- | --- |
| Tow force, worst | 6.0 % (4 kn) | 0.5 % | tank |
| Trim, worst | 1.05° | 1.05° | tank |
| 12 kn, 90° | 8.37 kn (+14 %) | 8.12 (+10 %) | Binns 7.36 |
| 12 kn, 45° | 4.90 | 4.94 | Day 5.25, Binns 5.31 |
| 15 kn, 179° | 6.02 (−4.4 %) | 5.99 (−4.9 %) | Day 6.30 |
| 18 kn, 90 / 105 / 120° | 9.63 / 10.82 / 10.65 | 9.46 / 10.79 / 10.39 | fleet 9.58 / 10.22 / 10.47 |
| 20 kn, 90 / 105 / 120° | 9.58 / 10.89 / 12.07 | 9.52 / 10.72 / 11.76 | fleet 9.73 / 10.14 / 10.70 |
| Speed test | 79.6 % (9/13) | 81.0 % (8/13) | |
| Tack comparison | 72.1 % (4/6) | 71.7 % (4/6) | |

It explains 0.25 of the 1.0 kn on the 12 kn reach, about a quarter; +10 % is left. The one check lost is the 6 kn race VMG (2.64 against 2.5 kn, just over 5 %).
Adopted the same day by the author's choice; "as is" above is the table before it. The repeated runs match the trial.

## SMS heeled side force: the two corrections tried in the sim (2026-12-22, headless; both turned on for the SMS the same day)

The prediction is the table of the next entry, written before these runs. Switches: `-hullopt noheelside` (the bare hull's CFD heel side force left out, its yaw moment kept) and `-zeroliftleeway on`
(`FoilForces.zeroLiftLeeway`: λ0 on keel and rudder, 0.31° at 20° of heel for this hull, heel capped at 30°).

| `DelftTowAppended` | Side force sim / tank at 10 / 20 / 30° (predicted) | Grade | Tow force with leeway, rms / mean | Centre, mean abs. |
| --- | --- | --- | --- | --- |
| Both off | 1.18 / 1.16 / 1.21 | 40.1 % (1/7) | 12.5 / -10.1 % | 0.54 m |
| No heel side force | 1.08 / 1.04 / 1.17 (1.08 / 1.04 / 1.17) | 57.9 % (2/7) | 13.0 / -11.0 % | 0.54 m |
| Zero-lift leeway | 1.13 / 1.05 / 1.09 (1.13 / 1.05 / 1.10) | 58.1 % (1/7) | 13.5 / -11.6 % | 0.53 m |
| Both | 1.03 / 0.93 / 1.05 (1.03 / 0.93 / 1.05) | 66.7 % (3/7) | 14.2 / -12.5 % | 0.57 m |

- **Confirmed** as computed. The price: 20° goes 7 % low, the tow force, already low, falls a little further (less side force, less induced drag) and the centre moves 0.03 m the wrong way.
- Sailing the SMS with both: speeds within 0.01 kn, leeway upwind 3.4 → 3.7° (10 kn) and 3.6 → 3.9° (15 kn), 0.3° more rudder. Turning 90° at 8 / 16° of rudder 12.4 / 6.9 s (12.0 / 6.5); 24° is inside its known scatter.
- With both off every file compared (tow, RunAll, Speed, tack comparison, SMS turning) is identical to the run before the switches existed. Not run: the ILCA with the zero-lift leeway on.
- The formula comes from Delft hulls, so a better grade here is calibration, not validation.
- **Kept, by the author's choice, for the SMS only:** `zeroLiftLeeway` on in the SMS prefab, its builder and the appended tow; the heel side force 0 in the Delft hull table. All twelve headless tests rerun: SMS as in the trial, every ILCA data file unchanged.

## Why the SMS has too much side force when heeled (2026-12-22, from the appended tow's breakdown; nothing changed in the model)

Appended tow (`DelftTowAppended`, 47 heeled or yawed runs with a tank side force over 2 λ³ N): sim / tank 1.00 / 1.18 / 1.16 / 1.21 at 0 / 10 / 20 / 30° heel. By part, as a share of the tank's force:

| Heel | Keel | Rudder | Hull | All |
| --- | --- | --- | --- | --- |
| 0° | 1.05 | -0.06 | 0.01 | 1.00 |
| 10° | 1.15 | -0.07 | 0.10 | 1.18 |
| 20° | 1.10 | -0.07 | 0.12 | 1.16 |
| 30° | 1.18 | -0.06 | 0.09 | 1.21 |

- **The keel's lift slope is right.** A line through each heel and speed group (2 to 5 runs): side force per degree of leeway is 0.97 / 0.99 / 1.07 of the tank's at 10 / 20 / 30° (0.98 upright). The tank's slope falls with
  heel as cos² (0.97 / 0.87 / 0.74 of upright against 0.97 / 0.88 / 0.75), which the sim's geometry gives by itself.
- **The error is a constant part.** The tank's boat needs some leeway before it makes any side force when heeled: the line crosses zero at 0.26 / 0.38 / 1.45° (mean of the speeds; 0.07° upright), the sim's at -0.11 / -0.15 / 0.61°.
- **Cause 1, the hull's own heel force** (`hull_heel_side_force_n`, bare hull in OpenFOAM, 295 N at 20°, 196 N at 30°, Froude 0.3) pushes to the high side, against what the tank shows with the keel on. It is nearly the whole hull part at 10 and 20°
  and about half at 30°. Probably the same double count as `hull_side_force_coeff` (set to 0 on 2026-12-17): the keel's carry-over is a regression of hull and keel together.
- **Cause 2, the zero-lift leeway is missing.** Keuning and Verwerft's method, as Day (2017) gives it, takes λ0 = (0.405 (Bwl / Tc) φ)² off the leeway (degrees, φ in radians; the unit is inferred, Day does not state it). The sim uses
  its hull factor (1 + 1.8 Tc / b) but not λ0. For this hull (Bwl / Tc 3.97) 0.08 / 0.32 / 0.71°. Its heel factor 1 - 0.382 φ must not be added: the sim's cos² already does that job (with it 0.95 / 0.79 / 0.83).

Worked out from the runs' own forces, **not run in the sim** (the tow holds heel and leeway, so the parts add up; sinkage and trim would move a little), sim / tank at 10 / 20 / 30°:

| Change | 10° | 20° | 30° |
| --- | --- | --- | --- |
| Now | 1.18 | 1.16 | 1.21 |
| Without the CFD heel force | 1.08 | 1.04 | 1.17 |
| With the zero-lift leeway | 1.13 | 1.05 | 1.10 |
| Both | 1.03 | 0.93 | 1.05 |

**Limits.** With both, a speed trend is left (20°: 1.05 at 3 m/s, 0.84 at 4.5 m/s), so neither the CFD force's speed squared nor a λ0 without speed is the whole story. The regression was made on Delft hulls, so agreement here would be calibration,
not validation. The effect on the side force's centre, on the sail balance and on the ILCA (Bwl / Tc about 11, where λ0 would be 2.5° at 20°) was not looked at.

## Why the SMS turning test did not repeat (2026-12-22, headless)

Two runs of the same player gave 5.6 and 6.5 s to turn 90° at 24° of rudder. The 8° case, the first one, was the same in both to the last printed digit; the difference appeared when the test put
the boat back for the next case. Not the cause: the Rigidbody's interpolation (`-interpolation off`) or the drawn frames per step (`-frames 2`), both still scattered.

**Cause:** `YachtTest` asked for a flat sea but did not snap it flat, so the waves died down gradually, and waves that turn with a new wind are reborn with random phases (`GerstnerWaveController._turnRnd`,
no seed). The forces used the flat level (`HullBuoyancy.flatWater`), but `PlaceAtWaterline` asked the waves for the height, so each later case dropped the boat from a slightly different height.
The ILCA suite snaps the sea flat first, so its tests repeated already.

**Fix:** `PlaceAtWaterline` uses the flat level when the hull is on flat water, and `YachtTest` snaps the sea. After it three turning runs and two speed runs, five players at a time, are identical byte for byte.
Turning now (rudder: time to 90°, to 180°): 8° 12.0 s, 24.2 s; 16° 6.5 s, 14.0 s; 24° 6.9 s, 13.0 s. Every ILCA data file is unchanged; the Delft tows move by at most 0.05 % in tow force and
2 mm in sinkage (SMS appended tow still 40.1 %, 1/7).

## Centre of mass check (2026-12-21, visible Editor, diagnostic)

Boat lifted 300 m, gravity, wind and controls off (`CentreOfMassCheck`; `com_report.txt`, `com_reaction_steps.csv`). Unity 6000.6.10f1.
- **Rest, 10 s: no speed, only mm-level creep.** Setting `centerOfMass` and the inertia every step does not give the body speed
  in this Unity; the forum report (Unity 2020.3) does not apply here. The position moves 0.1 to 8.8 mm in 10 s between runs
  (once a steady 0.28 mm/s) while the velocity reads 0.000. With `BoatMassModel` switched off the creep is 0.0 mm; with it on
  (all other scripts on, only the hull scripts off or all force scripts off) it is 0.1 to 0.4 mm in 5 s. So it comes from
  rewriting the centre of mass each step; most likely float rounding of the body's pose at 300 m (a float step there is 0.03 mm).
  Not proved (the lift height was not varied). It is 0.0005 kn at the worst seen, small against every speed the tests grade.
- Hike 0 to 1, Sailor Reaction off: the world centre of mass jumps by what it moved inside the boat (481 of 480 mm), as the model intends.
- **The "reaction on diverges" of the first runs was a set-up artefact, not the model.** Bisected by switching scripts off per
  case: with all force scripts off, or only `Windage` and `RigWaterContact` off, the case is stable (spin 2.4 °/s at most);
  boom and sail off, `AddedMass` off, `FoilForces` off or the hull scripts off still diverged. `Windage` puts the hull's wind
  force at the water level (`at.y = water + ...`), 300 m below the lifted boat, so a tiny spin gives that point 9 m/s of
  air speed and a torque on a 300 m lever: positive feedback, the boat is gone in 0.1 s. Windage is now off in every case
  (the wind is zero anyway); one case keeps it on to show this. Sailor Reaction itself is not shown to be unstable.
- A jump is not what the reaction answers: the pose of a hike step (0.48 m) or an aft step (0.25 m) arrives in one step, which
  `BoatMassModel.ReactToSailor` treats as a placement (more than 5 m/s) and answers with no force, so the centre of mass jumps with
  reaction on as well (480 and 254 mm). **With a slow movement (2 s ramp) the reaction works:** the world centre of mass
  stays (hike 0 to 1: 25 mm of 480, 12.8 mm at most; sailor 0.5 m aft: 0.6 mm of 254.5), the boat turns 11.6° and slides 0.4 m the
  other way instead (momentum kept), with reaction off the centre of mass moves the full 481 mm. First check of the reaction
  against a zero-force boat; the sailor moving while the boat moves or turns is still untested.
- **Boom placed at 25°: the centre of mass moves 17.8 mm inside the boat** (boom 3 kg and sail 2.5 kg are moving parts of
  the mass model), as it should; nothing pushes the boat back after a placement. The first runs read 0 mm because
  `BoomRig.ResetState` clamps the angle to the sheet (`sheetMaxAngle`), which is 0° (sheeted in) when `BoatControls` is
  off, so the boom never left the centreline. The test now lets the sheet out to 40° for that case. No model fault.
- **Sailor moving while the boat moves and turns** (3 m/s, all air and water force scripts off; with them on, the 3 m/s apparent wind
  on the sail alone pushed the boat about 4 N and the case was not a zero-force one): hike ramp with reaction on keeps the centre of
  mass on its straight line (10.8 mm of 496 mm, 33.7 mm at most); moving and turning 30 °/s the same (18.3 mm of 496 mm);
  reaction off moves it the full 498 mm. The boat turns 15° (88° with the 30 °/s spin) as the sailor's momentum is given back.
  Linear momentum only; the angular momentum of a turning boat was not checked separately.
- Not tested: the water's forces.

## Tack comparison exit speed: where the speed goes (2026-12-18, headless, diagnostics)

Bow at 40° (the new baseline). Speed change of tack 1 split by force (kn, from the series' running impulses along the
velocity, `tack_paper_series.csv`), from 1 s before the rudder moves to the end of the study's window (+6.3 s):
sail +10.50, board lift +1.27, rudder lift +0.52; **wind drag on hull, mast and sailor −5.85**, hull resistance −2.94,
board drag −1.80, rudder drag −0.80, hull side force −0.75, added mass −0.67. In the first 1.3 s (to head to wind, −2.05 kn)
the "other" of the report is mostly wind drag (−1.00) and hull side force (−0.32).

After the tack the boat is heel-limited while still slow: the roll's flattening swings it to 11° to windward, then 12.6° to
leeward at full hike, so the sheet is eased to 25° and the drive drops (3 to 6 s after the rudder moves).

New switches `-tackopt nowindturn,exitease=N,foot=N`. Exit speed (study 0.92 × 2.43 = 2.24 m/s), time back to 80 % (7.60 s):

| Variant | Exit m/s | Exit / entry | Mean / entry | Back to 80 % s | Grade |
| --- | --- | --- | --- | --- | --- |
| as is (foot 10°) | 2.05 | 0.81 | 0.82 | 9.0 | 30.0 % (1/7) |
| no wind drag in the turn (a bracket, not physics) | 2.15 | 0.85 | 0.86 | 8.5 | 39.9 % (2/7) |
| foot 20° after the tack | 2.14 | 0.84 | 0.83 | 8.5 | 43.2 % (2/7) |
| foot 0° | 1.92 | 0.76 | 0.81 | 9.6 | — |
| no roll tack | 1.95 | 0.77 | 0.78 | 9.2 | — |
| sheet eased until speed returns | 1.92 | 0.76 | 0.80 | 9.4 | — |
| exit ease 0° or 25° | 2.05 | 0.81 | 0.82 | 9.0 | unchanged (the turn ends before it acts) |
| no wind drag in the turn + foot 20° | **2.24** | 0.88 | 0.87 | 8.2 | 57.0 % (4/7) |

- **Wind drag is the largest loss**, twice the hull's resistance over the window. Its size is plausible (about 80 N at 23 kn
  apparent: drag area near 0.9 m² for hull topsides, mast and a sailor side-on) and follows Day's method; a real sailor
  ducks under the boom at head to wind, which the model does not (the sailor's drag area does not change with the pose).
- **The rest is the test sailor's technique**: how far it bears away while slow (foot) and the heel swing after the roll.
  Both are chosen, with no measured sizes.
- Nothing changed by default; diagnostic outputs restored.
- **Sailor ducks in the turn, adopted the same day** (author's choice; Windage Duck Factor 0.5, assumed; the tack test's sailor
  ducks from the rudder moving until the new course). The sailor is 0.30 of the 0.66 m² from ahead (hull front 0.30, mast the rest).
  Graded run: exit 2.06 m/s (was 2.05), lowest 1.18 (1.13), time to 80 % 8.92 s (8.96), Clark settling 4.54 s (4.74);
  **29.4 % (1/7)**, was 30.0 %. Small: the turn lasts under 2 s and the speed gained there decays during the recovery. The
  exit gap is in the recovery (heel-limited slow boat, footing), not in the turn's wind drag.
- **Footing 20°, adopted the same day** (author's choice; 10° before, both chosen): exit 2.15 m/s (0.85 of entry), mean 0.83
  (within), time to 80 % 8.48 s, helm 4.21°; Clark settling 6.14 s against 5.75 (was 4.54: the sailor now settles later
  than Clark's, still outside 5 %), duration 1.52 s. **46.6 % (2/7)**, was 29.4 %. Seen before choosing: the footing angle is
  calibration, not validation.
- **The heel swing after the roll is not the loss** (same day; new switches `-tackopt stiffexit,presum=N,rollgain=N`). After the
  turn the gentle hiking, started with a hiking memory of 0.8, swings the boat to 12° to windward, then 13° to leeward at full
  hike with the sheet eased to 33°. Removing the swing does not make the boat faster:

  | Variant | Heel after the turn | Sheet max | Exit m/s | Lowest | Back to 80 % s | Grade |
  | --- | --- | --- | --- | --- | --- | --- |
  | as is | −12.4 to +13.4° | 32.6° | 2.15 | 1.18 | 8.5 | 46.6 % (2/7) |
  | stiff hiking until 95 % of entry speed (`stiffexit`) | −12.2 to +8.6° | 21.3° | 2.13 | 1.37 | 8.7 | 34.6 % (2/7) |
  | hiking memory 0.4 | −8.1 to +13.5° | 32.6° | 2.13 | 1.18 | 8.6 | 41.8 % (2/7) |
  | hiking memory 0 | +0.4 to +13.8° | 32.8° | 1.89 | 1.18 | 9.4 | 22.0 % (1/7) |
  | both: stiff, memory 0.4 | −6.2 to +9.5° | 22.1° | 2.10 | 1.32 | 8.8 | 32.1 % (1/7) |
  | roll flattening gain 0.05 or 0.2 (0.10 now) | unchanged | | 2.15 | | 8.5 | 46.6 % |

  The windward heel after the turn helps: rolling the boat back up swings the rig to windward and drives it (the roll tack's
  point), and without it (memory 0) the exit falls to 1.89 m/s. Holding the heel under 9° keeps the sheet in but the slow boat
  gains no speed from it. The flattening gain does nothing here: the turn ends before it acts. Defaults unchanged.
- What is left of the exit gap (2.15 vs 2.24 m/s, −4 %) is not in the test sailor's hiking. Not separated: the wind drag after
  the turn (normal sailing, Day's method), the sail's drive while slow, and the study sailor's kinetics.

## Tack comparison entry speed: the test sailor pinches (2026-12-18, headless, diagnostics)

The tack comparison entered at 2.07 m/s against Semb's 2.43 (−15 %). Before the tack the boat sailed with the bow 35° to the
true wind (Close-Hauled 40° less the 5° Leeway Allowance, chosen 2026-12-10), sheet 20°, flattened (0.60), fully hiked at
1.7° of heel: under the 8° limit, so underpowered and pinching. New switches `-tackopt sheet=N,lee=N,flat=N,twist=N`.

| Variant | Entry m/s (2.43 ± 0.12) | Exit / entry (0.92) | Mean / entry (0.87) | Back to 80 % s (7.60) | Helm° (3.30) | Course change° (80 ± 7) | Grade |
| --- | --- | --- | --- | --- | --- | --- | --- |
| as is (bow 35°, sheet 20°) | 2.07 | 0.84 | 0.83 | 7.62 | 3.45 | 69 | 53.0 % (3/7) |
| sheet 10° | 2.26 | 0.79 | 0.82 | 8.04 | 4.91 | 67 | 34.4 % (0/7) |
| sheet 5° | 2.27 | 0.80 | 0.82 | 8.02 | 4.83 | 68 | 35.0 % (0/7) |
| bow 40° (`lee=0`) | **2.54** | 0.81 | 0.82 | 8.96 | 4.21 | **84** | 30.0 % (1/7) |
| bow 40°, sheet 5° | 2.54 | 0.79 | 0.82 | 9.36 | 4.22 | 80 | 25.1 % (1/7) |

- **The pointing is the cause.** With the bow at 40° to the wind (no leeway allowance) the entry is 2.54 m/s, +4.5 %, within,
  and the course change over ground is 84° against the study's 80 ± 7 (69° before). Two of the study's numbers now agree,
  which the 5° allowance had hidden: it was chosen when a sliding approach needed it, before the roll tack.
- **The sheet is secondary** (2.07 → 2.27 m/s): the heel stays under the limit, so the sail could be trimmed harder, but
  pointing at 35° keeps the boat slow.
- **What a fast entry exposes:** the exit is still low in absolute terms (2.05 m/s against the study's 0.92 × 2.43 = 2.24) and
  the ratios fall; the weather helm before the tack rises to 4.2° (study 3.30), the same excess as the 14 kn helm item. The
  old 53 % grade rested on a slow entry: those checks were iterated against it.
- Nothing changed by default (Leeway Allowance is the test sailor's, the author's call). Outputs of the diagnostic runs restored.
- **Adopted the same day** (author): the comparison holds the bow at 40° (`paperLeewayAllowance` 0). Graded run: 30.0 % (1/7),
  as in the `lee=0` row; Clark settling 4.74 s, duration 1.52 s. Next: the exit speed and recovery, and the helm.

## Strong-wind speeds against ILCA 7 race tracking (2026-12-18, no sim run)

Data: `ReferenceData/sap_ilca7_race_legs.csv` (`tools/sap_leg_speeds.py`): every ILCA 7 / Laser Standard race on SAP Sailing
Analytics (sapsailing.com, public API) whose wind summary is 10 kn or more: World Cups 2016 to 2024, Olympics 2012 to 2024,
Worlds 2023, Kiel Week, Medemblik and others, 1112 legs. Each row: the fleet's median and top-ten average GPS speed over
ground on one leg, the leg type and its course angle to the wind. Used here: wind measured (not typed into the race log), the
race's min to max within 4 kn (3 kn at 12 kn). What the speeds include: waves, current, tacks and gybes, and kinetics (free
pumping is often allowed in a breeze). The wind's source and height are not given. Sim: the 2026-12-18 speed test, flat water.

| Wind, course | Sim kn | Races: median (top ten) kn | Legs (races) | Sim vs median |
| --- | --- | --- | --- | --- |
| 12 ± 1 kn, 80–100° (median 94°) | 8.37 (90°) | 7.54 (8.07) | 12 (12) | +11 % |
| 12 ± 1 kn, 115–135° (121°) | 6.36 (120°) | 7.42 (7.95) | 27 (26) | −14 % |
| 15 ± 1 kn, 80–100° (98°) | 9.03 (90°) | 9.03 (9.55) | 6 (6) | 0 % |
| 15 ± 1 kn, 115–128° (120°) | 8.59 (120°) | 9.39 (10.05) | 20 (19) | −9 % |
| 18 ± 1 kn, 115–128° (121°) | 11.62 (120°) | 10.92 (11.50) | 6 (6) | +6 % |
| 15 ± 1 kn, upwind leg | 5.29 (45°, no tacks) | 4.96 (5.12), ~5 tacks | 80 (37) | — |
| 18 ± 1 kn, upwind leg | — | 4.96 (5.18) | 41 (20) | — |
| 15 ± 1 kn, downwind leg | 6.02 (179°) | 7.70 (8.04), ~14 gybes | 88 (37) | angles differ |
| 18 ± 1 kn, downwind leg | — | 9.20 (9.47) | 42 (20) | — |

- **The broad reach climbs too steeply with wind.** At 120° the sim goes from 14 % below the fleet at 12 kn to 6 % above at
  18 kn, faster than the median and level with the top ten, although the fleet has waves and pumping and the sim has neither.
  This supports the author's doubt about 14 kn+ wind and 10 kn+ boat speed. Suspects: planing lift (share 0.23 at 18 kn, Froude
  0.98) and the trim (−0.6° at 18 kn against the tank's 2.9 to 3.2° bow up at 8 to 9 kn); not separated.
- **The 90° reach is flat with wind.** Sim +0.66 kn from 12 to 15 kn, the fleet +1.5 kn. At 12 kn the fleet median (7.54) is
  close to Binns's 7.36, so the races support Binns: the sim's 12 kn reach is too fast.
- **Upwind the fleet holds 5.0 kn from 12 to 23 kn** (leg average with tacks). The sim's straight-line 5.29 kn at 15 kn sits
  just above it, as it should.
- **Downwind** the fleet sails by the lee and broad and gybes; the sim's legs are at other angles, so no comparison yet.
- Not graded: no limits were fixed before looking. A graded check would need its limit in `evidence-ledger.md` first.

**Strong-wind legs run** (headless, `-speedopt strong`, flat water, General hull with the ILCA table;
`TestResults/archive/speed_strong_2026-12-18.txt`). Race bands: wind ± 1 kn, courses 80–100°, 98–113°, 113–128°.

| Wind, course | Sim kn | Races: median (top ten) kn | Legs | Sim vs median | Hull drag N | Trim° | Planing lift (share of weight) | Fn |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 18 kn, 90° | 9.86 | 9.45 (10.00) | 5 | +4 % | 239 | −0.2 | 0.10 | 0.83 |
| 18 kn, 105° | 11.24 | 10.18 (10.67) | 13 | +10 % | 278 | −1.0 | 0.20 | 0.95 |
| 18 kn, 120° | 11.62 | 10.79 (11.38) | 7 | +8 % | 300 | −0.6 | 0.23 | 0.98 |
| 20 kn, 90° | 9.61 | 9.24 (9.79) | 1 | +4 % | 227 | −0.5 | 0.08 | 0.81 |
| 20 kn, 105° | 11.76 | 10.23 (10.99) | 5 | +15 % | 287 | −1.5 | 0.21 | 0.99 |
| 20 kn, 120° | **14.93** | 10.11 (10.91) | 2 | **+48 %** | 363 | **−3.6** | 0.34 | 1.26 |

- **The doubt is confirmed.** Above about 16 kn every reach is faster than the fleet median, and from 105° on faster than
  the top ten, in flat water without kinetics. At 20 kn and 120° the boat runs away: 14.9 kn, 3.5 kn above the best top-ten leg (11.4).
- **The signs point at the hull above 9 kn, where the tank data end** (the ILCA table stops at 4.63 m/s). Past it,
  `HullFaceForces` scales Michell's thin-ship wave drag to meet the table's last value, and Michell's curve falls past the
  hump; the planing lift rises to a third of the weight; the boat trims bow *down* (−3.6°) where planing dinghies trim bow up.
  Less wetted hull, less drag (363 N at 14.9 kn against 218 N at 9 kn): the drag hardly rises while the sail's drive does.
- 90° is limited by heel (eased sheet, 7–9° heel), so it stays near the fleet; 20 kn at 90° is slower than 18 kn.
- Not done: which of the three (extrapolated drag, planing lift, bow-down trim) carries it. A drag check above 9 kn needs data:
  no Laser tank or CFD run above 9 kn is in the repo.

**Separated, one switch at a time** (same day, headless, `-hullopt` and `-speedopt` diagnostics;
`TestResults/archive/speed_strong_switches_2026-12-18.csv`; the plain run repeated to the last digit). Speeds in knots:

| Variant | 18 kn 90° | 18 kn 105° | 18 kn 120° | 20 kn 90° | 20 kn 105° | 20 kn 120° | 20 kn 120°: trim°, lift share |
| --- | --- | --- | --- | --- | --- | --- | --- |
| as is | 9.86 | 11.24 | 11.62 | 9.61 | 11.76 | 14.93 | −3.6, 0.34 |
| drag above 9 kn held (`draghold`) | 10.05 | 11.71 | 13.07 | 9.64 | 12.07 | 15.23 | −3.3, 0.33 |
| drag above 9 kn × speed² (`dragsq`) | 9.63 | 10.82 | 10.65 | 9.58 | 10.89 | 12.07 | −1.6, 0.24 |
| no thin-ship lift (`nowavelift`) | 9.93 | 11.48 | 11.34 | 10.23 | 11.49 | 13.58 | −2.1, 0 |
| no thin-ship bow-up moment (`nowavepitch`) | 8.72 | 11.13 | 12.26 | 8.63 | 10.99 | 14.70 | −5.6, 0.31 |
| neither (`notrim`) | 9.47 | 11.13 | 11.74 | 8.57 | 11.68 | 14.07 | −4.2, 0 |
| sail plate force × 0.9 | 9.87 | 11.50 | 11.37 | 9.75 | 11.92 | 14.56 | −3.3, 0.33 |
| `dragsq` + `nowavelift` | 9.66 | 11.33 | 10.55 | 9.96 | 10.72 | 11.82 | −1.3, 0 |
| races, median (top ten) | 9.45 (10.00) | 10.18 (10.67) | 10.79 (11.38) | 9.24 (9.79) | 10.23 (10.99) | 10.11 (10.91) | |

- **The drag above 9 kn is the biggest lever.** The ILCA table stops at 4.63 m/s (133 N of pressure drag); above it Michell's
  shape gives 141, 162, 180, 192 N at 5, 6, 7, 8 m/s, nearly held (the `draghold` run is almost the same). Growing it with the
  speed squared (396 N at 8 m/s, a bracket, not data) takes 20 kn 120° from 14.93 to 12.07 kn.
- **The thin-ship lift is the second** (−1.35 kn at 20 kn 120°): a third of the weight from a theory with no free surface,
  above its range (item 28 in `open-questions.md`).
- **The bow-down trim is not a cause.** Without the thin-ship bow-up moment the bow goes further down (−5.6°) and the speed
  hardly moves; the trim comes from the rig and the sailor's seat, and is a result, not a driver.
- **The sail's plate force is not it** (× 0.9: −0.4 kn), and the sailor depowers for heel at 90 and 105° anyway.
- **Both hull fixes together** bring 18 kn 120° to the fleet (10.55 vs 10.79) but leave 20 kn 120° at +17 % over the median
  (+8 % over the top ten), and 105° at +5 to +11 %. The rest matches the 12 kn 90° gap (+11 % in the tank's own speed range,
  item 2): the sail's drive at 55 to 80° apparent wind (61° at 18 kn 90°, 76 to 81° at 120°) is the suspect left.
- The cure needs data, not a chosen exponent: Laser resistance above 9 kn (tank or CFD, with trim free) and a planing-lift
  model with a free surface. Nothing in the model was changed.

## Delft series tow, four dinghy-like hulls the model was not built from (2026-12-17, headless)

Limits fixed before the first run (tow force 15 %, trim 0.5° over Fn 0.25 to 0.76; heeled 20°: force 15 % over Fn 0.25 to 0.55).
Grade 42.2 %, 3 of 13 checks within limit. The General hull model, ILCA scene, no force table on the towed hull. Sim minus tank:

| Hull (B/T) | Tow force, worst in Fn 0.25 to 0.76 | Where | Trim, worst | Above Fn 0.76 | Heeled 20° force, worst |
| --- | --- | --- | --- | --- | --- |
| 26 (12.9) | 14.1 % (within) | low, -10 to -13 % at Fn 0.45 to 0.55 | 2.04° (bow up early, Fn 0.45 to 0.75) | no data | no data |
| 33 (10.9) | 53.0 % | high, +29 to +51 % at Fn 0.25 to 0.45 | 1.07° | no data | 65.2 % (Fn 0.25 to 0.35) |
| 24 (11.0) | 27.4 % | high at the hump, +18 % at Fn 0.35 | 2.07° | 11.3 % (within), low at Fn 1.15 | 24.0 % (hump) |
| 28 (6.8) | 20.4 % | high at the hump, +14 % at Fn 0.35 | 1.97° | 10.8 % (within), low at Fn 1.05 | 19.1 % (hump) |
| 1, parent (not graded) | 169.8 % | the hump | 1.81° | - | 158.2 % |

Triage (model error, weak reference or test effect):
- **Trim is a model error, not the ILCA's reference.** Three independent hulls (26, 24, 28) are 1.7 to 2.1° too far bow up
  from Fn 0.45 to 0.75, the sim at 3.3° against the tank's 1.3° on hull 26 at Fn 0.6. The ILCA's own hydro check (worst 1.05° against 0.35°) is the same
  behaviour. The tank's towing-point height is in each reference's spec line, so the tow geometry is the tank's. Cause not found.
- **Force at the hump** is high on every deep hull (Michell's wave drag, known since 2026-12-10); hull 33 is the worst (+51 %), the hull with the most
  aft LCB (-0.131 m). Hull 26, the shallow one, reads low past the hump (-10 to -13 %). Heeled it is the same shape, +19 to +24 % at the hump (65 % on 33).
- **Above Fn 0.76** the force is within limit and low at the very top (-11 % at Fn 1.15, hull 24): where a planing correction would act.
- The meshes are IGES-built canoe bodies (volume -1 to -4 %, waterline beam -1 to -5 %): a small part of a 15 % limit but not nothing;
  its effect was not separated. Tank scatter is not given for these sheets, so the limit is a choice.
- Nothing was changed in the model for this result; it is a baseline for the next change (`dsyhs_series_history.csv`).
- Pitfall met: hulls 28 and 33 first failed to start (`HullBuoyancy: couldn't find the hull's bottom and deck`): their IGES surfaces run
  along u not v, so `tools/dsyhs_hull.py` built no deck or transom. It now picks the along-hull parameter and orders the grid itself;
  the meshes of 1, 24 and 26 did not change.

Not repeated: speed, tack, tack comparison, sail aero beyond the suite. Run All (headless) gave the same grades as the baseline.

## SMS with its new rig, and the flapping cloth (2026-12-16, headless)

Mean cloth speed relative to the boat (the `flap` column of the `-hand yes` report), worst of 30 runs: 44 x 18 cells
20 m/s; 22 x 9 0.43; 11 x 6 0.38; 44 x 18 with 24 substeps in place of 8 about 72 (worse). The dinghy's sail: 0.45.

With the new rig: speed legs 5.81 / 6.52 / 6.90 / 6.19 / 5.22 kn at 10 kn, 45 / 60 / 90 / 120 / 150°; 5.73 / 7.38 /
7.20 at 15 kn, 45 / 90 / 135°. Against the reference polar for the same rig 94 / 97 / 99 / 97 / 100 and 83 / 94 / 99 %.

## SMS could not be sailed by hand (2026-12-16, headless, `-hand yes`)

Beam reach to start, A / D pressed as a person holding it would; degrees off the reach, mean from 15 to 40 s. Sheet 45°.

| variant (mast from bow, rudder span, rig scale) | from rest, 8 / 12 / 16 kn | under way |
|---|---|---|
| 15 %, standard, 3.0 (before) | 67 / 65 / 47 | 2 to 3 |
| 5 %, standard, 3.0 | 47 / 57 / 40 | 2 to 5 |
| 15 %, × 2.3, 3.0 | 36 / 34 / 36 | 4 to 5 |
| 5 %, × 2.3, 3.0 (SMS now) | 9 / 4 / 7 | 5 |
| 2 %, × 2.3, 3.0 | 5 / 4 / 5 | 5 |
| 5 %, × 2.3, 2.6 | 5 / 4 / 4 | 5 |

Sheeted hard in from rest the boat slides sideways in every variant (no drive on a beam reach: expected). Full A or D held
from rest does not steer it in any: the blades have no flow yet.

## Keel carry-over span (2026-12-16, headless)

The yacht's leeway drag gap (entry below) was the keel's carried-over lift charged on the keel's own span. With it on a span
to the waterline (`CHANGELOG.md`), the full-size Delft tow with leeway goes from mean +16.0 % (rms 36.7 %) against the tank
to −7.9 % (rms 12.2 %). The sailing Delft against its reference polar: 10 kn 93 / 96 / 99 / 96 / 98 % at 45 / 60 / 90 / 120 /
150°; 15 kn 83 / 93 / 98 % at 45 / 90 / 135° (5.76, 6.50, 6.89, 6.12, 5.11; 5.66, 7.31, 7.14 kn). ILCA: speed 98.0 %,
tack comparison 82.2 %, the rest unchanged.

## Yacht speed gap traced: the test's helm (2026-12-16, headless)

The gap in the entry below was mostly the yacht test's automatic helm, not the physics. A per-second log of each leg
(`yacht_speed_series.csv`, new) showed the 9.4 t boat weaving instead of sailing a course. Over the 30 s average the heading
swung 10° to 54° on the 10 kn 45° leg, passing head to wind with the sail luffing and drive at −144 N, and 36° to 168° on
the 150° leg with the rudder at its 30° limit. The causes were the dinghy helm's yaw damping (0.5° of rudder per °/s) and
holding the course over the ground: with leeway, the helm pointed higher, slowed, slid more and pointed higher still.

Diagnostic runs (headless options `-steer`, `-yawdamping`, `-startspeed`, `-heellimit`; sim kn at 10 kn 45° / 15 kn 45° / 10 kn 150°):

| helm | 10 kn 45° | 15 kn 45° | 10 kn 150° |
|---|---|---|---|
| course over the ground, damping 0.5 (before) | 2.42 | 1.50 | 3.52 |
| same, started at 0.62 of the wind speed | 2.44 | 1.86 | 4.16 |
| heading, damping 0.5 | 3.88 | 4.39 | 4.64 |
| course over the ground, damping 3 | 4.06 | 4.62 | 5.15 |
| heading, damping 3 (new default) | 5.53 | 5.42 | 5.11 |
| reference (`sysser_vpp.py`) | 6.18 | 6.85 | 5.21 |

With the new helm the heading stays within ±6° and the speed within 0.1 kn. Against the reference the sim now makes:

| wind kn | TWA | sim kn | reference kn | sim / ref | heel sim / ref | leeway sim / ref |
|---|---|---|---|---|---|---|
| 10 | 45 | 5.53 | 6.18 | 89 % | 14.1 / 17.0 | 2.7 / 3.7 |
| 10 | 60 | 6.42 | 6.75 | 95 % | 13.0 / 15.1 | 1.7 / 2.7 |
| 10 | 90 | 6.88 | 6.97 | 99 % | 8.0 / 8.5 | 0.7 / 1.3 |
| 10 | 120 | 6.11 | 6.40 | 95 % | 3.6 / 3.2 | 0.8 / 0.6 |
| 10 | 150 | 5.11 | 5.21 | 98 % | 2.6 / 0.9 | 0.9 / 0.3 |
| 15 | 45 | 5.42 | 6.85 | 79 % | 14.0 / 27.8 | 2.8 / 5.6 |
| 15 | 90 | 7.31 | 7.84 | 93 % | 9.2 / 14.6 | 0.6 / 1.7 |
| 15 | 135 | 7.14 | 7.25 | 98 % | 4.3 / 3.6 | 0.2 / 0.5 |

What is left, upwind (not fixed):
- Leeway drag. The sim's keel multiplies its lift by the hull carry-over 1 + 1.8 T / b (2.05 on this yacht, about 1.24 on
  the ILCA) and takes the induced drag of that lift on the keel's own aspect ratio, 1.04 (`FoilForces.Blend`). In the tow
  report (2026-12-12) drag per side force squared is 2.8 times the tank's at 1.98 m/s and 1.9 times at 3.47 m/s, upright.
  The tank's figure implies an effective span of about 2.8 m, 1.3 times the total draft. Put into the reference, 2 to 2.8
  times its leeway drag costs 4 to 7 % upwind.
- Sail drive. Offline, the sim's trimmed wing law (`tools/fit_sail_wing.py`) gives 5 to 15 % less drive than the
  reference's ORC coefficients at the same apparent wind angle, and about the same side force.
- 15 kn upwind: the sim heels 14° at full power, the reference 28°. With the depowering limit at 28° (`-heellimit 28`) every
  number was the same, so the limit is not the cause. Not traced.

## Sailing Delft Sysser 1 against its reference polar (2026-12-16, headless and offline)

Reference: `tools/sysser_vpp.py` (Delft tank forces for this hull, ORC's published mainsail method; `docs/boats.md`). Sim:
`tools/run_headless.sh YachtSpeed "Delft Sysser 1 Sailing"` on a fresh player (flat water, General hull with the Delft table).

| wind kn | TWA | sim kn | reference kn | sim / ref | heel sim / ref | leeway sim / ref |
|---|---|---|---|---|---|---|
| 10 | 45 | 2.42 | 6.18 | 39 % | 10.2 / 17.0 | 9.6 / 3.7 |
| 10 | 60 | 3.61 | 6.75 | 53 % | 10.7 / 15.1 | 4.5 / 2.7 |
| 10 | 90 | 5.50 | 6.97 | 79 % | 7.5 / 8.5 | 3.6 / 1.3 |
| 10 | 120 | 4.15 | 6.40 | 65 % | 7.6 / 3.2 | 5.1 / 0.6 |
| 10 | 150 | 3.52 | 5.21 | 68 % | 7.8 / 0.9 | 6.3 / 0.3 |
| 15 | 45 | 1.50 | 6.85 | 22 % | 14.9 / 27.8 | 35.5 / 5.6 |
| 15 | 90 | 5.48 | 7.84 | 70 % | 12.1 / 14.6 | 3.1 / 1.7 |
| 15 | 135 | 7.16 | 7.25 | 99 % | 4.4 / 3.6 | 0.5 / 0.5 |

Sensitivity: with the sail's effective span cut by 20 % (`--span 0.8`, more induced drag) the reference drops only 2 to 3 %
upwind (10 kn, 45°: 6.01 kn; 15 kn, 45°: 6.72 kn) and under 1 % on a reach, so the gap is not that assumption.

The sim is 1 to 78 % slower, worst upwind. Two signs stand out. Upwind it heels less than the reference yet slides 2.6 to
6 times as far sideways (35° in 15 kn: stalled). Off the wind it heels 7 to 8° with 5 to 6° of leeway and 20° of rudder
where the reference sails almost upright. That points first at the helm balance and the sail's side force in the sim, which
the speed legs show as rudder drag and leeway (already noted: heavy weather helm). Not yet traced to a cause. The righting
arm from the hull lines agrees with the sim's stability test (0.23 / 0.44 / 0.63 m at 10 / 20 / 30°, sim 0.23 / 0.43 / 0.62).
That agreement checks only the arithmetic: both use the same lines and centre of mass.

## Visual wake check (2026-12-16, Editor)

Speed test in the Editor, `Tools > Boat > Save Hull Wave Map`. 4.8 kn upwind: height −5.8 to +2.9 cm, head up to 3.2 cm.
8.3 kn reach: −6.0 to +3.6 cm, a clean V with transverse and diverging waves whose edges lie on the 19.47° lines. No bad texels
after the NaN fix (before it the whole map sat at the −60 cm clamp). Spray: about 10 drops in the air at 4.8 kn upwind, none
on a run (the closing speed stays under 0.8 m/s). Headless suite and speed test unchanged (`CHANGELOG.md`).

## ILCA hull table: GPU solver against OpenFOAM (2026-12-15, headless)

With `ILCA7_hull_gpu.csv` in place of `ILCA7_hull_cfd.csv`: speed 95.0 % (16/17) against 97.8 % (17/17). Upwind 6 / 9 / 12 / 15 kn
3.44 / 4.63 / 4.60 / 4.99 kn against 3.60 / 4.83 / 4.86 / 5.25 (Day 3.70 / 4.90 / 5.25 / 5.25); reaches and runs within 0.3 kn.
Tack comparison 77.6 % against 78.8 %: entry 1.98 m/s (2.05), weather helm 4.25° (3.52°, study 3.3). Hydrostatics, sail aero and
hydrodynamics identical. The GPU table's heel drag (+25 to +34 N) is about three times OpenFOAM's: the likely cause of the slower
upwind legs. `docs/gpu-flow.md`.

## Sail lift at small angles (2026-12-11, offline)

`python3 -B tools/fit_sail_wing.py`. ORC "low lift" mainsail below its maximum-lift angle (Day 2017 Table 1), not used
in the fit. Day argues that for a una-rig there, easing the sheet by X° acts like sailing X° closer to the wind, so the
points also stand for an eased or pinching sail (his argument, not a measurement).

| Attack | ORC lift | Wing, boom 0° | Wing, boom 20° |
| --- | --- | --- | --- |
| 7° | 0.86 | 0.72 (-17 %) | 0.69 (-20 %) |
| 9° | 1.05 | 0.97 (-8 %) | 0.92 (-12 %) |
| 12° | 1.16 | 1.11 (-5 %) | 1.04 (-11 %) |

Attack is taken as the apparent wind angle (boom on the centreline). The model's own trimmed sheet at 28° is 3°; if
ORC's sail were held there, the attack at each point would be 3° less and the wing further below. The luffing range
(full only from 10°, chosen) is the main cause at 7°. No published Laser sheet-angle data was found upwind: Clark's
thesis logged boom angle but reports none; the ILCA 7 tunnel sweeps sheet only at 150 to 190°; Marchaj (1979) has a
Finn upwind sheet sweep (not obtained).

## Tack comparison against wind and sheet (2026-12-11)

Two test conditions changed in code for the run and put back (`TackTest`: `PaperWind`, `closeHauledSheet`); physics
and test sailor unchanged. Flat water, rudder 42°, graded case; reports in `TestResults/archive/tack_paper_report_*`.

| Wind, close-hauled sheet | Grade | Within limit | Entry | Exit / entry | Mean / entry | Back to 80 % | Helm |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 17.9 kn, 20° (the test) | 79.0 % | 3/5 | 2.04 m/s | 0.75 | 0.74 | 9.5 s | 3.1° |
| 15 kn, 20° | 76.6 % | 3/5 | 1.70 m/s | 0.79 | 0.76 | 9.0 s | 1.9° |
| 17.9 kn, 10° | 79.9 % | 4/5 | 2.25 m/s | 0.73 | 0.77 | 9.8 s | 4.1° |
| 15 kn, 10° | 89.0 % | 5/5 | 2.31 m/s | 0.83 | 0.81 | 8.7 s | 2.7° |
| Study (Semb 2025) | | | 2.43 ± 0.45 | 0.92 ± 0.20 | 0.87 ± 0.12 | 7.6 ± 1.4 s | 3.3 ± 3.0° |

- 15 kn is an inference, not data: the study's 9.2 m/s is from a weather station of unstated height, and a 1/7 power
  law from 10 m gives about 15 kn at the sail's height. The test uses 17.9 kn at every height.
- Neither change alone helps much. Together every check is within limit. With the sheet at 10° the sailor does not
  pull in any further while turning (`turnSheet` is 10°).
- The combination was picked after seeing results and the test sailor's trim moves this grade by about 30 points, so
  it is not evidence that the physics is right. The test keeps 17.9 kn and 20° until the author chooses.

## Upwind angles against Day's curves (2026-12-11)

The speed test with its legs changed for one run (9 and 12 kn at 40 to 60°; nothing else changed; report in
`TestResults/archive/speed_report_upwind_angles_2026-12-11.txt`). Day's curves are calculations; 40° is read from the
same figures.

| Course | 40° | 43° | 46° | 50° | 55° | 60° |
| --- | --- | --- | --- | --- | --- | --- |
| 9 kn: sim - Day | -2 % | -3 % | -3 % | -2 % | -2 % | 0 % |
| 9 kn: leeway | 3.7° | 3.4° | 3.1° | 2.7° | 2.4° | 3.0° |
| 12 kn: sim - Day | -8 % | -8 % | -7 % | -6 % | -5 % | 0 % |
| 12 kn: leeway | 5.9° | 5.2° | 4.3° | 3.6° | 3.1° | 2.7° |

- At 9 kn (no depowering) the sim is within 3 % at every angle.
- At 12 kn the gap grows towards the wind. There the sailor flattens the sail to 0.72 to hold 8° of heel (chosen
  limit) and the leeway rises. Which of the depowering, the heel and the leeway costs the speed is not separated.
- The 60° legs have the board 25 % up (the test's rule from 60°), so they are not quite like the others.

## Grades over time

Runs of 2026-12-04, after the fixes to blades, mass, wind drag, depowering, sail force position and heel:

| Category | Grade | Within limit | Lowest graded checks |
| --- | --- | --- | --- |
| Hydrostatics | 86.6 % | 57 / 67 | prismatic coefficient 46 %, midship coefficient 66 %, LCB/LCF 66 % |
| Sail aerodynamics (wind tunnel part 93.8 %) | 96.0 % | 53 / 53 | tunnel drive at AWA 170°, sheet 90°: 77 % |
| Hydrodynamics | 97.1 % | 11 / 11 | pitch damping ratio 89 % |
| Speed (run with the resistance at the hull) | 91.6 % | 11 / 13 | 45° at 6 kn 66 %, 45° at 9 kn 73 % (both outside the limit) |
| Buoyancy modes: columns / plane | 83.7 % / 86.5 % | 46 / 58, 57 / 67 | columns: grid independence 0 % |

The boat is 167 kg all-up since these fixes (156 kg before): 6.5 kg of fittings and 5 kg of sailor's clothing, after
Day's 79.5 kg boat without sail. The Laser hull references are interpolated at the displaced volume, so they moved
with it. The hiking check now compares the moment per sailor mass (Taylor: 712 ± 38 N·m at 79.4 kg): 782 N·m against
762 for our 85 kg (92 %). Unadjusted it is 10 % above Taylor's figure.

Before this, hydrostatics and the wind tunnel gave 100 % to anything inside its limit, so their overall figures read
higher (98.8 % and 100 %) from the same measurements. `history.csv` (`overall_pct` and the group columns) and the
hydrostatics and tunnel columns of `suite_history.csv` mix the two rules: compare grades only from 2026-12-03 19:04 on.

## Hydrostatics

Hydrostatics, static step: the report also splits the vertical force at rest by script (boom and sail, mass model,
hull buoyancy, foils, wind drag, hull hydrodynamics, added mass; read by force taps between the scripts, as the helm
probe does) and gives ρ g V of the measured displaced volume. On 2026-12-07 buoyancy carried all 1638 N, every other
script 0, and the volume error was 0.0 % in two runs; if the +2.8 % failure comes back, this line shows whether a force
or the volume measurement is at fault.

Hull lines (2026-12-07): the hull below the waterline was reshaped toward Day's Laser coefficients (finer ends, harder
bilges, bottom lifted aft; script and before / after pictures in `Blender/archive/hull_lines_2026-12-07/`, the earlier
hull in `Blender/backup/`). Five smooth shape parameters were fitted to Day (2017) Table 2 at 162.9 L, level trim, with
the hull's own geometry, by rays through the mesh in Blender (that calculation reproduced the Unity report to 0.3 %); a
first fit with 40 % narrower ends matched better but left a crease at the waterline and was not kept. Results in Unity:
Real Laser 11/11 (6/11), Cp 0.561 (0.595; Day 0.537), Cm 0.749 (0.706; 0.758), centre of buoyancy 53.1 % (55.0 %; 53.1 %),
waterplane 2.92 m² (3.03; 2.87). The boat now floats 0.78° bow up (0.44°, limit 0.5°): its centre of mass, which was
not moved, sits 2.9 % of the waterline length behind the new hull's centre of buoyancy. Bow-down trimmed rows now lose
less wetted area than the paper's (-4.9 % against -8.4 %).

Second hull-lines fit (2026-12-07, `Blender/archive/hull_lines_2026-12-07b/`): every hull-shape check of this test is
recomputed offline (`grade.py`: the mesh cut exactly at the water plane, as plane-mode `MeasureFlat` does; the 7.5° heel
moment in `heel.py`, which reads 2 to 3 % above Unity and is scaled by 0.968) and seven smooth shape strengths are fitted
to them (`fit.py`, Nelder-Mead; cost = sum of squared error/limit with a steep penalty past 0.9 of a limit). Hydrostatics
92.5 %, 67/67 (was 88.7 %, 59/67). Finer bow waterline, fuller stern end, deeper forefoot; the bow-down rows now lose
-6.7 / -8.6 % of wetted area (paper -8.4 / -10.3 %), and the boat floats 0.47° from the transom-touching trim. Nothing is
left with a wide margin: Cp, Cm, the heel moment and the trim at rest each sit at about 0.95 of their limits.

Why it floats bow up (checked 2026-12-07, nothing changed). The only measured fore-aft mass position found is Day (2017):
the boat with mast and boom but no sail or sailor, 79.5 kg, has its centre of gravity at the forward end of the cockpit
(no distance given). In the hull mesh the cockpit starts 2.02 m behind the bow tip on the centreline but about 2.26 m 20 cm
off it, and the sim's boat without sailor (82 kg) is at 2.26 m: within that landmark. The sailor (85 kg) sits 0.86 m behind
the hull's mesh centre, a seat that is assumed (moved 10 cm forward on 2026-12-01 to pass this check). Floating level
would need the sailor about 36 cm further forward. Day and Nixon's "level trim" is a chosen waterline (transom just
touching), not a measured attitude, and no source gives the trim at rest with the sailor aboard, so the 0° target is
also an assumption.

Since 2026-12-07 the check targets that definition instead of 0°: the hull alone is pitched, at this boat's displaced
volume, until the lowest point of the transom (the lowest centreline vertex where the bottom turns up into the raked
transom; the aftmost vertices are the deck's lip and are skipped) is at the water surface. The rounded corner spans about
2.5 cm of height, so the target is uncertain by about ±0.5°. First result: target +0.25° bow up, floating +0.78°, transom
1.6 cm under, 0.54° off (limit 0.5°).

## Speed test

Results of 2026-12-05 (grade 95.7 %, 17/17), speeds in knots, wind the same at every height. "Gradient" is the
graded run of the same morning with the wind weaker towards the water (91.6 %, 11/13). Trim is bow up from the
floating pose; planing lift is the hull's speed-dependent vertical force (beyond still-water buoyancy) as a share of
the weight (negative: the hull squats, as in the tank below about 6.5 kn).

| Wind | Course to the wind | Sim | Gradient | Day (2017) | Measured | Trim° | Planing lift | Froude |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 6 kn (3.1 m/s) | 45° | 3.38 (-9 %) | 3.19 | 3.70 | | -0.2 | -18 % | 0.28 |
| 9 kn (4.6 m/s) | 45° | 4.61 (-6 %) | 4.37 | 4.90 | 4.88 | -0.1 | -27 % | 0.39 |
| 9 kn | 150° | 4.32 (-2 %) | 3.87 | 4.42 | 5.97 | -0.2 | -25 % | 0.36 |
| 12 kn (6.2 m/s) | 45° | 4.79 (-9 %) | 5.15 | 5.25 | 5.31 | -0.2 | -27 % | 0.40 |
| 12 kn | 90° | 7.05 | 6.22 | | 7.35 | 1.2 | -3 % | 0.59 |
| 12 kn | 120° | 6.03 | | | 8.2 | 1.0 | -17 % | 0.51 |
| 12 kn | 150° | 5.34 (-2 %) | 4.82 | 5.44 | 7.36 | 0.5 | -25 % | 0.45 |
| 15 kn (7.7 m/s) | 45° | 5.06 (-4 %) | 5.19 | 5.25 | | 0.1 | -27 % | 0.43 |
| 15 kn | 90° | 9.45 | | | | 0.3 | -10 % | 0.80 |
| 15 kn | 120° | 7.86 | | | | 1.0 | 1 % | 0.66 |
| 18 kn (9.3 m/s) | 120° | 10.09 | | | | 0.3 | -15 % | 0.85 |

The same run repeated with the same code gave the same speeds to 0.01 kn. With the hull carry-over of the board's lift
(15:19 the same day, 95.5 %, 17/17) every speed is within 0.02 kn of this table; leeway upwind is 0.7 to 0.8° less
(9 kn 3.8 to 3.1°, 15 kn 4.5 to 3.7°) and the rudder angle 0.7 to 0.9° more (9 kn 1.3 to 2.0°, 12 kn 2.3 to 3.1°,
15 kn 1.9 to 2.8°).

- All graded legs are 2 to 9 % below Day. The wind is now the same at every height, so the sail gets the 10 m wind
  (faster off the wind and in light air) and so do the hull and sailor (slower once overpowered: at 12 kn upwind the
  wind drag is 43 N of the sail's 104 N drive, and the sailor already flattens the sail to 0.75).
- Wind drag on hull, mast and sailor is a third of the sail's drive at 6 kn upwind (12 of 37 N) and almost half at 15 kn
  (61 of 137 N). Its areas and coefficients follow Day; how Day's wind varies with height is not stated in the paper
  (a text search found nothing), so whether his hull sees the same wind is not known.
- Planing legs (12 kn and more at 90° and 120°, not graded: Day gives no reaching speeds). The sim reaches 9.5 kn on a
  15 kn beam reach and 10.1 kn on an 18 kn broad reach, past hull speed (Froude 0.4). The bow is up only 0.3 to 1.2°,
  where the tank measured 2.9 to 3.2° at 8 to 9 kn: the sail's force, high above the hull, pushes the bow down, and the
  automatic sailor stays at its starting spot instead of moving aft as sailors do. Resistance above 9 kn continues the
  tank's last slope (not measured).
- 12 kn at 120° is 6.0 kn against 8.2 measured (-26 %), slower than the beam reach. The sail coefficients there match
  the ORC table (drive 1.12 at 90° apparent; `docs/sail-model.md`), and the force balance closes (drive 136 N, hull
  121 N). The measured run had waves; at 150° the measurement is 26 to 35 % above both Day and the sim, a gap Day puts
  down to surfing and measurement error. The earlier race-table comparison was 24 to 32 % slow on the same reach.
  Not explained by anything checked here; candidates: waves and surfing, the sailor moving aft and pumping (not
  modelled), the extrapolated resistance, the sail's drive with the boom far out.
- The measured downwind speeds are far above both the sim and Day's calculation; Day suggests surfing and measurement
  error among the causes. The sim's speed test is on flat water.
- The sail model was fitted upwind to the ORC table that Day also uses, so upwind agreement is not an independent
  test of the sail.

### Speed variants

20:16, wind the same at every height, change in kn against the model as it is:

| Changed | 9 kn, 45° | 9 kn, 150° | 15 kn, 45° |
| --- | --- | --- | --- |
| Model as it is (kn) | 4.61 | 4.32 | 5.04 |
| No wind drag on hull, mast and sailor | +0.60 | -0.08 | +1.20 |
| Hull wind drag by cross flow (Windage > Hull Cross Flow) | +0.16 | -0.04 | +0.45 |
| Sailor holds 10° of windward heel | 0.00 (not reached upwind) | +0.04 | |
| Hull yaw moment not topped up to Day's | 0.00 | | 0.00 |
| No mast bend | -0.04 | | -0.01 |
| Depowering with the sheet alone | | | -0.28 |

- Cross flow: the wind along the hull meets its front area and the wind across it the side area, each pushing its own
  way, instead of Day's |sin β| blend along the wind. Wind drag along the boat 25 -> 18 N at 9 kn and 61 -> 39 N at
  15 kn; 9 kn upwind 4.77 kn (Day 4.90, measured 4.88), 15 kn 5.49 (Day 5.25). Neither law is measured for a Laser hull,
  so the two bracket the hull's share: up to 0.16 kn at 9 kn and 0.45 kn at 15 kn.
- Depowering with the sheet alone is now 0.28 kn slower at 15 kn (0.00 on 2026-12-04, with the wind gradient).

Run of 2026-12-04 (with the wind gradient, before the variants above were rerun), for comparison: no wind drag +0.37 /
-0.02 / +0.66, wind the same at every height +0.25 / +0.46 / -0.13.

- (2026-12-04, gradient) With no wind drag, 9 kn upwind was 4.73 kn against 4.75 before the fixes: the added mass, smaller blades and other
  changes about cancel there. At 15 kn it is 5.83 against 5.64: they gain (the heavier sailor holds more sail force),
  a split that was not measured one by one.
- Mast bend and the yaw moment change the rudder angle (about 2° and 0.2° of weather helm), hardly the speed.

### Earlier one-off runs

Before the fixes: a run with uniform wind (2026-12-03, 13/13) and one against a race-course
planning table (pace in minutes per mile, no source or sea state given; `pace_table_report.txt`: speed made good upwind
-11 to +14 %, 120° reach 24 to 32 % slower than the table, run 13 to 29 % slower, board down). An offline balance made
then put the slowness off the wind against Day mostly to wind over height (+8 to +17 % with uniform wind), then the
centreboard (+2 to +5 % half up, now R / F). Against the race table and the measurements about 7 % on a 17 kn reach was
left even so: likely waves, surfing and pumping, which Day also leaves out. These were not repeated.

## Helm probe

**Run of 2026-12-05, uniform wind (gradient removed), hull carry-over on; carry-over off in brackets** (one extra run,
outputs not kept). The committed outputs are the carry-over-on run.

| Case | Speed kn | Leeway | Heel | Helm |
| --- | --- | --- | --- | --- |
| 45°, flat boat | 4.73 (4.81) | 3.3° (3.8) | 4° | 2.8° (2.2) |
| 45°, heel 13° | 5.21 (5.24) | 4.0° (3.5) | 13° | 3.6° (3.7) |
| 45°, heel 20° | 1.39 (1.38) | 105° (102) | 20° | 30°, rounded up and stalled |
| 45°, heel 30° | 1.59 (1.59) | 118° (118) | 31° | 20°, rounded up and stalled |
| 45°, Flat 0.6, Twist 0.3 | 4.84 (4.90) | 3.5° (4.2) | 11° | 2.5° (1.7) |
| 70°, flat boat | 6.74 (6.76) | 1.2° (1.5) | 3° | 2.2° (1.8) |
| 70°, heel 20° | 3.60 (4.47) | 6.8° (3.1) | 22° | 30° (30), rudder at its limit |

- The weather helm at 13° heel is about the same as with the gradient (3.4°, table below) and inside the on-water
  3.3° ± 1.1. The carry-over adds 0.4 to 0.8° of helm where the boat sails steadily and nothing at 13° heel.
- **The 20° heel cases now round up and stall** (with the gradient: 3.9 kn, 24° of helm at 45°; 6.5 kn, 4.8° at 70°).
  Carry-over off stalls too, so the cause is the uniform wind: the whole 14 kn now reaches the sail. How the sailor's
  settling (sheet 8°, hike 0.4 while still heading up) contributes was not separated.

Run of 2026-12-04 night, with the gradient, after a correction to the probe (below). Moments in N·m, + = bow towards the wind:

| Case | Speed kn | Heel | Helm | Sail | Board | Hull | Resistance | Rudder | Rudder's moment at stall |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 45°, flat boat | 5.10 | 3° | 2.0° | 103 | 74 | 14 | -38 | -144 | 590 |
| 45°, heel 13° | 5.43 | 13° | 3.4° | 182 | 83 | 19 | -54 | -222 | 637 |
| 45°, heel 21°, sheet 14° | 4.62 | 21° | 13.0° average, not steady* | 220 | 46 | 19 | -29 | -228 | 376 |
| 45°, Flat 0.6, Twist 0.3 | 4.67 | 10° | 1.0° | 23 | 71 | 16 | -19 | -85 | 469 |
| 70°, flat boat | 6.77 | 3° | 1.8° | 208 | 59 | 11 | -77 | -191 | 1077 |
| 70°, heel 21° | 6.46 | 21° | 4.8° | 315 | 40 | 7 | -62 | -287 | 830 |

\* In this case the rudder swung between 3 and 26° during the averaging window (`helm_series.csv`), so 13.0° is an average
of a swinging rudder, not a steady helm angle. Its moments are averages of the same kind.

**Correction to the probe.** It took each step's forces about the centre of mass read *after* the step, 0.02 s of sailing
later. Now it uses the one from before the step. Predicted before the run and found: the "hull cross-flow" moment, -11 to
-18 N·m before, is 0 to -1; the sail's moment is 11 to 18 N·m lower (13° heel: 200 before, 182 now); the logged sail and
foil positions moved 5 to 7 cm forward; the residual against the foils' own forces is 0.0. The rudder's moment at stall
now uses the aspect ratio of the wet blade, as the force does (12 to 25 % lower). The boat's motion and the helm angles
are as before. The tack tests still take their moments the old way (their reported moments only).

`helm_series.csv` now starts with each case and also logs the rudder's wet fraction, area, aspect ratio, water speed and
downwash, the apparent wind, sail attack and boom angle, the sail force and where it acts, the resistance and its arm, the
sailor's controllers and the residual. At 13° heel: rudder 63 % wet (0.102 m² of 0.152, aspect ratio 2.8), water at
boat speed, downwash 1.7°, resistance 87 N acting 0.61 m to leeward.

"Hull" is cross-flow drag (about 0) plus side force and Munk moment; "Resistance" is the hull's resistance, which acts to
leeward of the centre of mass (`docs/hydrodynamics.md`, section 1); wind drag on hull, mast and sailor adds -6 to -13.
The sail's moment is mostly its drive acting 1.1 to 1.7 m to leeward of the centre of mass (boom out, heel); the board's
centre of pressure is 0.40 m ahead of it.

- **At speed the rudder has plenty in hand**: full rudder bears away to 90° in 1 to 3 s.
- **Resistance at the hull.** Until 2026-12-04 evening the hull's resistance acted below the centre of mass and turned
  the boat not at all. Acting at the hull it takes 0.5 to 1.5° off the steady helm. With it, the 21° heel case holds its
  course (53° to the wind when the rudder went over) at 4.6 kn and bears away to 90° in 2.8 s. Before, it was stuck near
  27° at 3.1 kn with full rudder and never reached 90°.
- **The trap is slow and sheeted in.** Overpowered at 30° of heel with the sheet in, the boat rounds up and stops (1.2 kn
  at 21° to the wind, sliding sideways): unchanged. The rudder's moment goes with speed squared (older runs, full-blade aspect ratio: 93 N·m at 2.2 kn, 3 at
  1 kn). Sideways drift adds to its angle, so 30° of rudder meets the water at 35 to 110° and brakes. The sheeted sail
  turns a slow boat back up: from 50°, rudder in the middle, to 25°. Letting the sheet right out gets to 90° in 9 s.
- **Mast bend.** With the full 29 cm shift at any load the boat could not get out: nearly stopped at 20°, sheet 15°,
  10° of rudder reached 30° at 1.9 kn (bend off: 90° in 11 s, 5.8 kn). Scaled with the load: 41° at 4.7 kn (30° of
  rudder: 52° at 4.0 kn, was 27° at 1.1 kn; with the resistance at the hull 60° at 4.3 kn). Munk top-up off: no change.
- Why the sail does not let go when the boat rounds up: with the sheet held, the wing model keeps nearly all its side
  force while the apparent wind comes forward from 30° to about 15° (sheet 5°), and only its drive falls. Worked out from
  the force law (`fit_sail_wing.py`), not measured; the luffing range that sets this is chosen ([sail-model.md](sail-model.md)).

### Helm assumption sweeps

Run of 2026-12-04; the three unchanged cases gave the same helm as above (2.0, 3.4, 1.8°). Steady helm in degrees,
change from the unchanged case in brackets:

| One assumption changed (model's value) | 45°, flat | 45°, heel 13° | 70°, flat |
| --- | --- | --- | --- |
| none | 2.0 | 3.4 | 1.8 |
| sail force at 27 % of the foot (33 %) | 0.9 (-1.1) | 2.2 (-1.2) | 1.1 (-0.7) |
| sail force at 39 % of the foot | 3.1 (+1.1) | 4.6 (+1.2) | 2.5 (+0.7) |
| no mast bend (10.6° rake) | 0.2 (-1.8) | 1.3 (-2.1) | 0.9 (-0.9) |
| mast rake 7.6° | 1.1 (-0.8) | 2.4 (-1.0) | 1.4 (-0.4) |
| mast rake 13.6° | 2.9 (+0.9) | 4.4 (+1.0) | 2.2 (+0.4) |
| no board downwash on the rudder (0.6) | 0.2 (-1.7) | 1.6 (-1.8) | 1.0 (-0.9) |
| full downwash (1) | 3.2 (+1.2) | 4.6 (+1.2) | 2.4 (+0.6) |
| rudder meets 90 % of the flow (100 %) | 2.9 (+1.0) | 4.4 (+1.0) | 2.5 (+0.7) |
| whole rudder under water (partly, from the water height) | 0.6 (-1.4) | 1.4 (-2.0) | 0.8 (-1.0) |
| **range** | **0.2 to 3.2** | **1.3 to 4.6** | **0.8 to 2.5** |

- **Quote helm with its range**: for example 3.4° (1.3 to 4.6) at 13° of heel. It is what single changes span, not an
  error bar: combinations were not run, "no mast bend", "no / full downwash" and "whole rudder under water" are bounds
  rather than likely values, and the model's missing parts (a heel-only hull moment, a sail force that moves with the
  attack angle) are not in it.
- **Speed hardly notices**: 0.11 kn at most between any two variants of a case. Speed tests cannot choose between them.
- The force position and mast rake move the sail's moment (13° heel: 182 N·m; -60 / +62 for the force position, -104
  without bend). Downwash, inflow and wetted area leave it alone and change the angle the rudder needs.
- Predicted before the run, mostly at 45°: force position ±58 N·m, ±1.2 to 1.3° (found 49 to 62 N·m, 1.1 to 1.2°); no
  mast bend about -100 N·m, -2° (-82 / -104, -1.8 / -2.1); rake ±3° ±0.9° (0.8 to 1.0); downwash -1.7 / +1.1°
  (-1.7 to -1.8 / +1.2); inflow 90 % +1.1° (+1.0); fully wet up to -2° (-1.4 to -2.0). At 70°, where the rudder is
  faster and so stronger, every effect is about half to two thirds as large.
- "Whole rudder under water" uses the mesh's 0.152 m² blade, which may be larger than a class rudder (read from a
  drawing not to scale, not measured), so it may overstate that effect.
- The 21° heel and depowered cases were not swept.

### With the refill delay (2026-12-05)

Probe rerun with the sail's 0.3 s refill delay (`docs/sail-model.md`); the tables above were not redone. Most steady
cases and manoeuvres are within 0.1 kn and 1° of 2026-12-04, with two exceptions:

- **45° with 20° of heel got worse**: steady 3.9 kn (was 4.6) and 24° of helm (was 13°), 5.3° of leeway; bearing away to
  90° takes 4.4 s (was 2.8), or 5.2 s with the sheet eased (was 2.4). The likely reason, not checked: the sail there works
  near its luffing range, and emptying at once while filling slowly lowers its average fill when the angle wavers.
- 45° / 13° heel, bearing away with the sheet eased: after 10 s the boat is at 2.0 kn (was 4.8); the time to 90° is the same.

## Held-boat forces

`captive_report.txt`, `captive.csv`. A to D below are the run of 2026-12-04; mirrored cases agree within 2 %. Rerun
2026-12-07 (new hull lines, hull carry-over of board lift since 2026-12-05): rudder 4 % above the Finn figures, and in C
the side force (322 N at 4°, 827 N at 10°) acts 0.10 m behind the middle of the waterline (-0.025 and -0.028 lengths).

**A. Rudder**, upright, no leeway, 2.315 m/s, beside Finn rudders in a towing tank
([Persson et al. 2018](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2018-04__Persson_et_al___Performance_Evaluation_and_Ranking_of_7_rudders.pdf)):

| Rudder | 1° | 2° | 5° | 10° |
| --- | --- | --- | --- | --- |
| Sim side force (N) | 19.1 | 38.3 | 95.8 | 191.6 |
| Finn, measured (N) | 19.4 | 38.8 | 96.9 | 194 |

Within 2 %. Read it as "the right size", not validation: another class, its blade area not read, and the sim's blade is
only 65 % wet here (0.106 m²). Heel takes force away: at 5° of rudder 94 / 80 / 57 N at 10 / 20 / 30° of heel.

**B. Bare hull**, 2.5 m/s. At 4° of leeway the side force and Munk moment are 15 / 19 / 26 / 38 N·m at 0 / 10 / 20 /
30° of heel, as Day's formula (the sim uses it, so this checks code only). Side force about 10 N. **At no leeway the
only moment from heel is the resistance's, -8 to -11 N·m (bow away from the wind), -20 at 3 m/s.** Keel yachts measured
in tanks also have a hull-shape moment from heel, towards the wind; the sim has none. Its size for an ILCA is unknown.

**C. Hull, board and rudder centred**, 2.5 m/s. The water's side force (276 N at 4° of leeway, 706 N at 10°; hull
10 and 40 N of it) acts **0.19 to 0.22 m behind the middle of the 3.77 m waterline**: -0.049 and -0.052 lengths
upright, -0.057 at 20° heel and 4°. The 470 dinghy's tank tests put it ahead of its hull centre, +0.050 and +0.017
lengths ([Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)).
The gap is about 0.07 to 0.1 lengths. It may be real or may be the boats: the 470's board, rig and hull differ, its
reference point (2.25 m ahead of the transom) is not defined the same way, and its figures were read by eye. A point
further aft means *less* weather helm for the same sail force. Board position on a real ILCA would help settle it.

**D. Sail against heel**, 14 kn, 45° off the bow, sheet 15°, boat 2.5 m/s. Turning moment about the middle of the
waterline 169 / 244 / 292 / 309 N·m at 0 / 10 / 20 / 30° of heel. The rise is 0.90 / 0.81 / 0.73 of drive x height x
sin(heel): the force point swings out as that geometry says, while the sail force itself falls with heel and moves
down. The 470 tunnel tests also fall below the simple formula at 30°. This is geometry the sim should get right, and does.

**E. Turning** (added 2026-12-07), upright, board down, rudder centred, no leeway at the centre of mass: the boat is held
at a speed and turned at a steady rate, as on a rotating arm. Yaw inertia 139 kg·m² plus 20 kg·m² of hull added inertia.

| Speed | Rate | Moment N·m | Rudder | Board | Hull | Rudder flow angle, sim / geometry | N_r N·m·s |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 2.5 m/s | 5°/s | -210 | -162 | -24 | -24 | 4.0° / 3.4° | 2410 |
| 2.5 m/s | 15°/s | -646 | -500 | -71 | -75 | 11.7° / 10.2° | 2469 |
| 2.5 m/s | 30°/s | -858 | -557 | -142 | -158 | 22.4° / 19.8° (rudder stalling) | 1639 |
| 1.0 m/s | 15°/s | -173 | -113 | -28 | -33 | 26.9° / 24.3° | 662 |
| 0.3 m/s | 15°/s | -77 | -57 | -8 | -13 | 55.8° / 56.4° | 295 |
| 2.5 m/s, foils off | 15°/s | -75 | | | -75 | | 287 |

Run of 13:40, with the hull's resistance to turning (`HullHydrodynamics.hullYawDamping`); the hull column is its
cross-flow drag plus that term.
- The turn's own sideways flow reaches the foils: the rudder's flow angle follows atan(rate × 1.72 m / speed), 10 to 15 %
  larger at speed (the board's wake adds to it). Mirrored cases agree. This checks the code.
- At speed the turn is damped hard, mostly by the rudder (about 77 %), then board and hull (11 % each): with the rudder
  centred a turn would die out in about 0.06 s at 2.5 m/s, 0.2 s at 1 m/s and 0.5 s at 0.3 m/s. The damping falls with
  speed, since every part's force goes with speed times the turn's sideways flow.
- Before the hull term (13:33 run) the bare hull gave 16 N·m·s, all from its cross-flow drag: its Munk moment uses only the
  leeway at the centre of mass, so a turn without leeway got none. With foils off a turn now dies out in 0.55 s, not 10.

## Tack test

The sailor holds the sail flattened to 0.7 and twisted to 0.19 through every case, and wind drag on hull, mast and
sailor is on.

Results of 2026-12-04 with the fixes (speed in kn: when the rudder moves, head to wind, 8 s after the turn). The morning
run, with the full sail and without the fixes, also gave 4 of 5 clean on flat water and 4 of 4 in waves.

| Case | Sea | Rudder | Sailor | Head to wind after | New course after | Speed | Largest heel | Outcome |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | flat | 30° | sheet held | 1.5 s | 3.0 s | 5.3, 3.5, 5.2 | 13° | clean |
| 2 | flat | 20° | sheet held | 2.2 s | 5.5 s | 5.3, 2.9, 5.0 | 7° | clean |
| 3 | flat | 15° | sheet held | 3.1 s | 11.5 s | 5.3, 2.3, 5.0 | 8° | clean, almost stopped |
| 4 | flat | 15° | sheet pulled in while turning up | 2.3 s | 6.1 s | 5.3, 3.6, 5.0 | 11° | clean |
| 5 | flat | 30° | weight left hiked out until head to wind | 1.4 s | 2.2 s | 5.3, 3.8, 2.2 | 96° | capsized to leeward |
| 6 | waves | 30° | sheet held | 1.4 s | 4.4 s | 4.9, 4.3, 5.0 | 30° | clean |
| 7 | waves | 15° | sheet held | 5.0 s | 12.3 s | 5.4, 2.1, 5.4 | 10° | went backwards (3.7 kn), got round |
| 8 | other waves | 30° | sheet held | 1.6 s | 2.8 s | 4.8, 3.5, 5.3 | 19° | clean |
| 9 | other waves | 15° | sheet held | 4.3 s | 13.8 s | 5.0, 1.3, 5.0 | 16° | went backwards (2.0 kn), got round |

**Run of 2026-12-05 17:31** (uniform wind, angular damping 0): 4/5 clean on flat water, 4/4 in waves, as above, but
slower. Entry 4.9 kn on flat water (5.3); flat cases 1 to 4 reach head to wind in 1.7, 2.6, 3.9, 2.4 s at 2.8, 1.8, 0.6,
3.0 kn, and cases 2 to 4 now go backwards, as do 5, 7 and 9. Case 5 (weight left out) is still knocked down. Many things
changed since 2026-12-04 (wind gradient removed, refill delay, hull carry-over, damping and more), so no difference here
is the effect of any one of them. The tables above and below are of 2026-12-04.

Speed lost between the rudder moving and head to wind, flat water (kn; negative = that force pushed the boat on;
"other" now includes the wind drag):

| Case | Hull resistance | Centreboard | Rudder | Sail | Other | Total |
| --- | --- | --- | --- | --- | --- | --- |
| 1: rudder 30° | 0.91 | 0.59 | 0.02 | -0.24 | 0.51 | 1.79 |
| 2: rudder 20° | 1.13 | 0.59 | -0.06 | -0.02 | 0.81 | 2.45 |
| 3: rudder 15° | 1.30 | 0.50 | -0.06 | 0.21 | 1.07 | 3.02 |
| 4: rudder 15°, sheet pulled in | 1.46 | 0.77 | -0.17 | -1.30 | 0.97 | 1.73 |

What it shows, for this sim:

- **All nine runs got through head to wind**, but at 15° of rudder the boat now nearly stops or goes backwards (cases
  3, 7 and 9).
- **Full rudder does not stall it.** The boat starts turning as the rudder goes over, so the stern moves sideways and the
  rudder meets the water at only 2 to 5° at most in the first 2 s (stall is 14°). 30° got round soonest.
- **Pulling the sheet in while turning up** kept the sail drawing: 3.6 kn head to wind instead of 2.3 (rudder 15°).
- **The weight is the delicate part.** Left hiked out (case 5), the boat capsizes after the turn. A first version of the
  sailor (morning of 2026-12-04) hiked 80 % out as soon as the bow crossed, before the sail had filled: 6 of its 8
  tacks capsized to windward.

How far to trust it: one wind strength, a scripted sailor, and four tacks in waves are a small sample. How fast a real
ILCA turns and what it loses are not known here; the added yaw inertia (about 19 kg·m²) is an estimate, and nothing in
yawed motion is validated. Going backwards at up to 4 kn over the ground in case 9 is doubtful (motions in waves are
unvalidated). Roll tacking was not tried, and the sim has no way to back the sail by hand.

## Tack comparison

Close-hauled is 40° off the wind over ground, half the study's mean course change (80°), and coming out of a turn the
sailor looks 0.35 s ahead by the turn rate (half the time the rudder takes to come back), so it settles on the new course
instead of swinging past it.

Only the flat-water 42° tack is graded; limits are about two standard deviations of the study's tacks. Run of 2026-12-04
(the first version of the sailor in brackets: close-hauled 45°, assumed, and no look-ahead):

| Check | Sim | Study | Limit | Grade |
| --- | --- | --- | --- | --- |
| Entry speed over ground | 2.27 m/s (2.75) | 2.43 | ± 0.45 | 91 % (82 %) |
| Exit / entry speed | 0.93 (0.73) | 0.92 | ± 0.20 | 99 % (77 %) |
| Mean speed over 10 s / entry | 0.87 (0.83) | 0.87 | ± 0.12 | 100 % (92 %) |
| Time back to 80 % of entry speed | 7.8 s (7.1) | 7.6 | ± 1.4 | 97 % (91 %) |
| Steady weather helm before the tack | 0.8° (2.1) | 3.3 | ± 3.0 | 79 % (90 %) |

**2026-12-05, wind the same at every height: grade 47.6 %, 1/5** (91.8 %, 5/5 the same morning with the gradient).
Entry speed 1.66 m/s, exit / entry 0.49, mean / entry 0.64, no recovery to 80 % within the window, helm 1.2°. The
study's 17.9 kn now reaches the sail in full; with the gradient the sail's centre of effort (about 2.8 m up) got 0.88 of
it, about 15.8 kn. The boat is not overpowered before the tack (heel 0°, hike 0.88, sheet 20°, flat 0.7, twist 0.19)
but sails slow and high: 3.1 kn, heading 32.5° off the true wind with 7.5° of leeway to make good 40° (with the
gradient 4.3 kn, 35.5° and 4.5°). Slower foils need more leeway for the same side force, which turns the bow higher
still. The rudder meets the water at 5.6° while the tiller shows about 1°: leeway takes the rest, so high leeway also
lowers the measured helm. It goes backwards in every tack. The study's 17.9 kn is kept (author's choice, 2026-12-05).

**2026-12-05, with the hull carry-over of the board's lift** (`docs/hydrodynamics.md`): **79.7 %, 3/5**. Before the
tack 4.0 kn, heading 34.5° off the wind, about 5.5° of leeway, heel 5°, fully hiked. Entry 2.06 m/s (80 %), exit /
entry 0.76 (80 %), mean / entry 0.74 (outside), back to 80 % in 9.2 s (outside), **weather helm 4.05°** (94 %, study
3.3). No tack goes backwards on flat water; one in waves does. The approach has two states (slow and high, or faster and
lower) and a 13 % stronger board moved it from one to the other, so the helm jump (1.2 to 4.05°) is far larger than
the 0.7 to 0.9° the same change gives in the speed test. Treat the helm agreement as a hint, not a match.

**2026-12-05 17:05, every force logged through the tack** (the series now carries the running impulse of each force;
no model change): 79.4 %, 3/5. Flat water, 42° of rudder, speed change in knots from the rudder moving to the slowest
point (3.5 s) and from there to 12 s; steady force before the tack in newtons (negative = holds the boat back):

| Force along the boat's velocity | Steady N | To slowest | Slowest to 12 s |
| --- | --- | --- | --- |
| Wind on hull, mast and sailor | -69 | -2.91 | -4.73 |
| Sail | +140 | +0.22 | +10.66 |
| Hull resistance | -33 | -0.43 | -1.16 |
| Centreboard, drag / lift | -21 / -2 | -0.94 / +0.77 | -2.67 / +0.85 |
| Rudder, drag / lift | -6 / -6 | -0.53 / +0.36 | -0.66 / +0.66 |
| Hull side force and cross-flow | -1 | -0.35 | -0.49 |
| Water's added mass | 0 | +0.56 | -0.71 |
| Total | +1 | -3.25 | +1.75 |

The measured change of speed is -3.16 and +1.85 (the forces are taken along the velocity at the start of each step).

- Wind on hull, mast and sailor is the largest drag, before and during the tack: twice the hull resistance when steady.
  It gets the full 17.9 kn at 0.2 to 1 m above the water.
- In the recovery the automatic sailor also loses drive: it has eased the sheet to 56° and pulls it back in at 30°/s,
  and from about 8 s it points near 30° off the wind instead of 40°, where the sail gives 54 to 89 N against 140 N.
  These are the test's sailor, not the model; their share was not measured by changing them.

**2026-12-05 17:28, the boat's Rigidbody angular damping set to 0** (by the author; it was 0.05, Unity's default, on top
of the modelled damping): **83.8 %, 5/5** (79.4 %, 3/5 the run before, 79.7 % the one before that). Entry 2.06 m/s as
before, exit / entry 0.79 (0.75, 0.76), mean / entry 0.76 (0.74, 0.74; only just inside the limit of 0.75), back to 80 %
in 8.4 s (9.2, 9.2), weather helm 4.06°. The two earlier runs agreed within 0.05 s and 0.01 on these, so the change is
larger than their repeat scatter. At the tack's peak turn rate the damping was only about 7 N·m (rigid yaw inertia
197 kg·m²); why it matters this much was not isolated, and it acted on roll and pitch too. The force split above is of
the 0.05 run.

**2026-12-05 evening, hull inertia and the sailor's movement** (`BoatMassModel`; four runs, flat 42° tack):

| Settings | Grade | Exit / entry | Mean / entry | Back to 80 % | Course change |
| --- | --- | --- | --- | --- | --- |
| Hull as box x 1.6 (as before) | 84.0 %, 5/5 | 0.81 | 0.76 | 8.5 s | 84° |
| Hull as mesh shell (default now) | 65.2 %, 3/5 | 0.70 | 0.77 | not in window | 99° |
| Shell and Sailor Reaction | 56.5 %, 2/5, knocked down | 0.48 | 0.69 | not in window | 117° |

Yaw inertia fell from 215 to 136 kg·m². The boat turns faster and gets through head to wind with more speed, but the
test sailor's steering (look-ahead and gains chosen for the slower boat) overshoots the new course. With the reaction on,
the sailor crossing the boat moves it too; the test sailor was not written for that. Nothing was retuned.
A longer look-ahead (0.7 s, 2026-12-07) made it worse (58.3 %, 2/5, course change 107°): the turn ended at head to
wind and the boat still swung past the new course, so the overshoot happens after the sailor's turn, in the
course-holding steering or in the boat's own yaw.

**2026-12-07, a sailor who can sail with the reaction on.** The body now has a top speed (`SailorPose.hikeMaxSpeed`,
2.5 hike per second, assumed) and the test sailors move gently (gains chosen; `CHANGELOG.md`). Why the old ones
failed: hiking out throws the sailor's upper body to windward, and the push back rolls the boat to leeward first, before
the weight starts to right it; the boat is also pushed sideways (at 1.5 kn, a sailor crossing at 2 m/s moves the 167 kg
boat about 1 m/s the other way). The old sailors answered heel with more righting moment than the hull itself has
(0.04 per degree is about 31 N·m per degree; the hull gives about 23), so with the lag of the body they pumped the
roll: a death roll at 150° in 9 and 12 kn. Damping against the roll rate alone made it worse upwind in 6 kn (the
sailor chased the boat's first, wrong-way roll).

| Sailor, reaction | Speed | Tack comparison | Clean tacks | Exit / entry | Course change |
| --- | --- | --- | --- | --- | --- |
| old, off (baseline) | 95.3 %, 17/17 | 57.5 %, 2/5 | 4/4 | 0.50 | 106° |
| old, on | 78.6 %, 13/17 | 76.6 %, 3/5 | 0/4 | 0.56 | 154° |
| stiff in the turn, gentle after, on | - | 84.8 %, 4/5 | 2/4 | 0.74 | 137° |
| gentle (kept), off | 95.3 %, 17/17 | 56.0 %, 2/5 | 4/4 | 0.51 | 113° |
| gentle (kept), on | 95.4 %, 17/17 | 51.0 %, 2/5 | 3/4 | 0.32 | 167° |

The tack comparison moves by 30 points between reasonable test sailors, so its grade measures the test sailor as much
as the boat. The reaction stays off.

**It is not a steering overshoot (checked 2026-12-07).** "Course changed" is the study's measure: the direction of
travel over the ground, 1 s at each end of the window, not where the bow points. In the graded tack the bow comes to
at most 44 to 45° off the wind on the new tack (the sailor aims at 40°), with the reaction off and on. The rest of the
113° (off) or 167° (on) is the boat moving sideways: it nearly stops head to wind (0.2 / 0.4 kn), the centreboard
meets the water at 58 to 130° and is stalled, and at the end of the window the leeway is still 23 to 35° (off) and
58 to 100° (on, partly going astern). With the reaction on the leeway is already 35 to 62° while the boat turns up
(6 to 23° off): the sailor crossing the boat pushes the hull sideways. So the excess course change is the slow, sliding
start after the tack (the acceleration probe's 49° of leeway from 0.5 kn), not the test sailor's steering. Earlier
"overshoot" notes in this file (99°, 107°) were the same course-over-ground measure, and their headings were not checked.

**2026-12-07, keeping speed through the turn.** With the hull's turning resistance (Clarke) the graded tack fell to
53.5 % (exit / entry 0.40). Split from the series, 0.6 to 3.0 s (N·s along the velocity): wind on hull, mast and
sailor -141, board drag -58, sail -50, hull cross-flow -29, added mass -25, resistance -17. Two changes, run one after
the other:

| Change | Grade | Exit / entry | Lowest forward | Board's share of the first 1.5 s |
| --- | --- | --- | --- | --- |
| Before | 53.5 %, 2/5 | 0.40 | 0.40 kn | 1.26 kn |
| Turning terms of added mass (`AddedMass.turningTerms`) | 56.1 %, 2/5 | 0.47 | 0.59 kn | 1.00 kn |
| and the sailor facing across (`Windage.sailorFacesAcross`) | 57.5 %, 2/5 | 0.50 | 0.85 kn | 0.99 kn |

Speed 95.3 % (17/17; legs within 0.02 kn), hydrodynamics 97.1 % (11/11; towed push into waves lowest 3.22 -> 3.31 kn).
What is left: the test sailor turns 106° (study 80°), keeps the sail flattened (0.70) through the recovery and does not
roll-tack; the board is still stalled (attack 45 to 70°) while the boat is nearly stopped near head to wind.

**2026-12-07, where the graded tack loses its speed.** Impulse along the motion, read from `tack_paper_series.csv`
(graded case, hull of the second refit). Rudder over to head to wind (1.5 s): centreboard about 1.0 kn (lift and drag as
it turns the boat's momentum; it meets the water at up to 15°), wind on hull, mast and sailor about 1.0 kn (52 N head to
wind: hull front 21 N, sailor 19 N, mast 5 N, estimated from the drag areas), hull resistance 0.4 kn, the sail still
adds 1.1 kn. The tack report's "other" holds the wind drag, so its "centreboard largest" reading was wrong. Head to wind
to 31° on the new tack (1.7 s): 2.2 to 0.6 kn, wind drag the largest loss again and the sail a drag (the test sailor
eases to 32°, so it cannot fill before about 40°). Two one-off variants of the same run (switches on `TackTest`):

| | exit / entry | mean / entry | lowest m/s | course change |
|---|---|---|---|---|
| as it is (57.5 %) | 0.50 | 0.66 | 0.28 | 106° |
| sheet not eased after head to wind (`exitEase` 0, was 12°) | 0.52 | 0.67 | 0.35 | 104° |
| no wind drag on hull, mast and sailor during the turn (`windDragInTurn` off; a bracket, not physics) | 0.69 | 0.78 | 0.75 | 84° |
| study (Semb et al. 2025) | 0.92 ± 0.20 | 0.87 ± 0.12 | – | 80 ± 7° |

Wind drag is real and a real tack has more (the flogging sail's drag is not modelled), so it cannot be what the study's
sailor avoids. What the study's elite sailor has and the test sailor does not is a roll tack: heeling the boat and
pulling it flat drives the rig through the air. The model already has the physics for it (the sail's apparent wind
includes the rig's own motion, `BoomRig`; the sailor's weight rolls the boat), but the test sailor keeps the boat level.
The sailor's drag area does not change when crouching under the boom (assumed).

Momentum check of the same tack (1 s before the rudder moves to 3.2 s after): the impulses of all forces add to
-314 N·s and mass x change of speed is -308 N·s, so no speed is lost outside the named forces (see also
`RigidbodyCheck`). Per force: wind -245, centreboard -94 (its steady upwind drag, 19 N, is about half of that), hull
resistance -76, hull cross-flow -32, added mass -21, rudder -11, hull side force -5, sail +170 N·s.

Roll tack, tried and not kept (2026-12-07): an ungraded case in which the test sailor leans out hard on the old side from
25° before head to wind and then hard on the new side until flat. Three versions: sheet eased for heel as usual: exit /
entry 0.59, lowest 0.53 m/s (0.28), course change 91°, but heel 40° on the new side and slow afterwards (2.5 kn 10 s
on); sheet held through the roll: the boat rolled 20° to windward at head to wind (a real roll) and then on over to
86°; crossing started 5° before head to wind: 54°, exit / entry 0.48. The sailor crosses at the keyboard's hike rate
(1.8 per second plus 0.3 s smoothing), slower than a real crossing (about 0.5 s), so a scripted roll tack is limited by
the test sailor's timing and was left out rather than tuned further.

Hand tacks at 17 to 18 kn (2026-12-07 15:14 to 15:19, after the added-mass turning terms; five through the wind):
entered from 60 to 95° off the wind at 6 to 8.3 kn, so the turns were larger than the study's 80°. Speed at head to
wind 2.8 to 3.7 kn, lowest after it 0.2 to 2.4 kn (median 0.6), 1.1 to 3.8 kn 5 s later; back to 80 % of entry speed
in 2 of 5 (8 and 13 s). Most of the loss comes after head to wind. The sail backs from about 45° to -20° of the wind
(drive -30 to -65 N for about 2 s). Then the sheet is already in (24°) at 1.5 to 2 kn. The sail's side force (about
300 N) is more than the board can give at that speed before it stalls (about 130 N), so the boat crabs at 30 to 60° of
board attack, and the sail's 60 to 200 N·m of weather helm needs the rudder at 35°, itself stalled at 50 to 88°. The
same physics would hold for a real boat sheeted in before it has speed; easing for the first seconds was not tried.

**2026-12-08, one shared test sailor** (`Controls/AutoSailor.cs`, `CHANGELOG.md`). The tack tests' sailor before the
turn used to hike stiffly (0.04 per degree of heel, no roll damping, moving at once); now it is the speed test's gentle
sailor, as after the turn, unless `Stiff Approach` is on (the default, chosen by the author after this comparison). Graded flat-water tack, stiff (`TackTest > Stiff Approach` on, repeats 56.0 % exactly) against
gentle:

| | Stiff before the turn (default, author's choice) | Gentle | Study |
| --- | --- | --- | --- |
| Before the tack | 4.1 kn, 35.3° off the wind, heel +2.4°, hike full | 3.5 kn, 33.6°, heel -0.5°, hike 0.92 | – |
| Entry speed | 2.15 m/s (85 %) | 1.82 m/s (66 %) | 2.43 ± 0.45 |
| Exit / entry | 0.51 | 0.43 | 0.92 ± 0.20 |
| Mean / entry | 0.62 | 0.59 | 0.87 ± 0.12 |
| Course change | 113° | 133° | 80 ± 7° |
| Weather helm | 3.20° | 3.38° | 3.3 ± 3.0 |
| Grade | 56.0 %, 2/5 | 49.4 %, 1/5 | |

The approach again shows its two states: the gentle sailor keeps the boat flat or slightly to windward, the course-over-
ground steering then points higher and the boat settles slow. No model physics changed; this is the test sailor.

### Rigidbody check

**Rigidbody check** (`Tests/RigidbodyCheck.cs`, on whenever the boat is dynamic, 2026-12-07): after all scripts have
pushed the boat it reads the total force and torque, and at the start of the next step the new velocity and spin, and
reports any force, torque or kinetic energy Unity adds beyond integrating them (`rigidbody_check.txt`, `.csv`). First
run, the tack comparison (167 s, 11 s turning faster than 10°/s): **0.000 N, 0.000 N·m and 0.000 W** in every second
except the two where the test placed the boat (filtered out since: a hidden force over 100 N counts as a placement).
So Unity integrates exactly F = m·a and τ = I·α and takes no speed of its own, turning included. What it leaves out is
the gyroscopic term −ω × Iω of Euler's equations (Unity does not apply it): 0.8 N·m on average in yaw, at most
16.5 N·m, against 100 to 250 N·m from the rudder. Added the same day (`AddedMass.gyroscopic`, off = Unity's way): tack comparison 57.5 -> 57.7 % (2/5, flat-water tacks unchanged within 0.01), hydrodynamics 97.1 % (11/11). Over that hydrodynamics run the check (with the 100 N filter) read 0.000 N, 0.97 N·m at most, 0.000 W.
Unity check: moving `Rigidbody.centerOfMass` keeps the centre of mass's velocity, so the hull's points change speed by
ω × shift (0.36 m/s for 0.6 m at 0.6 rad/s, checked in Play). That is what momentum conservation gives, so it is not
an error.

### Stuck in irons by hand

Stuck in irons by hand (16 kn, 2026-12-07): no hand tack has been logged, so the cause is not measured. Read from the
code and the helm probe: with the sheet held in, the sail fills again from 0° of attack and its side force, acting to
leeward of the centre of mass, turns a slow boat back up (helm probe case 11 stays at 31° off the wind with 30° of
rudder; with the sheet out, case 12 bears away to 90°). The keyboard rudder went to 60° (the blade stalls from 14°) and
mostly braked (35° since 2026-12-07, after the hand-tack logs below), and going astern it must be reversed as the test sailors do. Wind drag on hull, mast and sailor takes
most of the way off. The sail cannot be held backed. The astern-flow correction (`FoilForces.asternFlow`) left the tack
test's flat-water tacks unchanged (within 0.01 kn, on and off); all 9 tacks were clean both ways.

### Tack comparison, first version of the sailor (2026-12-04)

The opening of this note was lost in an earlier edit; the surviving text follows.

, 5/5 within limit both times. Course change 80° (88°; not graded, and now close by construction).
The speed no longer drops below 80 % again after recovering (before: until about 12 s into the window). The 30° tack
recovers in 7.9 s.

Read it with care:

- **No model physics changed.** The better grade comes from the test's sailor doing more nearly what the study's did.
  Both changes were chosen after seeing the first result, then run once and kept as they came out.
- **It is not all better.** The helm check got worse (pointing higher needs less helm). In waves one of the two cases
  nearly stops head to wind (forward speed 0.07 kn, exit/entry 0.45, course change 107°); with 45° it kept 3.3 kn.
- **The 40° is inferred.** Their wind direction is estimated as the bisector of the two tacks' courses over ground, and
  the weather station's differed from it by 22°. The sim heads 35.5° off the true wind there, which is very high.
- **The study's conditions are only partly known**: wind height, waves, sail trim, sailor mass and the rudder sensor's zero
  are not given. The sail is set flat 0.7, twist 0.19 by our choice, and the wind speed is taken as the 10 m value.
- **The recovery time** is timed from the start of the window (their times only fit in the window read that way). The very
  first run timed it from the rudder moving (3.4 s, outside the limit); that was a coding error, fixed after seeing it.
- **The helm target is weak**: read from published figures, short windows next to tacks, in waves; port tack 6.6°,
  starboard -0.1°, averaged to cancel the sensor's zero (standard error about 1.1°).
- Nothing in the model was fitted to this study, but one sailor on one day is not a validation.

## Weather helm by hand

`python3 -B tools/yaw_balance.py` (no Unity). The boat holds its course when the turning moments about
the centre of mass add to zero. Few terms matter: the sail's drive acting to leeward and its side force acting ahead or
aft, the centreboard, the hull, and the rudder, which makes up the rest. The rudder force gives the rudder's angle to
the water; leeway and the board's downwash turn that into the angle on the tiller.

1. **With the sim's own sail force, positions and wet rudder** (helm probe, 14 kn): 45° flat 2.4° by hand against 2.0°
   in the sim, 13° heel 4.0 against 3.4, Flat 0.6 / Twist 0.3 1.0 against 1.0, 70° 2.2 against 1.8, 70° at 21° heel 5.5
   against 4.8: within 0.7°. (With the whole blade assumed wet the hand value was 0.6 to 1.8° low.) This checks the
   arithmetic, not the physics. The 45° / 21° heel case is left out (not steady, see the helm probe).
2. **For the study's conditions with assumed ranges** (not the sim): 2.2° in the middle of every range, 90 % of random
   draws 0.5 to 4.2°. This part still assumes the whole rudder is wet; a partly wet one would raise it by a few degrees. The inputs that matter most are boat speed, leeway, sail side force and where the sail force acts
   (fore-aft and to leeward). Study 3.3 ± 1.1°; the sim's tack comparison has 0.8° at 40° off the wind (2.1° at 45°).
3. **Downwind sail moments against the tunnel** (Magnander 2023, CC BY 4.0; local file in `ResearchMaterial/`): the
   roll moment puts the side force 3.2 m above the water, but the sim's turning moment about the mast is 2.2 to 3.6 times
   the tunnel's, and heel to windward changes the tunnel's about a third as much as that height predicts. The tunnel's
   turning moment disagrees with its own roll and pitch moments by about a factor of 3, so **do not use it as a target**
   until that is explained. It does not show that the sim is wrong.

## Capsize drill

Run of 2026-12-04: with the latest weight shift peak heel 50° at 3.2 s against 67° at 2.8 s in the video (48° on 2026-12-03); rms differences over 6 s 31 / 56 / 67° for the three shifts (28 / 49 / 61°). Nothing tuned to it.

## Acceleration probe

| Start | As it is | Sail holds its shape (luff 2°→0°, refill at once) | Foils stall at 18° | Sheet eased 10° for 5 s | Footing 55° for 5 s |
|---|---|---|---|---|---|
| 45°, 1 kn | 7.1 s to 80 % | 7.0 | 6.4 | 7.1 | 6.1 |
| 25°, 0.5 kn | 10.3 s to 80 % | 10.6 | 10.0 | 10.6 | - |

80 % is of the 5.3 kn the boat settles at from 5 kn (it stays there: the fast state is stable). From 25° and 0.5 kn the
boat slides sideways while it bears away (7.2 s to 40°): leeway 49° over the first 8 s, the board meets the water at 49°
(stalled, a flat plate), and board and rudder drag along the motion is 125 N against the sail's 100 N of drive. From 45°
and 1 kn it is 16° and 81 N against 144 N. None of the three model assumptions tried (luffing, stall angle, the
sheet) moves the time by more than 0.7 s: the slow state comes from how slow and how close to the wind the boat leaves the
tack, not from them. The rudder limit case changed nothing because the sailor never asked for more than 20°. The tack
study's elite sailor leaves the tack at 0.92 of entry speed, so never reaches this state; the sim's test tack leaves at
0.50, losing most (1.0 kn of 1.9) to the centreboard in the first 1.5 s. Roll tacking (the sailor rolling the boat
to fan the sail through the turn) is not modelled.

**2026-12-08, shared gentle sailor** (was 0.08 per degree and 0.03 per °/s): 80 % of the settled 5.3 kn after 8.7 s
from 1 kn at 45° (7.1) and 11.1 s from 0.5 kn at 25° (10.3); the other cases move by the same 1 to 1.6 s. Settled
speed unchanged (5.31 kn).

**2026-12-08, rudder stall limit** (`FoilForces.RudderStallRange`, General hull, the probe's own cases 8 and 14). From
1 kn at 45°: 80 % of the settled speed after 8.6 s (9.1 s with the rudder up to 35° and no limit), 5.41 kn at 10 s
(5.01); rudder 8° on average in the first 8 s, meeting the water at 27° (10° and 30°). From 0.5 kn at 25°: 10.7 s
(11.1), but bearing away to 40° took 9.4 s (7.4): the blade, sliding sideways at 60° of leeway, is past its stall at
any rudder angle, so only the 10° always allowed is left on that side. By hand at 1.8 kn and 6° of leeway the HUD
showed the limit at −18 / +13°; once the boat turns, the turning side opens to the tiller's end (the turn swings the
flow at the stern). The blade's stall is the first peak of its lift curve, about 16° for its wet aspect ratio of about
3; the highest point of that curve (flat plate, near 40°) gave no limit and was not kept.

## Hand tacks

First six hand tacks (2026-12-07, 16 and 13 kn, rudder 60°): within 20° of the wind the rudder at 50 to 60° gave 0 to
43 N·m of turning moment and the centreboard 74 to 84 N·m; the sum of sail, mass model and hull buoyancy (which includes
the hull's sideways water force) resisted the turn by 84 to 109 N·m in the quick tacks. The slow tack at 16 kn stayed
8.7 s near head to wind with the sail two-thirds full (sheet 29°) and went backwards at up to 2.9 kn.
Split (2026-12-07, four tacks by keyboard at 16 kn, rudder 35°, sheet left fully in at 0°, auto-trim on): the rig's yaw
moment equals the sail force's moment about the centre of mass in every row, and the mass model adds none, so the rig
part is the sail. Hull buoyancy's own part (its sideways water force; the upthrust is vertical) swings ±100 N·m and
averages 16 to 27 N·m helping or 10 to 67 N·m resisting within 15° of the wind. In the quick tack (0.8 s) the sail
resisted by 50 N·m, the hull's sideways force by 67 and the rudder by 155 (the stern swinging sideways at 36°/s turns its
flow), and the turn was carried by the boat's own yaw momentum. In the two stuck tacks the bow crossed or reached the wind
at 1 to 2 kn, the sail refilled within about 0.6 s at 10 to 20° off the wind with the boom on the centreline, and its
moment (40 to 200 N·m) turned the bow back up, a weathervane, while board and rudder near zero speed gave little; the boat
then went backwards (to -1.6 kn), the rudder's flow reversed and the held helm turned it the wrong way. So the resisting
moment at head to wind is the sail's, once it refills with the sheet in.
Backing the sail (2026-12-07): J / L push the boom out by hand (`BoomRig.pushToDeg`, at most 200 N·m about the mast,
assumed). Tried once by hand at 16 kn, stuck 12 to 24° off the wind going backwards: with the boom pushed out on the
windward side the hand held it at 40 to 48° (not the 60° asked for: the wind's torque took the rest), the sail's moment
turned the bow at up to 26°/s (130 to 190 N·m) through the wind onto the other tack in about 4 s, and the boat went
backwards to 4.9 kn. Let go while still going backwards with the sheet at 60°, it capsized (heel 100°). How fast a
backed Laser goes astern has no reference here.


## General hull model (2026-12-08)

First runs of `SimulationSettings > Hull Model = General` (nothing fitted to the Laser): tables and discussion in
`hydrodynamics.md`, section 7. Hydrodynamics 78.5 % (9/11), speed 79.2 % (11/17) with the slender-body vertical lift and
91.0 % (13/17) without it, tack comparison 64.7 % (2/5). Reports: `TestResults/archive/*_general_2026-12-08.txt`.
With thin-ship sinkage and trim (same day): hydrodynamics 84.2 % (9/11), speed 94.0 % (15/17), tack comparison 65.7 %
(2/5). Reports: `TestResults/archive/*_general_trim_2026-12-08.txt`.

## Weather helm at low speed (2026-12-09)

Question from the author: the helm feels too strong at low speed. Investigation only; no model change, nothing rerun.
Read from the code (`Water/FoilForces.cs`) and the outputs already committed.

**Steady sailing is not the problem.** The speed test (2026-12-08) holds 0.6° of rudder at 6 kn of wind, 1.7° at 9,
0.6° at 12 and 1.0° at 15 upwind, about 1° off the wind. A real Laser in light air is usually described as nearly
neutral, heeled to leeward for feel (sailing practice, not measured), so these are not too large.

**The excess is in slow states** (after a tack, accelerating, rounded up). Acceleration probe series
(`accel_series.csv`, all 14 cases, 3 510 rows, binned by boat speed). Downwash is the model's own formula
evaluated at the logged board attack (aspect ratio 3.0, carry-over gain with an assumed 0.16 m draft); the wake's
sideways offset at the rudder is 2.1 m (estimated board-to-rudder distance) × tan(leeway):

| Boat speed kn | Rows | Leeway | Board attack | Downwash at the rudder | Wake offset at the rudder | Rudder (abs.) |
| --- | --- | --- | --- | --- | --- | --- |
| 1 to 2 | 480 | 55° | 54° | 6.4° | 4.2 m | 9.6° |
| 2 to 3 | 403 | 28° | 28° | 7.4° | 1.1 m | 13.4° |
| 3 to 4 | 288 | 7.8° | 7.7° | 5.9° | 0.29 m | 14.0° |
| 4 to 5 | 210 | 3.2° | 3.7° | 3.0° | 0.12 m | 8.1° |
| 5 to 6 | 2 034 | 2.7° | 3.0° | 2.4° | 0.10 m | 0.9° |

Two things in the foil model make a slow boat need more rudder than the physics they stand for would give:

1. **Downwash with no geometry.** The board's downwash, 0.6 × 2 C_L / (π e AR) (share 0.6 chosen), is added to the
   rudder's flow whatever the leeway and whatever the board's state. Its C_L includes the stalled branch (sin 2α), so
   a board sliding at 45° still sends about 8° of organised downwash. Two pieces of theory say otherwise: a stalled
   board sheds a broad separated wake, not a clean trailing-vortex sheet; and the wake trails along the flow, so at
   leeway β it passes about L tan β to leeward of the rudder. With the board's half span about 0.35 m, the rudder is
   in the wake up to about 9° of leeway and outside it beyond (where a trailing vortex gives upwash, not downwash).
   At 3 to 4 kn (7.8° of leeway) the offset is already near the edge. Downwash takes attack off the rudder that
   leeway gave it, so the tiller must make it up: about 4 to 7° of extra helm in these states (estimate).
2. **Stall at the geometric attack.** Both foils stall at 14° of attack (chosen) measured from the flow far ahead,
   with the 3-D lift slope. A section stalls at its own effective attack, the geometric attack less the induced
   angle C_L / (π e AR). For aspect ratio 3 and e = 0.85 that is 0.53 of the geometric attack, so a 14° section stall
   is near 27° geometric; with a lower section stall at the blades' Reynolds number (about 2 × 10⁵ at 1.5 kn, often
   10 to 12° for a NACA 0012-like section, textbook value, not checked here) 19 to 23°. The early stall makes the board
   let go sooner (the boat slides into the rows above), caps the rudder's lift about a quarter low, and narrows the
   hand-steering limit (`RudderStallRange`, first peak about 16°).

Not suspects at low speed: the sail's moment, Munk moment and resistance moment all scale like the rudder's at a given
leeway; the sheeted sail turning a slow boat up is real (`Hand tacks`, `Stuck in irons by hand`).

Possible changes, general (theory, any boat), each behind a switch: fade the downwash as the wake's offset passes the
board's half span and as the board stalls; stall the foils at the section's effective attack. Neither is tried yet.
Tests to compare: acceleration probe, tack comparison, helm probe (with a low-wind case), speed test.

### Both fixes tried (2026-12-09, later)

Switches `FoilForces.downwashGeometry` and `sectionStall` (`hydrodynamics.md`, section 6), both on. **Correction to
the estimate above:** "near 20 to 27° geometric" took the thin-wing slope up to a 14° section angle, which would give
the section C_L 1.5, more than such a section makes. Stalling where the lift reaches a section maximum of 1.1 (assumed)
gives 16.7° for the board and 17.2° for the part-wet rudder: a smaller change than estimated, C_L,max 0.9 -> 1.1.
The downwash fade is also milder near the boat than the table above suggests: at 3 to 4 kn (z about 0.3 m) the rudder
still meets about 85 % of it.

| Run | Neither (2026-12-08) | Both | Section stall only | Downwash geometry only |
| --- | --- | --- | --- | --- |
| Tack comparison | 66.0 %, 3/5 | **85.6 %, 5/5** | 84.4 %, 5/5 | 66.5 %, 4/5 |
| exit / entry (study 0.92) | 0.73 | 0.83 | 0.81 | 0.75 |
| back to 80 % (study 7.6 s) | not within window | 8.6 s | 8.8 s | not within window |
| weather helm before (study 3.3°) | 2.89° | 2.70° | 2.89° | 2.70° |

Acceleration probe (both on; 17.9 kn): from 1 kn at 45°, 80 % of the settled 5.43 kn after 8.2 s (9.1), leeway over
the first 8 s 23° (27), board and rudder drag 91 N (113). Case 4, stall fixed at 18° (section stall off), shows the
downwash change alone: 9.1 -> 8.2 s. From 0.5 kn at 25°: bore away to 40° in 6.5 s (7.4), with the stall limit 7.5 s
(9.4); 80 % after 10.1 s (11.1). Settled speed unchanged. Rudder held by the probe's sailor, binned by boat speed:
2 to 3 kn 13.1° -> 11.1°, 3 to 4 kn 13.8° -> 13.0°, 5 to 6 kn 0.9° -> 0.8°; the boat also spends less time slow
(2 to 3 kn rows 339 -> 256).

Steady sailing hardly moves: speed test 94.5 %, 16/17 (same), every leg within 0.01 kn and its rudder within 0.1°;
hydrodynamics 84.8 %, 9/11 (same). Not run: hydrostatics and sail aerodynamics (no foil flow), helm probe and its
sweeps, held-boat forces (rudder upright at 1 to 10° stays below both stall angles), tack test, speed variants. The
section-stall and downwash-only tack runs were made with the switches set in the Inspector, not saved.

## Heeled hull: the thin-ship trim moment (2026-12-09)

Helm probe after the foil changes, General hull: the hull's water forces turned a heeled boat's bow away from the wind
(−255 N·m at 12° of heel, −436 at 22°; Tank model about −55), so the boat carried lee helm (−0.3° and −0.4°), against
sailing practice and the on-water 3.3°. The leftover after the hull's own side force, Munk moment and resistance
(−200 and −380 N·m) matched the thin-ship bow-up moment tipped by the heel, M sin φ (predicted −230 and −480 from the
start-up table: about 1100 N·m at 5.5 kn, 1290 at 6.8 kn). Predicted before the fix: helm about +3° at 12° of heel.
Found: 4.3° (the speed also fell, 5.52 → 5.31 kn, so the rudder makes less force per degree). A first, fully level
version broke the upright tows (+35 % at 5 kn); the kept version removes heel only (`hydrodynamics.md`, section 7).
Not run: hydrostatics, sail aerodynamics, helm sweeps, acceleration probe, held-boat forces, tack test, speed variants.

## 2026-12-09 Seabed and shallow water

Run All with the sample seabed in the scene (the suite switches it off): hydrostatics 91.9 % (64/67), sail aerodynamics
95.8 % (52/52), hydrodynamics 84.8 % (9/11), the same as the baseline; the head-sea push moved within its usual noise.
In Play, 7.9 kn of wind, boat placed off the sample beach: shallow tint and a narrow surf band at the waterline, HUD
depth 1.7 m at 30 m from the shore. Put in 0.75 m with the board down it ran aground (AGROUND), slowed from 2 to 0.3 kn
in about 5 s and sat steady. Wave heights over the bottom were not measured against data.

## 2026-12-09 Wave refraction

The solver (`WaveRefraction`) was checked outside Unity. Straight beach, depth 20 → 1 m over 640 m, 6 s wave at 45°,
129 × 129 grid: wavenumber within 0.5 % of the dispersion relation (2.6 % at 1.4 m), crest direction within 0.5° of
Snell's law, refraction factor within 2 % of √(cos θ₀ / cos θ) (it was 10 % high until the ray integration stopped
reading the node's own unset value). Sample island, 13.7 m wave from the south: crests turn to face each shore, the lee
20 m off the north shore gets waves running south at Kr 0.28, 180 m off the open-sea heading and height are back.
Where the two wrapped fronts meet in the lee, the phase slope gave 0.63 k₀ instead of about 2.3 k₀, so the wavenumber
is now taken from the dispersion relation and only the direction from the phase. 6 ms per wave at 128 × 128.
In Play (7.9 kn of wind) the boat sailed in 3.6 m of water south of the island with no errors. Run All unchanged
(hydrostatics 91.9 %, sail aerodynamics 95.8 %, tunnel 93.0 %, hydrodynamics 84.8 %); the suite switches the Seabed off.

## 2026-12-09 Where the sailor sits (speed variants)

Two speed variants (flag 8, ungraded) move the test sailor along the boat with everything else as in the speed test
(General hull model, simplified physics hull). Distances are chosen, not measured: 0.3 m forward upwind in light air
and 0.45 m aft on the planing reaches, about where dinghy sailors sit then (Sailor Pose allows 0.35 forward, 0.55 aft).
The baseline rows of the run match the graded speed test of 12:28 the same day to 0.01 kn.

| Wind | Course | Sailor | Speed kn | Change | Trim° (bow up) | Hull drag N |
| --- | --- | --- | --- | --- | --- | --- |
| 6 kn | 45° | 0.3 m forward | 3.18 | −0.05 | −0.2 → −0.8 | 24 → 22 |
| 9 kn | 45° | 0.3 m forward | 4.31 | −0.10 | 0.2 → −0.5 | 59 → 54 |
| 12 kn | 90° | 0.45 m aft | 7.36 | +0.14 | 1.4 → 2.4 | 177 → 176 |
| 12 kn | 120° | 0.45 m aft | 6.34 | +0.22 | 1.7 → 2.9 | 144 → 147 |
| 15 kn | 90° | 0.45 m aft | 9.20 | +0.08 | 0.2 → 1.2 | 228 → 227 |
| 18 kn | 120° | 0.45 m aft | 10.24 | −0.06 | 0.1 → 1.1 | 267 → 262 |

- Sitting forward does not close the 6 kn upwind gap to Day (−13 %): the boat is slightly slower, with 0.2° more
  leeway. Why it is slower (wetted surface, the bow's wave, the yaw balance) is not separated.
- Sitting aft raises the bow by 1.0 to 1.2° on every reach, but on the planing legs (9 to 10 kn) the bow stays at
  1.1 to 1.2°, still well under the tank's 2.9 to 3.2° at 8 to 9 kn. So the sailor's seat is not the main reason the
  bow stays down; the remaining candidates are the hull model's planing lift (no free-surface version) and the sail's
  bow-down moment.
- Speed changes by −0.06 to +0.22 kn: the seat does not explain the 12 kn 120° gap to the measured 8.2 kn (6.34 kn with
  the sailor aft), nor do the speeds above 9 kn depend on it.
- A first run of these variants was wrong: a variant that skipped the leg setting a new wind sailed in the previous
  wind (the "12 kn" reaches were sailed in 9 kn). The test now sets the wind whenever a leg's wind differs from the
  last one; the graded speed test is unaffected (its legs run in order).

## 2026-12-09 Speed test against race VMG (Pan and Sun 2022)

The speed test of 2026-12-09 12:28 (flat water, the current baseline) compared by hand with the leg averages of 63
Laser races (World Cup 2019 to 2020, Tokyo 2020; Pan and Sun 2022, Table 2; `ReferenceData/pan_sun_2022_race_vmg.csv`).
Nothing was rerun and nothing is graded. The race wind is only a band (below 8, 8 to 12, above 12 kn) given per race,
not measured at the boat, and race VMG includes tacks, gybes, roundings, shifts, waves and pumping, so read it to about
±10 to 20 %.

| Leg | Wind band | Race VMG kn (fleet / top ten) | Sim VMG kn (wind, course) | Sim against fleet |
| --- | --- | --- | --- | --- |
| Upwind | below 8 kn | 2.5 / 2.7 | 2.29 (6 kn, 45°) | −8 % |
| Upwind | 8 to 12 kn | 3.2 / 3.3 | 3.12 to 3.40 (9 to 12 kn, 45°) | −3 to +6 % |
| Upwind | above 12 kn | 3.7 / 3.8 | 3.43 (15 kn, 45°) | −7 % |
| Downwind | 8 to 12 kn | 4.7 / 4.7 | 3.67 to 4.59 (9 to 12 kn, 150°) | −22 to −2 % |
| Downwind | above 12 kn | 7.8 / 7.9 | no leg (Day's flat-water best: 6.3 at 15 kn) | - |
| Reaching | 8 to 12 kn | 5.8 / 6.1 | 6.12 to 7.22 speed (12 kn, 120° to 90°) | above |
| Reaching | above 12 kn | 9.1 / 9.5 | 7.89 to 9.12 speed (15 kn, 120° to 90°) | −13 to 0 % |

- Upwind the sim is near the fleet in 8 to 12 kn and 7 to 8 % below it in light and strong wind, although the race
  figure includes 14 to 18 tacks per race and the sim sails straight. Against steady sailing the gap is larger (the
  tack losses are not known here; a few per cent is a guess). This agrees with the gap to Day's VPP (−8 to −13 %).
- Downwind above 12 kn the races average 7.8 kn of VMG, more than Day's flat-water best (6.3 kn at 15 kn): surfing on
  waves and pumping (usually allowed in strong wind) are what flat water lacks, so this band cannot test the sim.
- Reaching legs: the course angle to the wind is not given, so they are only a rough check.

## 2026-12-10 Speed gap to Day: an offline force balance

Question from the author: why every graded leg is slow, and what physics sets the speed. Investigation only: nothing in
the sim changed and no Unity test was run. New `tools/speed_gap_balance.py` balances the forces offline with the sim's
own laws (sail from `fit_sail_wing.py`, wind drag as `Windage`, foils as `FoilForces`) and the tank resistance, boat
flat, no yaw balance. It reproduces the speed test of 2026-12-09 12:28 to 0.03 kn at 6 and 9 kn (3.22 / 4.45 against
3.24 / 4.42 kn; leeway, wind drag and sail drive within 0.2° and 2 N) and is about 0.15 kn fast at 12 and 15 kn, where
it leaves heel out. Day (2017) was read again for what his prediction contains (his Figures 11 and 12 give the shares
of each drag).

**1. At Day's own speeds the sim's water drag matches Day's; its sail does not.** The sim's laws at Day's state:

| Wind, course, Day's speed | Water drag, sim laws (tank hull) | Day's total (upright hull / its share in his Fig. 11) | Sail less wind drag, sim |
| --- | --- | --- | --- |
| 6 kn, 43.6°, 3.70 kn | 40.4 N | about 42 N | 31.5 N |
| 9 kn, 45°, 4.90 kn | 90.2 N | about 101 N | 74.6 N |

The shares agree as well: at 6 kn the sim's water drag is hull 69 %, board friction 14 %, rudder 8 %, induced 9 %
(Day at 5 kn: 67, 15, 6.5, 10 %); along the apparent wind at 9 kn the sim's air drag is sail 56 %, hull and mast 28 %,
sailor 17 % (Day at 10 kn: 57, 26.5, 16.5 %). So the foils and the wind drag are as Day has them, and at Day's speed
the sim's rig pushes about a quarter less than Day's.

**2. The sail's force acts on the triangle, not on the sail.** The force law matches the ORC "low lift" table with
aspect ratio 4.5 to within 1 % of drive from 20 to 33° of apparent wind, the range the boat sails in. But the ORC
coefficients are per **cloth area, roach included** (the ORC formula measures the sail's widths; Day says he used that
area with a correction for the foot curve), and the sim multiplies them by 7.06 m², the class's nominal area, which is
the luff times the foot over two (5.12 × 2.75 / 2 = 7.04 m²). The ILCA 7 MKII sail plan in the class rules (2024
handbook: luff 5.12, foot 2.75, widths at ¼, ½ and ¾ of the leech 2.345, 1.760, 0.990 m, maxima) gives about
**8.35 m²** (Simpson's rule; measured from the plan, a real sail is slightly smaller); the sail mesh measured 8.08 m² on
2026-12-03. Day's own conversion of Flay's tunnel lift from the triangle to the cloth area is × 0.85 (1.53 → 1.30): the
same ratio, 1.18.

- The one upwind measurement of a Laser rig (Flay 1992, 1/6 scale with topsides, apparent wind 28.5°, 10° of heel, as
  quoted by Day), put on the triangle: lift 1.53 to 1.61, total drag of sail, mast and topsides 0.27 / 0.85 = 0.32.
  The sim: 1.37 to 1.40 and 0.28. With the force on 8.35 m²: 1.62 and 0.32. The comparison made on 2026-12-05
  (0.28 against 0.27, `sail-model.md`) mixed the two areas.
- Offline, sail force × 8.35 / 7.06: +0.31 kn at 6 kn (+9.6 %), +0.26 at 9 kn, 0.0 at 12 kn and +0.14 at 15 kn (the
  boat is held by its heel limit there, so a bigger sail buys little).
- Downwind the force law is the plate fitted to the ILCA 7 tunnel (Magnander and Larsson 2023), whose coefficients
  are on 7.06 m², so it is right as it is and a fix must keep it (scale the plate by 7.06 / 8.35 if the area changes).
  That tunnel gives 13 % less force dead downwind than the ORC table on the cloth area (drive 1.36 to 1.43 against
  1.345 × 1.18 = 1.59), which fits the sim being 3 to 4 % slower than Day downwind.

**3. The General hull drags 11 to 16 % more than the tank while it sails upwind.** Michell's thin-ship wave-making
over-predicts the hump of this beamy hull (62 N at 5 kn against the tank's residuary 40 N; the start-up table in the
Editor log). In the free tow the hull trims 2.5° to its axis and the trim-tilted thin-ship suction then pushes 27.6 N
forward at 5 kn, which brings the tow within 4 %. Sailing, the sail's bow-down moment holds the axis at 0.5 to 1.3°, so
only a third to a half of that push is there:

| Speed (upwind leg) | Hull drag logged (`ResistanceN`) | Less the tilted suction | Tank at that speed | Over the tank |
| --- | --- | --- | --- | --- |
| 3.24 kn (6 kn wind) | 24 N | 23 N | 19.8 N | +15 % |
| 4.42 kn (9 kn) | 59 N | 52 N | 46.7 N | +11 % |
| 4.85 kn (15 kn) | 87 N | 74 N | 64.1 N | +16 % |

The tow check passes partly through this push, and in this model the drag falls as the bow rises at 4 to 5 kn, where
the tank's rises (stern down 1.1°: +25 to +32 %). Offline, tank hull instead: +0.15, +0.12, +0.17, +0.21 kn.

**4. Together.** Speed at 45°, kn (offline; Day near 45°: about 3.78, 4.90, 5.25, 5.25):

| | 6 kn | 9 kn | 12 kn | 15 kn |
| --- | --- | --- | --- | --- |
| The sim as it is | 3.22 | 4.45 | 4.99 | 4.97 |
| Sail force on 8.35 m² | 3.53 | 4.71 | 5.00 | 5.11 |
| Tank hull | 3.37 | 4.57 | 5.16 | 5.18 |
| Both | 3.69 | 4.90 | 5.17 | 5.32 |
| Both, and the wind drag in a sea-surface wind profile | 3.83 | 5.04 | 5.35 | 5.56 |

With both, and the 0.15 kn this balance reads fast at 12 and 15 kn taken off, every upwind leg is within about 5 % of
Day (6 kn −2 %, 9 kn 0 %, 12 kn −4 %, 15 kn −1 %).

**5. Wind near the water (real, but not the gap to Day).** Over the sea the wind falls towards the surface on a
logarithmic profile; the ORC VPP applies one from 10 m (z0 0.005 m since 2022, 0.001 before) to the sail and to every
windage item at its own height. Here and in Day's paper the wind is the same at every height, so the hull at 0.17 m and
the sailor at 0.7 m meet the full wind. A profile on the wind drag alone (stated wind at the sail, z0 0.0002 m): +0.14,
+0.15, +0.16, +0.28 kn. ORC's profile on everything, stated wind at 10 m: −0.26, −0.31, −0.07, +0.29 kn (the sail loses
more than the wind drag gains in light wind). Neither Day nor Binns et al. say at what height their wind is.

**Checked, not the gap.** The sail's aspect ratio (4.5, chosen): 6 gives +0.15 kn at 6 kn, but with the force on the
cloth area the drag already matches Flay's. The test sailor sheets for most drive and sits flat in light wind, as Day's
optimum does (flat upwind to 9 kn). Foils and wind drag: shares above.

**What would fix it, in order ((1) done the same day, next section).** (1) Put the sail force on the sail's real area: `BoomRig.sailArea` from the
sail plan or mesh, the ORC-fitted wing unchanged, the tunnel-fitted plate scaled by 7.06 / 8.35, the offline copy
refitted; then rerun sail aerodynamics, speed, tack comparison and the helm probe (more heeling force: earlier
depowering, more helm; reaches faster too). (2) The General hull's wave-making at Froude 0.35 to 0.5: a method that does
not treat the hull as thin (the planned panel method), or a viscous correction of the stern's wave-making; the Tank
model shows the size meanwhile. (3) A wind profile on the wind drag, once a reference height is chosen.

## 2026-12-10 Sail force on its cloth area

Fix (1) of the section above, in the sim. The wing's coefficients now multiply 8.35 m², the cloth area with its roach
from the class sail plan (measured from the plan; `BoomRig.ClothArea`), instead of the 7.06 m² triangle. The ORC-fitted
wing numbers are unchanged. The tunnel-fitted plate is multiplied by 7.06 / 8.35 (`SailWing.tunnelArea`), so its force
in newtons is the tunnel's as before. Switch: Simulation Settings > Sail Area (Cloth; Triangle = before). The tunnel
benchmark now divides by the tunnel's area, Test D by the sim's. Offline copy (`fit_sail_wing.py`) changed the same
way; it agrees with the new Unity tunnel values to 0.009.

Refitting the upwind numbers on the new area (`--refit`, four seeds) did not help: the best fits pushed CLmax to the end
of its range (1.9) and still left the 120° drive 10 % below the ORC table, so the fitted values were kept. The reason: at
90 and 120° of apparent wind the force is mostly the plate, and on the same area the ILCA tunnel gives 9 to 13 % less
force than the ORC table (as dead downwind, above).

**Graded results (General hull, simplified physics hull):**

| Category | Before (2026-12-09) | Now | Changed |
| --- | --- | --- | --- |
| Sail aerodynamics | 95.8 % (52/52), tunnel 93.1 % | 94.6 % (51/52), tunnel 93.1 % (22/22) | Test D at 90 and 120° below ORC per cloth area (drive 1.05 / 1.13 and 1.09 / 1.24, the second outside ±0.08); 28 and 60° unchanged |
| Speed | 93.8 % (16/17) | 97.3 % (17/17) | below |
| Tack comparison | 85.4 % (5/5) | 79.0 % (3/5) with the test sailor's sail flatter (below); 64.0 % (2/5) with it as before | below |
| Hydrodynamics | 84.8 % (9/11) | 84.8 % (9/11) | nothing beyond noise (wave cases have wind) |

Hydrostatics was not rerun (no wind, no sail).

**Speed test, kn (Day; Binns et al. 2002 measured with waves):**

| Wind, course | Before | Now | Day | Measured | Heel°, flat now |
| --- | --- | --- | --- | --- | --- |
| 6, 45° | 3.24 (−13 %) | 3.57 (−3 %) | 3.70 | – | 0.0, 1.00 |
| 9, 45° | 4.42 (−10 %) | 4.76 (−3 %) | 4.90 | 4.88 | 4.7, 1.00 |
| 9, 150° | 4.25 (−4 %) | 4.25 (−4 %) | 4.42 | 5.97 | 0, 1.00 |
| 12, 45° | 4.83 (−8 %) | 4.86 (−7 %) | 5.25 | 5.31 | 8.6, 0.72 |
| 12, 90° | 7.22 | 8.20 | – | 7.35 | 1.1, 1.00 |
| 12, 120° | 6.12 | 6.42 | – | 8.20 | 0, 1.00 |
| 12, 150° | 5.30 (−3 %) | 5.30 (−3 %) | 5.44 | 7.36 | 0, 1.00 |
| 15, 45° | 4.85 (−8 %) | 5.22 (−1 %) | 5.25 | – | 8.0, 0.60 |
| 15, 90° | 9.12 | 8.94 | – | – | 7.7, 0.75 |
| 15, 120° | 7.89 | 8.42 | – | – | 0, 1.00 |
| 18, 120° | 10.30 | 11.39 | – | – | 0, 1.00 |

- Upwind in 6 and 9 kn the gap fell from 10 to 13 % to 3 %, as the offline balance said (3.53 and 4.70 kn there; it
  now reproduces the sim to 0.06 kn). At Day's own state the rig's net push is now 39.5 N against a water drag of
  41.5 N at 6 kn, and 92.5 against 92.8 N at 9 kn (offline, tank hull): the force balance at Day's speeds closes.
- 12 kn upwind gained little (−7 %): the boat is held by its heel (8.6°, flattened to 0.72), so more sail buys only a
  little; the rest is hull drag (fix 2 above) and the test sailor's 8° heel limit.
- Downwind unchanged (the plate keeps its newtons).
- Reaches gained: 12 kn 90° is now 12 % above Binns's measured 7.35 kn (before −2 %), though that measurement had
  waves, which Day says make reaching faster than flat water; 120° is still 22 % below its 8.2 kn. The sim is faster at
  90° than at 120°, the measurement the other way. 18 kn 120° went from 10.30 to 11.39 kn, a speed the author already
  doubts.

**Helm probe (14 kn, ungraded):** weather helm at about 12° of heel 4.3° as before (heel 12.9 against 12.3°); the
sailor eases the sheet to 24° instead of 20° and the force is about the same (side 344 against 340 N), because it is
held by the heel. Flat boat: 3.0° against 3.1°.

**Tack comparison.** With the test sailor's sail held as before (flat 0.70, twist 0.19, set before the tack in 17.9 kn),
the boat comes out of the turn overpowered: largest heel 17° against 14°, the sheet eased for the heel, exit / entry
0.64 (study 0.92 ± 0.20), not back to 80 % of entry speed within the window; 64.0 % (2/5). With the sail as flat as it
goes (0.60), as the speed test's own sailor already sets it at 15 kn: exit / entry 0.77, back to 80 % in 9.5 s (8.6 s
before, study 7.6 ± 1.4), mean / entry 0.74 (outside 0.87 ± 0.12); 79.0 % (3/5). Flat 0.60 was kept as the tack test's
setting, **chosen after seeing this result**. The flat-water cases repeat exactly; the wave cases (ungraded) still tack
cleanly.

**Offline balance after the change** (`speed_gap_balance.py`, its heel cap kept at the 2026-12-09 15 kn state): the sim
as it is 3.53, 4.70, 5.01, 5.11 kn at 6, 9, 12, 15 kn; with the tank hull as well 3.69, 4.90, 5.21, 5.32 (Day about
3.78, 4.90, 5.25, 5.25).

## 2026-12-10 Tack comparison: steering by the wind, and a lift lag

**Research.** Three literature searches on tacking (measured tacks; water forces; air forces and the sailor's actions),
mostly abstracts and secondary summaries, since many primary sources were not readable online:
- Semb et al. (2025) is the only per-tack ILCA data found. Their 12 tacks give exit / entry 0.93 ± 0.13 (0.81 to 1.13)
  and back to 80 % in 7.6 ± 0.6 s, counted from the start of the 10 s window, as `TackTest` does. Their speed is GPS at
  1 Hz held between fixes, which smooths the low; the sim does not imitate that (not done). Three of their tacks left
  faster than they entered (roll tacking; the racing rules allow up to the entry speed).
- Head to wind a sail is a drag: drive coefficient about −0.1 measured on a 34 ft yacht (Masuyama and Fukasawa 2011),
  about 60 N here, against the sim's 43 N mean; windage about 50 N from Day's coefficients against the sim's 55 N. So the
  sim's losses up to head to wind are of the right size, and the 0.3 s refill is already faster than unsteady-wing
  theory (Wagner: 90 % after about 1.3 to 1.6 s here).
- At 0.4 to 1 m/s the board can give only about 120 N before it stalls, against about 300 N of sail side force, so a slow
  boat must slide. Coaching material: keep the sheet in to head to wind, ease a little, foot a little low and hike
  before sheeting in. A roll tack is worth 3 to 5 % in light wind (one Laser Radial study, abstract only), likely less at
  17.9 kn.
- Foil lift builds over a few chords travelled (Wagner), about 2 s for the board at 1 m/s; the sim's foils were
  quasi-steady.

**The approach fell into a spiral.** The test sailor steered a track over the ground and learnt the leeway, so a slower,
more sliding boat was pointed higher. With the lift lag on, the approach (16 s from 5 kn) arrived at 3.35 kn instead of
3.92; with 40 s it was at 2.9 kn and falling; from 4 kn it stalled before the tack. The speed test's steady speeds did
not change (within 0.03 kn): the lag changed which way the approach went, not the steady state. Steering the bow at
35° to the true wind (40° less 5° leeway, chosen), the approach settles at 3.95 kn with the lag on or off.

| Graded tack, steering by the wind | grade | exit / entry | mean / entry | back to 80 % | lowest m/s | 10 s after the turn |
|---|---|---|---|---|---|---|
| before (track over the ground, no lag) | 79.0 %, 3/5 | 0.77 | 0.74 | 9.52 s | 0.38 | 4.35 kn |
| by the wind, no lag (kept) | 84.3 %, 5/5 | 0.81 | 0.76 | 8.58 s | 0.41 | 2.95 kn |
| by the wind, lift lag on (40 s approach) | 66.6 %, 4/5 | 0.75 | 0.77 | not within 10 s | 0.53 | 3.43 kn |

With the lag the boat is back to 3.06 kn at 5.5 s, then the test sailor lets the boat heel 5 to 7° to windward and
points 6° above its heading (29° off the wind), and the drive falls to about 50 N until 8 s. The same swing is smaller
without the lag. The remaining tack loss after head to wind is the test sailor's swing more than the water forces.

## 2026-12-10 Dynamic stall on the foils

The author asked whether the foils resist sliding too little at low speed (weather helm after the tack). Checked first:
steady foil forces are not too small. Attached lift goes with speed squared (about 120 N from the board at 1 m/s), the
assumed section peak 1.1 is if anything above low-Reynolds data (0.7 to 1.0), and stalled the flat-plate blend gives
a normal force coefficient up to 2, the infinitely long plate's (short plates about 1.2). What was missing is dynamic
stall: a foil whose angle grows fast keeps its flow attached past the steady stall. Added after Øye (1991), on.

Graded tack (flat water, rudder 42°, sailor steering by the wind), yaw moments in N·m, + bears away on the new tack:

| 4.5 to 5.5 s | speed | rudder angle | rudder attack | board attack | sail | board | rudder |
|---|---|---|---|---|---|---|---|
| quasi-steady stall | 2.7 to 3.4 kn | −11 to −5° | 12 to 19° | 10 to 29° | −88 to −141 | −78 to −184 | +166 to +225 |
| dynamic stall | 2.4 to 3.0 kn | −2 to +2° | 15 to 22° | 13 to 23° | −83 to −101 | −95 to −110 | +155 to +200 |

The rudder now gives its counter-moment from the boat's own yaw and slide (attack 15 to 22° held past its steady
stall), so the helm stays near zero, as the study's sailor's (±5° after the turn). The grade falls 84.3 -> 77.3 % (3/5):
the exit speed is read 4.5 to 6.5 s after the rudder moves, where the boat is now 0.2 to 0.3 kn slower (the rudder and
board working at higher attack, more drag); 10 s after the turn it is faster (3.73 kn against 2.95). Speed test
unchanged (97.3 %, every leg within 0.01 kn).

## 2026-12-10 Slow after the tack: heading, not drag; the sail's force point

Impulse along the motion in the graded tack, quasi-steady foils against dynamic stall (N·s):

| 3 to 4.5 s | sail | board drag | wind | all |
|---|---|---|---|---|
| quasi-steady | 346 | −84 | −31 | 158 |
| dynamic stall | 301 | −56 | −46 | 124 |

With dynamic stall the board drags less but the sail drives less: the rudder now holds the boat from swinging past its
course (quasi-steady it reached 46° off the wind, a wide angle that drives a slow boat hard), so it sails at 37 to 40°
while still at 1 to 2 kn. Coaches teach to foot after a tack; the test sailor now bears away by up to 10° (chosen) while
slower than its entry speed. It reached only about 41° (the boat follows its aim slowly against the weather helm):
grade 77.3 -> 79.0 %, speed 10 s after the turn 3.73 -> 4.22 kn, mean / entry and the 80 % time still just outside.

The sail's force now moves aft as its flow separates (flat-plate centre of pressure). It made no difference to the
tack (the sail's attack stays under 20° after the turn) and little downwind (rudder within 0.4°, speeds within 0.02 kn).


## 2026-12-10 A yacht hull nothing was fitted to: DSYHS Sysser 1 towed

First test of the General hull model (`HullFaceForces`) on a hull with no part in its making: the parent hull of the
Delft Systematic Yacht Hull Series, model scale (Lwl 1.6 m, Bwl 0.51 m, B/L 0.32, 0.0376 m³), bare hull upright, free to
heave and pitch, at the tank's eleven speeds (Fn 0.1 to 0.6). Mesh from the TU Delft IGES (`tools/dsyhs_hull.py`,
1510 triangles: volume −1.9 %, wetted area +0.8 %, waterplane −1.8 % against the DSYHS hydrostatics). Tank resistance
converted from fresh to sea water with ITTC 1957 friction (`tools/dsyhs_reference.py`). Diagnostic `DsyhsTowTest`.

| Fn | tow N | tank N | diff | of which wave-making (sim) | tank residuary (sea) | sinkage mm sim / tank | trim ° bow up sim / tank |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 0.10 | 0.32 | 0.27 | +18 % | 0.05 | 0.0 | 0.5 / −0.4 | 0.0 / 0.0 |
| 0.20 | 1.65 | 1.16 | +42 % | 0.71 | 0.20 | 2.2 / 2.7 | 0.0 / 0.0 |
| 0.30 | 5.26 | 3.14 | +68 % | 3.41 | 1.16 | 6.0 / 6.6 | 0.2 / 0.0 |
| 0.35 | 13.3 | 4.93 | +170 % | 11.8 | 2.32 | 10.7 / 10.4 | 1.1 / 0.1 |
| 0.40 | 24.9 | 10.1 | +146 % | 25.1 | 6.80 | 14.7 / 14.9 | 2.2 / 0.6 |
| 0.45 | 38.7 | 20.0 | +94 % | 41.3 | 15.9 | 15.5 / 25.0 | 3.4 / 1.6 |
| 0.50 | 48.6 | 33.7 | +44 % | 50.6 | 28.7 | 11.6 / 30.8 | 4.1 / 3.2 |
| 0.60 | 61.5 | 52.6 | +17 % | 58.4 | 45.7 | 1.9 / 21.2 | 4.4 / 5.3 |

- Friction and sinkage up to Fn 0.4 agree (sinkage within 1.2 mm of the tank from the same thin-ship flow).
- Michell's wave-making is 1.3 to 5 times the tank's residuary resistance and its hump comes early (Fn 0.35 to 0.45
  instead of 0.45 to 0.55); the bow rises early with it (2.2° against 0.6° at Fn 0.4), as on the Laser (§7 of
  `hydrodynamics.md`: bow up 1° early at 5 to 7 kn). Past the hump the hull sinks far less than in the tank.
- Thin-ship theory assumes a slender hull; this one is beamy (B/L 0.32, the Laser's 0.29). The same overshoot on both
  points to the theory, not to a Laser-specific fit. Nothing was changed to match.
- Tank sinkage sign: the sheet says "+ down", but its values grow negative with speed; read as negative = down, which
  is what matches the sim at low speed.
- The towed hull is unstable in yaw on its own (Munk moment, about 40 kg·U² per radian): with a weak yaw hold it turned
  across the flow at 1.7 m/s and stopped at 80 N. The test now holds yaw and sway stiffly, as the tank's guides do.

## 2026-12-10 DSYHS Sysser 1 at full size

The same hull scaled 6.25 times (10 m waterline, about 33 ft overall, 9.4 t), towed at Froude-scaled speeds (1.9 to
11.5 kn) against the tank runs scaled up (`ReferenceData/dsyhs_sysser01_full_scale.csv`: residuary part × 6.25³ and sea
over fresh density, ITTC 1957 friction at full-size Reynolds number; Delft's own full-scale table is 2 to 4 % lower).

| Fn | kn | tow N | tank N | diff | wave-making (sim) | tank residuary | sinkage mm sim / tank | trim ° sim / tank |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 0.10 | 1.9 | 49 | 37 | +31 % | 11 | −2 | 1.9 / −2.4 | 0.0 / 0.0 |
| 0.20 | 3.8 | 302 | 188 | +60 % | 167 | 50 | 12.6 / 16.9 | 0.0 / 0.0 |
| 0.30 | 5.8 | 1292 | 577 | +124 % | 1050 | 284 | 37.5 / 41.0 | 0.3 / 0.0 |
| 0.40 | 7.7 | 5935 | 2158 | +175 % | 6470 | 1661 | 96 / 93 | 2.4 / 0.6 |
| 0.45 | 8.7 | 9108 | 4501 | +102 % | 10239 | 3885 | 95 / 156 | 3.5 / 1.6 |
| 0.50 | 9.6 | 11409 | 7758 | +47 % | 12475 | 7010 | 71 / 192 | 4.1 / 3.2 |
| 0.60 | 11.5 | 14373 | 12216 | +18 % | 14293 | 11171 | 9 / 133 | 4.5 / 5.3 |

- Friction matches the ITTC line (39 N against 39 N at 1.9 kn). Wave-making and trim scale with the cube of the size, as
  Froude scaling says, so the picture is the model's: the overshoot is in Michell's wave-making, not in the hull's size.
- Friction is a smaller share at full size, so the relative error is larger at low speed (+60 % at 3.8 kn against +42 %
  for the model).
- Through its hull speed (about 7.7 kn, Fn 0.4) this sim cruiser needs 2.7 times the tank's push.

## 2026-12-11 Delft tows at the prefab's size (10 m)

From the start menu, both tows now put the Delft Sysser 1 prefab on the water (λ 6.25 from its length) and Froude-scale
the tank's runs to it in the test.

- Bare (`dsyhs_tow_full_report.txt`): the same as the OBJ-built full-size run of the morning. Tow force within 0.1 %,
  the scaled tank values within 0.01 N of `dsyhs_sysser01_full_scale.csv`, and sinkage 0.7 mm less.
- With keel and rudder (`dsyhs_appended_full_report.txt`, 63 runs, about 20 min): side force over the tank's 1.00
  upright and 1.21, 1.21, 1.24 at 10, 20, 30° heel (model scale: 0.99, 1.20, 1.20, 1.24). The centre is 508 mm too far
  forward on average (81 mm at model scale; model run 85). Leeway was held within 0.02°. The tow force is +94 % on
  average (largest +138 %) against +74 % at model scale. The tank's friction share is smaller at full size, so the
  sim's excess wave drag counts for more: per run the gap moves −12 to +91 points.

## 2026-12-11 Delft Sysser 1 with the standard keel and rudder: side force right upright, centre too far forward

`DsyhsTowTest` with keel and rudder (`dsyhs_appended_report.txt`): the series' standard keel (root 0.414 m, tip 0.262 m,
span 0.219 m, 45° sweep) and rudder from the DSYHS appendage table, at the tank's positions, given to `FoilForces` with
the ILCA's foil settings; the hull model General. Model scale, sea water, 63 runs: 14 upright, 49 heeled 0 to 30° at
leeway (heel and yaw held, free to heave and pitch), against `ReferenceData/dsyhs_sysser01_appended.csv`. Independent of
the sim except the keel's hull carry-over (× 2.05 here), which Keuning and Verwerft fitted to Delft series keels.

| | Sim against the tank |
| --- | --- |
| Side force upright (0° heel), per degree of leeway | 0.99 on average (−5 to +7 %) |
| Side force heeled 10, 20, 30° | 1.20, 1.20, 1.24 on average; per degree of leeway −13 to +6 %, the excess at the smallest leeways (up to 1.5 times) |
| Centre of the side force, 0° heel | 0.30 to 0.38 m forward of the centre of gravity against the tank's 0.08 to 0.18 m: about 0.2 m (12 % of Lwl) too far forward |
| Centre, heeled | −0.06 to +0.31 m from the tank's; 85 mm forward on average |
| Drag from leeway, as an effective span (drag = F² / (π q b²)) | 0.18 to 0.25 m against the tank's 0.28 to 0.47 m (the whole draft, hull and keel, is 0.347 m): about 2.4 times the tank's drag for the same side force |
| Upright drag | −16 to +15 % to 0.9 m/s (Fn 0.23); then +29 to +107 %, Michell's overshoot as on the bare hull |
| Foil drag upright | about half the tank's appendage share (with appendages less bare hull): 0.13 to 1.67 N against 0.27 to 6.39 N |

What the numbers point to (from the run's own breakdown; not yet tested by changing the model):

- Heeled, the keel meets more attack than the leeway gives it: leeway × cos(heel) + trim × sin(heel). The General hull
  trims bow up 1 to 2.5° at 1.4 to 1.8 m/s (Fn 0.35 to 0.45; the bare tank hull 0.1 to 1.6°, `dsyhs_tow` 2026-12-10),
  and heel turns that into up to 0.6° of keel attack towards windward. The tank's side force also grows faster than in
  proportion to leeway (a negative intercept even upright), the sim's nearly straight.
- The yaw moment at 0° heel, 1.39 m/s, 3° leeway: keel and rudder give 2.6 N·m in the sim, the tank's whole hull and
  appendages 3.1 N·m; the sim's hull adds 3.4 N·m on top (by difference: the hull's own side force is −0.13 N). That
  couple is most likely the bare hull's slender-body (Munk) moment (`HullFaceForces`; not logged on its own, but
  U v ρ π/2 ∫ d² dx on this hull's draft gives about 2 to 3 N·m). In slender-body theory with a keel, the
  flow leaves the keel's trailing edge carrying its sideways momentum, so most of the bare hull's couple would not
  appear (theory, not tried here). Whether the ILCA's weather helm (4.3° against a weak 3.3°) comes partly from the same
  couple is not known.
- The rudder pushes to leeward at every leeway at 0° heel (−0.4 to −1.1 N): the keel's downwash (from its lift with the
  carry-over, on an aspect ratio of 1.04) is larger than the leeway at the rudder.
- Drag from leeway: the carry-over multiplies the keel's lift and its induced drag together, on the keel's own aspect
  ratio; the tank behaves as if the whole draft were the span.
- Upright foil drag: the sim's 0.012 section drag on the side outline, no thickness or form factor (15 % thick keel)
  and no wave or interference drag, which in the tank grows past Fn 0.38 (2 to 6 N).

The test itself: the first run held yaw with a spring only, and the hull's own turning moment added 0.1 to 0.5° to the
leeway (+28 % side force at heel instead of +20 to 24 %); with an integral term the leeway is held within 0.02°. Speeds
within 0.02 m/s. The sheet gives heel and leeway both "positive to starboard"; read as a sailing pair (assumed). Sweep
read as the quarter-chord line's (assumed; the leading edge's would put the keel's tip 2.4 cm further aft). The extra
weight is put at the sheet's position for it (1.12 m), the trimming moment as a pure moment. About 8 min.

## 2026-12-11 Boats from settings assets, a copied boat, Esc back to the menu

Checks of the boat assets (`docs/boats.md`) and the pause, in one Play with several returns to the menu. No physics
changed; the ILCA 7 is now an instance of its prefab, with no setting of its asset ticked.

| Check | Result |
| --- | --- |
| ILCA 7, Run all from the menu after several returns to it (310 s) | hydrostatics 91.9 % (64/67), sail aero 94.1 % (51/52, tunnel 91.9 %), hydrodynamics 84.8 % (9/11): the same as the morning's run |
| Delft Sysser 1, tow at model scale after a return to the menu | tow force within 0.003 N of the morning's run, sinkage 0.005 mm deeper at every speed |
| A copy of the ILCA 7 with Sailor Mass ticked at 95 kg | the menu showed it live and hid the scene's boat; all-up mass 182.0 kg (167.0 before); free sail with it, Esc, Back: menu again on the copy |
| Esc during a free sail | speed and heel the same 3 s apart (time stopped) |
| After each return | one minimap, one course tracker, one pause menu; a race left that way left no fleet behind |
| Rigidbody check (written when Play stopped, 253 s of the boat moving) | mean hidden force 0.008 N, mean along the velocity 0.000 N; largest single step 49 N and 211 N·m (2026-12-09: 46 N, 156 N·m; the step was not found) |

- The small differences in the Run all (heave period 1.052 s against 1.054 s; the 8 m/s head-sea push's lowest speed
  3.43 kn against 3.48 kn; the held boat's largest height change 11.6 cm against 10.0 cm in the sail aero) are of the
  size seen between runs started at different moments.
- Back from a run the menu turned the boat head to wind with its springs and the boat heeled hard for about 6 s as the
  sail filled on the way round. Boats are now put head to wind when the menu shows them; it then sat upright at once.
- Not rerun: speed, tack comparison, tack, speed variants, buoyancy modes, the full-size tow, probes. The graded tests
  were not run on the copied boat.

## 2026-12-11 Runs started from the start menu

The first runs through the new start menu (Play, boat, Tests), each after about 30 s of the boat held head to wind
on its spot (`MenuBoatHold`):

| Run | Result | Against the last committed run |
| --- | --- | --- |
| ILCA 7, Run all (310 s) | hydrostatics 91.9 % (64/67), sail aero 94.1 % (51/52, tunnel 91.9 % 22/22), hydrodynamics 84.8 % (9/11) | hydrostatics and hydrodynamics the same; sail aero 94.6 -> 94.1 %, tunnel 93.1 -> 91.9 % |
| ILCA 7, sail aero by `run_suite.flag` 3 (menu skipped, 138 s) | 94.1 % (51/52), tunnel 91.9 % | the same as from the menu, forces within 0.1 N |
| Delft Sysser 1, tow at full size (about 4.5 min) | tow force +18 to +175 % | tow force within 0.3 N of 14 kN; sinkage 1.7 mm deeper at every speed |
| Delft Sysser 1, tow at model scale (about 2 min) | tow force +17 to +170 % | every number the same |

- Sail aero: the last committed sail report was made before the sail's force point moved aft (2026-12-10, `SailWing >
  Centre Moves Aft`), which was not rerun on this category. The downwind cases now give 1 to 3 % more force (drive at
  AWA 180°, sheet 60°: CFx 1.30 -> 1.35 against the tunnel's 1.33; sheet 80°: 1.39 -> 1.42 against 1.39), so the
  tunnel grade falls 1.2 points. The flag run shows the menu is not the cause. Why moving the force point changes the
  force here was not looked into (likely the cloth's shape, which the wing reads, under a different boom moment).
- Full-size tow: the same constant offset in sinkage at every speed means the reference floating height (read once,
  4 s after the hull is placed) differed, not the flow. A 9.4 t hull heaves with a period of about 2 s (estimate) and
  may still be moving at 4 s; when the run starts changes the frames counted in those 4 s. Not checked further.
- The hold itself: the Rigidbody check over 22 s in the menu gave 0.00 N hidden force and 0.00 N·m hidden torque
  (the springs are script forces, so Unity integrates only F = m·a); the boat moved at 0.21 kn on average.
- Speed and tack comparison were not rerun (measured on 2026-12-10 after the last physics change).

## 2026-12-10 Michell's overshoot on six Delft hulls: no simple physical fix

`tools/michell_check.py` repeats the sim's Michell integral offline (within about 5 % of the sim's tables on Sysser 1)
and compares it with the tank's residuary resistance (Rt minus ITTC 1957 friction) for six DSYHS hulls. Nothing in the
sim changed.

| Hull | L/B | B/T | Michell / tank residuary, Fn 0.3 to 0.45 | Total (friction + Michell) / tank, Fn 0.2 to 0.6 |
| --- | --- | --- | --- | --- |
| 1 (parent) | 3.15 | 4.0 | 2.7 to 4.0 | 1.29 to 3.02 |
| 3 | 2.75 | 5.4 | 2.7 to 3.8 | 1.27 to 2.91 |
| 23 | 3.47 | 4.1 | 2.3 to 3.4 | 1.25 to 2.63 |
| 27 | 4.50 | 2.5 | 2.0 to 3.7 | 1.16 to 2.43 |
| 39 | 5.00 | 7.0 | 1.7 to 2.1 | 1.01 to 1.49 |
| 26 | 3.99 | 12.9 | 1.0 to 1.6 | 0.88 to 1.20 |

- The overshoot grows with the hull's depth against its beam (low B/T) and peaks where the bow and stern waves
  interfere (Fn 0.3 to 0.45); at Fn 0.6 it is 1.0 to 1.3 on every hull. The Laser (B/T about 12) sits with hull 26,
  which is why the General model tows the Laser within −12 to +3 %.
- Overhangs are not the cause: all six have about the same (waterline 5 to 7 % longer 2 % of L above the rest
  waterline).
- Three physically argued changes, alone and combined (24 combinations scored on all six hulls): sources on the hull's
  sides (Hogner) instead of the centre plane only cuts Fn above 0.5; a weaker stern wave (the sources in the run × 0.5 to
  0.7, Wigley's boundary-layer argument) lowers everything but keeps the shape; a faster decay with depth (× 1.5 to 3)
  fixes the low speeds and undershoots Fn 0.5 to 0.6 by 30 to 40 %. The best combination still leaves each deep hull
  between 0.6 and 1.4 times the tank (rms log error 0.21, against 0.50 for plain Michell).
- So the error is in the shape of the theory's hump, not a factor: linear thin-ship theory does not hold for these
  beamy, deep hulls near Fn 0.4. Left for the author: a correction fitted on the Delft series and tested on the Laser,
  or a stronger theory (panel method).

## 2026-12-11 A Rankine panel method for wave drag, offline: much better on the Delft hulls, low on the ILCA

`tools/panel_wave.py` cuts the wet hull and a patch of water surface into flat source panels (1700 to 2200 unknowns)
and integrates the pressure on the hull. No fitted number; the hull is held at its resting waterline. Not in the sim.

- Check on Wigley hulls: on the thin one (B/L 0.02) it is 8 to 25 % above Michell at Fn 0.3, 0.4 and 0.5, and fills in
  Michell's hollows at 0.25 and 0.35 (0.10 against 0.05, 0.10 against 0.06, Cw x1000). A finer grid moves it by about
  10 % or less.
- Two linearisations. Dawson (about the flat-surface flow) is erratic, with spikes of up to 3x, and unstable on shallow
  hulls: dropped. Neumann-Kelvin (about the uniform stream) is kept. The choice was made after seeing both against the
  tank.

Total resistance (ITTC 1957 friction + wave drag) against the tank, root-mean-square of ln(sim / tank), smaller is
better:

| | Michell (sim now) | panel, Neumann-Kelvin | panel, Dawson |
| --- | --- | --- | --- |
| Six Delft hulls, 116 runs, Fn 0.2 to 0.75 | 0.455 | 0.154 | 0.440 |
| ILCA physics hull, 15 speeds, 2 to 9 kn, against Day 80 kg | 0.172 | 0.297 | 0.491 |

- Delft: the deep hulls (1, 3, 23, 27; B/T 2.5 to 5.4) come out at 0.76 to 1.2 of the tank's total; the shallower the
  hull, the lower it reads (39, B/T 7: 0.82 to 0.89; 26, B/T 13: 0.72 to 0.78).
- ILCA: total 0.66 to 0.87 of the tank's; wave drag about half the tank's at 5 to 7 kn.
- ILCA grid: not fully converged. Finer water grids raise the wave drag by up to about 25 % at 4 to 6 kn (still about
  half the tank's) and give a spike at 9 kn on some grids (90 to 250 N), so the method is not yet robust.
- Trim and sinkage: the tank's boat sinks and trims bow up 3 degrees, ours is held. Applying the tank's values to the mesh
  broke the solution from 5.5 kn (the transom goes under: hundreds to millions of newtons), so whether trim explains the
  ILCA gap is **not known**.
- Next: a transom condition and the hull's own sinkage and trim, then the same two scores again.

## 2026-12-11 Panel method with a transom hollow, sinkage and trim: good on the Delft hulls, unusable on a planing ILCA

`tools/panel_wave.py` now (1) cuts the hull where its bottom turns up more than 25 degrees towards the stern (assumed:
the flow leaves it there), (2) closes a submerged transom with a hollow of length U sqrt(2T/g), at least 4 T (assumed),
and counts the hydrostatic push a dry transom lacks, dry between depth Froude numbers 2.5 and 4.5 (chosen, as in the
sim), and (3) finds the sinkage and trim at which weight, buoyancy and the flow's force balance. Neumann-Kelvin only.
Offline; the sim is unchanged.

| Total resistance, rms of ln(sim / tank) | Michell | panels, held level | panels, sinking and trimming |
| --- | --- | --- | --- |
| Six Delft hulls, 116 runs | 0.455 | 0.140 | 0.159 |
| ILCA, 3, 4, 5, 6, 7, 9 kn | 0.160 | 0.292 | 3.9 (blows up) |

- Sysser 1, computed against the tank (sinkage mm / trim degrees bow up): Fn 0.3: 7.9 / 0.22 against 6.6 / 0.03;
  Fn 0.4: 17.8 / 0.94 against 14.9 / 0.56; Fn 0.5: 33.6 / 2.80 against 30.8 / 3.19; Fn 0.6: 32.2 / 5.00 against
  21.2 / 5.27. Nothing was fitted. The sim's thin-ship trim is 2.2 against 0.56 at Fn 0.4.
- Letting the hull move does not improve the drag score: from Fn 0.5 it reads 1.0 to 1.7 of the tank, level 0.74 to 1.03.
- ILCA: sinkage and trim agree to 4 kn and roughly at 5 kn (0.92 against 0.74 degrees); from 6 kn drag is hundreds to
  millions of newtons. At the tank's own sinkage and trim the drag at 5 kn is 214, 47 or 31 N with the hollow length
  halved, as above or doubled (tank 38 N), so it rests on that assumption. It was not tuned. The ILCA's draught (95 mm)
  is about the size of its transom's immersion, which a linear condition on a flat surface does not cover.

## 2026-12-12 First OpenFOAM run: ILCA at 6 kn, pressure drag 9 % under the tank's residuary

`tools/openfoam/` (README there). Hull held fixed at the tank's pose for 6 kn (Day and Nixon 80 kg: 1.86 degrees bow up,
5.4 mm down about the centre of flotation, 0.565 of Lwl from the bow), half model, flat deep water, `interFoam` with
k-omega SST and Spalding wall functions, no boundary layer cells. 321,549 cells (0.025 m at the hull, 0.05 m in the
wake, 0.1 m near the surface everywhere, 0.4 m far away), 1500 iterations of the steady solver, **10 min 19 s on 8 cores**
(mesh 42 s). Forces below are for the whole boat, averaged over the last 300 iterations.

| 6 kn, N | Tank | Michell (sim) | Panels (level) | OpenFOAM |
| --- | --- | --- | --- | --- |
| Total drag | 114.6 | | | 83.0 +- 3.5 |
| Friction | 42.1 (ITTC 1957) | 42 | 42 | 17.3 (wall function) |
| Pressure drag (tank: residuary) | 72.5 | 98.0 | 40.1 | **65.7 +- 3.6** (-9 %) |

- The pressure part is what a precomputed table would hold; friction stays with the sim. The CFD friction is 41 % of the
  ITTC value, so it is not used.
- **Corrected 2026-12-12 (the first version of this entry was wrong on two points).** The run had not settled: over
  the last 800 iterations the pressure drag along x went 55, 61, 65, 65 N (whole boat) and the vertical force 822, 834,
  808, 717 N, still falling 13 % between the last two windows. And the whole-boat vertical force is about 700 to 800 N,
  not 1491 N (that figure doubled a value already doubled). Against a weight of 1570 N and a buoyancy of 1805 N at this pose,
  it says the tank's pose is **not** in balance in this flow, by about 800 N; why is not known (the CFD pose, hull shape,
  wall treatment and unsettled flow are all possible). So there is no independent balance check, and the -9 % rests on
  an unsettled run.
- A fixed-time stop would have been wrong: after 600 iterations (4 min) the pressure drag was 46 N, not 65.
- Pitch moment 272 N m about the waterline origin, not checked.
- **Not done:** a mesh check (the 100k and 1M versions), other speeds, the same on the Delft hull, repeats. One mesh and
  one speed, so -9 % is not yet a result. The hull file has small holes and doubled edges at its bow and stern tips, far
  above the water, which the mesher accepted. Michell's and the panels' numbers are from `tools/panel_wave.py`.

## 2026-12-12 OpenFOAM ILCA at 6 kn, second attempt: the start level was wrong; two grids now

What went wrong in the entry above: the background grid did not put the waterline on a cell face, so the water started
up to 6 cm above the waterline and relaxed down for thousands of iterations (a run with no hull at all lost 64 mm of
level in 50 iterations; with the grid fixed, 0.5 mm in 600). The outlet was also changed from a flow-rate condition to a
fixed pressure that holds the level (`ilca_case/0.orig`). The first run's numbers were taken during that relaxation
and are not valid. The runner `tools/openfoam/run_case.py` now stops a run when the 200-iteration means of the pressure
drag and the vertical force change by under 1 % and 2 %.

| ILCA, 6 kn, tank pose, whole boat | Coarse grid | Fine grid | Tank |
| --- | --- | --- | --- |
| Cells | 72,631 | 308,445 | |
| Size at the hull / in the wake | 5 / 10 cm | 2.5 / 5 cm | |
| Run (cores, time to settle) | 4, 160 s (1343 iterations) | 8, 832 s (1850) | |
| Pressure drag | 57.7 N | **71.2 N** | 72.5 (residuary: Rt 114.6 less ITTC friction 42.1) |
| Difference from the tank | -20 % | -2 % | |
| Friction (not used) | 18.8 N | 20.6 N | 42.1 (ITTC) |
| Vertical force | 1111 N | 1056 N | weight 1570, hydrostatic at this pose 1805 |
| Water level change during the run | +0.6 mm | +0.2 mm | |

- Two grids show the answer moving with the grid (+23 % from coarse to fine); they do not show it has stopped moving.
  The -2 % could be luck. A third grid (about 1 M cells) is needed before it counts as a result.
- The vertical force is about 500 N under the weight on both grids, so the tank's pose is not in balance in this
  flow. Not explained: the hull file, the pose (heave at the centre of flotation, 5.4 mm; the tank's reference point is
  not known) or the missing planing lift are candidates.
- The hull file is the sim's 604-triangle physics hull; its small defects at the bow and stern tips (above the water)
  did not stop the grid from building (checkMesh passed on both grids).
- **Still-water check (same hull file, pose and coarse grid, 0.1 m/s, step limit 0.01 s):** vertical force 1867 to 1887 N
  against 1805 N of buoyancy for the posed hull (+3 to +4 %), drag -2 N, water level held to 0.5 mm. So the hull's size
  and volume in OpenFOAM and the force reading are right, and the 500 N shortfall at 6 kn is in the flow at speed or in
  the pose, not in the file's scale. At 6 kn the flow adds about -800 N of suction (1056 N against 1860 N still), where
  balance with the weight would need about -290 N. The panel method also gives hundreds of newtons of suction on this
  hull; the real boat at 6 to 7 kn starts to plane and rises, which a fixed pose and these grids may not reproduce.
  (A first still-water run diverged: the solver's step limit of 1 s is far too long for surface waves at 0.1 m/s.)

## 2026-12-12 OpenFOAM on the Delft Sysser 1 at 10 m: pressure drag within 15 %, weight balanced within 8 %

`tools/openfoam/run_delft_speed.sh` (case in `delft_case/`, hull from `Sysser01.obj` by `make_delft_stl.py`, closed, flat deck).
Full size (10.04 m waterline, scale 6.25), sea water (1025 kg/m3, nu 1.19e-6), flat deep water, half model, the same
solver settings as the ILCA, **coarse grid of about 77,000 cells** (0.15 m at the hull, 0.3 m in the wake, 0.6 m near the
surface), 4 cores. The hull is held at the tank's sinkage and trim for that speed (`dsyhs_sysser01_full_scale.csv`),
turned about the centre of buoyancy. Forces are whole boat, the mean of the last 20 % of the run.

| Froude | 0.3 | 0.4 | 0.5 |
| --- | --- | --- | --- |
| Speed, m/s | 2.97 | 3.96 | 4.95 |
| Pose: sinkage mm down / trim deg bow up | 41.0 / 0.03 | 93.3 / 0.56 | 192.3 / 3.19 |
| Cells | 77,502 | 77,177 | 76,757 |
| To settle (iterations, time) | 1201, 161 s | 1211, 160 s | 3897, 481 s |
| **Pressure drag** | 236 N | 1466 N | 7592 N |
| Tank residuary (Rt less ITTC friction) | 277 N | 1619 N | 6830 N |
| Difference | -15 % | -9 % | +11 % |
| Vertical force (weight 92,330 N) | 90,254 N (-2.2 %) | 92,872 N (+0.6 %) | 99,409 N (+7.7 %) |
| Total with the tank's ITTC friction, against the tank's total | 536 / 577 N (-7 %) | 2005 / 2158 N (-7 %) | 8519 / 7758 N (+10 %) |
| CFD friction (not used) / ITTC | 148 / 300 N | 258 / 539 N | 424 / 927 N |
| Window noise, drag / vertical | +-46 / 134 N | +-74 / 947 N | +-480 / 1655 N |

- The sim's Michell wave drag was 1.3 to 5 times the tank's residuary on this hull (results-log, 2026-12-10), and the
  offline panel method (held level) was -10 to +10 % at model scale. Here the CFD is within 15 % at all three speeds, and
  the total drag within 10 %, at one grid.
- Unlike the ILCA, the vertical force balances the weight at the tank's own pose (-2 to +8 %). The ILCA's 33 % shortfall at
  6 kn is then not the hull size or the force reading; it fits the ILCA planing, which the Delft hull does not do here.
- The pressure drag combines wave making and viscous pressure (form drag); they are not separated. A run with the water
  surface replaced by a flat wall would give the viscous part alone (not done).
- One grid per speed; Froude 0.5 settled slowly and its noise is large (+-6 %). No second grid, no pitch-moment check.
- **Froude 0.2 and 0.6 added (same grid, 77,562 and 77,297 cells; settled in 1526 and 1140 iterations, 190 s and 140 s):**

| Froude | 0.2 | 0.3 | 0.4 | 0.5 | 0.6 |
| --- | --- | --- | --- | --- | --- |
| Pressure drag, CFD / tank residuary (N) | 271 / 48 | 236 / 277 | 1466 / 1619 | 7592 / 6830 | 12029 / 10883 |
| Difference | +460 % | -15 % | -9 % | +11 % | +11 % |
| Total with the tank's ITTC friction, against the tank | +118 % | -7 % | -7 % | +10 % | +9 % |
| Vertical force against the weight | -1.4 % | -2.2 % | +0.6 % | +7.7 % | +5.6 % |

- **A straight line through the errors at 0.3, 0.4, 0.5 (written down before these two runs) predicted -30 % at Froude 0.2
  and +22 % at 0.6. The runs gave +460 % (+223 N) and +11 %: the pattern did not hold,** and the low speed fails
  in the other direction. At Froude 0.2 the CFD pressure drag (271 N) is larger than the friction (140 N), which a clean hull
  does not have; the cause is not found. Candidates: the stern (a wet transom or the coarse grid's cells there), waves of
  2.5 m length on 0.6 m surface cells (4 per wavelength), a wrongly read tank pose at the lowest speed. A grid test at
  this speed is the next check; until then the table is not usable at Froude 0.2 and below, where drag is mostly friction.

## 2026-12-12 Delft Sysser 1 at Froude 0.4: a second grid (the third was stopped)

Same hull, pose, speed and settings; the background grid has 1.41 times more cells along each edge (73 x 21 x 22 against
52 x 15 x 16), so every cell is 1.41 times smaller. The finest grid planned (about 620k cells) was stopped by the author
because the medium one had already taken over 20 minutes in total; it was not run.

| Delft, Froude 0.4, whole boat | 77,177 cells | 187,971 cells | Tank |
| --- | --- | --- | --- |
| Cell size at the hull | 15 cm | 10.6 cm | |
| Time to settle (cores) | 160 s (4) | 772 s (8, 3233 iterations) | |
| Pressure drag | 1466 N | 1402 N | 1619 N (residuary) |
| Difference from the tank | -9.5 % | -13.4 % | |
| Vertical force against the 92,330 N weight | +0.6 % | -2.0 % | |
| Friction (not used) | 258 N | 255 N | 539 N (ITTC) |
| Window noise on the drag | +-74 N | +-104 N | |

- The drag fell 4 % with the finer grid: away from the tank, and by about the size of the noise. The ILCA's drag rose 23 %
  from 5 to 2.5 cm cells. The two hulls do not converge the same way, so one grid factor cannot be carried between them.
- Two grids do not give a convergence order. For orders 1 and 2 the converged drag would be about 1220 and 1320 N
  (-25 % and -18 % from the tank); that is a bound, not a result. The coarse grid's -9 % was partly luck.
- CFD friction did not change with the grid, so the factor of two under the ITTC line is from the wall treatment, not the grid.
- **A coarser grid, 24,390 cells (background 38 x 11 x 11, about 20 cm at the hull, 130 s on 4 cores, 3205 iterations):**
  pressure drag **1345 N (-16.9 % from the tank)**, vertical force +0.4 % of the weight, friction 256 N, window noise +-31 N.
  Across the three grids the drag is 1345, 1466, 1402 N for 24k, 77k, 188k cells: not in order, spread +-4 % about 1404 N
  (-13 %), about the size of the noise. At this speed on this hull, the coarsest grid is already within 4 % of the finest.
  One hull and one speed; the ILCA, with its 9.5 cm draught, showed a 23 % grid effect.

## 2026-12-12 The Delft boat's hull force table in the sim: tow force within 5 % of the tank

`Assets/Resources/HullTables/Sysser1_full_size_pressure_drag.csv` (made by `tools/openfoam/make_force_table.py`) is read by
`HullFaceForces` (Force Table; set from the boat's `BoatSettings > Hull Force Table` through `BoatIdentity` and `HullBuoyancy`) in place
of Michell's wave drag and the thin-ship lift and pitch moment. Eleven speeds, Froude 0.1 to 0.6 (0.99 to 5.94 m/s). A boat with no table is
unchanged. The Delft full-size tow (`run_dsyhs.flag` = 2, `TestResults/dsyhs_tow_full_report.txt`) in three states, tow force against the tank:

| Froude | 0.1 | 0.2 | 0.3 | 0.4 | 0.5 | 0.6 |
| --- | --- | --- | --- | --- | --- | --- |
| Michell and thin-ship (2026-12-11) | +31 % | +60 % | +124 % | +175 % | +47 % | +18 % |
| Table: drag only | +5 % | -0 % | +0 % | -6 % | -36 % | -34 % |
| **Table: drag, lift and pitch moment (final)** | **+3 %** | **-0.4 %** | **+0.7 %** | **+3.1 %** | **-1.7 %** | **-2.0 %** |

- Final run, all 11 speeds: tow force -2.7 to +4.8 % of the tank's. Trim 0.51, 1.53, 2.97, 4.29, 4.91 degrees bow up against the
  tank's 0.56, 1.62, 3.19, 4.67, 5.27 at Froude 0.4 to 0.6 (the thin-ship trim was 2.8, 4.0, 4.6 at 0.4 to 0.5). Sinkage 5 to 17 mm
  under the tank's (85 against 93 mm at Froude 0.4).
- **This is a calibration, not a test.** The drag column is the tank's residuary resistance (CFD x the tank factor); lift and moment
  are what put the hull at the tank's own sinkage and trim (below). The independent part is the CFD: at the tank pose its pitch
  moment (kN m) is 21.5 against 21.8 at Froude 0.4, 123.0 against 123.4 at 0.5, 162.8 against 167.7 at 0.55, 193.5
  against 186.3 at 0.6, and its vertical force (less buoyancy) -18.6 against -19.1 kN at 0.4, -42.7 against -49.8 kN at 0.5.
- Lift = weight - buoyancy of the hull mesh at the tank pose (sinkage about the centre of buoyancy, then trim); moment =
  x_b buoyancy - x_g weight + R h, with R h the tank's towing couple (tow force x 1.59 m). The CFD's own values are in the CSV
  beside them (`lift_cfd_n`, `pitch_cfd_nm`) for a hull without tank data.
- Two things found on the way: with the table's lift applied square to the hull's axis (the thin-ship way) a downward lift of
  50 kN at 3 degrees of trim pushes the hull forward by 2.7 kN, so the lift now acts along the water's normal when it comes from
  a table; and drag alone cannot work, since the old lift and moment put the bow 2 to 3 degrees too high.
- ILCA hydrodynamics afterwards: 84.8 % (9/11), as the baseline. Not repeated: the other ILCA tests (no table; the code path is off when a boat has none, but BoatIdentity now also sets the
  table field on HullBuoyancy), the model-scale tow (no table), the keel-and-rudder tows. The CSV's speeds are the tank's; above 5.94 m/s
  the drag scales the Michell table and lift and moment are held; below 0.99 m/s all three fall with the speed squared.

## 2026-12-12 Turning: the hull's slender-body couple, switched off (Delft with keel and rudder, model scale)

Checking the side-force centre that was 0.2 m too far forward (2026-12-11). Diagnostic switch in `DsyhsTowTest`: flag `5` (model scale) or `6`
(full size) runs the keel-and-rudder tow with `HullFaceForces.sideLift` off (the hull's slender-body side force and its Munk moment); outputs in
`TestResults/archive/dsyhs_appended_nosidelift_*_2026-12-12`. 63 runs, about 8 min, against the 2026-12-11 run with it on. Centre of the side force,
sim minus tank (mm, + = sim further forward), over the runs where the tank's side force is over 2 N:

| Heel | Runs | Hull couple on | Hull couple off | Share of the hull couple that zeroes the error |
| --- | --- | --- | --- | --- |
| 0° | 6 | +201 | +15 | about 0 (-0.08) |
| 10° | 15 | +60 | -134 | 0.69 |
| 20° | 15 | +88 | -84 | 0.49 |
| 30° | 11 | +50 | -97 | 0.66 |
| All | 47 | +85 | -91 | 0.52 |

- **Upright, the hull's couple is the whole error:** with it off the centre is 15 mm from the tank's (Lwl 1600 mm); with it on, 201 mm. The prediction
  of 2026-12-11 (a bare-hull Munk couple added in full on top of the keel's) holds there. A keel sheds most of it, as slender-body theory says.
- **Heeled, the tank is in between:** off puts the sim 84 to 134 mm too far aft, on 50 to 88 mm too far forward; the share that fits is 0.5 to 0.7. No
  single scale fits both, so one constant would trade the upright error for a heeled one.
- **The side force itself does not move** (sim / tank 0.99 to 0.98 upright, 1.20 to 1.19, 1.20 to 1.18, 1.24 to 1.21 at 10, 20, 30°): the hull's side
  force is 0.3 N on average against the keel's 15 N; its effect is the couple. The +20 % side force heeled (keel attack from trim and heel)
  is not touched by this.
- Not tested: full size (flag 6), the ILCA's weather helm (4.3° against 3.3°), any change to the model. Drag, leeway drag and foil drag unchanged
  (tow force mean difference 74.5 % against 74.4 % at model scale; the hull force table is for the full-size boat only).

## 2026-12-12 Drift tests in OpenFOAM: the bare Delft hull at a slant (what a turn asks of the hull)

`tools/openfoam/run_delft_drift.sh`: the whole bare hull (no symmetry cut, 155,000 cells, coarse grid as the straight runs, 8 cores, 4.5 to 7 min each) at
Froude 0.3 (2.97 m/s, 10 m hull, sea water) in the tank's pose for that speed, turned 0, 4, 8 and 12 degrees to the flow, upright. Forces on the whole
hull, last 20 % of each run; the yaw moment Mz is about the vertical axis through mid length. A turn needs this because each part of a turning
hull meets the water at its own slant, which the sim's per-face model already computes (so drift data set its coefficients).

| Slant | Drag, pressure part | Side force | Yaw moment Mz | Sim's slender-body couple (about the centre of mass) | Sim's side force |
| --- | --- | --- | --- | --- | --- |
| 0° | 233 N (the half-hull run gave 236) | about 0 | about 0 | 0 | 0 |
| 4° | 271 N | -314 N | 2479 N m | 4644 N m | -23 N |
| 8° | 355 N | -696 N | 5056 N m | 9265 N m | -45 N |
| 12° | 454 N | -1137 N | 7288 N m | 13842 N m | -67 N |

- Side force and yaw moment grow almost in proportion to the slant (moment 620, 632, 607 N m per degree; side force 79, 87, 95 N per degree); the drag
  rise is about 1.9 to 2.4 N per degree squared at 4 and 8 degrees, less at 12.
- **The sim's hull couple is about twice the CFD's** for the bare hull (CFD 53 to 55 % of it at all three slants), and **the CFD hull side force is
  14 times the sim's** (the sim's slender-body marching leaves only the momentum that flows off the transom). The CFD moment's sign is the Munk one:
  it turns the hull further across the flow. This agrees with the tank's keel-and-rudder runs wanting about half the hull's couple when heeled; upright they wanted
  almost none (with a keel the hull's share seems to be shed; not shown by these bare-hull runs).
- Noise (window half-range): drag 14 to 51 N, side force 83 to 133 N (about 10 to 35 %), moment 92 to 296 N m. One grid, one speed, upright, bare hull.
  `tools/openfoam/sim_hull_couple.py` gives the sim's numbers (the sim's own side force and couple were not read from a Unity run).
- Not done: the keel and rudder in the grid (needs cells near 4 cm on the rudder; about 400k to 500k cells), heel, other speeds, rotation.

## 2026-12-12 The CFD hull side force and couple in the sim: full-size Delft with keel and rudder

`HullFaceForces` got two settings, read from the Delft boat's table header: `Side Lift Scale` 0.54 (the slender-body side force and Munk couple, times the bare-hull CFD's
53 to 55 %) and `Side Force Coeff` 0.14 (the hull's net side force sliding sideways, F = C ½ρ U v x wet length x draught; the CFD gave 0.126 to 0.152). Defaults 1 and 0 leave other boats
unchanged. The keel and rudder stay wings in the sim. Full-size keel-and-rudder tow (flag 4, 63 runs, about 20 min; `dsyhs_appended_full_*`), against the tank
and against the run of 2026-12-11 (Michell, the hull's full couple), over the runs with more than 488 N of tank side force:

| Heel | Centre of the side force, sim minus tank (m): before / now | Side force, sim / tank: before / now | Tow force, sim against tank: before / now |
| --- | --- | --- | --- |
| 0° | +1.24 / +0.54 | 1.00 / 1.10 | +84 % / +27 % |
| 10° | +0.37 / -0.42 | 1.21 / 1.18 | +95 % / +5 % |
| 20° | +0.52 / -0.23 | 1.21 / 1.13 | +106 % / +5 % |
| 30° | +0.29 / -0.40 | 1.24 / 1.25 | +125 % / +37 % |
| All runs | +0.51 / -0.23 | | mean +94 % / +9 % |

- **The two CFD numbers were not tuned to these runs**, so this is an independent test of them. The centre's mean error halves and the upright error falls from 1.24 to 0.54 m; the
  1.25 m (12 % of Lwl) the first test found is now 0.54 m. Heeled it has swung to 0.2 to 0.4 m too far aft.
- The offline prediction held: with the model-scale diagnostic (0 and 1 of the hull couple: +0.09 and +1.25 m upright), 0.54 gives +0.5 m.
- **No single scale fits both.** The tank wants about 0 of the hull's couple upright and 0.5 to 0.7 heeled; 0.54 is right on average and wrong at each end. Why the hull's share grows
  with heel is not known; a bare hull heeled in the CFD would show whether it is the hull. The keel plausibly sheds the hull's couple only while it is aligned with the hull's own lift.
- Side force upright is now 10 % high (the hull force adds to the keel's); heeled it is 13 to 25 % high as before (keel attack from heel and trim, untouched).
- The tow force's improvement is mostly the hull force table's drag (above); the +27 and +37 % at 0 and 30° are the leeway-drag excess (2.4x the tank's, 2026-12-11) and not yet touched.
- Not repeated: the ILCA tests (no table). The ILCA's weather helm was not looked at.

## 2026-12-12 Heeled drift tests in OpenFOAM: a heeled hull has a built-in yaw moment; its slant couple does not grow with heel

Same bare Delft hull, Froude 0.3, coarse grid (156,000 cells, 8 cores, 4 to 7 min a run); rolled 20 and 30 degrees with the side that meets the flow (the leeward side) down, lifted (63 mm at
20°, 137 mm at 30°) to displace the volume of the upright hull in the same pose (assumed: the same dynamic load), then turned 0, 4, 8 degrees (20° heel) and 0, 8 (30°). `run_delft_drift.sh` with a heel
argument. Pressure forces on the whole hull; Mz about the vertical axis through mid length, positive turning the bow towards the windward (high) side.

| Bare hull, Froude 0.3 | Upright | 20° heel | 30° heel |
| --- | --- | --- | --- |
| Yaw moment at zero slant | 33 N m | **789 N m** | **1365 N m** |
| Side force at zero slant | +13 N | -295 N | -196 N |
| Yaw moment added per degree of slant | 607 to 632 N m | 640 (4°), 687 (8°) | 563 (8°) |
| Side force added per degree of slant | -79 to -95 N | -38 (4°), -57 (8°) | -46 (8°) |
| Drag at 8° slant | 355 N | 326 N | 317 N |

- **The couple per degree of slant is the same heeled as upright** (563 to 687 against 607 to 632 N m per degree, within the noise of +-100 to 250 N m). So the hull's slant couple does not grow with heel,
  and the tank's wish for more of it heeled than upright is not that.
- **A heeled hull makes a yaw moment by itself, with no slant:** 789 N m at 20°, 1365 N m at 30° (about 1.3 and 2.2 degrees of slant's worth), in the sense of a boat's weather helm (the bow towards the high side), plus a side
  force of 200 to 300 N. The sim's hull model has neither; it only reacts to slant.
- This would move the side-force centre forward when heeled, which is the direction of the sim's heeled error (0.2 to 0.4 m too far aft, previous entry). A rough size: 800 to 1400 N m over a side force
  of a few kN is 0.2 to 0.35 m. An estimate, not yet put in the sim.
- Upright, the 0.54 m forward error stays: the bare hull's couple is there in the CFD, and the tank's keel runs say the keel sheds it. That needs an interaction factor the bare-hull runs cannot give.
- Noise 30 to 250 N on the side force and 100 to 250 N m on the moment; one grid, one speed, two heel angles; the heeled pose (volume-matched) was not the tank's.

## 2026-12-12 The heeled hull's own yaw moment and side force in the sim: a small gain, and a worse side force

`HullFaceForces` got heel tables (`heelAnglesDeg`, `heelYawMomentNm`, `heelSideForceN`, reference speed 2.973 m/s, scaled with the speed squared), read from the Delft table's header
(`# hull_heel_yaw_moment_nm=0:0,20:789,30:1365`, `# hull_heel_side_force_n=0:0,20:295,30:196`, `# hull_heel_ref_speed_ms=2.973`; the CFD values of the entry above). The yaw moment turns the bow
towards the high side, the side force pushes to it, both at the centre of the wet faces, from the hull's heel (the world's up on the hull's side axis); boats without the lines are unchanged. Full-size
keel-and-rudder tow again (flag 4, 63 runs), against the run before the heel term (same table otherwise):

| Heel | Side-force centre, sim minus tank (m): before / with the heel term | Side force, sim / tank | Tow force against the tank |
| --- | --- | --- | --- |
| 0° | +0.54 / +0.54 | 1.10 / 1.10 | +27 % / +27 % |
| 10° | -0.42 / -0.35 | 1.18 / 1.28 | +5 % / +5 % |
| 20° | -0.23 / -0.14 | 1.13 / 1.25 | +5 % / +6 % |
| 30° | -0.40 / -0.21 | 1.25 / 1.29 | +37 % / +38 % |
| All runs | -0.23 / -0.14 (mean of the absolute errors 0.58 / 0.52) | | +9 % / +10 % |

- The heeled centre moves towards the tank's by 0.07 to 0.19 m, as the CFD predicted in direction (the rough size estimate of 0.2 to 0.35 m was larger than what came out), and upright is unchanged by design.
- **The heel side force adds about 10 points to the sim's side force**, which was already 13 to 25 % high heeled (now 25 to 29 %): the keel's excess (keel attack from heel and trim) is not touched, and
  the hull's force sits on top of it. Taking the side-force part out and keeping the moment is untested.
- Remaining gaps: upright centre +0.54 m (the keel sheds the hull's couple, not in the bare-hull CFD), heeled centre -0.14 to -0.35 m, heeled side force +25 to +29 %, leeway-drag excess (+27 and +38 % tow force at 0 and 30° heel).
- Not repeated: the ILCA tests (no table).

## 2026-12-12 A first sailing Delft yacht in the sim (free sail by hand, 8 and 14 kn)

Built by `DelftYachtBuilder` (`docs/boats.md`); it floats at its waterline, shows in the start menu (hull 13.35 m long, 3.66 m beam) and sails in a free sail in open water. Checked by hand only, in Unity:

- **Wind 7.9 kn, close-hauled (true wind angle 35 to 40 degrees), mainsail sheeted to 18 degrees:** sail drive 190 to 250 N and side force 430 to 490 N, speed 0.7 to 0.8 kn, heel 1 to 4 degrees,
  leeway 40 to 90 degrees. Slow: the keel makes little side force at that speed, so the boat slides while it accelerates.
- **14 kn:** drive about 1000 N, side force 1000 to 1200 N, speed 1.0 kn, heel -8 to -1 degrees; steering by keys was not good enough to hold a course, so no steady speed was reached.
  With the keys the rig is stiff (a 9.4 t hull with 3.6 t of keel). Auto-trim ON left the sheet at 0 degrees; off, W eases and S pulls (the HUD says "W / S").
- **Not done:** no speed or turning test (the speed and tack tests need a sailor and the test sailor's steering for a dinghy), no check of the rig's position against the keel's centre
  (weather helm), no mass or centre-of-gravity check against the DSYHS stability data, no race. The ILCA tests were not repeated (the ILCA prefab and code are unchanged except for the earlier table fields).
- Two input pitfalls met: a key held while the Game view had no focus stayed down in Unity's input (the rudder sat at -35 degrees until D and A were pressed once), and the Inspector's Wind Speed field
  needs a triple-click before typing (a double-click appended "14" to 7.93 and gave 148 kn, which threw the boat).

## 2026-12-12 The sailing Delft yacht under an automatic helm: speed legs and turning (ungraded)

`Tests/YachtTest.cs`, from the start menu (Delft Sysser 1 (sailing) > Tests: Speed legs, Turning): flat water, no hiking, the seabed off. The helm holds the course over the ground
(`AutoSailor.Steer`, rudder limit 30 degrees), the sheet is set for the most drive at the apparent wind, the sail is flattened and the sheet eased past 15 degrees of heel. Nothing is a reference: no measured speed or turning data exists for this boat.

**Mast position.** With the ILCA's 29.5 % of the length from the bow the first speed run failed on every close-hauled leg and at 15 kn (head to wind, 0.4 to 1.4 kn, rudder at its limit: strong
weather helm, the one big sail's centre of effort aft of the keel's). Moved to 20 % from the bow (assumed; one mainsail carries the whole plan), all eight legs hold their courses with 1 to 8 degrees of rudder.
Reports of the first run: `TestResults/archive/yacht_*_mast_295_2026-12-12.txt`.

Speed, mast at 20 %, mean over 30 s after 75 s (9.4 t, 44 m2 mainsail only, speed made good to the wind in brackets):

| Wind | 45° | 60° | 90° | 120° | 135° | 150° |
| --- | --- | --- | --- | --- | --- | --- |
| 10 kn | 2.51 kn (1.66), heel 4.7° | 4.21 (1.74) | 4.58 (0.37), heel 3.6° | 4.10 | | 3.97 |
| 15 kn | 3.11 kn (2.21), heel 9.9° | | 6.27 (1.31), heel 7.7° | | 6.09 | |

Turning from a steady 12 kn beam reach (5.4 to 5.7 kn), rudder put over to leeward at 40 degrees a second and held 45 s:

| Rudder | Speed at 90° turned | Time to 90° / 180° | Mean yaw rate to 90° | Max heel |
| --- | --- | --- | --- | --- |
| 8° | 5.20 kn | 41.5 s / (not reached) | 2.2 °/s | 14° |
| 16° | 4.16 kn | 10.5 s / 18.5 s | 8.6 °/s | 13° |
| 24° | 3.60 kn | 7.7 s / 14.9 s | 11.6 °/s | 15° |

- The beam reach gets 4.6 kn at 10 kn and 6.3 kn at 15 kn, plausible for a 10 m cruiser on the main alone. Upwind it is slow (2.5 kn at 10 kn, 1.7 made good) and the sail
  carries the weight of a rig built for a dinghy; a real boat of this size with a jib does about twice the upwind made-good speed (my estimate, not looked up).
- The yaw rates at 16 and 24 degrees of rudder (8.6 and 11.6 °/s, a half turn in 15 to 19 s) are on the quick side for 9.4 t, a hunch only; the hull's turning forces are the CFD drift-run ones.
- First test of the first run of a turning test: the first attempt sailed into the sample island (the speed and turning tests now turn the seabed off).
- Not checked: stability against the DSYHS data, the centre of gravity, a tack, a race, the keel at larger leeway, the ILCA tests (unchanged code).


## 2026-12-14 Stability and weight of the sailing Delft yacht (static, ungraded)

New test `Stability` (start menu, Delft Sysser 1 (sailing) > Tests; `YachtTest.LaunchStability`): the boat posed at 0 to 180 degrees of heel in flat water, water level and trim set so it
floats its weight (`HullBuoyancy.MeasureFlat`). `TestResults/yacht_stability_report.txt`, `yacht_stability.csv`.

- **It floated 1.2 degrees bow down** with the fittings mass 0.3 m aft (`TestResults/archive/yacht_stability_report_bow_down_2026-12-14.txt`). Moved to 1.26 m aft: trim 0.06 degrees. The speed and
  turning runs of 2026-12-12 were sailed with the old, bow-down trim and have **not been repeated**.
- Weight 9413 kg: the DSYHS canoe body displacement at 10 m waterline, so right by construction. The split into hull, keel (3600 kg, 38 %), rig and fittings is assumed.
- GM 1.47 m, righting moment 66 kN m at 30 degrees, largest righting arm 1.12 m at 65 degrees, stability vanishes at 141 degrees.
- Waterplane area against the DSYHS hydrostatics at 0, 10, 20 and 30 degrees: -1.0, -0.4, 0.0, 0.0 %. This checks the hull mesh, not the masses.
- **The stability is only as good as the assumed centre of mass** (0.40 m below the water, mostly the 2633 kg of fittings put low). 0.3 m higher would give GM about 1.17 m and vanishing
  stability near 129 degrees.
- Not counted: the keel's own buoyancy (about 0.6 m3 from the DSYHS keel volume; GM about 0.08 m lower, a hand estimate), coachroof, cockpit, downflooding.
- Against ordinary 10 m yachts (rules of thumb, not looked up; a web search found no figure to cite): GM and the vanishing angle are on the high side, the ballast share is normal. The sail is small:
  44 m2 is a sail-area/displacement ratio of about 10, where cruiser-racers have about 16 to 22 (about 75 m2). That fits the slow upwind speed of 2026-12-12.

## 2026-12-14 The sailing Delft yacht with a 75 m2 mainsail (ungraded)

The 44 m2 sail was small for a 9.4 t boat (sail-area/displacement about 10). The ILCA's rig is now scaled 3.0 times instead of 2.3 (mast 18 m above the deck, boom 8.2 m, cloth 75.2 m2), mast 250, boom 80,
sail 35 kg (assumed), fittings 2488 kg at 1.45 m aft, mast moved from 20 % to 15 % of the length from the bow. Reports of the 44 m2 runs: `TestResults/archive/yacht_*_sail44_*`.

**Stability** (static): floats level (0.00 degrees). GM 1.29 m (was 1.47), righting moment at 30 degrees 57.5 kN m (66), vanishing stability 134 degrees (141).

**Speed legs.** The auto helm does not hold the set angle under the heavier weather helm, so read the sailed angle (from VMG over speed), not the set one. The 44 m2 runs were off too (up to 18 degrees), which
2026-12-12 did not notice.

| Wind | Set | Sailed | Speed kn (was) | VMG kn (was) | Heel | Rudder (was) |
| --- | --- | --- | --- | --- | --- | --- |
| 10 kn | 45 | 45 | 1.98 (2.51) | 1.41 (1.66) | 10 | -5 (-1) |
| 10 kn | 60 | 48 | 4.15 (4.21) | 2.78 (1.74) | 12 | -10 (-6) |
| 10 kn | 90 | 82 | 5.68 (4.58) | 0.75 (0.37) | 10 | -8 (-1) |
| 10 kn | 120 | 115 | 4.77 (4.10) | -2.00 (-2.49) | 5 | -9 (-2) |
| 10 kn | 150 | 128 | 4.24 (3.97) | -2.58 (-2.68) | 3 | -15 (-8) |
| 15 kn | 45 | 47 | 3.65 (3.11) | 2.48 (2.21) | 14 | -14 (-2) |
| 15 kn | 90 | 83 | 5.91 (6.27) | 0.73 (1.31) | 11 | -17 (-8) |
| 15 kn | 135 | 133 | 6.96 (6.09) | -4.78 (-4.45) | 5 | -10 (-7) |

- Faster on most legs and better upwind (best VMG 2.8 kn at 10 kn of wind, 1.7 before). The 44 and 75 m2 rows are not at the same sailed angle, so compare loosely.
- **Weather helm is now heavy** (up to 17 degrees of rudder): moving the mast 0.7 m forward was not enough. It costs speed (15 kn on the beam is slower than before).

**Turning** from a 12 kn beam reach, bearing away: 8 and 16 degrees of rudder no longer turn the boat through 90 degrees (the weather helm wins); 24 degrees does it in 6.5 s and 180 degrees in 12 s. The three runs
did not start from the same steady state (heel 6, 22 and 1 degrees at the start), so these are **not a usable turning measurement** until the boat is balanced.

**Blow-up after the turning run.** About 20 s after the report was written the boat's forces went to infinity. It started right after the test handed the boat back (rudder and sheet restored, seabed switched on
again); which of these is the cause is not known. The report was already saved.

**Run paused.** Play stops when Unity is not the front app (Run In Background is off): a speed run had 3 minutes of sailing in 23. The yacht tests now switch Run In Background on for their own run.

## 2026-12-14 Headless test runs; the yacht tests were sailing in waves

**Headless runner** (`Menu/HeadlessRun.cs`, `Tools > Boat > Tests > Build Headless Player`, `tools/run_headless.sh`): a built player with no window, one physics step a frame.

| Run | Headless | Visible Editor | Same result? |
| --- | --- | --- | --- |
| Run All (ILCA) | 19 s | 310 s (2026-12-11) | grades and checks within limit identical: 91.9 % 64/67, 94.1 % 51/52, 84.8 % 9/11 |
| Yacht stability | 6 s | about 10 s | report and CSV identical |
| Yacht speed legs | 48 to 90 s | 14 min | not compared on flat water |
| Yacht turning | 24 s | 6 to 8 min | not compared on flat water |

**The yacht speed and turning tests never flattened the sea.** Until now they sailed in the wind's waves, with new random phases at every start, though their reports said flat water. That covers the
2026-12-12 runs and the 75 m2 runs above. Fixed: they now set flat water. On flat water, five headless runs (1 or 3 frames per physics step, interpolation on or off, one repeated) agree to within
about 0.2 kn, so neither matters.

**Yacht on flat water, 75 m2** (`yacht_speed_report.txt`; sailed angle from VMG over speed):

| Wind | Set / sailed | Speed kn | VMG kn | Rudder |
| --- | --- | --- | --- | --- |
| 10 kn | 45 / 42 | 2.42 | 1.80 | -8 |
| 10 kn | 60 / 52 | 3.83 | 2.34 | -7 |
| 10 kn | 90 / 92 | 5.49 | -0.23 | -7 |
| 10 kn | 120 / 93 | 4.16 | -0.21 | -20 |
| 10 kn | 150 / 85 | 3.52 | 0.29 | -23 |
| 15 kn | 45 / 59 | 1.50 | 0.77 | -30 (limit; 36 degrees of leeway) |
| 15 kn | 90 / 72 | 5.47 | 1.69 | -16 |
| 15 kn | 135 / 132 | 7.16 | -4.83 | -11 |

The helm cannot hold several courses (120 and 150 sail at 93 and 85 degrees) and fails at 45 degrees in 15 kn: the rig is out of balance, the test helm cannot cope, or both.

**Turning** (bearing away from a 12 kn beam reach): 90 degrees in 12.7, 12.3 and 6.4 s and 180 degrees in 20.6, 22.3 and 11.5 s with 8, 16 and 24 degrees of rudder. All three turn: the failure of 8 and
16 degrees noted above was in waves. Start speeds still differ (5.6 to 6.4 kn).

Not tried headless: tack tests, speed suite, DSYHS tows.

## 2026-12-14 ILCA grid study at 6 kn: flat from 23k to 140k cells, higher on finer grids

One run each on new grids of 23k, 53k, 140k and 263k cells (and a 138k one with only the water band refined), same hull
STL, pose and settings as 2026-12-12; the 308k run continued to a tighter stop. Table and recipe advice:
`openfoam-method.md` section 5.

- Pressure drag 60.1, 59.2, 58.3, 57.9, 62.0 N, and 69.4 N on 308k (71.2 where it first stopped); tank residuary 72.5 N.
- Vertical force 1439 N on 23k, 1041 to 1168 N on the others; weight 1570 N. The shortfall does not go away with cells.
- No grid is shown to be grid-independent. 53k is the cheapest that agrees with 73k to 140k (drag within 3 %).
- The first 263k attempt (80 x 24 x 16 blocks) failed to mesh and reported zero forces; nothing from it is used.
- Also sampled where the solver spends its time (`openfoam-method.md` 5a).
- Added later: a 503k grid started from the 308k flow (`mapFields`), 19 min: pressure drag **77 N** (swinging 73 to 80),
  vertical force 1126 N. The drag is still rising with cells, so the 308k value near the tank's was chance.

## 2026-12-14 Five 30k grids: cell height at the water and wall layers make the difference

ILCA 6 kn, same hull and pose, `tools/openfoam/make_grid_variants.py`; table in `openfoam-method.md` section 5.
Thin cells at the waterline give the finer grids' vertical force (1142 N) at 27k cells; hull layers raise friction by
half (20 to 29 N); pressure drag at this size moves by 19 N between two even grids, so it ranks nothing. One run each.

## 2026-12-14 Correction: the grid study stopped its runs too early

Six grids of 57k to 62k cells, 6000 iterations each (table with the 30k set in `openfoam-method.md` section 5). Their
force traces show the drag dipping to 55 to 70 N around iteration 1000 to 2000 and climbing until about 3000.
`run_case.py` let a run stop after 1000 iterations, so **the two entries above that compare grid sizes are withdrawn**:
"flat to 140k, then rising" and "53k is enough" do not stand, nor does the thin grid matching the fine grids.
The minimum is now 4000. The wall-layer friction result (20 to 29 N) stands. Even grids of 31k to 59k read 74 to 79 N
against the tank's 72.5 N.


## 2026-12-14 The ILCA with its CFD and tank table (headless)

Table rows and method: `openfoam-method.md` section 5c. With the table off the speed, hydrodynamics and tack comparison
results are identical to before. First run with it on: towing 36 % low at 5 kn, because the thin-ship lift, a downward force
square to a bow-up hull, pushed it forward by 20 to 30 N and the table's drag did not include that push as Michell's did.
Held to the water's normal: worst tow error 6.1 % (13.7 before), speed 97.8 % (17/17), tack comparison 78.8 % (3/5).
The same day the Delft speed test (headless, flat water) gave different numbers on two runs of the same
player (15 kn, 135°: 7.17 then 5.28 kn): it does not repeat exactly, cause not looked for.

## 2026-12-16 SMS without the dinghy's sail force ceiling (headless)

Found in the test overview: `SailCloth.maxBoatForce` = 3000 N cut SMS's sail force (law at the logged states: 3630 N
at 10 kn 45°, 6330 N at 15 kn 45°, 4260 N at 15 kn 90°). The ceiling now scales with sail area. Speed legs, kn
(heel), against the reference polar:

| TWS / TWA | before | after, depower past 15° | after, past 28° | reference |
| --- | --- | --- | --- | --- |
| 10 / 45 | 5.81 (12.8°) | 6.10 (15.0°) | 6.14 (15.5°) | 6.15 (15.2°) |
| 10 / 60 | 6.52 (11.8°) | 6.76 (13.3°) | 6.76 | 6.73 |
| 10 / 90 | 6.90 | 6.90 | 6.90 | 6.95 |
| 10 / 120 | 6.19 | 6.19 | 6.19 | 6.39 |
| 10 / 150 | 5.22 | 5.22 | 5.22 | 5.22 |
| 15 / 45 | 5.73 (12.7°) | 6.44 (15.0°) | 7.07 (27.4°) | 6.90 (28.7°) |
| 15 / 90 | 7.38 (8.5°) | 7.89 (11.3°) | 7.89 | 7.83 (13.6°) |
| 15 / 135 | 7.20 | 7.20 | 7.21 | 7.26 |

The reference is a prediction (tank hull and foil forces, ORC sail method), not a measured boat. The earlier heel-limit
runs that "changed nothing" never reached their limit because of the ceiling.

## 2026-12-16 SMS with its own mast drag (headless)

Mast drag area about 3.0 m² (0.8 x the mast's frontal area), was about 0.1; the reference polar assumes 3.3 m².
Speed legs, kn, with the helm depowering past 15° (28° in brackets where it differs): 10/45 5.92 (5.96), 10/60 6.63,
10/90 6.87, 10/120 6.18, 10/150 5.22, 15/45 6.15 (6.96), 15/90 7.86, 15/135 7.21. By hand, steered: 4° to 10° off
the beam reach (was 4° to 16°). Turning is slower (CHANGELOG).

## 2026-12-17 On-water data graded (Binns, Pan and Sun, Clark)

Limits written and committed before the first run (`docs/evidence-ledger.md`, "On-water checks"). Headless, ILCA 7, flat water.

- Binns 2002 (measured with waves): 9 kn upwind 4.86 against 4.88 kn (0 %), 12 kn upwind 4.90 against 5.31 (−8 %, at its 8 % limit),
  12 kn 90° 8.37 against 7.35 (+14 %), 120° 6.36 against 8.20 (−22 %); the two reaches were known to miss.
- Pan and Sun 2022, upwind VMG against the fleet average: 6 kn 2.58 against 2.5 (+3 %), 10 kn 3.44 against 3.2 (+7 %), 15 kn 3.74
  against 3.7 (+1 %); all within one race standard deviation. The sim sails steadily and the races include 14 to 18 tacks, so being
  at or above them is expected; the 2026-12-09 hand comparison (−8 to +6 %) had a lower sim.
- Clark 2014: tack duration 2.36 s against 5.75 ± 2.18 s. Different definitions (sim: bow within 10° of the new course; Clark: steady
  heading, rudder back to centre), so part of the gap is the measure, not the physics.
- The reaches are the sim's open question: 90° too fast and 120° too slow by a similar amount, the opposite order to the measurement.

## 2026-12-17 Clark's settling time

Definition and limit committed before coding (`2e9a329`). ILCA 7, 12.5 kn, rudder 49°, 40° close-hauled, flat water: the bow settles
within ±5° of its final angle (34.8° off the wind) 5.6 s after the rudder moves; Clark's 12 tacks: 5.75 ± 2.18 s. Within limit.
Tolerance sensitivity (from `tack_paper_series.csv`): ±2° 6.5 s, ±3° 6.2 s, ±5° 5.7 s, ±8° 2.7 s. Within limit from 2 to 5°. The result
includes the sailor's footing after the tack and one chosen rudder angle (his mean), so it tests the turn and recovery together, not a
free prediction of how a sailor tacks.

## 2026-12-17 Early bow-up in the General hull model: what was found (no fix yet)

Question: why the General hull model (thin-ship theory) trims three Delft hulls 1.7 to 2.1° too far bow up from Fn 0.45 to 0.75. Nothing in the
model changed; the Delft series baseline stays 42.2 % (3/13). Because I looked at hulls 24, 26, 28 and 33 for this, they are no longer a clean
hold-out for any change tried against them; hulls 3, 23, 27 and 39 (IGES in `ResearchMaterial/dsyhs/igs`, B/T 5.3, 4.1, 2.5, 7.0) have not been
run and would be.

- **It is an overshoot as well as early.** Hull 26: trim peaks at 3.45° at Fn 0.65 against the tank's 1.7° (hulls 24 and 28 the same, 3.8 and 4.2°
  against 2.3 and 2.5°), and at Fn 0.4 to 0.5 the sim is 1 to 2° ahead of the tank.
- **The pitch moment is about 1.7 times too large.** The thin-ship table for hull 26 gives a bow-up moment of 62 N·m from 5 kn (Fn 0.58) up. The
  hull's own pitch stiffness, from its waterline (second moment of area 0.136 m⁴, ρ g I = 24 N·m per degree, computed from the mesh), turns that into
  2.6°; the tank's 1.56° needs about 37 N·m. The sim reaches 3.45°, so something beyond the table adds a little too (not found). It is the
  free-surface (wave) part that does it: the rigid-wall part is −7 N·m.
- **Trim feedback and dry transom make it worse, not better** (the existing switches, `-hullopt trimfeedback`, `-hullopt trimfeedback,drytransom`):
  Delft series 9.3 % and 19.7 % (0/13 within limit both) against 42.2 %, trim worst 2.3 to 3.7° and tow force worst 60 to 130 %. The moment table
  grows with bow-up trim, so the feedback is positive here (as found on the ILCA on 2026-12-08, where it was put down to the wet transom; the dry
  transom did not cure it on these hulls either). Not kept.
- **Not tried:** a scale on the moment (it would be a fit to these hulls, so no); a panel method in place of the thin-ship sources (`tools/panel_wave.py`
  gives better wave drag offline on six Delft hulls; nothing for the moment yet; a large change); a viscous form factor (`formFactor`, 0 now; it would
  lift the low-speed force, which is 5 to 11 % low on hulls 24, 26 and 28, not the trim).
- The thin-ship assumption (beam small against length) fails here: B/L is 0.22 to 0.25 on these hulls (the ILCA 0.24). That is the likely root, with no
  hull in the series thin enough to show the trend.

## 2026-12-17 SMS checks graded (Delft keel-and-rudder tow, full size)

Limits committed first (`941ac1a`). Headless `DelftTowAppended "Delft Sysser 1"`, hull force table on: 73.3 %, 3 of 7 within limit. Upright tow force worst
−12.0 % (Fn 0.13 to 0.38; the whole upright set is −3 to −16 %, the appendages' drag 20 to 30 % low), tow force with heel and leeway 12.2 % rms, side force sim / tank
1.10, 1.29, 1.25, 1.31 at 0, 10, 20, 30° heel, centre of the side force 0.56 m mean absolute difference. The heeled side force being 25 to 31 % high is the same
finding as 2026-12-11 and 12-16; the new part is that it now has a number that can be watched. All seven are iterated against or tuned to, none validation.

## 2026-12-17 Heeled side force of the SMS: hypothesis written before the test

Side force per (speed² × leeway) from the appended run, relative to upright: tank 1.00 / 0.90 / 0.83 / 0.62 at heel 0 / 10 / 20 / 30°, sim 1.00 / 1.05 / 0.94 / 0.73.
The sim's keel alone falls 0.95 / 0.85 / 0.70 (about cos²), but the hull's own part rises with heel (0.64 to 0.72 units upright, 0.9 to 1.65 heeled; the CFD
net side force `hull_side_force_coeff = 0.14`, lift coefficient on wet length × draught, from OpenFOAM drift runs of the bare hull). The keel's hull carry-over
(×2.05, Keuning and Verwerft's regression of hull plus keel) is a factor on the whole appended hull's lift, so the hull's side force may be counted twice.
**Prediction, before running** with the hull's net side force coefficient set to 0 (`-hullopt nosidecoeff`): upright sim / tank falls from 1.10 to about 1.00
(the hull's 10 %), and heeled from 1.25 to 1.31 to about 1.05 to 1.15. If it falls by much less, the double count is not the cause.

**Result of the first test** (`-hullopt nosidecoeff`, headless `DelftTowAppended "Delft Sysser 1"`): upright sim / tank 1.10 → **1.00** (as predicted); heeled 1.27 / 1.25 / 1.31 →
1.17 / 1.16 / 1.21 (predicted 1.05 to 1.15: only partly). Tow force with leeway rms 12.2 → 12.5 %, mean −8.0 → −10.1 % (less side force, less induced drag).
The sim's hull part is still 580 and 650 units at 10 and 20° heel against 87 upright, so a second hull term rises with heel: the slender-body side lift (the
CFD heel table is only 295 and 196 N). **Second prediction, written before running** (`-hullopt nosidelift` added too, with the first off): heeled sim / tank falls to
about 1.07 to 1.10 at 10 and 20°, about 1.17 at 30° (the keel alone is 0.69 against the tank's total 0.62 there), upright unchanged at 1.00.

**Result of the second test** (`-hullopt nosidecoeff,nosidelift`): prediction **failed**. Heeled sim / tank 1.17 / 1.15 / 1.20 (first test 1.17 / 1.16 / 1.21): the slender-body hull side lift is not what grows
with heel, and the centre of the side force got worse (0.54 → 0.72 m). What remains: the keel's side force per (speed² × leeway) falls 0.98 / 0.86 / 0.69 of upright against
the tank's total 0.90 / 0.83 / 0.62; and the hull's part is 560 to 630 units at 10 and 20° heel (87 upright), from the faces' cross-flow and the CFD heel table (295 and 196 N). The tank has no bare-hull heeled
run to split these. **Kept:** the net side force coefficient set to 0 in the Delft table (confirmed on the upright side force; the heeled side is better but not within 15 %). Sailing: SMS speed
legs move by 0.01 kn or less. Open: why a heeled keel plus hull loses 10 to 38 % of its side force (tank) when the sim's loses 5 to 27 %.

## 2026-12-17: every derivative check set to 5 %

The author asked for one limit, 5 % of the reference, on every derivative check. Rerun headless (RunAll, Speed, TackComparison, DelftSeries, DelftTowAppended). Derivative grade and checks
within limit, with the old figure: hydrostatics 84.6 % (48/57, was 90.9 %), sail aero 88.5 % (27/30, 90.6 %), hydrodynamics 34.9 % (0/2, 49.9 %), speed 73.5 % (8/13, 88.0 %), tack
comparison 36.0 % (2/7, 81.5 %), Delft series 9.5 % (0/13, 42.2 %), SMS appended tow 40.1 % (1/7, 80.5 %). Hydrostatics has nine misses, the largest: Taylor's restoring moment (15 % off), the hull's level
pitch (0.2° against 0.03° allowed), the growth with displacement and Cp and Cm. The ILCA speed legs inside 5 % of Binns and Day: 6, 9, 15 kn upwind and the 9 and 15 kn reaches; outside: 12 kn upwind
(−7 and −8 %) and the 12 kn reaches (+14, −22 %). The tack comparison: speeds through the tack 13 to 15 % low, time back to 80 % of entry speed 20 % long, so a tack costs more speed
than Semb's sailors lose; Clark's settling time is the one untouched check within 5 %. The limits are the author's; the grades earlier today are not comparable. No model changed.

## 2026-12-17: what holds back the ILCA 12 kn speeds? Two variants, predictions written before running

Context: with 5 % limits the speed test is 8/13 (73.5 %). Misses: 12 kn upwind −7 / −8 %, 12 kn at 90° +14 %, at 120° −22 %, the 10 kn race VMG +7 % (interpolated from the 12 kn leg).
A correction to the first idea offered: the ILCA hull force table is already on in these runs, so "use the ILCA table" is not a test; the comparison is the old **Tank** hull model
(the laser tank's own forces), which is also in the sim as a switch.

Variants (headless, graded legs, one thing changed each; `-speedopt waves`, `-speedopt tank`):
1. **Waves**: the legs sailed in the sea the wind builds (Binns's boats sailed in waves). Question: how much of the −22 % at 120° is the flat water? **Predicted:** waves cost the sim speed
   (added resistance, pitching) and do not close the reaches: 12 kn 120° stays at least 15 % under Binns (5.8 to 6.6 kn, was 6.36), 90° falls (7.6 to 8.4 kn, was 8.37), 12 kn upwind 4.5 to 4.9 kn (was 4.90).
   If the 120° gap closes, the sim's reaches were a flat-water artefact and the comparison needs waves from now on.
2. **Tank hull model**: the 12 kn upwind leg (and the others) with the hull model Tank. Question: is the 12 kn upwind gap the General hull's extra drag near the hump?
   **Predicted:** 12 kn 45° rises towards Day: 5.0 to 5.2 kn (Day 5.25, now 4.90), but not fully, because the 8° heel limit and the flattened sail also hold it (open-questions.md);
   6 and 9 kn upwind rise by about 0.1 kn (the earlier offline balance reached Day there), the 90° and 120° legs change by under 3 %.

**Results** (headless, `Speed`, all 11 legs, one run each; speeds in kn; flat / waves (speed sd in waves) / Tank hull; Binns where it exists):

| wind, course | flat (General) | waves | Tank hull | Binns |
| --- | --- | --- | --- | --- |
| 6 kn, 45° | 3.64 | 3.70 | 3.71 | - |
| 9 kn, 45° | 4.86 | 4.80 | 4.96 | 4.88 |
| 9 kn, 150° | 4.27 | 4.44 | 4.32 | 5.97 |
| 12 kn, 45° | 4.90 | 5.01 (0.32) | 4.99 | 5.31 |
| 12 kn, 90° | 8.37 | 8.12 (0.48) | 8.28 | 7.35 |
| 12 kn, 120° | 6.36 | 6.45 (0.60) | 6.32 | 8.20 |
| 12 kn, 150° | 5.33 | 5.90 (0.79) | 5.35 | 7.36 |
| 15 kn, 45° | 5.29 | 5.26 | 5.27 | - |
| 15 kn, 90° | 9.03 | 9.09 | 9.15 | - |
| 15 kn, 120° | 8.59 | 10.84 (1.68) | 8.47 | - |
| 18 kn, 120° | 11.62 | 11.45 | 10.93 | - |

Derivative checks within 5 %: flat 8/13 (73.5 %), waves 8/13 (74.6 %), Tank hull 7/13 (74.3 %). Both variants were one run each, so differences of about 0.1 kn are inside the run-to-run spread
(the speed sd in waves is 0.3 to 0.8 kn).

**Against the predictions.**
- *Waves*: 12 kn at 120° stays 21 % under Binns (6.45, predicted 5.8 to 6.6: **right**); at 90° it falls to 8.12 (predicted 7.6 to 8.4: **right**); 12 kn upwind did not fall but rose a little, 5.01 (predicted 4.5 to 4.9: **wrong**).
  So the flat water is **not** why the 120° reach is slow. Waves do speed up some other legs: 15 kn at 120° surfs to 10.84 (+26 %), 12 kn at 150° gains 0.57 kn (+11 %, now 8 % above Day's flat-water number).
  Leeway upwind grows by about 2° in waves (2.8 to 4.7° at 9 kn, 4.5 to 6.3° at 12 kn), which the sim's pointing pays for.
- *Tank hull*: 12 kn upwind 4.99 (predicted 5.0 to 5.2: **borderline, just under**), 6 and 9 kn up by 0.07 and 0.10 kn (**right**), 90° and 120° change by 1.1 and 0.6 % (**right**).
  The 12 kn upwind gap to Day goes from −7 % to −5 %: the General hull's extra drag is about a third of it, and the rest is not the hull model. The 10 kn and 6 kn race VMG go from within to outside 5 % (+10 %, +5 %): with Tank drag the boat is faster than the fleet.

**What is left.** 12 kn upwind: the boat heels 7.7 to 8.7° and holds its flat at 0.72, so the test sailor's 8° heel limit is the next suspect (a choice, not physics). The 120° reach: not the hull (Tank changes it by 0.6 %), not
the flat water; the sail test's ORC drive coefficient at 120° is 12 % low (1.09 against 1.24, tuned-to check), which is the same direction and about the size of the gap in speed terms. 90° too fast: neither variant moves it (8.12 to 8.37).
Not run: the other speed variants, and no sail change made.

## 2026-12-17: the test sailor's heel limit and the sail plate at 120°, predictions written before running

Two more variants of the graded speed legs (`-speedopt heel=N` and `-speedopt plate=K`, flat water, General hull, one run each).

**Why these two.** (a) 12 kn upwind: the boat heels 8.7° with the sail's flat at 0.72; the test sailor's heel limit is 8° (`SpeedTest.heelLimit`, chosen 2026-12-07 for the dinghy, not a measurement).
(b) 120° and 90°: the sail is mostly the separated-flow plate there, fitted to the ILCA tunnel in newtons (7.06 m² triangle) while the attached wing is fitted to the ORC table on the cloth area (8.35 m²),
`sail-model.md` records the two sources disagreeing by about 12 % at 120°. So the sail has two areas inside one model.

**Predictions.**
- `heel=12` (limit 8 to 12°): 12 kn 45° rises to 5.05 to 5.25 kn (was 4.90; Day 5.25); 15 kn 45° **overshoots**, 5.45 to 5.75 kn (was 5.29, Day 5.25: today within 1 %, so this leg would leave its limit);
  9 kn 45° unchanged within 0.05 kn (heel 5° is under the limit); leeway upwind +0.3 to +0.8°. Net checks within 5 %: no better than now (the 12 kn gain is paid for by the 15 kn leg).
  `heel=10` lies between.
- `plate=1.15` (plate force × 1.15, about what the ORC table asks at 120°): 12 kn 120° rises to 6.5 to 6.8 kn (was 6.36; Binns 8.20, so still 17 to 21 % under), 12 kn 90° rises to 8.4 to 8.8 kn (**worse**, was +14 % over Binns),
  15 kn 120° +0.2 to +0.5 kn, upwind legs move by under 0.05 kn (the plate is a small part of the force there). So scaling the plate to the ORC table cannot be the fix of the reaches: it helps one and hurts the other.

**Results** (headless `Speed`, flat water, General hull, one run each; kn):

| leg | base | heel limit 10° | heel limit 12° | plate × 1.15 |
| --- | --- | --- | --- | --- |
| 12 kn, 45° | 4.90 | 4.88 | 4.90 (heel 12.0°, leeway 5.3°) | 4.92 |
| 15 kn, 45° | 5.29 | 5.29 | 5.25 (heel 12.0°) | 5.28 |
| 12 kn, 90° | 8.37 | 8.37 | 8.37 | 8.40 |
| 12 kn, 120° | 6.36 | 6.36 | 6.36 | 6.50 |
| 15 kn, 90° | 9.03 | 9.13 | 9.22 (heel 10.9°) | 8.83 |
| 15 kn, 120° | 8.59 | 8.59 | 8.59 | 8.85 |
| 18 kn, 120° | 11.62 | 11.62 | 11.62 | 12.03 |

Checks within 5 %: 8/13 in all three (73.2, 74.0 and 74.9 % against 73.5 %).

**Against the predictions.**
- *Heel limit*: **wrong**. Letting the sailor heel 12° instead of 8° leaves 12 kn upwind unchanged (4.90, predicted 5.05 to 5.25) and 15 kn upwind at 5.25 (predicted 5.45 to 5.75): the extra heel costs
  (leeway 4.5 → 5.3°) what the extra sail power gives. So the 8° heel limit is not what holds the 12 kn upwind leg back, and it does not hide an overshoot at 15 kn either.
- *Plate × 1.15*: the direction and the small upwind change were right (upwind +0.02 kn, 12 kn 120° 6.50 = the bottom of 6.5 to 6.8, 90° 8.40 = the bottom of 8.4 to 8.8, 15 kn 120° +0.26 kn).
  The size is the finding: **+15 % sail force at 120° buys +2 % speed**, so closing −22 % by sail force alone would take about twice the force. The 120° leg is at Froude 0.54 (6.4 kn on 3.76 m), on the
  drag hump of the hull, where speed hardly follows force; Binns's 8.2 kn is past it.

**Next prediction, written before running**: plate × 1.5 and × 2.0 (a step test of speed against sail force at 120°, not a fix: it shows whether the boat jumps over the hump).
12 kn 120°: × 1.5 gives 6.8 to 7.6 kn, × 2.0 gives 8.0 kn or more (a jump to planing, Fn above 0.7 as at 90°). If there is no jump, the hull's resistance is steep all the way to 8 kn and the gap is not a hump.

**Step test result** (12 kn, 120°, plate force × K, flat water; kn): × 1.0 6.36, × 1.15 6.50, × 1.5 6.86 (Froude 0.58), × 2.0 7.46 (Froude 0.63). Other legs at × 2.0: 12 kn 90° 7.61 (heel 7.9°, flat 0.79), 15 kn 120° 10.51, 18 kn 120° 11.70.
Prediction: × 1.5 gave 6.8 to 7.6 (**right**, at the low edge); × 2.0 gave 8.0 or more (**wrong**: 7.46, no jump). Speed follows sail force smoothly and slowly, so the hull has no hump to climb at this speed; to reach
Binns's 8.20 kn the plate would need about × 2.7, against the 12 % (× 1.12) that separates the ILCA tunnel from the ORC table. The sail is therefore **not** the explanation of the 120° miss, and neither is the hull model (Tank: 6.32),
the flat water (waves: 6.45), the heel limit, or the plate.

**What the three days of variants say** (2026-12-17 speed work): the 12 kn upwind gap shrinks only by the hull model (a third of it, Tank) and does not move with waves, heel limit or sail plate: it is about −5 to −7 % whatever is tried, which is the
size of the accumulated uncertainty of the chain (sail law, mast bend, hull drag, test sailor), not one error. The reaches at 90° (+14 %) and 120° (−22 %) do not respond to any of these either. **A likely reading, not shown:** Binns's boats were sailed
in waves by people who pump and surf (his 150° speeds are 35 % above Day's flat-water calculation; the sim in waves gains only 11 % there), so the 120° figure of 8.2 kn at 12 kn of wind may include surfing the sim does not reproduce; the check is graded against it
anyway because its limits were fixed before the first run (evidence-ledger.md). Whether to keep, loosen or drop the Binns reach checks is a decision for the author; I have not changed them.

## 2026-12-18: the 12 kn reaches against Binns, researched; 120° no longer graded

A literature and code study (four parts: the reference, reaching technique, reach aerodynamics and hull resistance, the speed test's own legs). Findings, with what each rests on:
- **The reference** (read): Binns, Bethwaite and Saunders (2002, HPYD) is a paper about a Laser sailing simulator; its "measured" line is one faired curve per wind speed supplied by Bethwaite, with no
  method, sailor, instruments or sea state given, and the runs were made in surfing conditions. Read from the paper's own figure (vector paths): 12 kn 90° 7.36 kn, 120° 8.10 kn (we had 7.35 and 8.2 from Day's re-plot);
  the 9 kn curve is flat from 80° to 125° (no peak at 120°). Binns's own simulator misses the curve the same way as ours: +9 % at 90°, −14 % at 120°.
- **120° (my arithmetic from the ORC tables and Day and Nixon's tank resistance):** the leg sails at 88° apparent wind. The drive hardly grows with speed there (the apparent wind swings forward without
  strengthening) while the tank resistance rises 41 % from 6.36 to 8.2 kn. 8.1 kn needs a drive coefficient of about 1.5; the sim makes 1.04, the ORC tables 1.1 (2013) to 1.26 (2023). So 6.36 kn is about what
  flat water allows, and the miss is about the size of the surfing excess Day reports at 150°. **Correction to 2026-12-17:** "the ORC drive at 120° is 12 % low" was the sail test at 120° *apparent*; at the leg's 88° apparent the
  wing is about 7 % under ORC.
- **90°:** the leg is fully powered (full hike, 2° heel) and 8.37 kn is what ORC drive on the tank hull gives (arithmetic). The +14 % appeared with the 2026-12-10 cloth-area change (7.22 kn before). Waves and
  technique cannot make a real boat slower than flat water, so either Binns's point is low or a fully powered cat rig at 55° apparent is too strong. Open; kept graded.
- **Technique** (coaching, no measured sizes): board half up or more on reaches, sailor back and out to plane, flat boat; ILCA does not allow free pumping (Rule 42 only, one pump per wave to start surfing).
- **Code:** at exactly 120° the board is 50 % up (strict `<`), as the tooltip says; the speed test header, the check's comment and `evidence-ledger.md` disagreed with the code's 5 % grade. Fixed.

**Decision (author, 2026-12-18):** the 12 kn 120° Binns check is shown, not graded, like 150°; 90° stays graded. Grades before and after are not comparable. Next, not run: log angle of attack, plate share and foil drag
per leg; the sailor-aft variant on the current model (predicted +2 to +4 % at 120°); depowering at the hiking limit on the 90° leg.

## 2026-12-18: the 12 kn 90° leg (+14 % over Binns): hiking, sail area, a flatter boat and the sailor aft

The leg sails at 54° apparent wind, sheet 24°, full hike (1.00), heel 2.1°, no depowering (the limit is 8°): the sail is fully powered and the sailor only just holds the boat flat.
**Checks without a run** (outputs already in `TestResults/report.txt` and the docs):
- *Hiking*: full-hike moment 782 N·m against Taylor's measured 762 N·m at our weight (+2.6 %); crew centre of mass 0.938 m out against Day's 0.956 m limit for a 1.83 m sailor. The sailor is not too strong.
- *Sail area*: the wing's force is on 8.35 m²; Day uses the ORC coefficients on 7.06 / 0.85 = 8.31 m² (`sail-model.md`). The same area as the VPP the sail was fitted to, so not a double count.

**Predictions, written before running** (headless, flat water, General hull): (a) `-speedopt heel=1` (depower above 1°, keeping the boat flat as coaches ask on reaches): 12 kn 90° falls 2 to 3 %, to 8.1 to 8.25 kn, still about +10 %;
(b) speed variants, sailor 0.45 m aft: 90° within ±1 %, 120° +2 to +4 %.

**Results.** A first try at `heel=0` is not a result: the depowering integrator only winds back below the limit, and heel cannot go below 0, so the sail ended fully flat and twisted on every leg (150° included).
- (a) `heel=1`: 12 kn 90° **8.06 kn** (−3.7 %, heel 0.9°, flat 0.97, speed sd 0.15: less steady), so +9.5 % over Binns. Prediction: **right in direction, just past the low end**. 120° and 150° unchanged; the upwind legs lose 10 to 25 % (a 1° limit is not a sailing setting there).
- (b) Sailor 0.45 m aft: 90° 8.41 (+0.04 kn), 120° 6.38 (+0.03 kn). Prediction for 120° (+2 to +4 %): **wrong**, +0.5 %; hull drag falls only 3 N. The seat is not what the 120° leg is missing either.

**What this says.** Nothing in the test sailor's control closes the 90° gap: keeping the boat dead flat removes a quarter of it at most, and moving aft does nothing. The leg is what the ORC sail data and the Laser tank resistance give
for a fully powered sail at 54° apparent wind (arithmetic in the 2026-12-18 research), with a sailor whose hiking moment matches the measurement. What is left: (1) the sail's drive at 50 to 60° apparent, fitted to the ORC
table with no cat-rig data at reaching angles to check it (about −10 % drive would close the gap; ORC's own effective span shrinks as the sail is eased, which the wing does not copy); (2) Binns's 90° point
(one faired curve, waves, no method). Neither can be settled with the data in the repo. No model change.

## 2026-12-18: the sideways slide in the tack, and a roll tack for the test sailor

**Where the slide came from** (`tack_paper_series.csv`, graded tack, 42° rudder, 17.9 kn): at 2.3 s the bow reached the new course at 1.1 kn and the sailor sheeted straight back to 20°.
The sail's side force at that speed is more than the board can give, so the board stood at 20 to 30° of attack (stalled) for about 2 s, and the boat slid. In the 30° rudder case it nearly stopped
(0.05 m/s) and its track turned 130° (study 80°). Before head to wind the sailor came in at once, so the boat heeled 14° to the old leeward side and crossed slowly.

**Predictions, before running** (headless `TackComparison`, `-tackopt`): easing the sheet until the speed returns: exit / entry 0.79 to 0.83 to 0.88, time to 80 % 9.1 to 7 to 8.5 s; the 30° case's track under 110°.
Roll tack: a higher lowest speed and a slightly better exit, with some risk of windward heel at the flatten. Both: the best.

| sailor | grade | exit / entry | mean / entry | time to 80 % | lowest m/s | track 42° / 30° rudder |
| --- | --- | --- | --- | --- | --- | --- |
| before | 35.6 % (2/7) | 0.78 | 0.76 | 9.1 s | 0.52 | 78° / 130° |
| ease until speed | 19.3 % (1/7) | 0.62 | 0.69 | not in 10 s | 0.41 | 91° / 148° |
| roll tack | 53.0 % (3/7) | 0.84 | 0.83 | 7.6 s | 0.80 | 69° / 72° |
| both | 54.6 % (2/7) | 0.81 | 0.82 | 8.0 s | 0.80 | 68° / 72° |

- *Ease*: **wrong**. The eased sail lost more drive than the side force it saved; the boat stayed slow longer and slid further.
- *Roll*: **right**, and larger than predicted. The boat rolls up to 33° to the new leeward side, the hard flatten swings the rig to windward (the wing's apparent wind includes the roll), and the board
  stalls for about 0.5 s instead of 2. The slide is gone in every case: track 59 to 90°.
- Clark's settling time (untouched) went 5.60 to 4.98 s, now outside the 5 % rule (both together: 5.78 s).
- The ungraded tack test's slow, sheet-held turns (15 and 20° rudder) lay down with the first roll tack (3/5 flat, 1/4 in waves: the sailor held out for the whole slow turn); coming in
  as the windward roll passes 10° (`rollHeel`) restored 5/5 and 4/4 and left the graded tack unchanged.

**Kept:** roll tack on, ease off (author's request to improve the sailor; chosen after seeing the result). Left: entry speed −15 % (set before the tack, the same question as 12 kn upwind), exit −9 %.

## 2026-12-18: 15 kn dead downwind against Day (untouched)

Limit fixed and committed before the leg existed (5 % rule, `evidence-ledger.md`, ae8599a). Day's only 15 kn downwind number is his best downwind VMG, 6.30 kn at 179.4° (flat water, 80 kg sailor, board half up).
Headless speed test: **6.02 kn (−4.4 %), within**; heel 0°, sheet 85°, leeway 1.7°, speed sd 0.00. The 9 and 12 kn downwind legs (150°, iterated) are −3 and −2 %, so the sim sits a little under Day downwind at every wind
it is checked; the gap grows slightly with wind (not shown to be meaningful: three points). This is the first speed check above 12 kn off the wind; it does not test planing (Froude 0.51).
