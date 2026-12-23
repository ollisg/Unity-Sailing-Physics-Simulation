# Open problems

Faults of the simulation that have evidence, most important first. Rewritten 2026-12-23.

**What gets in.** An entry needs one of these: (A) a number that disagrees with a measurement or a reference calculation, (B) an effect that is known to exist and is
not in the model, (C) a part of the model that has never been compared with anything. How something looks or feels is not evidence. An entry leaves when its
"settled when" is met. Item numbers are fixed labels (code and other docs refer to them), so they are not in order and have gaps.

Findings in full: [`results-log.md`](results-log.md). What each check proves: [`evidence-ledger.md`](evidence-ledger.md). Values that are chosen or assumed: the
patch audit there. Model changes: [`../CHANGELOG.md`](../CHANGELOG.md).

| | Problem | Size | Reference |
| --- | --- | --- | --- |
| **5** | **Too fast upwind and into a tack** (before 2026-12-23: too slow out of it) | +3 to +8 % upwind (Day), +9 % (fleets, 14.5 kn), +14 % entry | Day (a calculation), GPS |
| **27** | **Too slow downwind** | −21 % downwind, −11 % on a broad reach; downwind / upwind 21 to 23 % low | GPS of ILCA 7 fleets |
| 26 | Filmed gybe round a mark: too slow in, too fast out | −23 % on the run, +34 % after it | Video, London 2012 |
| 2 | Beam reach: too slow in 9 kn, too fast in 12 kn | −9 %, +13 % | On-water speeds |
| 3 | Strong wind reaches at 105 to 120° too fast | up to +10 % | Race fleets |
| 8 | Hull turns to windward too strongly when heeled | 46 N·m at 20° heel, Day 0 | Day (a calculation) |
| 23 | Bow trim under way | 1.05° off, limit 1° | Towing tank |
| 13, 14 | SMS: tow force, foil drag, side force centre | −12.5 %, −20 to −30 %, 0.57 m | Delft tank |
| 12 | General hull model on wide hulls | pitch × 1.7, hump +14 to +51 % | Delft tank |
| 17, 18 | OpenFOAM and GPU solver do not balance the weight | 11 to 27 %, 21 to 23 mm | Weight, tank |

## High priority: speed through a tack (5)

**State.** The boat now gets its speed back as measured, and the filmed tack is within its (wide) margin; what is left is that the boat goes into the tack too fast.

| Default since 2026-12-23 (the slower wind near the water) | Sim | Before | Measured | |
| --- | --- | --- | --- | --- |
| Back to 80 % of the entry speed | 7.8 s | 8.2 s | 7.6 ± 0.38 s (Semb 2025, GPS) | within |
| Exit / entry speed | 0.93 | 0.88 | 0.92 ± 0.07 (Semb) | within |
| **Entry speed** | **2.78 m/s** | 2.55 | 2.43 ± 0.12 (Semb) | **outside** |
| Lowest speed, 17.9 kn | 1.46 m/s | 1.21 | 1.0 to 1.4 (Semb, six tacks) | just above |
| Video tack, 16 kn: before, lowest, after | 5.2, 2.7 to 3.0, 3.7 to 4.4 kn | 4.7, 2.5, 3.7 | 5.0 ± 0.6, 3.3 ± 1.0, 3.9 ± 1.0 | within |
| **Speed test** | **6/9** | 9/9 | Day: 6 kn +5 %, 15 kn +8 % upwind, 15 kn downwind −6 % | **outside** |

**What the loss was.** (1) Hull and sailor met the wind of the sail's height; over the sea it is slower near the water. (2) The video's lowest speed was read 0.8 kn too high, because the foam it is measured from drifts with the wind
([results-log.md](results-log.md), 2026-12-23). The boat's inertia was never lost: the logged forces add up to the speed change within 0.06 kn. Waves of the video's size change the lowest speed by less than 0.1 kn.

**What is not known.** Day's calculation has one wind for all heights, so a boat that meets less wind on the hull should be faster than his; how much is right is not measured. Against Binns's boats the sim is +4 % (9 kn) and +1 % (12 kn). Semb's wind comes from a weather
station of unstated height: taken at 10 m the entry is 2.64 m/s, still outside. The video's margin is wide (± 1 kn), so it cannot tell small errors.

