# Open problems

Faults of the simulation that have evidence, most important first. Rewritten 2026-12-23.

**What gets in.** An entry needs one of these: (A) a number that disagrees with a measurement or a reference calculation, (B) an effect that is known to exist and is
not in the model, (C) a part of the model that has never been compared with anything. How something looks or feels is not evidence. An entry leaves when its
"settled when" is met. Item numbers are fixed labels (code and other docs refer to them), so they are not in order and have gaps.

Findings in full: [`results-log.md`](results-log.md). What each check proves: [`evidence-ledger.md`](evidence-ledger.md). Values that are chosen or assumed: the
patch audit there. Model changes: [`../CHANGELOG.md`](../CHANGELOG.md).

| | Problem | Size | Reference |
| --- | --- | --- | --- |
| **5** | **The boat loses too much speed in a tack and regains it too slowly** | back to 80 % after 8.2 s, measured 7.6 ± 0.4 | GPS, six tacks |
| 2 | Beam reach: too slow in 9 kn, too fast in 12 kn | −9 %, +10 % | On-water speeds |
| 3 | Strong wind reaches at 105 to 120° too fast | up to +10 % | Race fleets |
| 8 | Hull turns to windward too strongly when heeled | 46 N·m at 20° heel, Day 0 | Day (a calculation) |
| 23 | Bow trim under way | 1.05° off, limit 1° | Towing tank |
| 13, 14 | SMS: tow force, foil drag, side force centre | −12.5 %, −20 to −30 %, 0.57 m | Delft tank |
| 12 | General hull model on wide hulls | pitch × 1.7, hump +14 to +51 % | Delft tank |
| 17, 18 | OpenFOAM and GPU solver do not balance the weight | 11 to 27 %, 21 to 23 mm | Weight, tank |

## High priority: speed lost in a tack (5)

**Fault.** Two measurements, both on the side of the sim losing too much or getting it back too late (wind the same at every height, the default):

| | Sim | Measured | |
| --- | --- | --- | --- |
| Back to 80 % of the entry speed | 8.2 s | 7.6 ± 0.38 s (Semb 2025, GPS) | outside |
| Exit / entry speed | 0.88 | 0.92 ± 0.07 (Semb) | within, low |
| Lowest speed, tack in 17.9 kn | 1.21 m/s | 1.0 to 1.4 (Semb, six starboard tacks) | within |
| Lowest speed, tack in 16 kn | 2.5 kn | 4.1 ± 1.0 (London 2012 video, foam method) | outside in every run |
| Speed 3 to 5 s after that tack | 3.7 kn | 4.7 ± 1.0 (video) | at the edge |

The slow recovery is the solid part. **The two sources disagree about the lowest speed**: Semb's boat slows as much as the sim's, the filmed one does not.

**The boat's inertia is not lost.** The speed change through the tack equals the sum of all logged forces divided by the mass within 0.06 kn (five tacks). Forces take the speed.
Copied crossing, 16 kn, from 4.7 kn down to the lowest at 2.1 s, in knots:

| Wind on hull, mast, sailor | Hull resistance | Board drag | Hull side force | Board lift | Rudder drag | Added mass | Rudder lift | Sail |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **−1.12** | −0.81 | −0.53 | −0.39 | −0.34 | −0.24 | −0.24 | +0.64 | +0.56 |

**Likely part of the cause (2026-12-23): the wind near the water is too strong.** The sim gives hull (0.2 m up) and sailor (0.7 m) the same wind as the sail (2.8 m). Over the sea the
wind falls towards the surface; ORC's speed prediction gives every part the wind of its own height. New switch, Windage > Wind Slows Near Water, **off by default**:

