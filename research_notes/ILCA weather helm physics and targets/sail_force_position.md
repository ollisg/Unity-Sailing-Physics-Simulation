# Where the sail force acts upwind (ILCA 7 and similar cat rigs): centre of effort, yaw and roll moments

Compiled 2026-12-04. Labels: MEASURED, FITTED, MODEL (formula/CFD/VPP), COMPUTED HERE (my arithmetic from a source's numbers), BY EYE (read from a plot; about +/-0.02 on coefficients). "Aft" and "leeward" are measured from the mast axis unless stated. This builds on `reports/ILCA weather helm benchmarking.md` and does not repeat its water-side content.

Local file paths used as sources:
- Paper: `ResearchMaterial/Wind-Tunnel Investigation of the ILCA 7.pdf`
- Data: `ResearchMaterial/ILCA_7_MKII_SAIL_COEFFICIENTS_FOR_DOWNWIND_SAILING.txt`
- Script: `BuoyancyTests/reference/yaw_balance.py`
- Analysis scripts written for these notes (temporary): `(scratch folder, not kept) tools/an.py` and `(scratch folder, not kept) tools/an2.py`

## Is there wind tunnel, dynamometer or CFD data giving the chordwise centre of pressure or yaw moment for upwind mainsail-only rigs?

### Takeaway
No readable open source gave a measured chordwise centre of pressure or yaw moment for an ILCA, Finn, OK or Optimist sail upwind. The best measured upwind yaw data read are for the 470 (mainsail PLUS jib, with heel); an Optimist full-scale tunnel study that apparently reports centre of pressure against angle of attack and trim exists but its publisher refused access.

### Cited Findings
- ILCA upwind, Flay 1992 (MEASURED, not read): Laser rig plus above-water hull, apparent wind 30 and 60 deg, heel 0-30 deg, smooth and turbulent sheared flow. Day gives lift coefficient peaks of 1.53 (turbulent) and 1.61 (smooth) near 28.5 deg on triangular area (1.30 and 1.36 on ORC cloth area) and total drag about 0.27; no CE or yaw moment is quoted by Day. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Scale conflict: Day cites "1/6-Scale Laser Model", Ship Science Report 55; a search summary of the Southampton record says 1/16th scale. Unresolved. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf); [record](https://eprints.soton.ac.uk/46414)
- Bossett and Mutnick (1997) measured driving and heeling forces on a full-scale Laser on a stationary dynamometer; Day rejected the data for scatter and unclear sail area. No CE reported by Day. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Day's assumed Laser CE (MODEL): height 36.4 % of luff length above the boom (ORC method with foot-curve correction); longitudinally 33 % of foot length aft of the luff; plus an equivalent mast rake of 11 deg at CE height upwind, read from photographs, to represent mast bend. With the depower twist coefficient 0.186 at 15 kn true wind the height drops to 32 % above the boom. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- 470 wind tunnel (MEASURED, mainsail + jib, port tack, heel 0/20/30), Fig. 20, BY EYE. CN = N / (0.5 rho U^2 A^1.5); negative = weather helm. — [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)

| AWA (deg) | CX | CY | CN upright | CN 20 deg heel |
|---|---|---|---|---|
| 20 | 0.17 | 0.86 | -0.17 | -0.20 |
| 30 | 0.40 | 1.33 | -0.22 | -0.31 |
| 40 | 0.60 | 1.32 | -0.20 | -0.36 |
| 50 | 0.75 | 1.12 | -0.16 | -0.37 |
| 60 | 0.86 | 1.04 | -0.17 | -0.43 |
| 90 | 1.08 | 0.80 | -0.27 | -0.59 |

- Same paper: heel is modelled as CN = (CN0 + CX0 * (zCE / sqrt(A)) * sin(phi)) * cos^2(phi); the authors say it matches 20 deg well and over-predicts at 30 deg, where sail trim was insufficient. — [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- Same paper: close hauled (AWA about 25 deg), upright, the sail CE is about 0.2 m ahead of the hull centre (quoted from Masuyama 2017). The paper calls CN in its Fig. 28 (spinnaker CFD comparison) the yaw moment around the mast. — [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- Olympic windsurf sail, full scale tunnel (MEASURED, no yaw moment, no chordwise CE): height of the resultant above the board, Zr = roll moment / force, Fig. 8d BY EYE: about 0.9-1.2 m at 1 deg angle of attack, 1.6-1.8 m at 5-8 deg, 1.8-2.05 m at 12 deg, converging to about 2.0 m at 16-24 deg. The flatter-camber setting has Zr about 20 cm different from the fuller one near 10 deg (the text says low camber gives the smaller Zr; the symbols in the figure are hard to reconcile with that by eye). Higher wind speed gives lower Zr (more twist). The mast head moved 6 cm to leeward from 4 to 8 m/s at 16.5 deg; the authors warn of a possible 33 % wall-induced lift at 25 deg and of suspiciously low drag. — [Flying shape of an Olympic windsurf sail, arXiv 2501.13254](https://arxiv.org/pdf/2501.13254)
- Optimist full-scale tunnel study (sail 2.7 x 2 m, 10-40 deg angle of attack, 5 m/s, four trims; reports moments and centre of pressure per a search summary). Publisher returned HTTP 403; values not seen. — [Mougakou et al. 2024](https://journals.sagepub.com/doi/10.1177/09544062241272701)
- Finn: a search summary says Marchaj's book tables include CE position for a Finn-type sail, and another repeats a rule of "around 40 %" of sail width aft of the leading edge close hauled, attributed to Marchaj. Neither was verified in a primary text; a targeted second search could not confirm the 40 %. Treat as unverified. — search summaries only; the primary text to check is [Marchaj, Aerohydrodynamics of Sailing](https://www.scribd.com/document/467646005/Aerohydrodynamics-of-Sailing-C-a-Marchaj) (not opened)

### Inferences
- COMPUTED HERE from the 470 table with A = 12.7 m2 (sqrt = 3.56 m): moment arm per unit total horizontal force, |CN| * 3.56 / sqrt(CX^2+CY^2), upright: about 0.69 m at 20 deg, 0.56 at 30, 0.49 at 40, 0.42 at 50, 0.45 at 60, 0.72 at 90. If the reference is the mast, this is a mix of aft and leeward offsets of a two-sail plan; use trends only (roughly flat close hauled to beam reach, growing as the boom goes out).
- COMPUTED HERE, applying their formula including cos^2(20 deg) = 0.883: zCE = (CN20/0.883 - CN0) * sqrt(A) / (CX0 sin 20) gives about 3.4 m at AWA 30, 3.6 m at 50 and 3.8 m at 90. (Differencing the raw CN values without cos^2, as the earlier lab-data note did, gives about 2.4-3.1 m.) By-eye uncertainty is large at AWA 30. Either way, measured upwind-to-reaching yaw moment changes with heel as "drive times height times sin(heel)" with a height of the expected size. This is the strongest measured heel target found.
- For a Day-style ILCA CE: 33 % of the 2.75 m foot = 0.91 m aft of the luff. The local chord at 36 % height of a near-triangular sail is about 1.75 m (matches the tunnel paper's chord at CE height), so 0.91 m is about 50 % of the LOCAL chord. "33 % of foot" is the area centroid of a triangle, i.e. mid-chord at CE height, not a measured centre of pressure.

### Gaps
- No measured upwind chordwise CE or yaw moment for ILCA/Laser, Finn, OK or Optimist was read.
- Flay 1992 and Marchaj's Finn tables need to be opened by a person (library or browser). The 470 reference point for Fig. 20 (its Fig. 19) and zCE were not independently confirmed here.
- No sail-dynamometer (Fujin) CE values as % chord were obtained; Fujin is a sloop and, per a search summary, reports x/z coordinates ([listing](https://repository.tudelft.nl/islandora/object/uuid:10e3ad26-aa31-4d85-ad09-84cbd82005d4)).

## What does thin cambered wing theory predict for centre of pressure travel, and how does a mast section change it?

### Takeaway
Thin-airfoil theory puts the centre of pressure of a cambered section at 0.5 chord at its ideal (zero geometric) angle and moves it forward towards 0.25 chord as angle of attack and lift grow; flatter sails sit further forward. No source read gives numbers for how a mast section ahead of the sail moves the centre of pressure.

### Cited Findings
- 2D sail sections with optimal camber and no mast (compiled tunnel data): the distance of the resultant lift from the luff, xAC/c (the author's "aerodynamic center"), varies between 0.455 and 0.495, close to the maximum camber at 0.5 for circular arcs. — [Remmlinger, Aerodynamic characteristics of 2D sail sections](https://remmlinger.com/2D%20aerodynamics.pdf)
- Same source: behind a mast the flow changes significantly, with large separated areas at every trim; RANS CFD captures Wilkinson's 2D mast-sail data only qualitatively (as quoted from Chapin et al.); the author's XFOIL mast-sail database (which includes xAC) cannot be fully validated for lack of suitable force measurements. Yacht mast diameter/chord at boom level is typically 2.7-5.6 %, rising to about 30 % near the head. — [Remmlinger](https://remmlinger.com/2D%20aerodynamics.pdf)
- Thin-airfoil theory: aerodynamic centre at quarter chord for symmetric and cambered sections; on a cambered one the centre of pressure moves with lift. — [ERAU classic airfoil theory, via search summary](https://eaglepubs.erau.edu/introductiontoaerospaceflightvehicles/chapter/classic-airfoil-theory/) (direct fetch returned HTTP 403)
- Wilkinson's 2D mast-sail pressure measurements (Southampton; mast diameter/chord about 4-10 %, camber about 12-15 %) are the usual CFD validation basis; no centre-of-pressure values were retrieved. — [Chapin et al., viscous CFD for rigs](https://hal.science/hal-04092546v1/file/Chapin_1025.pdf) (seen as search summary only)
- The MKII ILCA sail is designed with larger camber close to the mast than the MKI; the tunnel authors describe strong curvature near the mast and an almost flat leech. — [Magnander and Larsson 2023](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)

### Inferences
- Textbook parabolic camber line (COMPUTED HERE, standard thin-airfoil result): CL = 2 pi alpha + 4 pi (f/c); Cm(c/4) = -pi (f/c); so xCP/c = 0.25 + pi (f/c) / CL. Examples:

| f/c | CL 0.8 | CL 1.0 | CL 1.3 | CL 1.5 |
|---|---|---|---|---|
| 0.06 | 0.49 | 0.44 | 0.40 | 0.38 |
| 0.09 | 0.60 | 0.53 | 0.47 | 0.44 |
| 0.12 | 0.72 | 0.63 | 0.54 | 0.50 |

  So: easing the sheet towards luffing moves CP aft (until the front of the sail backwinds, where the formula and a soft sail both break down); sheeting in moves it forward; more camber moves it aft; flattening (outhaul, vang-induced bend) moves it forward at fixed CL. Camber further forward (MKII, cunningham) would move it forward relative to the parabolic result.
- At f/c about 0.09-0.10 and CL about 1.3 this gives 0.47-0.49, consistent with Remmlinger's 0.455-0.495.
- Finite aspect ratio, 3D twist and the mast's separation bubble are not in this formula. Fully stalled: expect CP to move aft from the attached-flow value towards about 0.5 chord at 90 deg (symmetry argument for a flat plate; camber and mast break the symmetry). Not sourced from a sail measurement.
- A practical chordwise target band for an attached-to-lightly-stalled ILCA sail is therefore 0.40-0.55 of local chord (0.70-0.96 m aft of the luff on a 1.75 m chord), drifting forward with angle of attack before stall and aft again after it. Calling this a theory band, not a measurement, is essential. The simulator's fixed 33 % of foot (about 0.52 local chord) sits at the aft end and cannot reproduce the travel (about 0.1 chord = 0.18 m, roughly 1 deg of helm by the report's estimate).

### Gaps
- No quantitative mast-section effect on xCP or Cm was found (Wilkinson thesis and Milgram 1978/79 not retrieved; a UPM mast-effect paper at oa.upm.es returned HTTP 403).
- No measured post-stall chordwise CP for a soft cat-rig sail.

## Are there ILCA/Laser CFD, FSI or photogrammetry studies of mast bend and flying shape that fix the upwind centre of effort?

### Takeaway
Nothing read quantifies the upwind CE shift of an ILCA from mast bend, vang, cunningham or outhaul; the only numeric figure remains Day's photograph-based 11 deg equivalent rake. The tunnel study gives the direction of the vang effect (tighter moves the aerodynamic centre aft/leechward) downwind.

### Cited Findings
- ILCA 7 aerodynamic data are very scarce; the tunnel authors knew only of Flay (1992) before their downwind study. Their CFD covered only 180 deg, upright, tight kicker, for blockage correction, with typically 10 % drive-force difference from measurement. — [Magnander and Larsson 2023](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- Their model scaled sail stretch and mast bend (full-scale cloth, steel rod mast, wind speed times sqrt 7); model mast slightly thin (scales 1/7.7 and 1/8). Outhaul was continuously adjusted and cunningham kept loose, so neither is a variable in the data. — [Magnander and Larsson 2023](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- Their explanation of the kicker effect: windward yaw moment increases when tightening because the aerodynamic centre moves towards the leech when the mast bends; tight kicker also gives most drive and least side force. — [Magnander and Larsson 2023](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- Sail twist and mast bend measured on a windsurf rig rise with angle of attack and wind speed and fall with clew (outhaul) tension, lowering the resultant at higher wind speed. — [arXiv 2501.13254](https://arxiv.org/pdf/2501.13254)
- The Zenodo record is v1 (7 May 2023, CC BY 4.0, one 22 kB file), shows no errata or coordinate definitions, and says it derives from the thesis (DOI 10.5281/zenodo.7864730). — [Zenodo 7905073](https://zenodo.org/records/7905073)

### Inferences
- A targeted search found no ILCA upwind FSI or photogrammetry study with CE numbers; this was one search, not exhaustive.

### Gaps
- Magnander's MSc thesis (2022) should contain the moment-transformation equations and CFD detail. It is public but is a 29.98 MB PDF, above the fetch tool's limit, and was NOT downloaded (downloading needs the user's permission): [record](https://odr.chalmers.se/handle/20.500.12380/305825), file `Gustaf_Magnander_Masters_Thesis_2022_X_22_396_2022-10-28.pdf`. This is the single most useful next step.
- No measurement of upwind CE movement with cunningham, outhaul or mast bend on an ILCA.

## How exactly does Magnander and Larsson (2023) define CMz, the axes, reference point, reference length and heel sign, and are their force and moment data consistent?

### Takeaway
The script's reading of the definitions is correct (reference length 0.25 m model = 1.75 m full scale, area 7.06 m2, origin at water level on the centre plane at the mast station). But the published yaw moments are internally inconsistent with the same file's roll and pitch moments by a factor of about 3, so the simulator's 2.2-3.6 times excess should NOT be taken as proof the simulator is wrong; the absolute CMz is unusable as a target until the authors or the thesis resolve it.

### Cited Findings (definitions)
- Origin: intersection of undisturbed water surface and centre plane at the longitudinal position of the mast; x forward, y horizontal to port, z vertically up; "positive rotation in roll is to starboard"; boat heeled to port in the tests, so all heel angles are negative. — [Paper sec. 3.2.3, Fig. 7](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- CF = F / (0.5 rho V^2 S) (eq. 26); CM = M / (0.5 rho V^2 S cCE) (eq. 27) with cCE = 0.250 m, "the chord length at the height of the geometrical CE in the sail model". Eq. 27 is stated for all moments. Scale 1/7; model sail area 0.144 m2; full scale sail 7.06 m2, luff 5.12, leech 5.555, foot 2.75 m. — [Paper sec. 3, 4](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- Heel sign: results text says "positive heel is to leeward"; Figs. 23-24 are labelled -10 and -20 deg (heel to windward); the data file lists them as 10 and 20. Side force: negative = to leeward, positive = to windward. Positive CMz is described as yaw moment to windward. — [Paper sec. 4.1](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf); [data file](https://zenodo.org/records/7905073)
- Moments were measured at the balance resolving centre, transformed to the x,y,z system, "a correction was made for the lateral displacement of the mast feet relative to the origin" (no equations given). Blockage: drive-force factor applied to pitch and yaw, side-force factor to roll. — [Paper sec. 3.2.6-3.2.7](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- Fig. 9 draws the three mast feet (0, -10, -20) laterally offset so that the three sail outlines' centre markers nearly coincide, well above deck. — [Paper Fig. 9](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- Plots Figs. 22-24 agree with the data file by eye, so the inconsistency is not a transcription error between file and paper (e.g. 170 deg, upright, sheet 90: CMz 0.12 / 0.19 / 0.28 for loose/medium/tight). — [Paper Figs. 22-24](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf); [data file](https://zenodo.org/records/7905073)

### Cited Findings (COMPUTED HERE from the data file, light-wind block, full scale with L = 1.75 m)
Source for all rows: [data file](https://zenodo.org/records/7905073); scripts `an.py`, `an2.py`.
- CE height from ROLL (slope of CMR against CFS over all AWA, trims, sheets): 3.23 m (0 heel), 3.40 (10), 3.50 (20); intercepts near zero (0.02-0.04 m), rms 0.05.
- CE height from PITCH (CMP*L/CFM, sheet 90, mean over AWA): 3.05 / 2.96 / 2.86 m upright for loose/medium/tight; 3.08-3.19 at 10; 3.19-3.26 at 20. Fit CMP*L = z CFM + x CFL gives z = 2.93 / 3.13 / 3.26 m.
- Roll and pitch therefore agree with each other and with geometry: CE about 2.9-3.5 m above water.
- Effective CE height implied by the HEEL CHANGE OF YAW, h = (lever0 - leverH)/sin(H) with lever = CMY*L/CFM (kicker-averaged, AWA-averaged): 0.74-1.09 m from the 10 deg step and 0.97-1.21 m from the 20 deg step, across sheets 60-120. Expected from roll/pitch: about 3 m. Ratio about 3 (2.5-4).
- Lever along the boom implied by CMY at face value, d = CMY*L / (CFM sin(sheet) - CFS cos(sheet)), upright, mean 150-190:

| sheet | angle of attack at AWA 170 | LKT d (face / x3) | MKT d (face / x3) | TKT d (face / x3) |
|---|---|---|---|---|
| 60 | 110 | 0.25 / 0.76 m | 0.38 / 1.15 | 0.47 / 1.42 |
| 70 | 100 | 0.19 / 0.58 | 0.31 / 0.93 | 0.41 / 1.24 |
| 80 | 90 | 0.17 / 0.50 | 0.27 / 0.80 | 0.37 / 1.10 |
| 90 | 80 | 0.16 / 0.49 | 0.24 / 0.72 | 0.33 / 1.00 |
| 100 | 70 | 0.17 / 0.52 | 0.24 / 0.73 | 0.34 / 1.02 |
| 110 | 60 | 0.20 / 0.61 | 0.27 / 0.81 | 0.35 / 1.04 |
| 120 | 50 | 0.27 / 0.81 | 0.33 / 0.98 | 0.40 / 1.19 |

- Alternative two-parameter model CMY*L = d*(arm) + yoff*CFM + xoff*CFS (all trims separately) fits with d = 0.9-1.3 m, yoff = -0.7 to -0.84 m upright, -0.96 to -1.10 at 10, -1.11 to -1.31 at 20, xoff about -0.1 to -0.19, rms 0.03-0.07. The change of yoff with heel (about 0.2-0.25 m per 10 deg) still implies only about 1.2-1.4 m CE height.

### Inferences
- The assumption "reference length 1.75 m, moment about the mast-foot axis" matches the paper's stated definitions. The script is not the source of the factor. (Strictly the origin is at water level and the z axis stays vertical when the mast heels; at 0 heel this is the mast axis.)
- Three independent signs that published CMz is too small by about 3 (or otherwise wrong): (1) broadside sail, sheet 90: d = 0.24 m is only 14 % of the 1.75 m local chord, where a separated plate should act near 40-55 % (0.7-0.96 m); (2) the heel effect needs a CE height of about 1 m against about 3 m from roll and pitch in the same file; (3) a single scale factor of about 3 repairs both at once, giving d(MKT, 90) = 0.72 m and h about 3 m.
- Possible causes, NOT established: yaw moment normalised with a different length (a factor 2.9-3.2 is close to luff or leech length over cCE: 5.12/1.75 = 2.93, 5.555/1.75 = 3.17; with 5.12 m the yaw-heel height becomes 3.0 m, equal to upright pitch); or an error in the BRC-to-boat-axes transformation / mast-foot lateral correction. Because Fig. 9 suggests the tunnel kept the sail centre at nearly the same lateral position at all heels, essentially all of the published heel dependence of CMz comes from that correction, which makes it a prime suspect. A constant-offset error alone (the two-parameter fit) does not remove the heel discrepancy.
- Under the x3 hypothesis the sim's 0.90 m along the boom is within about -10 % to +25 % of the medium-kicker data at sheet 80-120 (0.72-0.98 m), and loose-to-tight kicker moves the lever by about 0.5 m at sheet 90 (0.49 to 1.00 m). Under the offset hypothesis the kicker shift is smaller. At face value it is 0.17 m. So the vang-induced CE shift downwind is somewhere in 0.17-0.5 m: sign solid, size uncertain by 3.
- Robust targets from this file today: CE height 2.9-3.5 m above water downwind (sim about 2.8 m per `docs/sail-model.md`, slightly low); sign of heel and kicker effects. Not robust: absolute CMz, size of its heel and kicker changes.
- The "sim/tunnel 2.2-3.6" ratio varies with sheet; the x3 hypothesis leaves a residual U-shape (tunnel lever larger at sheets 60 and 120 than 90) that a fixed-CE sim cannot reproduce.

### Gaps
- Cause of the factor not confirmed. Check the MSc thesis' transformation equations, or contact the corresponding author (address printed in the paper); the user should decide whether to do so.
- Strong-wind (7 m/s) block not analysed here.

## Quantitative targets at apparent wind 20-90 deg, and how they move with sheet, angle of attack, vang/cunningham/outhaul, mast bend, twist and heel

### Takeaway
Only heel (yaw) and height (roll) have reasonably firm quantitative targets; chordwise position upwind rests on theory (about 0.4-0.55 local chord) and all control effects are known mainly by sign.

### Cited Findings
- Heel, measured (470 sloop): extra weather moment = drive x zCE x sin(heel), with total scaled by cos^2(heel); good at 20 deg, over-predicts at 30. — [470 paper](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- Height, assumed/ORC: 36.4 % of luff above boom, falling to 32 % with twist depowering at 15 kn. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Height vs angle of attack and twist, measured on a windsurf sail: drops strongly at low angle of attack as the head unloads, plateaus above about 12 deg. — [arXiv 2501.13254](https://arxiv.org/pdf/2501.13254)
- Longitudinal, assumed: 33 % of foot aft of luff plus 11 deg equivalent rake. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Vang downwind, measured sign: tighter increases windward yaw moment. — [Magnander and Larsson 2023](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)

### Inferences
Proposed targets (mine, for the simulator; moment about mast-foot axis, positive to windward: N = x_aft * S_perp + y_lee * D, where S_perp is the force across the centreline, D the drive, x_aft the CE distance aft, y_lee its distance to leeward):

| Quantity | Target | Basis | Strength |
|---|---|---|---|
| Chordwise CP, attached/light stall, AWA 20-60 | 0.40-0.55 local chord (0.70-0.96 m aft of luff on 1.75 m) | thin-airfoil + 2D sections | theory only |
| CP travel with angle of attack (before stall) | forward as sheeted in, about 0.09-0.13 chord (0.15-0.23 m) from CL 0.8 to 1.3 at f/c 0.06-0.09 | thin-airfoil | theory only |
| CP, broadside/stalled (AWA 90 over-sheeted, downwind) | about 0.4-0.6 local chord from luff | symmetry argument; consistent with x3 reading of ILCA data | weak |
| Flatter (outhaul, bend) | CP forward from camber; whole sail aft from mast bend; net for vang aft downwind | theory; tunnel sign | sign only for each part |
| Luff offset from bend/rake at CE height | up to Day's 11 deg equivalent rake (order 0.3-0.5 m at about 2.5 m above deck) | photographs | assumed |
| Height | 2.9-3.5 m above water (downwind, ILCA roll/pitch); Day/ORC 36.4 % of luff above boom | measured downwind; model | fair |
| Height with twist/low AoA | lower as head unloads; Day 36.4 -> 32 % | model; windsurf trend | sign fair |
| Heel | dN = D * z_CE * sin(heel); at z = 2.8 m, 20 deg this is 0.96 m * D (96 Nm per 100 N drive) | geometry + 470 | good to 20 deg |
| Roll moment | side force (across the mast) x CE height | ILCA roll slope, rms 0.05 | good downwind |

- Illustration of the upwind leeward-arm term (COMPUTED HERE, assumed values): x_aft 1.1 m, boom 10 deg so y_lee about 0.19 m, S 300 N, D 110 N, upright: N = 330 + 21 = 351 Nm about the mast. A 0.1 chord (0.18 m) CP error changes this by about 54 Nm, about 1 deg of rudder by the report's 47 Nm/deg estimate; 20 deg heel adds about 105 Nm.
- Sheet angle effect: sheeting out rotates the CE to leeward (y_lee = x_along_boom * sin(sheet) plus belly), turning drive into windward moment while shortening x_aft; this geometric term is larger than CP travel off the wind.
- Also check camber offset: the pressure centre lies off the chord line to leeward (of order two thirds of the camber depth, about 0.1 m), which a flat-chord CE omits (geometric estimate, unsourced).

### Gaps
- No measured upwind targets for CE movement with vang, cunningham, outhaul, mast bend or twist on an ILCA or similar cat rig.
- No measured upwind ILCA roll moment read, so upwind height is not directly validated.
- Cambridge Aeronautical Journal paper on close-hauled yacht balance ([abstract](https://www.cambridge.org/core/journals/aeronautical-journal/article/balance-of-helm-and-static-directional-stability-of-yachts-sailing-closehauled/675F236881F643B3CB1325FBDBCCDE70)) treats sails by aerofoil theory; full text unavailable.
