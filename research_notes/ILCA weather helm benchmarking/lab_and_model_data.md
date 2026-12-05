# Lab and computational data for benchmarking the parts of the ILCA 7 yaw balance

Compiled 2026-12-04. Labels: MEASURED = tank, tunnel or on-water data; FITTED = regression of measured data; MODEL = formula, VPP or CFD output; 2ND-HAND = only seen as quoted by another source or in a search summary. "Read from figure" values are eye readings from rendered pages (roughly +/-0.01 on sail coefficients, +/-0.0005 on 470 hull N', coarser on small values) and are not tabulated by the authors.

Short names and URLs:
- [Day2017] Day, "Performance prediction for sailing dinghies", Ocean Engineering. Open: https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf (also local in ResearchMaterial/).
- [DayNixon2014] Day and Nixon, Laser hull resistance (IJSCT 2014). Local PDF in ResearchMaterial/; record: https://pureportal.strath.ac.uk/en/publications/measurement-and-prediction-of-the-resistance-of-a-laser-sailing-d (URL taken from a reference list, not opened).
- [ILCA-WT] "Wind-Tunnel Investigation of the ILCA 7 MKII Sail in Downwind Conditions", J. Sailing Technology 2023. https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf (local copy in ResearchMaterial/ was read).
- [Zenodo] ILCA 7 downwind coefficient data set: https://zenodo.org/records/7905073
- [Masuyama470] Masuyama and Ogihara, "Science of the 470 Sailing Performance", J. Sailing Technology 2020, 5(1) 20-46. https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf
- [Wolfson] Prince and Claughton, yacht hull-sailplan balance (INNOV'SAIL 2013). https://generic.wordpress.soton.ac.uk/wolfsonunit/wp-content/uploads/sites/508/2024/02/INNOVSAIL2013MPARC.pdf
- [Chalmers2014] Lindstrand, Peter, Finnsgard, CFD of appendages and leeway, Laser hull. https://www.scitepress.org/Papers/2014/51911/51911.pdf

## Which sources contain measured yaw moment or rudder angle, versus only formulas or model output?

### Takeaway
No open source found gives measured hydrodynamic yaw moment, centre of lateral resistance or heel-induced hull yaw moment for a Laser/ILCA hull. The best measured substitutes are the 470 tank data (hull / hull+rudder / hull+board+rudder yaw moment against leeway and rudder angle, upright), the ILCA 7 downwind wind-tunnel yaw moments (with heel and kicker), and 470 sloop wind-tunnel yaw moments upwind with heel; measured Laser on-water rudder angle exists (Clark 2014 thesis) but its repository refused automated access.

### Cited Findings

Source classification
| Source | Boat | Yaw moment | Rudder angle | Status |
|---|---|---|---|---|
| Masuyama470 Figs 12, 13, 15, 20, 28 | 470 | MEASURED hull (tank, 1/5) and sail (tunnel, 1/6) | MEASURED tank rudder sweep; tacking time histories (Figs 5-6) | open |
| ILCA-WT Figs 22-24, 27 + Zenodo | ILCA 7 | MEASURED aero, downwind only | none | open |
| Day2017 Sec. 3.3, 6.3 | Laser | MODEL (Delft/Keuning formulas) | solved in VPP; no rudder-angle values or figure found in the text/figure list | open |
| Clark 2014 thesis | Laser | none known | MEASURED on water (per Day2017) | repository refused fetch |
| Chalmers2014 | Laser hull | no usable yaw/side-force numbers | none | open |
| DayNixon2014 | Laser hull | none (upright resistance only) | none | local |
| Wolfson 2013 | superyacht | method (tank+tunnel) | MODEL output (VPP) from measured inputs | open |
| Keuning and Vermeulen 2003; Keuning and Verwerft 2009 | yachts (Delft) | FITTED/formula, compared with measurement | - | full text not obtained |
| Carrico 2005, Binns et al. 2002 | Laser | MODEL | Binns: simulator | not obtained (2ND-HAND) |

- Day2017 solves yaw equilibrium by varying rudder angle; the hull/foil yaw moment is entirely from Keuning and Verwerft 2009 plus the Keuning and Vermeulen 2003 centre-of-pressure and Munk-moment rules. No Laser leeway/yaw tank data are used. — [Day2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Day2017 result: imposing yaw balance raises predicted upwind speed by about 1.0 % on average; downwind VMG changes by less than 0.05 % (Fig. 13); heel changes very little downwind (Fig. 14). MODEL. — [Day2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Clark (2014) instrumented a Laser on an inland lake in Melbourne and measured GPS speed/track, apparent wind at the bow, mast rotation (sail angle) and rudder angle. 11 laps, mean true wind 12.53 kn (lap means 10.68 to 13.86 kn); uncertainty about 0.5 kn boat speed, +/-1.1 kn wind speed, up to +/-3 deg wind direction upwind; daggerboard position not recorded; manoeuvres apparently not separated from steady sailing. Day uses only the speed polars. — [Day2017 Sec. 6.1](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Clark's thesis record is https://eprints.utas.edu.au/18684/ (redirects to figshare.utas.edu.au, which returned HTTP 403; not pursued). A search summary says a full PDF of about 3 MB is listed. Whether it plots rudder angle was not verified. — [UTas record](https://eprints.utas.edu.au/18684/)
- 2ND-HAND (search summary): Binns et al. "Verification and validation of an active sailing simulator" describes rudder-angle measurement with an encoder belt and a maximum of about 40 deg in manoeuvres, full scale and simulated. — [ResearchGate listing](https://www.researchgate.net/publication/257247271_Verification_and_validation_of_an_active_sailing_simulator)
- 2ND-HAND (search summary): a 2025 Applied Sciences paper instrumented an ILCA 7 with a rudder-angle potentiometer and presents upwind tacking data. — [doi 10.3390/app15158629](https://doi.org/10.3390/app15158629)
- Day2017 on Carrico (2005): Laser VPP with upright resistance from towing a full-scale boat along a canal and foil side force from published Laser foil data with an effective span; sail coefficients from Marchaj. — [Day2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Day2017 on Binns et al. (2002): unsteady Laser simulator VPP with surge, sway, heel and yaw equations; Delft upright resistance; foil coefficients from Lewis (1989); sail coefficients from Marchaj Finn data corrected for aspect ratio. — [Day2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Chalmers2014 is a CFD study with a towing-tank bare-hull comparison. Its heel/trim series with appendages and leeway was not completed; grid settings used in the main study could not be validated; bare-hull CFD under-predicted resistance (about 20 % in the 4 kn heel cases). It is not usable as a yaw or side-force benchmark. — [Chalmers2014](https://www.scitepress.org/Papers/2014/51911/51911.pdf)
- The Taylor thesis (local, ResearchMaterial/) is about hiking loads / pose capture; a text search found no yaw-moment, rudder-angle or weather-helm data (it notes rudder and mast angle measurements would be needed for a dynamic VPP). — local file `ResearchMaterial/Taylor_Thesis_accepted_corrections_e_thesis.pdf` (text extraction; figures not inspected)

### Inferences
- For a Laser, the hydrodynamic half of the yaw balance can currently only be checked against (a) another dinghy's tank data (470) and (b) yacht-derived formulas. Agreement with Day's formulas would be a model-to-model comparison, not validation.
- Clark's rudder-angle record is the most valuable single missing item; a person can try the UTas record in a normal browser.

### Gaps
- No measured Laser/ILCA hull side force or yaw moment with leeway/heel (tank, rotating arm, PMM or CFD) was found. Rotating-arm or PMM yaw-rate derivatives for any dinghy: nothing found.
- No measured hull-only heel-steering moment at zero leeway for any dinghy was found with numbers.
- No upwind ILCA wind-tunnel data with yaw moment found. ILCA-WT covers apparent wind angles 150 to 190 deg only.
- Flay (1992), 1/6 Laser wind tunnel (https://eprints.soton.ac.uk/46414/) was not fetched: eprints.soton.ac.uk refused another document with HTTP 403. Whether it reports yaw moment or CE is unknown.

## What applicability limits (hull shape, Froude number, heel, leeway) apply to a light planing dinghy?

### Takeaway
The Delft-based chain used by Day is only partly in range for a Laser: level-trim hull parameters are inside the series, but Froude limits stop at about planing onset, trimmed hulls fall outside, and the series under-predicts the Laser's measured residuary resistance. The side-force/yaw formulas come from displacement-type keel yachts and have no verified validity for a planing dinghy.

### Cited Findings
- Delft residuary-resistance coefficients are tabulated for Fn 0.15-0.75, about 1.8-8.8 kn for the Laser; the trim-correction coefficients for Fn 0.25-0.6 (about 3-7 kn). — [DayNixon2014](https://pureportal.strath.ac.uk/en/publications/measurement-and-prediction-of-the-resistance-of-a-laser-sailing-d)
- Laser form ratios (order: LCBfpp/Lwl, Cp, vol^(2/3)/Aw, Bwl/Lwl, LCBfpp/LCFfpp, Bwl/Tc, Cm, last column as printed): 150 kg 0.535, 0.546, 0.100, 0.291, 0.946, 12.262, 0.755, 0.141; 160 kg 0.532, 0.552, 0.103, 0.291, 0.941, 11.755, 0.757, 0.143; 170 kg 0.529, 0.558, 0.106, 0.291, 0.937, 11.234, 0.759, 0.145. Delft min: 0.500, 0.521, 0.079, 0.170, 0.930, 2.460, 0.646, 0.120; max: 0.579, 0.580, 0.265, 0.366, 1.002, 19.380, 0.790, 0.230. Column labels come out scrambled in text extraction; check against the table. — [Day2017 Table 2](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Level-trim Laser is inside the Delft parameter range; the two bow-down trims fall outside in Cp, and all three trimmed conditions outside in LCB/LCF. The Delft method under-estimates Laser residuary resistance, particularly at 3-5 kn (Fn 0.25-0.425), and under-estimates weight sensitivity by more than a factor of three at worst. — [DayNixon2014](https://pureportal.strath.ac.uk/en/publications/measurement-and-prediction-of-the-resistance-of-a-laser-sailing-d)
- The Delft induced-resistance model is based on tests with zero rudder angle; Day adds a separate rudder lift/induced-drag correction. — [Day2017 Sec. 3.4](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Day's model neglects waves; sail coefficients are ORC "low lift" yacht mainsail values, which he says need further confirmation for dinghies. — [Day2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- 470 hull: Lwl 4.4 m, draught with board 1.08 m, wetted area 4.52 m2, very flat hull whose wetted shape depends strongly on trim and heel. Resistance-coefficient peak at Fn 0.5-0.6; semi-planing Fn 0.63-0.94 (8-12 kn). Heave and trim change strongly through this range. The text does not state speed or Froude number for the leeway/rudder tank tests (Figs 12-15). — [Masuyama470](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- 470 tank rudder sweep: side force and yaw moment follow the linear fit to about +/-15 deg rudder, then stay flat (stall) while drag keeps rising. — [Masuyama470 Fig. 15](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- ILCA-WT limits: 1/7 scale; model sail area 0.144 m2; blockage up to 7.0 %, corrected with RANS CFD (no formal validation, typical 10 % computed-vs-measured drive-force difference); turbulence 2 % from a grid, no atmospheric boundary-layer simulation; Reynolds number a factor sqrt(7) low; mast radius slightly small; repeatability about 2.9 % standard deviation. Light case (full-scale AWS 4 m/s): 315 configurations, 5 apparent wind angles in 150-190 deg, sheet 60-120 deg, 3 heel angles (0, 10, 20 deg), 3 kicker trims. Strong case (7 m/s): 180 deg, zero heel, sheet 60-90 deg only. — [ILCA-WT](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- ILCA-WT authors flag one probably erroneous point in the strong-wind drive-force data (medium kicker). — [ILCA-WT](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- Wolfson practice for tank tests: at each speed/heel, leeway sweep on both tacks with a plausible fixed rudder angle (e.g. 2-4 deg), then rudder sweep (2, 4, 6, 8 deg) near sailing side force; testing only at zero rudder gives every point the wrong rudder angle. CLR is reported as % Lwl aft of FP and depends on side force and rudder angle. — [Wolfson](https://generic.wordpress.soton.ac.uk/wolfsonunit/wp-content/uploads/sites/508/2024/02/INNOVSAIL2013MPARC.pdf)

### Inferences
- With Lwl about 3.8 m, Fn 0.75 is about 4.6 m/s (8.9 kn), matching DayNixon's statement. Reaching in a breeze is outside the Delft range.
- The Keuning formulas were derived on keel yachts with far smaller Bwl/Tc typical values and deeper canoe bodies than a planing dinghy. Bwl/Tc of about 11-12 is inside the stated Delft min/max for resistance, but that does not show the side-force/yaw regressions were fitted over that range.
- A Munk-type slender-body moment assumes small leeway, attached flow and a displacement-like hull; at planing speeds the pressure distribution changes, so treat it as a low-speed estimate.
- The 470 differs from an ILCA (jib, pivoting centreboard, longer and heavier, different foil positions); compare dimensionless slopes and lever arms as fractions of length, not absolute moments.

### Gaps
- Original validity ranges of Keuning and Vermeulen 2003 / Keuning and Verwerft 2009 for heel, leeway and Fn were not read (see next section on access).

## Which are openly accessible, with URL, and which figures/tables hold the numbers? Give the numbers and formulas where readable.

### Takeaway
Readable and open: Day2017 (formulas), Masuyama470 (measured hull and sail yaw data in figures), ILCA-WT plus a CC BY 4.0 Zenodo table (ILCA yaw moments), and Wolfson (method). The Delft/Keuning originals, Flay 1992 and Clark 2014 were not retrieved.

### Cited Findings

#### A. Day2017 yaw-balance formulas (MODEL), Sec. 2.1, 2.3, 3.3, eqs 11-14
Source for all of A: [Day2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Daggerboard lift (eq 11): L_k = (dCL_k/da) * c_hull * c_heel * a_eff,k * 0.5 rho V_k^2 * A_lat,k.
- Lift slope as printed: 5.7 AR_E / (1.8 + cos(L) * sqrt( (AR_E^2/cos^4 L)^2 + 4 )), L = sweep. AR_E = 2 b_k / c_mean.
- c_hull = 1 + 1.80 (T_c / b_k). c_heel = 1 - 0.382 phi (phi in radians). V_k = boat speed.
- a_eff,k = lambda - lambda0, with lambda = leeway and zero-lift drift angle lambda0 = (0.405 (B_wl/T_c) phi)^2.
- Rudder (eq 12): same form; a_eff,r = lambda - lambda0 - delta_r - PHI; downwash PHI = a0 * sqrt(CL_k / AR_eff,k) (a0 value not given in the text read); V_r = 0.9 V_boat.
- Foil centres of pressure (from Keuning and Vermeulen 2003): quarter-chord line at 43 % of the total draught of each foil (waterline to foil tip).
- Hull Munk moment (eq 13): N = (pi/2) rho V^2 lambda * integral over -Lwl/2..Lwl/2 of h(x)^2 C(x) dx; h = local draught; C(x) = 3.33 c_ys^2 - 3.05 c_ys + 1.39; c_ys = local sectional area coefficient.
- Laser fit (eq 14): N = N0 (1 + 0.00966 phi_deg + 0.00134 phi_deg^2), with N0 = 0.0002164 D - 0.014572, D = total displacement in kg (fitted to eq 13 on free-trim hydrostatics, 3 displacements, 5 heel angles).
- Sail CE: ORC method with foot-curve correction, 36.4 % of luff length above the boom; longitudinal 33 % of foot length aft of the luff; equivalent mast rake of 11 deg at CE height upwind (from photographs of Lasers, accounts for mast bend moving CE aft).
- Depowering: CE height above boom Z* = Z (1 - 0.1 t) per the extracted equation (4), t = TWIST; at the baseline crew in 15 kn, t = 0.186 is said to put CE at 32 % of sail height above the boom. Verify eq 4: 36.4 % x (1 - 0.1x0.186) gives 35.7 %, not 32 %, so the extracted coefficient or form is probably wrong.
- Twist drag factor C_twist = 8.0 (from Jackson 2001). FLAT limited to 0.6-1.0.
- Table 1, ORC low-lift mainsail (apparent wind angle: CL, viscous CD): 0: 0.000, 0.043; 7: 0.862, 0.026; 9: 1.052, 0.023; 12: 1.164, 0.023; 28: 1.347, 0.033; 60: 1.239, 0.113; 90: 1.125, 0.383; 120: 0.838, 0.969; 150: 0.296, 1.316; 180: -0.112, 1.345.
- Flay (1992) as quoted by Day (2ND-HAND, MEASURED): AWA 30 and 60 deg, heel 0-30 deg; upwind peak CL about 1.53 turbulent / 1.61 smooth on triangular area (1.36 and 1.30 on cloth area; the text's pairing of turbulent/smooth after correction reads "smooth and turbulent ... to 1.30 and 1.36" and is inconsistent); total CD about 0.27 (turbulent, cloth area, includes hull and spars, no crew) versus 0.20 from the ORC approach at 10 deg heel.

#### B. ILCA 7 wind tunnel, MEASURED, downwind (Figs 17, 22-27), values read from figures
Source for all of B: [ILCA-WT](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- Axes: origin at the undisturbed waterline, centre plane, at the mast's longitudinal position; x forward, y to port, z up. CF = F/(0.5 rho V^2 S); CM = M/(0.5 rho V^2 S c_CE), c_CE = 0.250 m model scale. Positive CMz is described as yaw moment to windward. Negative heel in the figures is the tested heel; the text says "positive heel is to leeward", so -10/-20 are windward heel. Side force: positive = to windward.

Yaw moment CMz, AWS 4 m/s, AWA 170 deg. Columns are sheet angle 60/70/80/90/100/110/120 deg.
| heel | kicker | CMz |
|---|---|---|
| 0 | loose | .215 .160 .125 .120 .135 .155 .200 |
| 0 | medium | .325 .245 .195 .195 .190 .210 .240 |
| 0 | tight | .385 .345 .290 .285 .280 .280 .305 |
| -10 | loose | .085 .025 .010 -.030 -.010 .020 .085 |
| -10 | medium | .205 .130 .065 .050 .040 .060 .140 |
| -10 | tight | .265 .215 .130 .125 .130 .135 .190 |
| -20 | loose | .000 -.120 -.145 -.165 -.155 -.125 -.065 |
| -20 | medium | .115 -.010 -.060 -.095 -.080 -.055 -.010 |
| -20 | tight | .160 .085 .030 -.010 -.010 .000 .065 |

Drive coefficient CFx, same case, heel 0 (Fig. 17):
| kicker | CFx at 60..120 |
|---|---|
| loose | 1.305 1.345 1.38 1.395 1.325 1.225 1.06 |
| medium | 1.265 1.365 1.41 1.435 1.39 1.285 1.155 |
| tight | 1.25 1.345 1.435 1.455 1.42 1.33 1.17 |

Strong case, AWS 7 m/s, AWA 180, heel 0, sheet 60/70/80/90 (Figs 25-27):
| kicker | CFx | CFy | CMz |
|---|---|---|---|
| loose | 1.328 1.370 1.379 1.316 | -.425 -.19 .055 .28 | .248 .219 .205 .205 |
| medium | 1.330 1.374 1.381 1.388 | -.48 -.25 -.035 .215 | .312 .266 .249 .251 |
| tight | 1.321 1.366 1.407 1.384 | -.50 -.30 -.065 .19 | .346 .311 .291 .284 |

- Authors' findings: yaw moment to windward increases with tighter kicker (more mast bend moves the aerodynamic centre toward the leech); windward heel reduces it; minimum near 90 deg sheet at 170 deg. — [ILCA-WT](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)
- Full data set: one text file, ILCA_7_MKII_SAIL_COEFFICIENTS_FOR_DOWNWIND_SAILING.txt, 21,966 bytes, licence CC BY 4.0. Only the record metadata was read; the file itself was not downloaded. — [Zenodo](https://zenodo.org/records/7905073)

#### C. 470 tank and tunnel data, MEASURED, values read from figures
Source for all of C: [Masuyama470](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- Hydrodynamic coefficients (eq 3): X', Y' = F/(0.5 rho_w V^2 L D); N' = N/(0.5 rho_w V^2 L^2 D); L = 4.4 m, D = 1.08 m; moment about hull centre (stated as 2.25 m ahead of the transom).
- Fig. 12, upright, rudder 0, at leeway 4 / 10 deg:
  - hull only: N' about +.0006 / +.0015; Y' about .001 / .002-.003.
  - hull + rudder: N' about -.0023 / -.0053; Y' about .007 / .018.
  - hull + board + rudder: N' about +.0015 / +.0013 (about .0018 at 8 deg); Y' about .030 / .076.
- Authors: hull alone gives a weather-helm (destabilising) moment; adding the rudder reverses the slope; board plus rudder returns to a small weather-helm slope.
- Fig. 13, force application point from N/Y at 4 deg leeway, board angle 90/60/30/0 deg: about +0.18 (text: about 0.2) / -0.09 / -0.40 / -1.33 m ahead of hull centre.
- Fig. 14: Y' vs leeway for four board angles; board at 90 deg: about .030 at 4 deg, .076 at 10 deg, .09 at 14 deg (flattening). Slope at 60 deg about 17 % lower.
- Fig. 15, leeway 0, rudder sweep: magnitude of Y' about .0075 at 5 deg, .0145 at 10, .019 at 15, .020-.021 at 20-30; N' about .004, .008, .0105, .0105-.0115. At 6 kn rudder drag about 5 kgf at 10 deg and 12 kgf at 15 deg, against about 19 kgf total upright resistance.
- Heel: only qualitative (hull asymmetry gives a weather-helm moment); wetted area about -20 % at 25 deg (Figs 16-17). No hull yaw moment against heel is given.
- Close hauled (AWA about 25 deg), heel 0: sail CE about 0.2 m ahead of hull centre (cited to Masuyama 2017, a Japanese book), matching the hydrodynamic point, so rudder angle about 0.
- Fig. 20, main+jib wind tunnel, port tack; negative CN = weather helm; moment about the mast. CN at apparent wind 20/30/40/50/60/70/80/90 deg:
  - heel 0: -.17 -.22 -.20 -.16 -.17 -.18 -.25 -.27
  - heel 20: -.20 -.30 -.36 -.37 -.43 -.48 -.55 -.59
  - heel 30: about -.19 -.27 -.39 -.40 -.45/-.51 -.50 -.56 (no clear 90 deg point)
  - at 30 deg, heel 0: CX about .40, CY about 1.35 (peak CY about 1.4 near 35 deg).
- Normalisation from eq 7: N_sail = 0.5 CN rho_a U_A^2 A^(3/2). Heel model (eq 6, described in text): force coefficients scale with cos^2(heel); CN adds the moment of drive force times the leeward CE offset z_CE sin(heel). Measured values fall below the model at 30 deg.
- Fig. 28, downwind with spinnaker, CN about the mast (experiment) about -.10, -.08, -.10, -.065, -.07, -.075, -.105 at apparent wind 75, 90, 105, 120, 135, 150, 165 deg; CFD is lower in magnitude (about -.05 to -.065).
- Figs 30-37: VPP compared with measured race/on-water speed; Figs 5-6 rudder angle in tacks up to about 45 deg.

#### D. Other
- Wolfson 2013: open; Figs 1-2 example tank sweeps and CLR vs side force and rudder angle, Fig. 5 CE longitudinal (% Lwl) and height (% mast) vs heeling force from tunnel, Fig. 6 VPP rudder angles (about -2 to +4 deg) for a large schooner. Method reference only. — [Wolfson](https://generic.wordpress.soton.ac.uk/wolfsonunit/wp-content/uploads/sites/508/2024/02/INNOVSAIL2013MPARC.pdf)
- Keuning and Vermeulen, "The yaw balance of sailing yachts upright and heeled" (CSYS 2003; IJSCT 2003, doi 10.3940/RINA.IJSCT.2003.B1.5031). TU Delft record https://repository.tudelft.nl/islandora/object/uuid:94167bf2-c912-482f-9a6a-ac139c5e7c5a returned HTTP 403; a scispace copy https://scispace.com/pdf/the-yaw-balance-of-sailing-yachts-upright-and-heeled-16uye8jsx2.pdf returned no content. Search results also list https://repository.tudelft.nl/file/File_cf4fb055-4e10-40be-a370-e5bc8c19f9b8 (apparently this topic, not opened) for manual browser access. — [search listing](https://www.semanticscholar.org/paper/The-Yaw-Balance-of-Sailing-Yachts-Upright-and-Keuning-Vermeule/344ab2de34b620867995a3fc6833f9c170d7d7b0)
- Keuning and Verwerft 2009 side-force method (19th CSYS, pp 19-29); record https://repository.tudelft.nl/islandora/object/uuid:d2653979-33b2-4c51-ac45-2101374107ba (not fetched after the repository's 403). 2ND-HAND: regressions from tank tests of over fifty Delft series models with varying speed, heel and leeway. — [TU Delft record](https://repository.tudelft.nl/islandora/object/uuid:d2653979-33b2-4c51-ac45-2101374107ba)
- Carrico 2005, "A velocity prediction program for a planing dinghy", 17th CSYS, pp 183-192, doi 10.5957/CSYS-2005-014: publisher page only; not retrieved. — [OnePetro](https://onepetro.org/SNAMECSYS/proceedings-abstract/CSYS05/2-CSYS05/D021S002R006/462967)
- Further Laser hydrodynamic leads named in ILCA-WT's references, not read: Harrison (2012) open-water tow tests of a Laser and de Meijer (2014) full-scale towing hydrodynamics (University of Auckland theses); Magnander (2022) MSc on the tunnel tests https://odr.chalmers.se/handle/20.500.12380/305825; Lindstrand and Peters (2014) heel/trim thesis https://odr.chalmers.se/items/eb4167c0-4e0c-47cb-bf3e-3360c56d8bda. — [ILCA-WT references](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)

### Inferences
All items below are this researcher's arithmetic or judgement, not published results.

470 lever arms from Figs 12 and 15 (x = N' L / Y', positive forward of hull centre):
- Full configuration at 4 deg: .0015/.030 x 4.4 = +0.22 m, consistent with the paper's "about 0.2 m" (checks the reading). At 10 deg: about +0.08 m, i.e. CLR moves aft as leeway grows.
- Hull alone: nearly a pure couple (Y' tiny); at 10 deg N' = .0015 corresponds to N = .0015 x 0.5 rho V^2 x 4.4^2 x 1.08, about 0.031 x 0.5 rho V^2 (m^3). Apparent arm over 2 m.
- Rudder increment (H+R minus H, 10 deg): about -.0068/.016 x 4.4 = -1.9 m. Board increment (all minus H+R): about +.0066/.058 x 4.4 = +0.5 m.
- Rudder sweep: x = -(.008/.0145) x 4.4 = about 2.4 m aft, consistent with a stern-hung rudder. Linear slope dY' about .0015 per deg.

470 sail check (Fig. 20): the heel increment at 30 deg apparent, dCN about -.09 x sqrt(A = 12.7 m2) = 0.32 m per unit force coefficient; divided by CX of about .38 gives a lateral CE shift of about 0.8-0.9 m at 20 deg, consistent with z_CE of about 2.5 m x sin 20. So eq 6-style "drive x z sin(heel)" is supported by this data set.

ILCA-WT caution (important before using it as a benchmark):
- Full-scale c_CE = 0.25 x 7 = 1.75 m; S = 0.144 x 49 = 7.06 m2.
- With side force ignored (small near 170-180 deg, but not checked at 170), the implied lateral offset CMz x 1.75 / CFx at 90 deg sheet, 170 deg, upright is only about 0.15 m (loose), 0.24 m (medium), 0.34 m (tight). With the boom at 90 deg one would expect the CE several tenths of a metre further outboard (0.33 x foot is about 0.9 m).
- The heel increment (about -0.15 in CMz per 10 deg) implies a lateral shift of about 0.19 m per 10 deg, i.e. a CE height of only about 1.1 m above the origin, against an expected 2.5 m or more.
- Both are low by a similar factor (about 2-2.5). Possible causes: a different reference length or area than assumed here, the moment transformation or mast-foot offset correction, or a misreading of the definitions. Check against the roll moment in the Zenodo file (CMx x c_CE / CFx at 180 deg should give CE height) before comparing absolute yaw moments. Relative effects of kicker and heel are safer than absolute values.
- Kicker effect as published: loose to tight adds about +0.165 in CMz at 90 deg sheet, upright (about +0.2 m of lever on the stated normalisation).

Day2017 formula checks:
- The printed lift slope has an extra square inside the root; the standard Whicker-Fehlner form is 5.7 AR/(1.8 + cos L sqrt(AR^2/cos^4 L + 4)). Probably a typesetting error.
- lambda0 = (0.405 (Bwl/Tc) phi)^2 with Bwl/Tc = 11.755 and phi = 20 deg in radians gives 2.76; it only makes sense if the result is in degrees (2.8 deg). Units are not stated in the text read; verify against Keuning and Verwerft.
- Eq 14 numbers: 160 kg gives N0 = 0.0201; heel multiplier 1.00, 1.23, 1.73, 2.50 at 0, 10, 20, 30 deg. N0 appears to be the integral of eq 13 (units m^3), not a moment, since eq 13 carries pi/2 rho V^2 lambda. On that reading, 4 kn, 4 deg leeway, upright gives about 10 N m, and about 17 N m at 20 deg heel.
- The odd (linear) heel term in eq 14 assumes positive heel to leeward. The Munk moment as written is proportional to leeway, so it gives no moment at zero leeway: it is not a heel-steering model at zero leeway.
- 11 deg equivalent rake at a CE height roughly 2.5 m above the mast foot would move CE about 0.5 m aft; the exact pivot and height used by Day are not stated.

Suggested benchmark order for the simulation's parts: (1) foil lift slopes and rudder stall against Day eqs 11-12 and 470 Figs 14-15; (2) hull-only yaw moment vs leeway against Day eq 13-14 and the 470 hull-only slope (non-dimensional); (3) combined CLR against the 470 Fig. 13 trend; (4) downwind sail yaw trend with heel and mast bend against ILCA-WT/Zenodo; (5) upwind sail CE shift with heel against 470 Fig. 20; (6) whole balance against Clark's rudder angle if obtained.

### Gaps
- No tabulated 470 data; all values are figure readings. Test speed, trim and any heeled tank runs are not reported.
- No measured longitudinal or vertical CE for an ILCA/Laser upwind; the only values found are Day's ORC-based assumptions and photo-based mast-rake estimate.
- No measured Laser daggerboard or rudder lift curves or centre of pressure found (Lewis 1989 and Carrico's "published Laser foil data" not retrieved).
- Keuning's heeled-yacht yaw formulas and their residual heel moment could not be read from a primary source.