| | Default | Switch on | Switch on, study's wind taken at 10 m (15.8 kn at the sail) | Measured |
| --- | --- | --- | --- | --- |
| Back to 80 % | 8.2 s | **7.8 s** | **7.9 s** | 7.6 ± 0.38 |
| Exit / entry | 0.88 | 0.93 | 0.93 | 0.92 ± 0.07 |
| Mean / entry | 0.85 | 0.87 | 0.87 | 0.87 ± 0.04 |
| Entry speed | 2.55 m/s | 2.77 (outside) | 2.64 (outside) | 2.43 ± 0.12 |
| Lowest speed | 1.21 m/s | 1.46 | 1.42 | 1.0 to 1.4 |
| Tack comparison | 81.5 %, 5/6 | 85.0 %, 5/6 | 86.3 %, 5/6 | |
| Speed test | 89.8 %, 9/9 | 80.5 %, 6/9 | | |
| Video tack: before, lowest, after | 4.7, 2.5, 3.7 kn | 5.1, 2.7, 4.2 | | 5.2, 4.1, 4.7 |

It is not the default because the boat then sails upwind too fast: 15 kn 45° +8 % and 6 kn +5 % against Day, though Day's calculation also uses one wind for all heights;
against the measured points 12 kn improves (−4 to +1 %) and 9 kn gets worse (0 to +4 %). Nothing was tuned: 0.0002 m is the textbook roughness of open sea and 2.8 m the sail's centre.

**Not the cause** (three wave seeds each, lowest speed against 2.5 kn): Sailor Reaction on 2.1, sheet left alone in the turn 2.3. Earlier: the test sailor's hiking and heel swing, the time of the
crossing, a slower rudder (makes it lower), easing the sheet until the speed returns (worse). No wind drag at all during the turn gives 2.8, so wind drag alone cannot reach the video.
Added mass without its turning terms gives 2.9, but those terms follow from Kirchhoff's equations and taking them out would be a fit.

**Next.**
1. The wind drag of the hull. Two laws, neither measured for a Laser hull: Day's (default) and cross flow, about half as much along the boat. Cross flow and the slower wind together give 5.3, 3.0 and 4.6 kn in the video tack.
   A CFD run of the topsides at 0, 15, 30 and 45° decides between them.
2. A second filmed or logged tack in 14 to 18 kn, to decide whether 2.5 or 4 kn is the usual lowest speed.
3. If the slower wind becomes the default: find what then makes the boat 3 to 8 % fast upwind.

**Settled when** the time back to 80 % and the entry speed are both within 5 % of Semb with the same settings that keep the speed test within its limits.

## A. Disagrees with a measurement or a reference

**2. Beam reach.** 12 kn, 90°: 8.12 kn against Binns's 7.36 (+10 %); race fleets on 80 to 100° legs average 7.54. 9 kn, 90°: about −9 %. The error changes sign, so no single factor on the sail removes it.
The sail sits on its ORC table there, and half a knot of wind is half a knot of boat speed. Ruled out: hiking moment, sail area, flatter boat, sailor aft, waves (0.22 kn), gusts (0.1 kn), the choice between ORC's tables (8.05 to 8.60 kn).
*Next:* a cat-rig sail measured at 60 to 120° of apparent wind; none was found (`research/sail-reaching-data-search-2026-12-19.md`).

**3. Strong wind reaches.** Median of race fleets, 2026-12-22: 18 kn 90° 9.46 against 9.58 and 120° 10.39 against 10.47 agree; 105° is +6 % (18 and 20 kn), 20 kn 120° 11.76 against 10.70, +10 %.
The hull's drag above 9 kn is an extrapolation (speed squared): the tank stops at 9 kn. *Next:* Laser drag at 9 to 13 kn from a tank or a free-surface CFD run.

**8. Yaw moment of the heeled hull.** Held boat, no leeway: 24, 46 and 70 N·m at 10, 20 and 30° of heel, where Day has 0; at 20° heel and 4° leeway 81 against 26. That is 1.3 to 1.5° of rudder. The weather helm before a tack is 4.2° against
3.3 ± 2.2 measured, so within its margin. Not the Munk moment (tested). *Next:* split the moment into friction, wave and buoyancy parts in the held-boat test.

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
- **5b. Wind gradient.** On hull, mast and sailor behind a switch (item 5); the sail has one wind over its height.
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
