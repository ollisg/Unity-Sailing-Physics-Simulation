# Underwater yaw moment of an ILCA 7: heeled hull, centreboard and rudder

Researched 2026-12-04. This extends, and does not repeat, `docs/research/ILCA weather helm benchmarking.md` and `docs/research/notes/ILCA weather helm benchmarking/lab_and_model_data.md` (470 tank values, Day eqs 11-14, ILCA wind tunnel). New here: ILCA class-rule foil drawings, a numeric target table from Day's formulas, measured Finn rudder side force, and a few qualitative heel-moment sources.

Labels: MEASURED, FITTED, MODEL, ARITHMETIC (my calculation), QUALITATIVE.

## 1. Are there tank or CFD data for a Laser/ILCA or similar dinghy hull with heel AND leeway giving side force or yaw moment?

### Takeaway
None was found for the Laser/ILCA. The 470 tank study (upright, with leeway and rudder angle) is still the only dinghy yaw-moment data read, and no dinghy hull-only moment against heel with numbers was found.

### Cited Findings
- Lindstrand, Peter and Finnsgård (2014): CFD of a Laser with appendages and leeway, against SSPA bare-hull tank tests. The heel and trim series was not completed, simulations including leeway could not use the verified grid layout, their errors could not be estimated, and bare-hull results at 4 kn were about 20 % below test data. — [paper](https://www.scitepress.org/Papers/2014/51911/51911.pdf) (local text read)
- The underlying Chalmers thesis (Peter and Lindstrand Levin, 2014) likewise could not determine the best heel and trim; several simulations were incomplete or unreliable. Only the record page was read; the PDF (15.91 MB) was too large for the fetch tool. — [Chalmers ODR record](https://odr.chalmers.se/items/eb4167c0-4e0c-47cb-bf3e-3360c56d8bda/full)
- Pennanen (thesis, "Optimal sailor position on an Olympic dinghy"): CFD of a Laser at 2 to 5 kn with leeway fixed for each speed, a VPP, 45 deg true wind angle; side findings on centreboard, rudder and hull interaction. No side-force or yaw numbers were seen (abstract only). — [Chalmers ODR record](https://odr.chalmers.se/items/4efa3876-7058-4827-a022-3210040668da/full), handle https://hdl.handle.net/20.500.12380/248456
- Pennanen et al. (2016), "Numerical prediction of the best heel and trim of a Laser dinghy": heel/trim CFD at 2-5 kn plus an inverse VPP. Seen only as a search summary; no side force or yaw values seen. — [Chalmers record](https://research.chalmers.se/publication/234579)
- 470 (MEASURED, 1/5 tank, upright): the authors say the hull alone gives a weather-helm moment, the rudder reverses the trend and the board brings back a small weather-helm trend. Values read by eye earlier: N' (N / 0.5 rho V^2 L^2 D, L = 4.4 m, D = 1.08 m) at 4 / 10 deg leeway: hull +0.0006 / +0.0015; hull+rudder -0.0023 / -0.0053; all +0.0015 / +0.0013. Y' (F / 0.5 rho V^2 L D): hull 0.001 / 0.002-0.003; hull+rudder 0.007 / 0.018; all 0.030 / 0.076. — [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- 470 heel effect on the hull moment is described only qualitatively (weather helm from hull asymmetry, growing with heel). — [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- QUALITATIVE, model yacht (not a dinghy): an AMYA article reports P. Raynaud's pool tow of an IOM hull at about 1 m/s heeled 10, 20 and 30 deg; the hull turned to the weather side, with a tighter radius at more heel. No forces or radii are given. The author states that nobody knows how to calculate this luffing moment from the lines plan. — [onemetre.net, Balance part II](https://onemetre.net/Design/Balance,%20part%20II%20(AMYA%20MY%20188)/Balance%20part%20II%20(AMYA%20MY%20188).htm)

### Inferences
- ARITHMETIC from the 470 values: the force application point ahead of the hull reference centre is x = (N'/Y') x L. All-up: about 0.22 m at 4 deg and 0.075 m at 10 deg (0.05 and 0.017 hull lengths). Hull alone: very roughly 2-3 m ahead, that is mostly a couple with little side force (Y' is read very coarsely).
- ARITHMETIC: at an assumed 2.5 m/s in fresh water the 470 hull-only moment would be about 40 Nm at 4 deg and 100 Nm at 10 deg. The paper does not state its test speed, so this is only an order of magnitude. Scaled to a shorter ILCA it should be smaller.
- The Raynaud tow supports the sign of a heel-only hull moment (to windward for leeward heel, at zero sail force), not its size at ILCA scale.

### Gaps
- No Laser/ILCA, Finn, 420, Optimist, International 14 or Moth hull test with leeway or heel giving yaw moment was found (search not exhaustive).
- Clark's Laser thesis and the 2025 ILCA 7 tack paper are now local in ResearchMaterial/ (on-water rudder data, not hydrodynamic hull data); they were not analysed here.
- Access refused, not worked around: core.ac.uk copy of a Chalmers thesis (HTTP 403, https://core.ac.uk/download/80717962.pdf); Aalto repository (bot-protection page, https://aaltodoc.aalto.fi/items/15f6598c-2b28-4e86-94f8-7fe7adf84f84). Too large for the fetch tool: https://odr.chalmers.se/bitstreams/026b1ac5-d8e5-4d3b-acc3-b6224c9ba69f/download, https://research.chalmers.se/publication/519549/file/519549_Fulltext.pdf, https://matheo.uliege.be/bitstream/2268.2/16414/4/Master_Thesis_GOURNAY_Lazare.pdf. A person could open these in a browser.

## 2. How large is the heel-induced hull yaw moment, and is there an applicable empirical formula?

### Takeaway
The only formula found applied to a Laser is Day's Munk-moment fit: about 15 Nm upright and 26 Nm at 20 deg heel at 2.5 m/s and 4 deg leeway. It is zero at zero leeway, rests on yacht theory, and no validated heel-only dinghy formula was found.

### Cited Findings
- MODEL (Day eqs 13-14): N = (pi/2) rho V^2 lambda * integral of h(x)^2 C(x) dx; for the Laser the integral is fitted as N0 (1 + 0.00966 phi_deg + 0.00134 phi_deg^2), N0 = 0.0002164 Delta - 0.014572, Delta = total displacement in kg, from free-trim hydrostatics at three displacements and five heel angles. Day attributes the method to Keuning and Vermeulen (2003). — [Day 2017 sec. 3.3](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- MODEL (Day eqs 11-12): zero-lift drift angle lambda0 = (0.405 (Bwl/Tc) phi)^2; heel lift factor c_heel = 1 - 0.382 phi (phi in radians); hull factor c_hull = 1 + 1.80 Tc/b; foil effective angle = lambda - lambda0 (rudder also minus rudder angle and downwash a0 sqrt(CL_k/AR_k)); rudder inflow 0.9 V; foil centres of pressure on the quarter chord at 43 % of each foil's total draught. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Laser form ratio Bwl/Tc is about 12.3 / 11.8 / 11.2 at 150 / 160 / 170 kg, inside the Delft series span 2.46-19.38 quoted for resistance. — [Day 2017 Table 2](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Yaw balance changes Day's predicted upwind speed by about 1.0 % on average. — [Day 2017 sec. 6.3](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Keuning and Vermeulen (2003) is based on Delft Systematic Yacht Hull Series yaw-moment measurements against speed, heel and leeway; abstract/search summaries say heeling adds a considerable yaw moment through asymmetry. A garbled search snippet suggests the paper extrapolates measured yaw moment to zero leeway to get a heel term; treat as unverified. — [SciSpace copy](https://scispace.com/pdf/the-yaw-balance-of-sailing-yachts-upright-and-heeled-16uye8jsx2.pdf), [TU Delft publication page](https://research.tudelft.nl/en/publications/the-yaw-balance-of-sailing-yachts-upright-and-heeled/)

#### Target table (ARITHMETIC from Day eq. 13-14, fresh water rho = 1000, leeway 4 deg; moment is linear in leeway)
Source of formula: [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf). Values in Nm.

| Delta | V (m/s) | heel 0 | 10 | 20 | 30 |
|---|---|---|---|---|---|
| 167 kg (N0 = 0.02157) | 2.0 | 9.5 | 11.6 | 16.4 | 23.6 |
| 167 kg | 2.5 | 14.8 | 18.2 | 25.6 | 36.9 |
| 167 kg | 3.0 | 21.3 | 26.2 | 36.8 | 53.1 |
| 175 kg (N0 = 0.02330) | 2.0 | 10.2 | 12.6 | 17.7 | 25.5 |
| 175 kg | 2.5 | 16.0 | 19.7 | 27.6 | 39.9 |
| 175 kg | 3.0 | 23.0 | 28.3 | 39.8 | 57.4 |

Heel multipliers: 1.00, 1.23, 1.73, 2.50 at 0, 10, 20, 30 deg.

#### Zero-lift drift angle (ARITHMETIC, Bwl/Tc = 11.23)
| heel | lambda0 | c_heel |
|---|---|---|
| 0 | 0 | 1.00 |
| 10 | 0.63 deg | 0.93 |
| 20 | 2.5 deg | 0.87 |
| 30 | 5.7 deg | 0.80 |

### Inferences
- Units of lambda0: with phi in radians the result is only sensible if read as degrees (read as radians it would be 2.5 rad at 20 deg heel; with phi in degrees it is thousands). This is a plausibility argument; the unit was not found stated in the text read.
- If lambda0 is applied, the foils need lambda0 more leeway for the same side force, and the Munk moment (proportional to total leeway) then rises too. Example at 2.5 m/s, 20 deg: 2.5 deg extra leeway adds about 16 Nm (25.6 x 2.5/4) to the hull moment. This is the only heel-driven "asymmetry" mechanism in Day's chain; it still gives no moment at zero leeway.
- Extrapolation warnings: the 30 deg column rests on a quadratic fit and a yacht method; no check against any measurement at dinghy size exists. Planing flow (above roughly 3.5-4 m/s) is further from slender-body assumptions.
- Reasonable use as targets: hull moment from leeway is of order 10-60 Nm at 2-3 m/s, small against sail moments of 100-300 Nm in the project's helm probe. The heel-only term is unknown and should be a free, clearly labelled uncertainty, with sign to windward.

### Gaps
- No readable formula for hull yaw moment at zero leeway against heel. Keuning and Vermeulen (2003) and Keuning and Verwerft (2009) full texts were not read: a TU Delft repository record returned HTTP 403 (https://repository.tudelft.nl/record/uuid:3eac778a-8b41-43e4-ae6c-1b14a370df46), two file links returned 404, and the SciSpace link returned an empty page. Other repository pages there were not tried after the refusal. Opening the 2003 paper in a browser is the single most useful next step for this question; its validity range must be checked against a Laser (keel yachts).
- Masuyama-type manoeuvring derivatives with a heel term in N (N'phi): no values found.

## 3. Centreboard and rudder: aspect ratio, surface effects, centre of pressure, downwash, transom rudder lift

### Takeaway
The class rules drawing gives enough geometry to estimate board and rudder lift and centre of pressure. Measured full-scale Finn transom rudders give a linear side force to at least 10 deg and ventilate at 20 deg in many cases, a useful scale check for an ILCA rudder.

### Cited Findings
- ILCA measurement diagram, p. 34 ("not to scale"; the diagrams are stated to be guides to replacement): centreboard chord 341 mm measured square to the blade edges, 680 mm along the trailing edge up to the keel line, 135 mm offset between the bottom corners (square-to-edge station), bottom corner radius 60 mm, maximum thickness 33 mm. Rudder: chord 203 mm, trailing edge maximum 527 mm, pivot-to-bottom-tip maximum 635 mm, 66 mm bottom-corner offset, maximum 78 deg between rudder-head bottom edge and blade leading edge, maximum thickness 20 mm. — [ILCA Class Rules, July 2026 file, diagrams p. 33-34](https://ilcasailing.org/wp-content/uploads/2026/07/ILCA_Class-Rules-2026-July-2026-MR.pdf)
- Rule 15: the blade must be kept fully down while racing (except in water under 1.5 m); the leading edge may be cut where it touches the spacing pin to reach the 78 deg angle, and the pin may be taped to limit it to 78 deg; pintle spacers may lift the head; blade plus padding at most 20.3 mm. — [ILCA Class Rules](https://ilcasailing.org/wp-content/uploads/2026/07/ILCA_Class-Rules-2026-July-2026-MR.pdf)
- Finn rudders, MEASURED full scale, SSPA tank, hull dummy fixed upright with no leeway, 240 kg draught, transom edge touching still water, V = 2.315 m/s: side force at corrected angle 1 / 2 / 5 / 10 deg for rudder 1: 19.4 / 38.8 / 96.9 / 194 N; across seven rudders 173-196 N at 10 deg (214 N for rudder 1 moved aft with a spacer). Drag at 10 deg 16.7-22.8 N. — [Persson et al. 2018, Table 5](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2018-04__Persson_et_al___Performance_Evaluation_and_Ranking_of_7_rudders.pdf)
- Same tests: moving the rudder axis from 16 to 30 mm behind the transom let the transom wave climb higher on the blade, increasing side force and drag; in +/-20 deg oscillation, visually identified ventilation occurred in 0 to 100 % of maximum deflections depending on rudder (spacer version 100 % against 50 % without), yet no clear drop appeared in the force time series. Class limits there: chord at most 365 mm, axis 10-30 mm behind transom. — [Persson et al. 2018](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2018-04__Persson_et_al___Performance_Evaluation_and_Ranking_of_7_rudders.pdf), [Chalmers record](https://research.chalmers.se/publication/505707)
- 470 rudder, MEASURED tank at zero leeway: side force and yaw moment linear to about 15 deg, then level while drag rises. — [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- MODEL (Day): lift slope printed as 5.7 AR_E / (1.8 + cos(L) sqrt(AR_E^2/cos^4(L) + 4)) with AR_E = 2 x span / mean chord and L the sweep (the local text extraction shows the bracketing imperfectly; check the page). Foil centre of pressure: quarter chord at 43 % of total draught. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- QUALITATIVE/rule of thumb (model yachts): board downwash makes a "neutral" rudder carry lee helm relative to the local flow; the author's ballpark is about 5 deg downwash at 30 deg heel for keel aspect ratio 1.0. He calls these estimates and the relation debated. — [onemetre.net, Weather helm](https://www.onemetre.net/Race/Weather%20helm%20(AMYA%20MY%20182)/Weather%20helm%20(AMYA%20MY%20182).htm)
- The project's own documentation states its blade sizes are measured from the 3D mesh: board span 0.709 m, area 0.264 m^2, AR 3.0 (hull as end plate); rudder span 0.747 m, area 0.152 m^2, AR 4.8; downwash 60 % of far-wake value. — local file `docs/hydrodynamics.md` section 6

### Inferences
(ARITHMETIC from the rules drawing; assumes the drawn keel line is parallel to the bottom edge and blades fully down; accuracy no better than the drawing, which is not to scale)
- Board: sweep about atan(135/341) = 21.6 deg; area below keel line about 0.341 x 0.680 = 0.232 m^2; vertical span about 0.63 m; horizontal chord about 0.37 m; geometric AR 1.7; effective AR with hull image 3.4. Day's slope then about 3.3 per rad, times c_hull about 1.34 for Tc = 0.12 m (Tc is my assumption from Bwl/Tc and an assumed beam on waterline).
- Rudder: blade below the head at most about 0.203 x 0.527 = 0.107 m^2 if all of it is immersed; vertical span about 0.50-0.52 m for 12-18 deg sweep; geometric AR about 2.4; AR with an image plane about 4.7-5.0 (an image plane is doubtful for a transom rudder that pierces the surface and can ventilate). Day's slope about 3.8-3.9 per rad.
- Rudder side force per degree at 0.9 x 2.5 = 2.25 m/s: about 18 N/deg (Day slope, 0.107 m^2, no hull factor). With an assumed 1.8-2.0 m lever from the boat's mass centre this is about 33-37 Nm/deg. The earlier report quoted roughly 47 Nm/deg for the simulator.
- Finn cross-check: 19.4 N/deg at 2.315 m/s means CL x A of about 0.42 m^2 per rad (q = 2676 Pa). The ILCA estimate above is about 0.41 (3.85 x 0.107). The Finn rudder is a different, larger blade and its area was not read, so this is a magnitude check only.
- Scaled by V^2, Finn rudder side force at 10 deg would be about 145 N at 2 m/s and 325 N at 3 m/s.
- Centre of pressure depth with Day's 43 % rule: board total draught about 0.12 + 0.63 = 0.75 m, so about 0.32 m below the waterline; rudder about 0.22 m below for a 0.5 m draught.
- Possible discrepancy to check in the project: the simulator's rudder (0.747 m span, 0.152 m^2) is longer than the rules allow below the head (trailing edge max 527 mm; pivot-to-tip max 635 mm), and its board area (0.264) is about 14 % above the 0.232 m^2 estimate. The mesh measure may include parts inside the rudder head or above water, or the mesh may be oversize; I did not inspect the mesh or code. A rudder too large by that amount would lower the helm angle needed for a given moment.
- Downwash: because lambda0 and downwash both change the rudder's local inflow, the helm angle (relative to hull centreline) is not equal to rudder angle of attack; compare targets in lift (N) as well as in degrees.

### Rudder lift needed (order of magnitude)
- Required rudder side force = unbalanced yaw moment / lever. With an assumed lever of 1.9 m, each 50 Nm of net weather moment needs about 26 N of rudder side force, about 1.5 deg of extra rudder angle of attack at 2.5 m/s using the estimate above. This is ARITHMETIC with an assumed lever and the formula-based slope from [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf); rudder size from the [class rules](https://ilcasailing.org/wp-content/uploads/2026/07/ILCA_Class-Rules-2026-July-2026-MR.pdf).
- Combined centre of lateral resistance: no ILCA value exists in anything read. Compute it as (sum of F_i x_i + hull Munk couple) / sum of F_i; note the couple makes the effective point move forward as side force falls with heel. The only measured dinghy figure is the 470 all-up point above (0.22 to 0.075 m ahead of hull centre, 4 to 10 deg leeway, upright) from [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf).

### Gaps
- No measured Laser/ILCA centreboard or rudder lift curve was read. Day mentions that another Laser VPP used published Laser foil data with an effective span, but the data themselves were not found.
- No data on ILCA rudder ventilation onset angle or on effective aspect ratio of a transom-hung ILCA rudder with its wave.
- Day's downwash constant a0 was not found in the text read.
- Finn rudder area and span were not read, so no Finn lift coefficient is given.

## 4. Laser/ILCA geometry for the balance: positions, angles, rake, kick-up effect

### Takeaway
Class rules give blade outlines and the 78 deg rudder limit but, in the pages checked, no dimensioned fore-aft position for the daggerboard case or a mast rake; these need measuring on a boat or from a hull drawing.

### Cited Findings
- Rudder blade: maximum 78 deg between rudder-head bottom edge and blade leading edge; kept fully down while racing. — [ILCA Class Rules](https://ilcasailing.org/wp-content/uploads/2026/07/ILCA_Class-Rules-2026-July-2026-MR.pdf)
- Deck diagram p. 33 (guide only, distances chained from the transom): transom width fittings 965 min / 1067 max mm; fitting positions from the transom 684-796, 2426-2538, 2903-2947 and 3848-3961 mm. It does not label a centreboard-case position. — [ILCA Class Rules, p. 33](https://ilcasailing.org/wp-content/uploads/2026/07/ILCA_Class-Rules-2026-July-2026-MR.pdf)
- The ILCA 4 bottom section has about 5 deg aft pre-bend (not the ILCA 7). — [ILCA Class Rules](https://ilcasailing.org/wp-content/uploads/2026/07/ILCA_Class-Rules-2026-July-2026-MR.pdf)
- Day uses an equivalent mast rake of 11 deg at centre-of-effort height upwind, from photographs of Lasers, to include mast bend. — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)

### Inferences
- 78 deg between a horizontal head edge and the leading edge would mean about 12 deg aft rake of a fully down blade; the drawing's own bottom-corner offset suggests about 18 deg if the bottom edge were horizontal. The actual angle to the waterline depends on pintle/transom rake and boat trim, which were not found.
- Kick-up effect (geometry only): raking the blade a further 5 deg moves a centre of pressure about 0.35 m below the pivot roughly 3 cm aft. That barely changes the yaw lever (about 3 cm on about 1.9 m, under 2 %), so the helm angle needed hardly changes, but it lengthens the arm about the steering axis and so makes the tiller noticeably heavier. A half-raised blade also loses wet span and lift slope. No measured ILCA tiller force was found.
- Raising the daggerboard moves its centre of pressure up and, because the blade is raked, changes its fore-aft position; if the board slid along its own 21.6 deg raked axis, its centre would move forward about 0.37 m per metre slid. The case angle was not verified, so do not use this without measuring.

### Gaps
- Fore-aft positions of daggerboard slot, mast step and rudder axis relative to transom, mast rake angle for ILCA 7, and rudder pintle rake: not found as stated numbers. Measuring them on a real ILCA (tape from transom, inclinometer) is straightforward.
- The class-rules PDF was text-extracted and only diagram pages 33-34 were inspected visually; other diagram pages and the construction manual (not public) were not checked.
