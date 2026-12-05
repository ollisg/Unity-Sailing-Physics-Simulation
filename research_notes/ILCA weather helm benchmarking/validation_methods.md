# Validation of yaw balance, steering and manoeuvring for a real-time dinghy simulation

Research date 2026-12-04. Access limits: MDPI (Applied Sciences ILCA 7 paper), the University of Tasmania figshare record (Clark thesis) and the TU Delft repository (De Ridder and Keuning) returned HTTP 403 and were not pursued by other routes. For those, only search-result summaries are used and they are marked "search summary only". The ITTC PDF URL tried returned 404. Values read by eye from plots are marked as such.

## What published measured manoeuvre data exist for Laser/ILCA or similar dinghies?

### Takeaway
Very little is openly readable: no table of ILCA turning circles, zigzags, rudder-release or irons recovery was found, and no measured steady weather-helm angle for a Laser. What exists is a few tack time series (Taylor thesis), relative roll-vs-flat tack results, an instrumented ILCA 7 tack study (not accessible here, likely the most useful single source), and Laser full-scale trials by Clark/Binns whose raw manoeuvre data were not obtained.

### Cited Findings
Full-scale Laser trials (Clark, Binns)
- A University of Tasmania thesis validated a ride-on Laser/megabyte simulator against full-scale trials on Albert Park Lake, Melbourne (GPS velocity, apparent wind speed and angle, rudder angle). The simulator repeated the same laps and manoeuvres. The abstract says the manoeuvring model replicated the experiments, especially in manoeuvring response, but speed at given wind angles differed and hull drag and righting moment needed more work (search summary only) — [Clark thesis record](https://figshare.utas.edu.au/articles/thesis/Validation_of_a_sailing_simulator_using_full_scale_experimental_data/23235968)
- A related 2012 SimTecT paper describes a series of manoeuvring tests to obtain a Laser manoeuvring model for verification, validation and calibration; the record is restricted (search summary only) — [conference record](https://figshare.utas.edu.au/articles/conference_contribution/Verification_and_validation_of_an_active_sailing_simulator/23090681)
- Day (2017) describes Clark's data: GPS speed and track, bow-mounted wind sensors, mast rotation and rudder angle; stated systematic uncertainty 0.5 kn boat speed, wind speed ±1.1 kn and direction up to ±3 deg upwind; mean wind 12.53 kn (laps 10.68 to 13.86), variable because of buildings. Day found the Clark polars about half the Binns (2002) values at similar wind, suspected a processing error and dropped them. Daggerboard position was not recorded and manoeuvres were apparently not separated from steady sailing — [Day 2017](https://strathprints.strath.ac.uk/59980/1/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Day also notes the Binns (2002) measured polars (9 and 12 kn) come with no sailor mass, instrumentation, uncertainty or sailing strategy, and probably include some surfing downwind — [Day 2017](https://strathprints.strath.ac.uk/59980/1/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Binns and co-authors (2008, large-yacht starting simulator) estimated dynamic terms from full-scale tests of increasing complexity; later authors describe it as a six-test procedure, each isolating a part of the model (added mass, damping and so on) (search summary only; the paper was not read) — [record](https://eprints.utas.edu.au/8988/), [Chalmers full-scale review](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)

Taylor thesis (Southampton): on-water Laser roll tacks
- Chapter 9 shows a series of six roll tacks (labelled A to F, one subject) with hiking moment from pose capture, roll angle, GPS speed over ground (SOG), apparent wind speed (AWS), course over ground and sail angle of attack. No rudder angle: the author says the method would benefit from sail and rudder angle measurements — [Taylor thesis, Fig. 9.5, p.143](https://eprints.soton.ac.uk/474424/)
- Read by eye from Fig. 9.5 (about ±0.1 m/s): SOG before to minimum, m/s: A 1.3 to 0.45; B 1.85 to 1.05; C 1.5 to 0.7; D 1.6 to 1.2; E 2.1 to 0.95; F 1.4 to 0.9. AWS in the record is about 3 to 5 m/s — [Taylor thesis, Fig. 9.5](https://eprints.soton.ac.uk/474424/)
- Read by eye from the zoomed Fig. 9.6: roll goes from about +10 deg to about -22 deg and back to a few degrees; the marked phases A to D span about 8 s; SOG about 1.3 to 1.4 m/s before, minimum about 0.75 to 0.8 m/s, back to about 1.35 m/s about a second after the minimum; course over ground changes from about 345 to about 245 deg. The text calls the close-up "tack F, duration 10 s" while the caption says tack B (inconsistency in the source). Tack C started before speed had recovered and lost more — [Taylor thesis, pp.141-144](https://eprints.soton.ac.uk/474424/)

Roll vs flat tacking
- 13 sailors in a Laser Radial at sea, GPS, wind 2-4 and 4-6 m/s: roll tacks took less time, covered more distance, and boat speed was higher than flat by 5.3 % (light) and 2.8 % (medium). The abstract gives no absolute times or speeds — [Japan Journal of Coaching Studies 27(1)](https://www.jstage.jst.go.jp/article/jcoaching/27/1/27_23/_article/-char/en)
- A conference abstract reports on-water experiments on an instrumented Laser (wind sensors, cameras, IMU/GPS) where a roll tack gained more than one boat length over a flat tack (abstract level only) — [APS DFD 2015](https://meetings-archive.aps.org/dfd/2015/l16/8), [popular summary](https://www.sciencedaily.com/releases/2014/11/141124111104.htm)

Instrumented ILCA 7 tacks (2025)
- An Applied Sciences paper logs one elite ILCA 7 sailor with GNSS (10 Hz), IMU and potentiometers on rudder and mast; 12 upwind tacks with time series and a per-tack metric "time until 80 % SOG"; rudder movement at tack initiation shows a double peak (search summary only; MDPI refused automated access, so no values were obtained) — [doi:10.3390/app15158629](https://doi.org/10.3390/app15158629)

Qualitative technique
- Class guidance: head up gently on flat water to keep way on, turn faster once the sail flaps to shorten the no-drive phase; in light wind delay crossing to get more heel for the roll; in strong wind cross quickly and avoid heel; flatten on exit. No numbers; irons not covered — [ILCA: Tacking a Laser](https://ilcasailing.org/tacking-a-laser/)

Modelling work (not measurement)
- Day's Laser VPP imposes yaw equilibrium by solving for rudder angle: including it raised predicted upwind speed about 1.0 % and changed downwind VMG by under 0.05 %. A rudder angle value to compare against was not found in the extracted text — [Day 2017](https://strathprints.strath.ac.uk/59980/1/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Larger boats: Masuyama-type four-degree-of-freedom tacking simulations were compared with full-scale measurements on yachts (e.g. the 34 ft Fujin) with good agreement (search summary only) — [Southampton simulator paper](https://eprints.soton.ac.uk/372719/1/1_s2.0_S1877705814006535_main.pdf)

### Inferences
- The Taylor traces are in light wind (apparent 3-5 m/s). The simulation's existing tack test is at 16 kn true with a scripted sailor (5.3 kn entry, 3.5 kn head to wind, new course after 3.0 s at 30 deg rudder; 2.3 kn at 15 deg, per the project's `docs/test-suite.md`). These are not comparable. A matched case at roughly 5-8 kn true is needed, and even then Taylor's tacks are roll tacks measured as SOG.
- In Taylor's six tacks the minimum/entry speed ratio spans about 0.35 to 0.75 (computed from the by-eye values). This spread is a usable "envelope" check only: it cannot separate a good model from a mediocre one.
- Taylor and (as far as seen) the roll-tack studies are independent of the data this simulation was fitted from, unless the hiking-moment part of the thesis was used to set sailor limits. That should be checked before counting them as independent. The thesis PDF is already in the local ignored research folder.
- The 2025 ILCA 7 paper is open-access by publisher; a person can open it in a browser and copy the per-tack table. That is the highest-value next step.

### Gaps
- No measured ILCA/Laser turning-circle, zigzag, rudder-release, bear-away or irons-recovery data found.
- No measured steady rudder or tiller angle versus heel for a Laser found.
- No published Laser tack time loss in seconds or metres (other than the "more than one boat length" roll-vs-flat difference).
- Clark thesis values, 2025 ILCA 7 table, and De Ridder and Keuning (2004) speed-loss approximation ([record](https://repository.tudelft.nl/record/uuid:0101db81-c5cf-4541-a703-8a9b98a6e259)) not accessed. A larger search for an unpublished or request-only Clark dataset (write to the university) is an option.

## Which pass/fail or graded criteria could be derived honestly now and which need new data?

### Takeaway
Now: numerical verification checks, sign and trend checks (pass/fail), and wide convention-based plausibility bands reported separately from validation. Anything quantitative about turn rate, tack loss, zigzag response, heel steering magnitude or irons recovery needs new, independent measurements.

### Cited Findings
Practice for verification, calibration, validation
- ASME V&V 20 style: comparison error E = S - D, with E = δmodel + δnum + δinput - δexp, and validation standard uncertainty u_val = sqrt(u_num² + u_input² + u_D²), valid when the three are independent and random. If |E| is much larger than u_val, E is approximately the model error; if not larger, model error is within the noise of the other terms. An expanded U = k·u_val with k about 2-3 gives an interval — [NIST IR 8298](https://nvlpubs.nist.gov/nistpubs/ir/2020/NIST.IR.8298.pdf)
- A ship manoeuvring CFD study applies it with u_val² = u_num² + u_D², u_D taken from repeat model tests (precision only, bias not covered) — [ship-bank CFD V&V paper](https://www.vliz.be/imisdocs/publications/ocrd/66/223466.pdf)
- For sparse stochastic data the simple u_val formula may be unreliable (Sandia presentation) — [OSTI 1783664](https://www.osti.gov/servlets/purl/1783664)
- ITTC has a recommended procedure 7.5-02-06-03, "validation of manoeuvring simulation models" (2002, rev. 00), setting out development and documentation steps; the copy seen was incomplete — [copy](https://www.scribd.com/doc/116416905/ITTC-SimulationModel-Validation)

Standard manoeuvre definitions (ship practice)
- IMO MSC.137(76): turning circle to both sides at 35 deg (or maximum) rudder from steady approach; 10/10 and 20/20 zigzags with first and second overshoot angles; initial turning = distance run to 10 deg heading change at 10 deg rudder; limits scaled by ship length L (advance ≤ 4.5 L, tactical diameter ≤ 5 L, initial turning ≤ 2.5 L, 20/20 first overshoot ≤ 25 deg) — [MSC.137(76) copy](https://www.scribd.com/document/426042729/MSC-137-76-pdf)
- Pull-out test: after a steady turn, rudder to midships; a yaw-stable hull's turn rate decays to zero, an unstable one keeps a residual rate; needs calm conditions — [Wärtsilä glossary](https://wartsila.com/encyclopedia/term/manoeuvring-tests)

Rules of thumb on helm
- Yachting magazine: racing sailors cite about 4 deg rudder as optimum upwind — [Yachting Monthly](https://www.yachtingmonthly.com/sailing-skills/how-to-get-the-best-from-your-sailing-boat-learning-how-to-change-gears-101541) (search summary)
- Sailing World frames the target as rudder angle plus leeway of about 5-7 deg angle of attack — [Sailing World](https://www.sailingworld.com/how-to/the-power-of-positive-rudder-angle/) (search summary)
- A model-yacht analysis, using Keuning's downwash tank data and theory, argues the zero-lift (minimum drag) rudder angle is itself a positive weather-helm angle that grows with heel: about 1.5 deg for a small radio-controlled class at 18-20 deg heel, about 5 deg for a larger one at 30 deg. Estimates, not dinghy measurements — [onemetre.net](https://onemetre.net/Race/Weather%20helm%20(AMYA%20MY%20182)/Weather%20helm%20(AMYA%20MY%20182).htm)

### Inferences
Proposed tiered scheme (a proposal, not a published standard). Report each check with a "status" label next to its grade: Verification / Calibration / Plausibility / Validation (independent).

Tier 0, verification (pass/fail, available now, no sailing data)
- Port/starboard mirror cases give mirrored helm and tack results (tolerance e.g. 0.2 deg, chosen).
- Time step halved (0.02 to 0.01 s): change in steady helm, tack minimum speed and tack time becomes u_num.
- Steady state: summed yaw moments about the centre of mass close to zero relative to rudder moment (the helm probe already finds ~6 % agreement for board and rudder; set a limit).
- Zero-input cases: symmetric boat, no wind, zero rudder gives no yaw; rudder moment scales with speed squared at fixed flow angle; yaw rate decays after rudder to midships with sail removed (pull-out analogue).
- Repeatability: identical start state gives identical run.

Tier 1, qualitative trends (pass/fail, available now; sailor consensus and mechanics)
- Weather helm positive close-hauled and increases with heel at fixed trim. Current probe: 2.0 deg at 3 deg heel, 3.4 at 13, 12.9 at 21 (tighter sheet, so heel and sheet are confounded; add a one-variable sweep).
- Easing sheet / Flat / Twist reduces helm at similar heel. Raising or moving the board's centre aft increases helm.
- Rudder released while close-hauled with leeward heel: boat rounds up (no spin to leeward).
- At speed the rudder can bear away; authority falls as speed drops; stalled, sheeted-in, overpowered boat rounds up; easing the sheet allows recovery.
- Irons: nearly stopped head to wind, a defined input sequence (back the boom, push tiller, then sheet in) gets onto a close-hauled course. The sim cannot back the sail by hand, so this is currently "not testable".
- Tack: completes from close-hauled in moderate wind; slow turn (small rudder) loses more or stalls; leaving weight hiked out leads to capsize.
- Heel steering: with rudder free or fixed, windward heel turns the boat away from the wind and leeward heel toward it, including near-zero leeway (downwind). From the stated model structure (hull yaw moment only from sway and yaw rate) the hull-shape part is absent. Record it as a known failing/missing-physics check rather than omitting it. Sail-offset heel steering may still produce the right sign upwind, so test with the sail removed (towed or coasting boat) to isolate the hull.
- Roll tack beats flat tack in light wind (direction supported by the two roll-tack sources above). Not yet testable with a scripted sailor that does not roll.

Tier 2, plausibility bands (graded, labelled "convention", never "validation")
- Upwind, moderate heel (about 0-15 deg), trimmed: steady rudder 0 to about 5-6 deg weather. The 3-5 deg figure is practitioner convention, partly from keelboats; do not centre a percentage grade tightly on it. Current 2.0-3.4 deg sits inside.
- Overpowered (more than about 20 deg heel): helm clearly larger than at moderate heel. No sourced upper number; 13 deg should be reported, not graded.
- 70 deg to wind (1.8-4.8 deg): trend check only.
- Tack in light wind: minimum/entry speed inside the Taylor envelope (about 0.35-0.75, by-eye) and marked phase duration of order 8-10 s for a roll tack. Weak: one sailor, SOG, unknown rudder and true wind.
- IMO numbers should not be transferred to a dinghy as limits; reuse only the test shapes and express results in boat lengths and seconds.

Tier 3, independent quantitative validation (needs data; compute E and u_val)
- Suggested test matrix, flat water, both tacks, repeated at least 3-5 times: (1) steady helm sweep at several heel angles and two wind angles; (2) rudder release (time to 30 deg heading change, final heading, heel history); (3) turning circle at about 10/20/30 deg rudder, sail depowered and sailing (advance, diameter in boat lengths, speed ratio); (4) zigzag 20/20 on a beam reach (overshoot, period), which identifies yaw damping and inertia; (5) pull-out; (6) coast-down with fixed heel and rudder at zero (hull heel steering); (7) tacks: time between close-hauled courses, minimum speed, time to 80 % entry speed, distance made good lost against a no-tack extrapolation; (8) bear-away from close-hauled; (9) irons recovery time.
- Minimum instrumentation: 10 Hz GNSS, IMU (heel, heading, yaw rate), rudder angle sensor, boom angle, shore or buoy wind at known height, video for sailor position; water speed or a current check.

Tier 4, expert sailor in the loop (see the last section).

Graded criteria rule: a percentage grade should be defined from |E| relative to u_val or to a pre-declared tolerance; where u_val is larger than the tolerance the result should read "cannot be judged" rather than pass.

### Gaps
- No published tolerance values for sailing-dinghy simulator manoeuvres were found.
- No source quantifying hull-shape yaw moment with heel for the Laser hull was found in this scope.
- Official ITTC zigzag/uncertainty text and IMO text were not read from the issuing bodies.

## How should uncertainty and independence from fitting data be handled (including video, GPS and expert sources)?

### Takeaway
Keep a data register that marks every dataset as fit, tuning-influenced or held out, propagate numerical, input and data uncertainty into u_val, and treat video, public GPS and expert opinion as lower-grade evidence with their own stated limits.

### Cited Findings
GPS tracks
- Sailing body guidance on GPS evidence: course accuracy about ±2.5 deg at 2 kn improving to ±0.5 deg at 10 kn, speed typically within 0.1-0.2 kn; no published research on relative GPS accuracy in a marine environment; roll, pitch and sky obstruction degrade fixes; display smoothing can hide detail, so raw logs may be needed (search summary) — [RYA: GPS evidence in hearings](https://www.rya.org.uk/network/running-racing/guidance-and-good-practice/racing-responsibilities/gps-evidence-in-hearings/)
- Olympic-class Laser GNSS studies have used about 5 Hz trackers; sailing studies mention device rates of 1-20 Hz (search summary) — [GPS to assess an Olympic regatta](https://resolve-he.cambridge.org/core/journals/journal-of-navigation/article/gps-to-assess-an-olympic-regatta-49er-and-49erfx-classes/4336D8F027A475ED8F02CA438DC2A54B), [Laser GNSS thesis/paper](https://docta.ucm.es/bitstreams/e0a02f4e-5855-42c7-a43e-c37b2ebe8216/download)
- A GPS study of Laser sailors at 2019-2020 World Cup and Olympic events analysed VMG and ranking, not per-tack loss (search summary) — [Heliyon](https://www.cell.com/heliyon/fulltext/S2405-8440(22)02970-X)
- SailGP coverage describes about 1000 onboard sensor channels shared among teams; no public download was found (search summary) — [Sailing Scuttlebutt](https://www.sailingscuttlebutt.com/?p=87115)

Video and action-camera data
- GoPro's GPMF is a documented key-length-value telemetry format with an open parser — [gpmf-parser](https://github.com/gopro/gpmf-parser)
- Community tools report about 400 Hz gyro, 200 Hz accelerometer, 18 Hz GPS, with fix quality fields (third-party observations; varies by model) — [gopro-utils](https://pkg.go.dev/github.com/KonradIT/gopro-utils)
- An SAE paper compared GoPro telemetry with a calibrated reference unit in marine tests; results not read (paywalled) — [SAE 2021-01-0897](https://saemobilus.sae.org/content/2021-01-0897)
- Research on recorded sailing sessions uses the horizon as a stabilisation reference and notes camera motion from waves and steering (search summary) — [TU Delft, dinghy video analysis](https://repository.tudelft.nl/record/uuid:87f84eef-9b98-4efb-9bbe-5c35715cfe4c)

Expert and sailor-in-the-loop
- A Laser-deck VR simulator study (14 competitive helmsmen, standard 1 km upwind test): overall feel and physical movement rated about 5 on a 1-6 scale; completion time correlated with external ranking (Spearman r = -0.99), used as evidence that the test discriminates ability — [Walls et al. 1998 record](https://ecite.utas.edu.au/13712)
- In a review of earlier dinghy simulators, a physical wind cue helped student subjects but experienced sailors found it confusing; sailors judged roll the most important motion — [Taylor thesis, literature review](https://eprints.soton.ac.uk/474424/)
- A VR sailing study compared expert, intermediate and non-sailors and noted earlier validation relied on questionnaires about representativeness (search summary) — [Delft wind simulator study](https://link.springer.com/article/10.3758/s13414-015-0893-6)

### Inferences
Uncertainty
- u_num: time-step and solver-order sensitivity (Tier 0). Real-time physics has no grid study, so step halving is the practical analogue.
- u_input: vary assumed or uncertain inputs (true wind at sail height and gradient on/off, sailor mass and position, yaw inertia, added yaw inertia about 19 kg·m² which the project calls an estimate, board position, mast bend, sheet angle) one at a time or by a small Monte Carlo; report helm and tack results as ranges. Steady helm of a few degrees may be as sensitive to these as to the model itself, so publish the sensitivity next to the number.
- u_D: for own measurements, repeat runs (random part) plus sensor calibration (bias part: rudder zero offset is critical when the signal is 2-4 deg; wind direction error rotates the apparent wind angle).
- Helm should be compared at matched heel, wind angle, sheet and board position, not at matched wind speed alone.

Independence
- Register per dataset: source, quantity, used to fit (which parameter), used while tuning, held out. Any dataset looked at while changing the model counts as tuning-influenced from then on.
- Write the acceptance criterion before running a held-out comparison; keep the first result in history even if the model is then changed.
- When collecting new data, fit on some days/sailors/manoeuvres (e.g. steady helm and zigzag) and hold out others (tacks, irons). Do not fit and judge on the same tacks.
- Cross-model checks (against another VPP) are code comparison, not validation. Most existing project checks should keep the label "calibration".

Video-based benchmarking (method proposal, not found validated in literature)
- Heel: camera rigidly fixed and facing fore or aft; heel = horizon line angle minus a flat-boat offset taken at rest. Errors: lens distortion (use linear mode or calibrate), camera mount flex, camera yawed or pitched, horizon hidden by sail or shore, waves. Disable in-camera horizon levelling or the signal is removed.
- Tiller: aft or overhead view; mark tiller line and boat centreline; correct perspective with a homography from known deck points; rudder angle equals tiller rotation about the stock if linkage play and extension are excluded. Expect a few degrees of error unless markers and calibration are used, which is as large as the upwind helm signal. So public footage can check large inputs (tacks, bear-aways: peak angle, timing) but not 2-4 deg steady helm.
- Heading and speed: GPMF gyro for yaw rate; GPS course differs from heading by leeway and current; magnetometer heading needs checking.
- Public footage lacks true wind, sailor mass and sail settings: use it for timing and shape (tiller-in to head-to-wind, to new course, roll amplitude), with wide input uncertainty. Prefer own or permitted footage; do not commit third-party media to the public repository; check platform terms before downloading.
- The project already holds a frame-based heel reading from a capsize GIF whose original source is not recorded; record source and licence before relying on such material.

GPS logs (SailGP, Olympic trackers, personal fitness-app logs)
- Foiling catamaran data do not transfer to an ILCA. Fleet trackers give position at a few Hz without heel, rudder or on-board wind. 1 Hz logs cannot resolve a tack lasting a few seconds; they can give distributions of tack angle (course change), speed dip depth (biased shallow by smoothing) and recovery time over many tacks, and upwind speed/angle statistics.
- Other people's tracks are personal data and often not licensed for reuse; use own or consented logs, strip location and identity, keep raw files out of the public repository.

Expert sailor in the loop (protocol proposal)
- 3-6 experienced ILCA sailors; record experience and control device (keyboard fidelity limits judgements about feel).
- Script: familiarisation; steady upwind at two winds; deliberate heel changes; rudder release; five tacks; bear-away in a gust; irons recovery; downwind heel steering.
- Rate each item separately on a fixed scale (e.g. 1-7: "much less than real" to "much more than real", with 4 = like real) for helm angle, helm change with heel, turn rate, speed loss, recovery; plus free comment and "what gave it away".
- Blind A/B between two model variants (e.g. with and without a heel-yaw term) in random order; log all inputs and compare sailor input patterns with the instrumented-tack literature.
- Report agreement between raters and the spread, not only means. Treat results as face validity; do not tune on a session and then cite the same session as validation.

### Gaps
- No standardised, validated fidelity questionnaire for sailing simulators was found; the Walls et al. full text and items were not read.
- No validation study of tiller-angle or heel extraction from sailing action-camera video was found; error figures above are judgement, not measurement.
- No open SailGP, Olympic-tracking or fitness-app dinghy dataset with a usable licence was identified in this search (not exhaustive).
- Official ASME V&V 20 text not read; the formulas come from the NIST report's account of it.
