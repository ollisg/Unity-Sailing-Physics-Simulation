# On-water rudder angle, weather helm, heel and speed data for the ILCA 7 and similar dinghies

Researched 2026-12-04. Evidence tags used below:
- **[READ]** full text opened and read in this research.
- **[ABSTRACT]** only an abstract or metadata record was opened.
- **[SNIPPET]** only a search-engine summary of the page was seen. Not verified. Do not use as a benchmark until read in the original.
- **[ON-WATER]**, **[SIMULATOR]**, **[TANK]**, **[MODEL]**, **[ANECDOTE]** give the data type.

Bottom line: no source read here gives a table of steady upwind or reaching rudder angle against wind speed, heel or leeway for an ILCA 7. The best usable measured data read directly is for the 470 (two-person, trapeze, jib), with rudder, heading and speed time series through six tacks.

## What do on-water instrumentation studies of ILCA/Laser sailors report for rudder angle and heel?

### Takeaway
Two 2025-2026 MDPI papers (potentiometer rudder sensor; 360-degree video) are listed as CC BY open access, but their full text was not read here, and the only numbers seen are search-summary tack rudder ranges. Neither is known to give steady-state weather helm against wind or heel.

### Cited Findings
**Multi-sensor ILCA 7 manoeuvre study (Applied Sciences 2025, 15, 8629), [ON-WATER]**
- [ABSTRACT] Low-cost system: AdMos IMU/GNSS unit plus custom waterproofed potentiometers for rudder and mast rotation, synchronised by GNSS time. 12 selected upwind tacks with path overlays, detailed time series and performance metrics, from one elite ILCA 7 sailor. — [OpenAlex record](https://api.openalex.org/works/doi:10.3390/app15158629)
- [ABSTRACT] Listed as gold open access, CC BY, at the publisher; a repository copy (submitted version) is listed in the Norwegian research archive at https://hdl.handle.net/11250/3216378. The repository page returned HTTP 403 to the automated fetch. The publisher page was not fetched. — [OpenAlex record](https://api.openalex.org/works/doi:10.3390/app15158629), [DOI](https://doi.org/10.3390/app15158629)
- [SNIPPET] Starboard tack 3 had the shortest "80 % SOG" time, 6.5 s, with mast angle range 18 deg and rudder angle range 56 deg; its mean VMG was 1.8 m/s. — [DOI](https://doi.org/10.3390/app15158629)
- [SNIPPET] Tack 11 had a gentler rudder movement (range 17 deg). Most starboard tacks show a double low point in the rudder trace, port tacks a similar double-peaked shape; in tack 8 the maximum rudder angle was held about 1.5 s. — [DOI](https://doi.org/10.3390/app15158629)
- [SNIPPET] A mean VMG of 1.63 m/s is quoted for starboard tacks and 1.48 m/s for another grouping; the summary's wording was garbled, so the grouping is unclear. — [DOI](https://doi.org/10.3390/app15158629)

**360-degree video pose and rig estimation (Applied Sciences 2026, 16, 1386), [ON-WATER, computer vision]**
- [ABSTRACT] Estimates athlete pose, boom angle and rudder angle from a single onboard 360-degree camera (panorama slicing, keypoint rig detection, ray casting) under real on-water conditions. — [OpenAlex record](https://api.openalex.org/works/doi:10.3390/app16031386)
- [ABSTRACT] CC BY at the publisher; a repository copy (submitted version) is listed at https://hdl.handle.net/11250/5368800 with no direct PDF link and a "not yet published" flag. Neither was fetched. — [OpenAlex record](https://api.openalex.org/works/doi:10.3390/app16031386)
- [SNIPPET] No quantitative ground-truth accuracy for rig angles seemed to be reported; the authors list ground-truth capture as future work. Rudder estimates were described as mostly reasonable but with outliers approaching 90 deg, and athlete occlusion of the rudder during tacks as a problem. The summary was ambiguous about which paper some of these sentences came from. — [DOI](https://doi.org/10.3390/app16031386)

**Earlier ILCA 6 conference paper (IEEE STAR workshop, Lecco, July 2024, pp. 88-93), [ON-WATER]**
- [SNIPPET] "Data acquisition and analysis of ILCA 6 dinghies sailing upwind". One summary says six ILCA 6 boats with IMU and GPS, focused on roll amplitude and frequency, with logger firmware and test data on an open platform; another summary attributes rudder/mast potentiometers to it. These conflict and neither was verified. The data location was not found. Access status of the PDF unknown. — [IEEE Xplore](https://ieeexplore.ieee.org/iel8/10635100/10635908/10635948.pdf)

**Instrumented Laser, University of Tasmania thesis (2014), [ON-WATER + SIMULATOR]: most promising unread source**
- [ABSTRACT] "Validation of a sailing simulator using full scale experimental data". Full-scale trials at Albert Park Lake, Melbourne, logged dinghy velocity, apparent wind speed and angle, **rudder angle** and GPS position; the same courses were repeated on a Virtual Sailing ride-on simulator. The manoeuvring model matched well; velocity against true wind angle differed from the simulator "by up to an order of magnitude" (author's abstract, paraphrased except that phrase). — [figshare API record](https://api.figshare.com/v2/articles/23235968)
- [ABSTRACT] One PDF, 3.4 MB, public, no embargo, rights "In Copyright". Landing page: https://figshare.utas.edu.au/articles/thesis/Validation_of_a_sailing_simulator_using_full_scale_experimental_data/23235968 (old link https://eprints.utas.edu.au/18684/). The landing page returned 403 to the automated fetch; only the public API metadata was read and the PDF was **not** downloaded. A person can try it in a browser. — [figshare API record](https://api.figshare.com/v2/articles/23235968)
- [READ] Day (2017) describes these same data: GPS speed and track, bow-mounted anemometer and vane, mast rotation and rudder angle; triangular course, 11 laps, mean wind 12.53 kn (10.68 to 13.86); stated uncertainty 0.5 kn boat speed, +/-1.1 kn wind speed, up to +/-3 deg wind direction upwind. Daggerboard position not recorded; steady sailing not separated from manoeuvres. Day found the speed polars about half those of another data set, suspected a scaling or units error, and discarded them. Day reports no rudder angles from them. — [Day 2017, author copy](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)

**Day (2017) Laser VPP, [MODEL] for helm and heel**
- [READ] Yaw balance solved with rudder angle as a free variable. Including yaw balance raised predicted upwind speed by about 1.0 % on average (differential loading of rudder versus hull and board); downwind VMG changed by less than 0.05 %. Figure 13 shows speed with and without yaw balance, Figure 14 heel. No rudder-angle values or figure were found in the extracted text. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- [READ] [MODEL] Optimum upwind heel: flat up to about 9 kn true wind, small heel above; apparent wind angle about 27 deg at 5 kn to 33 deg at 15 kn. Figure 9 gives heel and apparent wind angle for an 80 kg sailor. Downwind windward heel of about 20 deg in light wind is from analysis of photographs (observation, not instrumented). — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- [READ] Binns et al. (2002) measured Laser speed polars at 9 and 12 kn (re-plotted in Day's Figure 3), with no sailor, instrument or uncertainty details; Day mentions no rudder data for them. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)

**Other ILCA on-water work without rudder data**
- [SNIPPET] GPS study of Laser sailors by ranking and wind category (speed, VMG, distance, manoeuvre counts; no rudder or heel appeared in the summary). Open at PMC. — [PMC9719898](https://pmc.ncbi.nlm.nih.gov/articles/PMC9719898/)

### Inferences
- The 56 deg and 17 deg "ranges" are peak-to-peak potentiometer ranges over a tack. They are not peak deflection from centre and not weather helm.
- The 2025 paper is the closest like-for-like benchmark for the simulation's scripted tack (same boat, measured rudder). Reading it in a browser is the highest-value next step, together with the Tasmania thesis.

### Gaps
- No measured steady upwind or reaching rudder angle for an ILCA/Laser was obtained.
- No measured ILCA heel time series, leeway or tiller force was obtained.
- Wind speed, heel, tack duration, speed traces and sign conventions of the two MDPI papers were not verified.

## Are there theses or technical papers with measured rudder angles on Lasers or similar dinghies?

### Takeaway
The strongest data read directly is a 470 paper in the SNAME Journal of Sailing Technology (2020) with measured rudder angle, heading, speed and track through six tacks at 6.1-7.0 m/s. Finn rudder work gives only a camera-derived oscillation amplitude plus tank forces.

### Cited Findings
**470: Masuyama and Ogihara, "Science of the 470 sailing performance", J. Sailing Technology 2020, 5(1), 20-46. Open PDF on SNAME hosting** (the OnePetro copy returned 403)
- [READ] [ON-WATER] Figures 5 (starboard to port) and 6 (port to starboard), journal p. 25: 25 s records starting 5 s before each tack, showing (a) rudder angle and heading, (b) boat speed, (c) trajectory. Six runs: UT = 7.0, 6.7, 6.8 m/s (Fig 5) and 6.3, 6.3, 6.1 m/s (Fig 6). Three styles: red = gentle, max up to 45 deg; blue = quick, up to 45 deg; green = gentle, up to 30 deg. Authors judged red the most reasonable; blue and green may lose more speed. — [470 paper](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- [READ, values digitised by eye from the rendered figure, about +/-5 deg and +/-0.5 s] Fig 5 rudder: blue reaches about 35 deg 1.2 s after the start, peak about 45 deg at about 2.2 s, back through zero with about -8 deg counter-rudder at about 3.5 s. Red peaks about 40 deg at about 3 s, about -10 deg counter-rudder at about 4 s. Green peaks about 25 deg at about 4 s, holds about 20 deg at 5 s, back near zero by about 6.3 s. Fig 6 shows the mirrored pattern with peaks of roughly 45 (blue), 40 (red) and 30 deg (green). — [470 paper, Figs 5-6](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- [READ, digitised by eye] Heading goes from about 40-45 deg on one side to about 40-45 deg on the other (about 80-90 deg turn, with overshoot to about 55 deg in some runs). Speed about 6-7 kn before, minimum about 3-3.5 kn (Fig 5) and about 1.8-3 kn (Fig 6) some 3.5-6 s after the start, back to about 6 kn roughly 8-12 s after the start. Trajectory grid 10 m, boat positions each second. — [470 paper, Figs 5-6](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- [READ, digitised by eye] Steady close-hauled rudder before and after the tacks stays mostly within about +/-5 deg, with brief excursions to about 10 deg. — [470 paper, Figs 5-6](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- [READ] [TANK] 1/5-scale model: side force and yaw moment match the fitted curves within +/-15 deg rudder; beyond that they stay constant (rudder stall) while drag keeps rising. Rudder drag example at 6 kn: 5 kgf at +/-10 deg, 12 kgf at +/-15 deg, against about 19 kgf total upright straight-line resistance (Figure 15). — [470 paper](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- [READ] [TANK/CALCULATION] Close-hauled, upright, centreboard fully down: sail centre of effort and hydrodynamic force point nearly coincide, so helm is about neutral (rudder about 0 deg). Heeled hull alone produces a weather-helm moment (Figs 16-17, 0 and 25 deg heel); wind-tunnel sail moments (Fig 20, heel 10 deg and more) show weather helm growing with heel; centreboard angle moves the force point (Figs 13-14). — [470 paper](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- [READ] [ON-WATER] Also: motorboat towing resistance of a full-scale 470, 260 kgf (Fig 7); race and university speed polars against VPP (Figs 30-31); high-speed 30 s records of wind angle, wind speed and boat speed (Figs 36-37). [CALCULATION] Righting/heeling moment against heel (Fig 4): balance about 10 deg at 6 m/s full power, about 20 deg at 8 m/s with 70 % power. — [470 paper](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)

**Finn rudders: Persson et al., J. Sailing Technology 2018-04. Open PDF**
- [READ] [ON-WATER, camera observation only] Upwind in moderate waves: sinusoidal rudder amplitude +/-15 deg, period 1.5 s, "determined from mast camera footage" of a Finn (Figure 2 is a frame at maximum rudder angle). No time series or wind speed given in the text read. — [Persson et al. 2018](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2018-04__Persson_et_al___Performance_Evaluation_and_Ranking_of_7_rudders.pdf)
- [READ] A second case, +/-20 deg with 12.58 s period, represents a heavy-air bear-away but was chosen to provoke ventilation; it is a test design, not a measurement. [TANK] Full-scale towing of seven Finn rudders: drag and side force at rudder angles including 1-10 deg (Tables 2-5), uncorrected for leeway; the authors note the rudder's effective angle of attack is rudder angle plus half the leeway angle (centreboard downwash). — [Persson et al. 2018](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2018-04__Persson_et_al___Performance_Evaluation_and_Ranking_of_7_rudders.pdf)
- [READ] Customised Finn rudder paper (Chalmers, open): CFD at 0, 5, 10 deg (drag -16.5 % at 0 deg; side force/drag +0.61 % at 5 deg, +22.6 % at 10 deg) and structural design with a 1 kN design load at the tiller tip. [MODEL/design load, not a measured tiller force]. No on-water rudder data seen. — [Chalmers full text](https://research.chalmers.se/publication/519544/file/519544_Fulltext.pdf)

**Located but not read**
- A University College Chichester thesis PDF surfaced for the Laser instrumentation search; it exceeded the fetch size limit, so its content and relevance are unknown. — [eprints.chi.ac.uk](https://eprints.chi.ac.uk/id/eprint/846/1/405825_vol1.pdf)

### Inferences
- Sign reading of the 470 figures (not stated by the authors in the text read): in Fig 5 (starboard tack first) the luffing rudder is positive, and the pre-tack rudder averages about -3 deg, i.e. a few degrees against luffing = slight weather helm. After the Fig 6 tack (starboard again) it is about -3 to -5 deg, the same sense. On port tack it is close to 0 to 2 deg. A sensor zero offset of 1-2 deg would explain the port/starboard asymmetry. So a defensible reading is: 470, 6-7 m/s, close-hauled, mean weather helm of order 0-4 deg.
- For the ILCA simulation the 470 tack data are useful for shape and timing (rudder 25-45 deg peak, 3-6 s of rudder use, about 10 deg counter-rudder, speed roughly halving). They should not be treated as ILCA targets: the 470 is heavier with two crew, a jib and trapeze.
- The Finn +/-15 deg at 1.5 s is wave steering activity, not mean helm.

### Gaps
- No HPYD or Sports Engineering paper with measured Laser rudder angles was found. No Southampton, Strathclyde or Auckland thesis with such data was found (one Southampton repository PDF returned 403 and its content is unknown).
- No measured rudder data found for Optimist (on water), 420, Europe or RS Aero.
- No measured tiller force for any dinghy found. A search summary mentioned owner-reported loads on a trimaran (not a dinghy, anecdotal); excluded.
- Hochkirch and Brandt (1999) full-scale sailing dynamometer is a keel-boat study mentioned in a search summary; not pursued.

## Are there open datasets with dinghy rudder angle logs?

### Takeaway
None found. The only candidate is the unverified claim that the 2024 ILCA 6 paper published firmware and test data on an open platform, whose location was not found.

### Cited Findings
- [SNIPPET] ILCA 7 MKII downwind sail coefficient data set (wind tunnel); sail forces only, no rudder. — [Zenodo 7905074](https://zenodo.org/records/7905074); companion [Chalmers full text](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- [READ] A Zenodo record with rudder angle, roll, pitch, yaw and speeds (200 Hz step 0.005 s, 79.82 s) is for a high-speed autonomous surface vessel, not a dinghy. — [Zenodo 21426806](https://zenodo.org/records/21426806)
- [SNIPPET] A Zenodo GNSS/IMU vessel record is restricted and shows no rudder channel. — [Zenodo 8063423](https://zenodo.org/records/8063423)
- [SNIPPET] ILCA 6 paper's data "available on an open-access platform" (unverified). — [IEEE Xplore](https://ieeexplore.ieee.org/iel8/10635100/10635908/10635948.pdf)

### Inferences
- Digitising published figures (470 Figs 5-6; the 2025 ILCA paper's tack plots) is currently the practical route to time-series benchmarks.

### Gaps
- GitHub and OSF were not searched specifically. Search coverage of Zenodo and figshare was via web search only, so absence is not proven.

## What do sailing simulator studies report for rudder angle and heel?

### Takeaway
ILCA and Optimist simulator studies compare rudder and heel between skill levels, but no degree values were obtained. All of this is **simulator data**.

### Cited Findings
- [ABSTRACT, partial] [SIMULATOR] ILCA study (Int. J. Performance Analysis in Sport 2025, 25(5), 984-994): 36 sailors (8 Olympic, 28 regional); speed, heading, boom, heel, rudder angle, hiking effort and their short and long-term steadiness. Olympic sailors: higher speed and hiking effort; lower heading, boom, heel and rudder angles; greater steadiness in some variables. No numbers on the page; full text paywalled at the publisher. — [EconPapers](https://econpapers.repec.org/RePEc:taf:rpanxx:v:25:y:2025:i:5:p:984-994), [DOI](https://doi.org/10.1080/24748668.2025.2479938)
- A university repository copy of this study exists but returned 403. [SNIPPET] One summary of it contained a sentence saying regional sailors were closer to 0 deg rudder, contradicting the abstract's wording; this could be a sign convention or a garbled excerpt. — [roderic.uv.es record](https://roderic.uv.es/items/e910924a-0cd9-4ff1-b9b1-31c9b8e505e9)
- [ABSTRACT] [SIMULATOR] Optimist (Sports Biomechanics 2024, 23(12), 3478-3489): 32 sailors, upwind leg, rudder and heel among variables; top and bottom groups differed in means and steadiness; steadiness correlated with performance (r 0.385-0.768). Not open access; no degree values obtained. — [Europe PMC record](https://www.ebi.ac.uk/europepmc/webservices/rest/search?query=DOI:10.1080/14763141.2024.2368700&format=json&resultType=core), [DOI](https://doi.org/10.1080/14763141.2024.2368700)
- [SNIPPET] [SIMULATOR vs ON-WATER] "Verification and validation of an active sailing simulator": a figure compares on-water and simulated rudder angle during tacks; maximum about 40 deg in both. Laser/Virtual Sailing context; boat and conditions not verified. ResearchGate page not fetched. — [ResearchGate](https://www.researchgate.net/publication/257247271_Verification_and_validation_of_an_active_sailing_simulator)
- [SNIPPET] A related starting-manoeuvre paper (America's Cup class, **not a dinghy**) reports adding about 3 deg rudder after the peak to match full-scale tacks. — [ResearchGate](https://www.researchgate.net/publication/257246939_The_development_and_use_of_sailing_simulation_for_IACC_starting_manoeuvre_training)

**Coaching / anecdote [ANECDOTE], not benchmarks**
- [SNIPPET] A forum post recommends 0-3 deg rudder upwind in any condition (Laser context uncertain). — [Sailing Anarchy forum](https://forums.sailinganarchy.com/threads/laser-heel.242499/) (the summary did not clearly identify which page held the sentence)
- [SNIPPET] General guidance that dinghies go better upwind with slight weather helm, increasing with leeward heel. — [SailZing](https://sailzing.com/manage-upwind-helm-balance-for-speed-and-feel/) (the summary did not clearly attribute the sentence to one page)

### Inferences
- Qualitative benchmark only (simulator): better ILCA sailors use less rudder and less heel upwind.
- Suggested benchmark status for the physics simulation: (1) 470 tack time series and steady helm of a few degrees: measured, different class, digitised; (2) ILCA tack rudder range 17-56 deg: measured, unverified until the paper is read; (3) Laser/simulator tack peak about 40 deg: unverified; (4) steady ILCA weather helm against wind and heel: no measured benchmark found.

### Gaps
- Mean rudder and heel values in degrees, wind speed and simulator type for both skill-level studies.
- Access notes: HTTP 403 was returned by OnePetro, ScienceDirect, the University of Valencia, Southampton and UPM Madrid repositories, the Norwegian research archive page and the University of Tasmania figshare page; PMC served a bot-check page. None of the blocked pages or files was retried. After the figshare page refusal, only figshare's public metadata API was queried (no file download); after the PMC bot check, the Europe PMC API was tried and returned nothing.
- One web search that included two paper authors' surnames was blocked by the permission classifier; it was not run.
