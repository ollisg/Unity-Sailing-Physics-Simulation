# Measuring weather helm on a real ILCA 7 for simulation benchmarking: measurement methods

Research date: 2026-12-04. "Cited Findings" carry a source. "Inferences" are the researcher's own reasoning and arithmetic, not measured or published results. Findings marked "(search summary)" come from search-result summaries only; the page itself was not read, so check them before quoting.

## 1. Rudder angle: methods, accuracy, zero, tiller extension and play

### Takeaway
A potentiometer on the rudder head has a published ILCA 7 precedent, and one onboard camera is the only listed sensor-like option that class rules allow in racing. No published validated accuracy for either method on a dinghy was obtained, so the student should calibrate against a protractor jig and report their own error.

### Cited Findings
- An Applied Sciences 2025 study built a low-cost in-situ system for ILCA 7 combining GNSS, IMU and potentiometers for rudder and mast angles, with streams synchronised by GNSS time stamps. Components named include an AdMos GNSS/IMU logger, an MT22 wire-wound multi-turn potentiometer, a BNO055 IMU, a NEO-9M GNSS module, a Piher potentiometer, ESP32, SD card and GoPro (search summary; which part serves which channel is not confirmed). The publisher refused automated fetching (HTTP 403), so the paper was not read. — [Multi-Sensor System for Analysis of Maneuver Performance in Olympic Sailing](https://doi.org/10.3390/app15158629)
- In that system the rudder sensor is mounted to the hull with a spring-loaded clamp between the two gudgeons, with a guide rail on the rudder head following the angle (search summary). A rudder angle range of 56° during tacks is reported (search summary). — [Same paper](https://doi.org/10.3390/app15158629)
- A study estimates 3D athlete pose, boom angle and rudder angle in Olympic dinghy sailing from onboard 360° video, motivated by ILCA rules that permit a single onboard camera. No error figures were visible in the search result. — [Search result: synapsesocial record](https://synapsesocial.com/papers/6980fcd6c1c9540dea80ea02) (search summary; verify title, authors and URL match)
- An instrumented Laser on an inland lake in Melbourne (Clark 2014, M.Phil thesis, Australian Maritime College) logged GPS speed and track, apparent wind speed and angle from a bow-mounted anemometer and vane, mast rotation (equal to sail trim angle on a Laser) and rudder angle. Reported systematic uncertainty: 0.5 kn boat speed; wind ±1.1 kn and up to ±3° upwind. Daggerboard position was not recorded. — [Day 2017, Ocean Engineering, accepted manuscript](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- The thesis is catalogued as "Validation of a sailing simulator using full scale experimental data"; testing was at Albert Park Lake (search summary). The repository refused automated fetching (403), so its rudder results and sensor details were not read. — [UTAS repository record](https://figshare.utas.edu.au/articles/thesis/Validation_of_a_sailing_simulator_using_full_scale_experimental_data/23235968)
- Day reports that Clark's data set differs from an earlier Laser data set by about a factor of two in speed, suspects a processing error, notes that manoeuvres appear not to have been separated from steady sailing, and does not use it. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- The AS5600 contactless magnetic angle sensor is 12-bit; Adafruit's breakout is quoted at about 0.1° precision and 0.4° accuracy, magnet within about 3 mm of the chip, price roughly £5.40 to AU$/US$15 depending on retailer (search summary). Nothing on waterproofing was found. — [Adafruit AS5600 guide](https://learn.adafruit.com/adafruit-as5600-magnetic-angle-sensor/overview), [AS5600 datasheet](https://www.infineon.com/assets/row/public/documents/24/49/infineon-as5600-datasheet-en.pdf)
- Day's yaw-balance model: including yaw equilibrium (rudder carrying load) raised predicted Laser upwind speed by about 1.0 % on average against a straight-line, rudder-central assumption; downwind VMG changed by under 0.05 %. This is a model prediction. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Class rules: the blade may be cut away at the spacing pin to achieve the maximum 78° rudder angle relative to the bottom edge of the rudder head (this is the blade's rake angle, not steering deflection). Tiller and extension are unrestricted apart from stated conditions (removable, downhaul fitting, straight top edge). — [ILCA Class Rules, July 2026](https://ilcasailing.org/wp-content/uploads/2026/07/ILCA_Class-Rules-2026-July-2026-MR.pdf)

### Inferences
- Measure the angle at the rudder stock relative to the hull, not at the extension. The extension pivots on a universal joint and says nothing reliable about rudder angle. Tiller-to-rudder-head and pintle-to-gudgeon play sit between a tiller-mounted sensor or marker and the blade. A sensor on the rudder head relative to the transom avoids tiller-to-head play but not blade-in-head play.
- Camera plus markers (cheapest): a fisheye-corrected action camera on the aft deck or on a short boom viewing a tiller marker and fixed deck markers. At a marker radius of 0.8 m (assumed), a 5 mm position error equals about 0.36°. Likely error sources are tiller vertical movement (parallax), lens distortion, heel-independent camera shake, spray on the lens and occlusion by the sailor. A target of ±0.5 to 1° seems plausible but is unverified.
- Potentiometer or Hall sensor: better time resolution and automated processing; needs a waterproof housing, a linkage without backlash and tolerance of rudder lift-up and removal. A contactless magnet on the pintle axis is attractive but the axis is hard to access; a four-bar or parallel linkage to a sealed potentiometer is simpler. The linkage ratio must be calibrated.
- IMU on the tiller: rudder yaw would be the difference of two yaw estimates (tiller and hull). Both drift and are disturbed magnetically, and with the rudder axis tilted by heel and rake the mapping is not a pure yaw. Not recommended as the primary channel.
- Calibration: on the trolley, clamp the blade down, put a printed protractor under the blade or tiller, step through for example -30° to +30° in 5° steps in both directions. The up/down difference gives hysteresis and play; repeat with side load applied by hand. Repeat before and after each session.
- Zero: define it from blade geometry (blade chord parallel to the hull centreline, found with a string line from the bow centre to the transom centre and equal offsets at the blade trailing edge, or a laser line). Cross-check on the water by motor-towing or sailing symmetrically; the mean of equal steady legs on port and starboard tacks, with sign convention "positive = to windward correction", cancels a zero offset in the average and exposes it as half the tack difference. That difference also contains rig, hull, wave and sailor asymmetry, so it is not a pure zero error.
- Separate geometric rudder angle from hydrodynamic angle of attack. The latter also depends on leeway, daggerboard downwash and the yaw rate; Day's model treats these separately. Compare the simulator's geometric helm angle with the measured geometric angle.

### Gaps
- No published accuracy for camera-based, potentiometer-based or Hall-based rudder angle on an ILCA was read. Values in the 2025 MDPI paper and the 360° video paper need manual reading.
- No measured steady upwind rudder angle values for an ILCA 7 as a function of wind and heel were obtained. This is the main benchmark target and may need Clark's thesis, the MDPI paper or new data.

## 2. Tiller force

### Takeaway
No published on-water tiller-force measurement for a dinghy was found. An in-line load cell in the tiller extension is feasible and not restricted by class rules on the extension, but would be novel and needs its own calibration.

### Cited Findings
- Targeted searches found no peer-reviewed study measuring helm force with a sensor on a tiller or extension. The nearest figure is a magazine test on a Corsair F-24 (a small trimaran, not a dinghy): peak about 10 lb (about 44 N) at the tiller end and under 2 lb (about 9 N) in ordinary sailing (search summary). — [Practical Sailor](https://www.practical-sailor.com/marine-electronics/the-tricked-out-tillerpilot/)
- A laboratory sailing simulator used a dinghy deck with tiller position input and rudder and heel force feedback, calibrated with on-water boat-speed recordings (search summary; whether tiller forces were measured on water is not established). — [Binns et al., Development of a More Realistic Sailing Simulator](https://www.researchgate.net/publication/257246942_Development_of_A_More_Realistic_Sailing_Simulator)
- Full-scale towing-tank tests of seven Finn rudders measured drag and side force across rudder angles, with achieved rudder angle accurate to ±0.1° (search summary). — [Persson et al., Journal of Sailing Technology 2018-04](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2018-04__Persson_et_al___Performance_Evaluation_and_Ranking_of_7_rudders.pdf)
- ILCA rules leave the tiller extension unrestricted. — [ILCA Class Rules, July 2026](https://ilcasailing.org/wp-content/uploads/2026/07/ILCA_Class-Rules-2026-July-2026-MR.pdf)

### Inferences
- An in-line S-type or button load cell in the extension measures only the push/pull along the extension. Hinge moment = force x perpendicular distance from the rudder axis to the extension's line of action, so the joint position and the extension-to-tiller angle must be known (camera). Any sailor weight or friction on the extension outside the cell is invisible.
- Better alternative: a strain-gauge bending bridge on the tiller itself, near the rudder head, aft of the extension joint. It reads steering moment directly, independent of extension angle. The traveller rubbing or the sailor holding the tiller aft of the gauges would corrupt it.
- Calibrate in place with hanging masses or a luggage scale at a measured arm, both directions; record zero before and after each leg (let go of the tiller, in air, rudder up) for drift.
- The sign and size of helm force depend on blade rake (a kicked-back blade raises hinge moment), so record the downhaul setting and keep the blade fully down. Force is a secondary outcome unless the simulator computes rudder hinge moment.
- Size the cell for roughly ±200 to 500 N to survive knocks (an assumption), while resolving about 1 N.

### Gaps
- No dinghy tiller-force values, no ILCA hinge-moment data, no verified load cell prices.

## 3. Heel, trim, heading, speed, course, leeway, sheet/boom angle, hiking position

### Takeaway
A single action camera, a phone or small logger with GNSS and IMU, and optionally a sailing instrument cover most channels. Heel under acceleration and leeway are the weak points.

### Cited Findings
- GoPro GPMF telemetry: community documentation gives about 400 Hz gyro, 200 Hz accelerometer, 18 Hz GPS position/speed, with a GPS accuracy/fix field at 1 Hz (model-dependent; search summary). — [gopro/gpmf-parser](https://github.com/gopro/gpmf-parser), [Trek View: GoPro sensors](https://www.trekview.org/blog/evolution-of-gopro-camera-sensors-gpmf/)
- A timing-software vendor reports GoPro GPS as generally good but accelerometer data sometimes unusable (search summary). — [Race Technology wiki](https://race-technology.com/wiki/index.php/GoProOnlySoftware/DataThatIsAvailable)
- phyphox location data are limited to the operating system's rate, about 1 Hz in forum reports. — [phyphox forum](https://phyphox.org/forums/showthread.php?tid=1130)
- Doppler-derived GNSS speed is generally more accurate than speed differenced from positions; higher logging rate does not by itself raise accuracy (enthusiast sources; search summary). — [GPS guides: Doppler](https://logiqx.github.io/gps-guides/guidance/doppler)
- Vakaros Atlas 2: dual-band L1+L5 multi-constellation GNSS at 25 Hz, 50 Hz motion fusion; vendor/retailer position accuracy claims vary between 25 and 50 cm; a retailer lists heel and pitch and 10 Hz logging; prices seen US$1,199 and £949 inc. VAT (search summaries; the manufacturer page returned HTTP 429 and was not read). — [Boathouse listing](https://boathouse.ca/products/Atlas-2-Sailing-Instrument-p736418865), [Panbo](https://panbo.com/vakaros-atlas-2-racesense-the-promise-dual-band-gps/), [Melges](https://melges.com/products/vakaros-atlas-2), [Ovington](https://ovingtonboats.com/product/vakaros-atlas-2/), [Yachts and Yachting listing](https://www.yachtsandyachting.com/product/item/2062)
- Rowing study: a smartphone GPS plus accelerometer complementary filter improved accuracy of boat speed, distance and distance per stroke over GPS alone by 44, 42 and 73 %; roll was ignored in the model. — [PLOS ONE: adaptive smartphone sensor fusion in rowing](https://journals.plos.org/plosone/article?id=10.1371%2Fjournal.pone.0225690)
- Boom/sail trim: on a Laser the mast rotation equals the sail trim angle; Clark measured it as such. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Hiking: Taylor, Banks and Turnock built an on-water system estimating hiking moment from sailor pose with inertial sensors, demonstrated on a single-handed Laser (search summary; repository refused fetch, 403). — [Southampton eprint 400462](https://eprints.soton.ac.uk/400462)
- Leeway is hard to measure at full scale; one thesis notes it is generally below 5° and of the order of the apparent-wind-angle uncertainty (search summary; yacht context). — [Thesis on downwind sails](https://theses.hal.science/tel-01420394/document)

### Inferences
- An accelerometer reads gravity minus boat acceleration, so heel error is about atan(a_lateral/g): 0.5 m/s² gives about 2.9°. In a turn at 2.5 m/s and 10°/s the centripetal acceleration is 0.44 m/s², about 2.6°. Use gyro-integrated, GNSS-aided fusion, log raw data, and check heel against a horizon-facing camera. In steady straight legs averaged over many waves the error largely averages out; in manoeuvres and release tests it does not.
- A masthead or high-mounted IMU sees larger wave accelerations; mount rigidly near the daggerboard case or under the deck line. Zero heel and pitch ashore on a levelled hull, then record afloat with the boat held upright (the sensor mounting offset matters more than sensor resolution).
- Heading: use a magnetometer/IMU kept away from steel and electronics; calibrate hard/soft iron on the boat; correct magnetic declination. Check heading against a transit between two charted marks. Aim for about 2 to 3° (a target, not a verified spec).
- Course over ground noise: a 0.1 m/s cross-track velocity error at 2.5 m/s is about 2.3°. Averaging 60 s reduces random noise but not bias.
- Leeway = water-track angle minus heading. GNSS gives ground track, so current enters directly: an uncorrected 0.2 m/s cross current at 2.3 m/s boat speed is up to about 5°, as large as the leeway itself. Options: sail in a lake with negligible current; track a drogued drifter to measure surface current; average both tacks; or film the wake or a trailed thread from a stern camera against the centreline (curved wake and waves limit this to a few degrees).
- Boom angle: the mainsheet length alone does not fix the angle (vang, mast bend, traveller). Use a deck-looking camera with marks on boom and deck, or a potentiometer on mast rotation. Also mark and log the vang, cunningham, outhaul and daggerboard height, which change the helm balance.
- Hiking position: a side or stern camera with marks on the deck; record sailor mass and kit mass wet. Reducing it to a fore-aft and athwartships centre-of-mass estimate per leg is enough for a rigid-sailor simulator. Trim (pitch) and sailor fore-aft position should be logged because they move the hull's centre of lateral resistance.
- Synchronise all loggers by GNSS time, or by a visible/audible event (tap the boat three times) at start and end to estimate clock drift.
- Budget tier (rough, unverified except where cited): used or borrowed action camera with GPS + a phone in a waterproof case with a raw-sensor logger + DIY microcontroller, GNSS module, IMU and potentiometer (tens of euros in parts). A sailing instrument at about £949 is the main optional spend.

### Gaps
- No sailing-specific validation of phone or watch heel/heading accuracy was found.
- No reliable specs or rates were obtained for Sensor Logger accuracy, SailMon E4, RaceQs or sports watches.
- No verified Vakaros heel or heading accuracy figure.
- No published full-scale ILCA leeway measurement was found.

## 4. Wind, wind gradient and current

### Takeaway
A well-sited anemometer on an anchored boat or buoy near the course is the cheapest defensible wind reference; correct it to 10 m with a neutral log law and remove water current. An on-board wind sensor adds apparent wind but sits in the sail's disturbed flow.

### Cited Findings
- Calypso Ultrasonic Portable: speed accuracy 0.3 m/s or 3 % (0 to 16 m/s), 5 % (16 to 25 m/s); direction 3° (1 to 5 m/s), 1° (5 to 16 m/s), 6° (16 to 25 m/s); 1 Hz; listed at €576 but the page showed it as not available for sale. — [Calypso Instruments](https://www.calypsoinstruments.com/shop/cmi1006-ultrasonic-portable-solar-wind-meter-2)
- Bow-mounted anemometer and vane on a Laser gave ±1.1 kn and up to ±3° upwind; downwind the sensor may be in the wake of sailor and mast. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- In the same Laser data set, the wind quoted was an 11-lap average of 12.53 kn, with lap averages from 10.68 to 13.86 kn and variability attributed to surrounding buildings. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Neutral log-law correction: U10 = Uz x ln(10/z0)/ln(z/z0). — [Neutral stability height correction for ocean winds](https://ar5iv.arxiv.org/html/1107.1416) (search summary)
- z0 = 0.0002 m is a typical open-sea value (search summary). — [TU Delft OCW offshore wind climate](https://ocw.tudelft.nl/wp-content/uploads/Module_4_offshore_wind_climate.pdf)
- NOAA NDBC used a power-law exponent of 0.11 over the ocean (archived page; search summary). — [NDBC archive](https://webharvest.gov/peth04/20041015033753/http://ndbc.noaa.gov/adjust_wind.shtml)
- Sea roughness varies with waves, and stability affects the shear profile (search summary). — [Golbazi and Archer 2019](https://iris.polito.it/retrieve/handle/11583/3009474/88786677-88af-451c-b308-9c1154be6abd/Advances%20in%20Meteorology%20-%202019%20-%20Golbazi%20-%20Methods%20to%20Estimate%20Surface%20Roughness%20Length%20for%20Offshore%20Wind%20Energy.pdf)

### Inferences
- With z0 = 0.0002 m: multiply wind at 1 m by about 1.27, at 2 m by 1.17, at 3 m by 1.13 to get 10 m wind. Inland lakes with upwind shores differ; if possible measure at two heights. Record the anemometer height, and run the simulator with its wind-gradient profile enabled and the same 10 m speed, or compare at anemometer height.
- Place the shore/anchored reference upwind or abeam of the course, away from sails and the coach boat superstructure, on a mast of 2 to 4 m, log at 1 Hz or faster with GNSS time. A shore station behind trees or buildings is not adequate.
- An anchored reference measures wind relative to ground. The boat feels wind relative to water: subtract the current vector (water wind = ground wind minus current velocity, as vectors, with direction conventions handled carefully).
- Boat-mounted wind: apparent wind needs corrections for heel, mast motion, upwash and flow around sail and sailor. Compare port and starboard true wind direction to find the vane offset/upwash. Wind indicators and tell-tales are free and permitted.
- Weather helm depends on wind mostly through heel and sheeting, so measured heel and boom angle reduce the sensitivity of the comparison to wind error; report wind per leg with its standard deviation.

### Gaps
- No source on how well a remote anemometer represents wind at the boat over distances of 50 to 500 m was found.
- Prices and accuracy of cheap cup/vane loggers and handheld meters were not researched.

## 5. Experimental protocol and analysis

### Takeaway
No published weather-helm test protocol for dinghies was found, so the protocol below is a proposal. The core design is paired steady legs on both tacks plus a deliberate heel sweep, with the same manoeuvres scripted in the simulator.

### Cited Findings
- Speed-trial practice uses double runs on reciprocal headings to cancel current; a simple two-run mean is exact only if current changes uniformly, and ITTC procedure uses a mean-of-means over run sets assuming parabolic current variation (search summary; ship context). — [ITTC speed/power procedure copy](https://www.scribd.com/document/461808798/75-04-01-012-ITTC), [Springer: speed trial analysis](https://link.springer.com/10.1007/s00773-015-0304-7)
- Sailing instrument calibration compares true wind direction between the two tacks to expose upwash/compass errors; it depends on a fast, accurate compass (search summary). — [Sailmon Calibration Manual](https://sailmon.com/wp-content/uploads/2023/06/Sailmon-Calibration-Manual-and-Data-Reference-V3.0.pdf)
- The criticism of Clark's data (manoeuvres not separated from steady sailing, noisy polars, moving-average end effects) is a direct warning for analysis. Day also notes that missing sailor mass/height, instrumentation uncertainty and sailing strategy limit another data set's value. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Day's VPP predicts the boat sailed flat upwind up to about 9 kn, then at small heel, with apparent wind angle from about 27° at 5 kn to about 33° at 15 kn (model predictions). — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)

### Inferences (proposed protocol)
- Session conditions: flat water, steady 6 to 12 kn, negligible or measured current, same sailor, fixed and photographed rig settings, daggerboard height fixed and marked.
- T1 steady close-hauled: 60 to 120 s legs after at least 20 s settling, alternate port/starboard (P S S P order to balance drift), at least 5 pairs per wind bin per session, repeated on 3 or more days.
- T2 heel sweep at fixed course: targets of about 0, 10, 20° (30° only in light-to-moderate wind with safety cover) with the sailor adjusting body position, sheet held at a mark; at least 3 repeats per heel per tack in randomised order. Fit rudder angle = a + b x heel (+ c x heel x speed). The slope b is the best single weather-helm benchmark because it is insensitive to zero offset. Heel, sheeting and sailor position are correlated in sailing, so log all three.
- T3 tiller release: from a steady leg, let go (or release to a free tiller) and record yaw rate, heel, rudder angle for 5 to 10 s; at least 10 per tack per heel condition. A free rudder trails according to hinge moment and friction, so this differs from a rudder fixed at zero. For model comparison also do a "rudder held fixed at the trim angle" and a "rudder snapped to zero and held" variant. Heel changes immediately if the sailor moves, so require a frozen body position and discard runs where heel drifts beyond a set limit before the heading has changed, say, 15° (threshold to be chosen).
- T4 heel-only steering: rudder held or lightly locked at zero, sailor induces windward and leeward heel steps; measure yaw acceleration and steady yaw rate against heel.
- T5 bear-away and head-up steps: scripted heading change with and without sheet ease; compare rudder angle (and force) time histories. Because the human controls differ, replay measured rudder, heel and boom angle time series into the simulator and compare the yaw response.
- T6 rudder step at steady heel (small zig-zag, e.g. ±10°): gives rudder effectiveness, which is needed to convert helm angle differences into yaw-moment differences.
- Steady-window criteria (set before looking at results): standard deviation of heading below about 5°, heel below 3°, speed below 5 to 10 %, no tack, gybe or large sheet change in the window. These thresholds are starting guesses to tune on pilot data.
- Analysis: one mean per leg is one sample (samples within a leg are autocorrelated). Report mean, standard deviation and 95 % interval across legs; pair port and starboard; half-sum cancels zero offset and first-order asymmetry, half-difference diagnoses them. Combine systematic (calibration) and random errors separately. Current cancellation by tacking applies to averaged speed only partly, since close-hauled tacks are not reciprocal headings; measure current or add reciprocal beam-reach runs.
- Benchmark in the simulator with matched mass, sailor position, rig settings and 10 m wind, and compare distributions, not single runs. Keep some conditions unused for fitting so that part of the comparison can be called validation rather than calibration.

### Gaps
- No literature values for required repeats, steady-window criteria or uncertainty budgets for dinghy on-water testing were found.
- No published dinghy tiller-release or heel-only steering tests were found.

## 6. ILCA class rules and safety

### Takeaway
Racing rules prohibit almost all electronics except restricted compasses, timers and one camera; private research sailing outside a race is not a class-rules event, but sailing instructions govern any event. Safety planning should centre on cold water, capsize and snag hazards from added cables.

### Cited Findings
- July 2026 class rules: electronic self-contained compasses using only magnetic input and timing devices are permitted; such devices must not display, transmit, calculate or store wind, boat speed or position information; any other electronic equipment is prohibited unless sailing instructions modify the rules. One camera may be worn or mounted if nothing but fasteners pierces the hull cavity. Wind indicators may be attached as desired provided the sail is not cut and hull/mast buoyancy is not impaired. — [ILCA Class Rules, July 2026](https://ilcasailing.org/wp-content/uploads/2026/07/ILCA_Class-Rules-2026-July-2026-MR.pdf)
- An August 2026 version is also listed by World Sailing (not read; check which is current). — [ILCA Class Rules, effective 10 August 2026](https://www.sailing.org/wp-content/uploads/2020/02/ILCA_CR_10-August-2026.pdf)
- RYA: wear a buoyancy aid where entering the water is expected, e.g. dinghy sailing; cold water shock comes well before hypothermia. — [RYA cold water shock and hypothermia](https://www.rya.org.uk/water-safety/cold-water-shock-safety/cold-water-shock-and-hypothermia/), [RYA look after yourself](https://www.rya.org.uk/water-safety/look-after-yourself/)
- A rowing club guide treats immersion below 15 °C as the cold-shock concern, greatest in the first minutes (search summary). — [Cold water immersion guidance](https://www.hexhamrc.co.uk/wp-content/uploads/2023/09/ColdWaterImmersionGuidance-19Mar09.pdf)
- RNLI general checklist: buoyancy aid or lifejacket, means of calling for help, know your location, kill cord where appropriate (powered craft, e.g. the support boat) (search summary). — [RNLI safety afloat](https://rnli.org/safety/choose-your-activity/yacht-sailing-and-motorboating/how-to-stay-safe-when-you-go-afloat)

### Inferences
- Outside racing, instrumentation is a matter for the owner and the venue, but keep modifications reversible and non-penetrating if the boat is to remain class legal. Do not drill the hull cavity.
- Have a safety boat with a second person (who can also run the anemometer and call manoeuvres), VHF or phone, agreed abort limits for wind, water temperature and daylight, and clothing suited to water temperature (December at northern latitudes is likely unsuitable; plan the campaign for the warm season).
- Assume capsizes: IP67/IP68 enclosures, tethered devices, redundant logging. Route cables so they cannot snag the sailor, mainsheet, hiking strap or tiller extension; use breakaway connectors. The extension load cell must not create a hard or sharp point or weaken the extension. Tiller-release and high-heel tests risk accidental gybe or capsize; start in light wind.
- For a university project, expect to need a written risk assessment, insurance cover and, if the sailor is a participant whose video is recorded, consent and data-protection handling.

### Gaps
- No dinghy-specific research-safety or entanglement guidance was found; use the student's university and sailing club procedures.
- The current approved class-rule version on 2026-12-04 was not confirmed.
- Sources not obtained because publishers refused automated access or rate-limited: MDPI 2025 multi-sensor paper (403), UTAS thesis record (403), Southampton eprint PDF (403), Vakaros product page (429). A person can open these in a browser.