**Next.**
1. The wind drag of the hull. Two laws, neither measured for a Laser hull: Day's (default) and cross flow, about half as much along the boat (which would make the boat faster still). A CFD run of the topsides at 0, 15, 30 and 45° decides.
2. Which height the wind of each reference belongs to; none of them states it.
3. A second logged tack in 14 to 18 kn, with a swell if there is one. (The second film, 2026-12-23, is a gybe: problem 26. Its boat too is slower upwind than the sim.)

**Settled when** the entry speed is within 5 % of Semb and the speed test within its limits with the same settings.

## A. Disagrees with a measurement or a reference

**2. Beam reach.** 12 kn, 90°: 8.28 kn against Binns's 7.36 (+13 %; +10 % before the slower wind near the water); race fleets on 80 to 100° legs average 7.54. 9 kn, 90°: about −9 %. The error changes sign, so no single factor on the sail removes it.
The sail sits on its ORC table there, and half a knot of wind is half a knot of boat speed. Ruled out: hiking moment, sail area, flatter boat, sailor aft, waves (0.22 kn), gusts (0.1 kn), the choice between ORC's tables (8.05 to 8.60 kn).
*Next:* a cat-rig sail measured at 60 to 120° of apparent wind; none was found (`research/sail-reaching-data-search-2026-12-19.md`).

**3. Strong wind reaches.** Median of race fleets, 2026-12-22 (not repeated with the slower wind near the water): 18 kn 90° 9.46 against 9.58 and 120° 10.39 against 10.47 agree; 105° is +6 % (18 and 20 kn), 20 kn 120° 11.76 against 10.70, +10 %.
The hull's drag above 9 kn is an extrapolation (speed squared): the tank stops at 9 kn. *Next:* Laser drag at 9 to 13 kn from a tank or a free-surface CFD run.

**8. Yaw moment of the heeled hull.** Held boat, no leeway: 24, 46 and 70 N·m at 10, 20 and 30° of heel, where Day has 0; at 20° heel and 4° leeway 81 against 26. That is 1.3 to 1.5° of rudder. The weather helm before a tack is 3.3° against
3.3 ± 2.2 measured, so within its margin. Not the Munk moment (tested). *Next:* split the moment into friction, wave and buoyancy parts in the held-boat test.

**27. Too slow downwind.** ILCA 7 fleets (`SpeedTest.gps`, [results-log.md](results-log.md), 2026-12-23): 5.72 kn against 7.25 ± 0.66 downwind (282 legs), 7.71 against 8.66 ± 0.79 on a broad reach (151 legs); downwind / upwind speed 0.84 against 1.10 ± 0.05 and 1.00 against 1.26 ± 0.07, without any wind reading.
A beam reach agrees (+4 %), so one wrong wind cannot be the cause; on the broad reach 12 % more wind would do. Problem 26 shows the same on another day (−23 %). Day's flat-water calculation lies about halfway between the sim and the fleets (ratios 0.84, 0.97 and 1.10), so there are two parts: (a) 40 to 50 %, the sim against Day, slower on the run (3 to 6 %) and faster
upwind (problem 5); (b) the rest, which Day lacks too. Not known for (b): how much is waves and the sailor's movement, which the sim has not, and how much is the sail's pull or the hull's drag on a run. **Looked into 2026-12-23** ([results-log.md](results-log.md), "Why the boat is too slow on the run"): ruled out as the main cause are the steady wake behind the sail (it is in the tunnel's force; the fleets would need 2.5 to 4.4 where the tunnel's best is 1.45), trim, 10 % of hull drag, and waves
with a passive sailor (-0.2 to +0.4 kn). Most likely: the sailor's work, rocking and steering the sail through S-turns and staying on waves; +47.5 % pull in short waves, a figure from an unreviewed calculation, closes 52 to 60 % of the gap.
*Next:* (1) read the numbers in Schutt's thesis (Cornell 2017, S-turns); (2) let the test sailor do S-turns with roll and sheet, and see whether the quasi-steady sail alone gains; (3) only then a force for the shed vortices, from Schutt's measurements and not fitted to these fleets; (4) why the sim is 3 to 6 % slower than Day.
*Settled when* the ratio is within its margins with a cause that has its own evidence.

**26. Filmed gybe round the leeward mark** (`GybeVideoTest`, one boat, one rounding, 16 kn assumed; [results-log.md](results-log.md), 2026-12-23). With the video's heading, sheet and crossing copied:
- *Too slow in:* 3.25 m/s on the run against 4.20 ± 0.35. Day's flat-water calculation explains about 6 % (15 kn, 179°); the rest is not explained. Not the short waves in the sim (none or moved: 0.01 m/s). Possible, not tested: riding longer waves, a gust, more wind than 16 kn.
- *Too fast out:* 2.40 m/s against 1.79 ± 0.2, 1 to 5 s after the turn. The same direction as problem 5; whether it is the same cause is not known. The sheet and trim there are the test sailor's, not read from the film.
- The shorter way in the turn (11.8 m, 14.4 ± 0.9) and hitting the mark fit the low speed going in: the heading was followed within 2.6° rms.

*Next:* the same test in 18 and 20 kn and with a longer swell, as a sensitivity and not to pick the best fit; it shows how much of the run's gap wind or waves could make.

**23. Trim under way.** The tow's bow trim is 1.05° from the tank at the worst speed, limit 1°; bow up about 1° early at 5 to 7 kn.

**13. SMS side force.** With the heeled corrections of 2026-12-22 the force is 1.00, 1.03, 0.93 and 1.05 of the tank's at 0, 10, 20 and 30° of heel. Its centre is 0.57 m off (limit 0.5), and the force with leeway has a speed trend at 20°
(high at 3 m/s, low at 4.5). The ILCA has neither correction. *Next:* a bare hull, heeled, in OpenFOAM, to split hull from keel.

**14. SMS drag of keel and rudder.** Upright it is 20 to 30 % below the tank's appendage drag; the towing force with heel and leeway is 12.5 % low on average. The foil drag has no thickness form factor and no wave or interference drag.

**12. General hull model (not used by the ILCA or SMS, which have force tables).** Thin-ship theory on wide hulls: pitch moment about 1.7 × the tank's, bow up 1.7 to 2.1° early on three Delft hulls, hump drag +14 to +51 % on deep ones.
Accepted as a limit 2026-12-17. A replacement has to be tried on hulls 3, 23, 27 and 39, which were kept aside.

**17. OpenFOAM.** ILCA at 6 kn: the vertical force is 11 to 27 % under the weight, though the pressure drag fits (74 to 79 N, tank 72.5). Delft hull at Froude 0.2: 223 N too much drag. *Next:* the same case on two finer grids.

**18. GPU solver (feeds nothing).** The free ILCA sinks 21 to 23 mm and trims 3.6° bow up; tank 5 mm and 1.86°. No steady position above 6 kn.

## B. Known to exist, not in the model

- **4. Surfing and pumping.** Binns's 12 kn, 150° speed is 35 % above Day's flat-water one; the sim's waves give +11 %. The sailor does not steer for waves or pump, so on-water downwind speeds cannot be used as checks.
- **5b. Wind gradient over the sail.** Hull, mast and sailor meet the wind of their own height (item 5); the sail has one wind over its whole height.
- **15. SMS: crew weight and reefing.** Neither exists, so its strong-wind behaviour is not a yacht's.
- **20. Shallow water.** Only the waves' height follows the depth. No shoaling, refraction or shelter from land, and the hull's waves and the foils assume deep water.
- **24. Spilling wind.** Day's third depowering step, a smaller angle of attack upwind, is missing; Flat and Twist exist.

## C. Never compared with a measurement

- **19. Motions in waves** (heave, pitch, roll of a sailing boat).
- **7. Being stopped head to wind, and knockdowns, in 16 kn and more.** Both happen in hand sailing; no measured rate or limit was found to judge them by.
- **9. 20 to 30° of heel close-hauled.** The boat rounds up with full rudder; no measurement at that heel.
- **11. Force of a luffing sail.** The range (10 to 0° of attack) is chosen and the refill time (0.3 s) assumed. In the filmed tack the luffing sail holds the boat back by 38 to 58 N.
- **16. SMS sail, 75 m².** Heavy helm and broad legs sailed high were seen before its rebuild of 2026-12-16; not repeated since. Sizes meant for a dinghy were found in `SailCloth.maxBoatForce` and `Windage`.
- **25. SMS turning test.** It depends on the start: 5.2 to 6.9 s to turn 90° at 24° of rudder. *Next:* the mean and spread of several starts.
