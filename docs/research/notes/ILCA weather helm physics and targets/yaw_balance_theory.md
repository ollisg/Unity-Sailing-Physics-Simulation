# Sailing yaw balance (weather helm) in VPPs and manoeuvring simulators, for checking an ILCA 7 simulation term by term

Research date 2026-12-04. Flat water, upwind. Not repeated here: the earlier project report (`docs/research/ILCA weather helm benchmarking.md`) already covers the missing ILCA rudder data, the 470 towing-tank trends and 470 heeled sail CN values, the ILCA downwind tunnel, and the check of Day's Munk formula against the simulator.

## Which yaw moment terms do established models include?

### Takeaway
The two usable open "recipes" are a VPP one (Day 2017, after Keuning: sail force at a geometric CE, daggerboard and rudder lift at fixed centres of pressure with downwash and wake, a Munk hull moment with a heel multiplier) and a manoeuvring one (Masuyama: sail force at the geometric CE, hull yaw derivatives in leeway AND heel, rudder with flow straightening and yaw-rate inflow, hull and keel yaw damping). The Masuyama form contains a measured heel-only hull yaw moment at zero leeway, which the Day form does not carry as a moment.

### Cited Findings

**Equilibrium frame**
- A 4-DOF VPP (WinDesign6, Wolfson Unit) solves surge, roll, sway and yaw (hydrodynamic yaw moment minus aerodynamic yaw moment = 0) by Newton-Raphson, with rudder angle as a free variable; hydrodynamic inputs are tabulated against speed, heel, leeway and rudder angle (resistance, side force, Mx, Mz) — [Prince and Claughton, INNOV'SAIL 2013](https://generic.wordpress.soton.ac.uk/wolfsonunit/wp-content/uploads/sites/508/2024/02/INNOVSAIL2013MPARC.pdf)
- The same paper lists as components: keel, bulb, rudders, daggerboards (viscous, induced, wave drag and interaction such as downwash and wake) and sails, mast and rigging windage and interaction; bare hull and mast windage are tested separately in the tunnel — [Prince and Claughton](https://generic.wordpress.soton.ac.uk/wolfsonunit/wp-content/uploads/sites/508/2024/02/INNOVSAIL2013MPARC.pdf)
- Day's Laser VPP converges yaw balance to |aero moment − hydro moment| < 0.01 Nm by varying rudder angle — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)

**Day 2017 (Laser) term list, exact formulas**
- Sail CE height: ORC approach with foot-curve correction, 36.4 % of luff length above the boom. Longitudinal CE: **assumed 33 % of foot length aft of the luff**. Mast bend: **equivalent mast rake of 11° at CE height**, read from photographs, used in the upwind yaw moment — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Depowering: TWIST lowers CE, Z*_CEb = Z_CEb (1 − t) (eq. 4); the baseline sailor in 15 kn has t = 0.186, CE at 32 % of sail height above the boom; extra induced drag uses C_twist = 8.0. No change of longitudinal CE with FLAT or TWIST appears in the text read — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Daggerboard lift (eq. 11): L_k = (dC_L/dα) · c_hull · c_heel · α_eff,k · ½ρV²·A_lat,k, with dC_L/dα = 5.7 AR_E / (1.8 + cosΛ · sqrt(AR_E²/cos⁴Λ + 4)), AR_E = 2b_k/c_k, c_hull = 1 + 1.80 T_c/b_k, c_heel = 1 − 0.382 φ (φ in rad), α_eff,k = λ − λ0, λ0 = (0.405 (B_wl/T_c) φ)², V_eff,k = V_boat — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Rudder lift (eq. 12): same form; α_eff,r = λ − λ0 − δ − Φ; downwash Φ = a0 · sqrt(C_L,k / AR_eff,k); **inflow speed 0.9 V_boat** — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Centres of pressure of daggerboard and rudder: **on the quarter-chord line at 43 % of each foil's total draft** below the waterline (after Keuning and Vermeulen 2003) — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Hull Munk moment (eq. 13): N = (π/2) ρ V² λ ∫ h(x)² C(x) dx over the waterline, h = local draught, C(x) = 3.33 c_ys² − 3.05 c_ys + 1.39 (c_ys = local section area coefficient) — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Laser fit (eq. 14): N = N0 (1 + 0.00966 φ_deg + 0.00134 φ_deg²), N0 = 0.0002164 Δ − 0.014572, Δ = total displacement in kg. Multiplier at 10/20/30° = 1.23 / 1.73 / 2.50 (arithmetic) — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Rudder drag due to deflection: C_Di = C_L²/(π AR_E), with a planform efficiency from Nita and Scholz and a cos²φ factor on aspect ratio — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)

**Masuyama manoeuvring model (4 DOF: surge, sway, roll, yaw), validated on tacks of three keel cruisers 6.45 to 10.4 m LOA**
- Hull plus keel yaw moment: N_H = (N'_V V' + N'_φ φ + N'_Vφφ V' φ² + N'_VVφ V'² φ + N'_VVV V'³) · ½ρ V_B² L² D, V' = −sin β, D = draft including fin keel, L = waterline length, moment expressed about midships — [Masuyama and Fukasawa 2011](http://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2011-01.pdf)
- Rudder: N_R = C_Nδ sin α_R cos δ cos φ · ½ρ V_B² L² D; α_R = δ − γ_R β − atan(l_R ψ̇ / U). γ_R = reduction of inflow angle, mainly keel downwash; it is not applied to the yaw-rate term; l_R = CG to rudder quarter chord — [Masuyama and Fukasawa 2011](http://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2011-01.pdf)
- Yaw-rate damping (eq. 12): N_ψ̇ = (2d_m/L)(2d_m/L − 0.54) ½ρ V_B L³ D − 2 a0 (h − h̄) ½ρ V_B A_F c̄² (first term canoe body, after Inoue et al. 1981; second fin keel from lifting surface theory; h̄ = (h0 + h_wb)/2; a0 = keel lift slope). Rudder damping comes only through α_R. Surge-yaw coupling: X_Vψ̇ = m'_y (C_m − 1) ½ρ L² D, C_m = 0.3 — [Masuyama and Fukasawa 2011](http://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2011-01.pdf)
- Sails: Y_Sd (normal to the mast) applied at the geometric CE: x_GCE for the fore-aft arm (yaw), z_GCE for height — [Masuyama and Fukasawa 2011](http://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2011-01.pdf)

**Other formulations**
- Angelou and Spyrou's manoeuvring model sums rudder, keel, hull and sail moments; hull uses strip-theory added-mass terms plus a cross-flow drag integral N = −(ρ/2)∫ A(x,T) C_D v_x|v_x| x cos φ dx, with v_x = v + r x; the canoe body lift is C_L = 0.5π sin a cos a (A + a) type (Hoerner very-low-aspect form, as extracted); rudder angle of attack a_R = δ − γ_R β; N_component = Y_component × x_CE — [Angelou and Spyrou 2017](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2017-06__Angelou_and_Spyrou__A_New_Mathematical_Model_for_Investigating_Course_Stability_and_Maneuvering_Motions_of_Sailing_Yachts.pdf)
- ORC SY VPP 2026: CE height is a fraction of mast height (0.36 upwind and reaching, 0.46 downwind). A text search of the fetched file (22 pages as extracted) found no yaw-moment balance — [ORC SY VPP documentation 2026](https://orc.org/uploads/files/Rules-Regulations/2026/ORC-SY-VPP-documentation2026.pdf)

### Inferences
- Reference-independent statement of the drive couple, useful for a code check: in steady equilibrium the yaw moment from the longitudinal forces is drive × (lateral position of the sail drive line − lateral position of the net resistance line). Lateral: sail CE to leeward = h_CE sin φ + boom/camber offset; resistance line = hull resistance centre (moves to leeward as the immersed volume shifts) plus foil drag. Sailor/CG position cancels out in steady state; it enters through heel. A model that moves the sail CE with heel but keeps hull resistance on the centreline plane through the CG will misstate the couple.
- Longitudinal-force couple for mast, hull and crew windage follows the same rule N = x·F_y − y·F_x. A hiked sailor's drag acts to windward (adds a turn-to-windward moment); mast windage near the mast step acts well forward on an ILCA, so its side force pushes the bow to leeward. No source gave numbers for either as separate yaw terms.
- Day applies the heel multiplier in eq. 14 with a linear term, so the sign convention of φ matters (see earlier report).

### Gaps
- Value of a0 in Φ = a0·sqrt(C_Lk/AR) was not found in the Day text extracted; the Keuning and Vermeulen 2003 and Keuning and Verwerft 2009 originals were not obtained (the Delft repository record returned 403 and two file links 404; not pursued). A search-engine summary (not verified, and not tied to a specific result page; the nearest listed hit was a [Delft keel-rudder interaction record](https://repository.tudelft.nl/record/uuid:1be75bf7-04b2-4089-95af-95ac4031e034), not opened) says Keuning and Verwerft approximate downwash as 50 % of leeway and rudder inflow speed reduced by 10 %.
- Units of λ0 in Day's formula are not stated. With φ in radians the result can only be sensible if λ0 is in degrees (inference; ILCA B_wl/T_c ≈ 10 assumed).
- Hazen's CE model: no open source with formulas found.
- Nomoto and Tatano (1979, HISWA, "Balance of helm of sailing yachts") is the root reference for the slender-body hull moment but no full text was found.
- No source gave aerodynamic yaw moments of mast/hull/crew for a dinghy, or free-surface or wave yaw terms usable on flat water beyond what is embedded in tank-tested derivatives.

## What formulas or empirical values exist?

### Takeaway
Masuyama and Fukasawa publish full towing-tank hull and rudder yaw coefficients for three keel boats; their heel-only term is remarkably consistent and equals about 0.15° of rudder per degree of heel on all three. Sail CE data are thinner: upwind the measured fore-aft CE sits at the geometric centre of area and moves forward as the apparent wind angle widens or the sails are eased.

### Cited Findings

**Hull and rudder coefficients (Table 1), Fujin / Fair V / Sea Dragon** — [Masuyama and Fukasawa 2011](http://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2011-01.pdf)

| | Fujin | Fair V | Sea Dragon |
|---|---|---|---|
| LWL / BWL (m) | 8.80 / 2.64 | 8.55 / 2.42 | 5.30 / 1.87 |
| Canoe draft / total draft D (m) | 0.44 / 2.02 | 0.41 / 1.96 | 0.28 / 1.30 |
| Displacement with crew (kg) | 4410 | 3780 | 1370 |
| x_CG from midship / l_R (m) | −0.60 / 4.40 | −0.10 / 4.22 | 0.0 / 3.06 |
| Geometric sail CE x from CG (m) | 0.67 | 0.87 | 0.39 |
| Sail CE z from CG (m, negative = up) | −6.13 | −6.20 | −4.15 |
| N'_V | −3.23e-2 | −2.73e-2 | −4.82e-2 |
| **N'_φ** | **−1.52e-2** | **−1.49e-2** | **−1.45e-2** |
| N'_Vφφ | 2.71e-4 | 8.53e-3 | 4.13e-2 |
| N'_VVφ | −9.06e-2 | −6.14e-2 | −8.97e-2 |
| N'_VVV | −2.98e-2 | 1.87e-2 | −9.02e-2 |
| N'_ψ̇ (yaw rate, as tabulated) | −5.89e-3 | −5.21e-3 | −6.43e-3 |
| C_Nδ | 9.74e-2 | 9.10e-2 | 1.01e-1 |
| C_Yδ | −1.80e-1 | −1.78e-1 | −1.52e-1 |
| J_zz added yaw inertia / I_zz (kg m²) | 6700 / 17200 | 7600 / 11300 | 1000 / 1300 |

- Heel angle φ in these formulas is in radians: Fujin's measured N'_H at β = 0 in Fig. 10 shifts to roughly +0.007 to +0.008 at φ = −30°, matching N'_φ·φ = +0.0080 (my read of the figure). So a heeled hull-plus-keel with zero leeway **measurably produces a turn-to-windward yaw moment** — [Masuyama and Fukasawa 2011, Fig. 10](http://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2011-01.pdf)
- Fujin rudder: Y and N linear up to roughly 10 to 15° and stalled beyond; Fujin hull data without rudder (Fig. 10) — [Masuyama and Fukasawa 2011](http://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2011-01.pdf)
- 470 tank, β = 0: rudder N' (normalised ½ρV²L²D) is about +0.01 at 15° rudder, i.e. about 0.00067 per degree in the linear range (read from Fig. 15) — [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- 470 wetted area falls about 20 % at 25° heel and becomes strongly asymmetric, which the authors say produces weather helm even on the bare hull (no coefficient given) — [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)

**Sail CE position**
- 34 ft Fujin, full-scale sail dynamometer, main plus 130 % jib: measured x_CE coincides with the geometric centre of sail area (mast excluded) at the closest apparent wind angle and **moves forward as AWA increases**; same upwind coincidence for 75 % jib and main alone. Vertical CE data scattered, taken as geometric — [Masuyama and Fukasawa 2011](http://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2011-01.pdf). A search summary of an unidentified wind-tunnel thesis claimed the CE moves aft with effective wind angle; I did not open it, treat as unverified.
- Wind tunnel, large multi-masted yacht sail plan, AWA 30/36/45° (Fig. 5, read by eye): as non-dimensional heeling force is reduced by easing from about 1.5 to 1.0, longitudinal CE moves from about **48 % to 43 % of LWL aft of the forward perpendicular (forward)**, and CE height from about 36 % to 32 % of mast height (lower). Authors note multi-sail plans ease the aftmost sail most, so the shift is a rig effect — [Prince and Claughton 2013](https://generic.wordpress.soton.ac.uk/wolfsonunit/wp-content/uploads/sites/508/2024/02/INNOVSAIL2013MPARC.pdf)
- 470 sail yaw moment with heel (eq. 6): C_N(φ) = (C_N0 + C_X0 · (z_CE/√A) · sin φ) cos²φ, with C_N = N/(½ρ_a U_A² A^1.5), forces C_X(φ) = C_X0 cos²φ; matches measurements at 20°, over-predicts at 30° (sail under-trimmed). At close-hauled AWA 25 to 30°: C_X ≈ 0.3 to 0.4, C_Y ≈ 1.2 to 1.4 upright — [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)

**Design "lead" (geometric CE ahead of geometric centre of lateral plane, % LWL)**
- Secondary design guidance: schooner 7 to 12, ketch 11 to 14, yawl 12 to 15, sloop 13 to 17 %; higher for wide hard-bilged hulls and tall rigs — [Duckworks, Sutton article](https://duckworksmagazine.com/05/vintage/sbj/3/index.htm). The Larsson and Eliasson textbook values were not obtained.
- Wolfson Unit: long-established lead rules can no longer be relied on for large yachts; component force centres are needed — [Prince and Claughton 2013](https://generic.wordpress.soton.ac.uk/wolfsonunit/wp-content/uploads/sites/508/2024/02/INNOVSAIL2013MPARC.pdf)

### Inferences
- **Heel-only helm from Masuyama's table:** the rudder angle that cancels N'_φ·φ is δ ≈ (|N'_φ|/C_Nδ)·φ = 0.156 φ (Fujin), 0.164 φ (Fair V), 0.144 φ (Sea Dragon), ignoring cos factors. At 20° heel that is about 3° of weather helm from the heeled hull alone. This is the largest quantified candidate for the simulator's missing term, but it comes from cruiser hulls with fin keels, B_wl/T_c about 6 to 7.
- Transfer to an ILCA moment is very uncertain. Froude-scaling Sea Dragon at 15° heel to 167 kg gives about 70 Nm if scaled by displacement (λ = 0.50, matching V = 2.78 m/s) and about 200 Nm if scaled by waterline length (λ = 0.72, assumed LWL 3.8 m). Directly applying N'_φ with assumed L = 3.81 m, D = 0.85 m, V = 2.78 m/s gives about 190 Nm. Treat as "order 0.5 to 1 times the sail moment, to be measured", not as a coefficient to install.
- The N'_φ term scales with V² in this form and does not need leeway. It is additional to the Munk term, and distinct from λ0 (a drift-angle offset in the side force) in the Delft form.
- Sea Dragon N'_V term at 4° leeway gives N' ≈ +0.0034, smaller than the heel term at 20° (+0.0051). (N'_V here includes the keel, so it is not a pure Munk moment.)
- 470 eq. 6 is exactly "rotate the upright force system with heel": drive times h_CE sin φ added to the upright moment, then dynamic-pressure loss cos²φ. A simulator that computes sail forces in the heeled frame should reproduce it automatically; test it directly.
- The Wolfson CE shift (about 5 % LWL for one third less heeling force) would be about 0.19 m on a 3.8 m waterline, but the mechanism (aft sail eased most) does not exist on a una rig. On a single sail, twist unloading the head, which sits near the mast, and camber/draft position matter instead; no ILCA data.
- Lead rules are upright geometric design heuristics and should not be used as a pass criterion for an ILCA.

### Gaps
- Delft Systematic Yacht Hull Series explicit heeled yaw-moment regression: not found in any source opened. Delft publishes the Munk integral plus side-force corrections (via Day); I found no separate DSYHS heel-yaw polynomial.
- γ_R numerical values for the three boats are measured but not given in the table I read.
- Normalisation of the tabulated N'_ψ̇ was not confirmed (presumably non-dimensional with L, D and V); do not use the numbers without checking Masuyama et al. 1995.
- No measured upwind CE variation with angle of attack, twist or kicker for an ILCA or any unstayed una rig.

## What rudder angle do VPPs predict upwind, and how is it validated?

### Takeaway
Published predictions found are small (a few degrees either side of zero) and validation of rudder angle specifically is rare and mostly qualitative. No VPP rudder angle for a Laser/ILCA was found in what was read.

### Cited Findings
- Large multi-masted schooner superyacht, single centreline rudder, tank plus tunnel data in WinDesign6: predicted rudder angles lie within the plotted range of about −2 to +4° across 6 to 20 kn true wind and TWA 50 to 160°, called reasonable. Switching to twin rudders moved the CLR 7 % LWL aft, gave strongly negative upwind rudder angles (twin-rudder plot reaching about −8°) and lost up to 2.7 kn in the speed table; moving the sailplan aft cut the loss to under 0.45 kn. No full-scale comparison — [Prince and Claughton 2013](https://generic.wordpress.soton.ac.uk/wolfsonunit/wp-content/uploads/sites/508/2024/02/INNOVSAIL2013MPARC.pdf)
- Same source on tank practice: testing at zero rudder is "clearly wrong"; set a plausible 2 to 3° (example used 4°) and sweep 2, 4, 6, 8° to get the CLR change per degree — [Prince and Claughton 2013](https://generic.wordpress.soton.ac.uk/wolfsonunit/wp-content/uploads/sites/508/2024/02/INNOVSAIL2013MPARC.pdf)
- 10.6 m cruiser full-scale sea test vs VPP (tank hull data 1/4.275, tunnel sail data): measured wind, speed, leeway, heel and rudder angle reported in good agreement with calculation (abstract only; PDF fetch failed) — [J. Soc. Naval Arch. Japan 1992, vol 172](https://www.jstage.jst.go.jp/article/jjasnaoe1968/1992/172/1992_172_349/_article)
- 14 m SYRF yacht CFD-VPP in waves, upwind: mean rudder −2.0° (quasi-static sail model) and −1.8° (unsteady), amplitudes 21.0 and 16.2°, heel 13.2 and 14.1°, leeway −3.0°. Sign convention not checked; wave case, not a flat-water target — [Persson, Chalmers thesis 2025](https://research.chalmers.se/publication/546243/file/546243_Fulltext.pdf)
- Persson's review: an earlier CFD-VPP (Roux et al. 2008) neglected rudder yaw equilibrium; Böhm (2014) enforced it with an empirical rudder model; Lindstrand Levin and Larsson (2017) meshed the rudder and used a stepped proportional controller that cannot fully remove the imbalance — [Persson 2025](https://research.chalmers.se/publication/546243/file/546243_Fulltext.pdf)
- 470 close-hauled at zero heel: sail force application point about 0.2 m ahead of hull centre, coinciding with the hydrodynamic force point with centreboard fully down, so rudder ≈ 0° — [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf) (the 0° heel balance was already noted in outline in the earlier report)

### Inferences
- The "0 at zero heel, a few degrees weather with heel" pattern in the 470 matches the simulator's 2 to 3.4° at 3 to 13° heel in sign and size; it is not evidence for the individual terms, since errors can cancel.

### Gaps
- No published numeric prediction-versus-measurement error for upwind rudder angle (degrees) was found.
- Keuning and Vermeulen's own validation of predicted rudder angle against Delft heeled models was not obtained.
- Day's VPP rudder angles: not reported in the text read.

## Which terms are typically large for a small hiked dinghy with an unstayed rig?

### Takeaway
By estimate, the big items are the heel-induced sail drive offset, the longitudinal sail CE (including mast bend), and probably the heeled-hull asymmetry moment; foil positions and downwash set rudder effectiveness; Munk, boom/camber offset and yaw damping (in steady sailing) are smaller. Almost all magnitudes below are my estimates, not ILCA measurements.

### Cited Findings
- Weather moment grows with heel because the sail force point moves to leeward and thrust then contributes to yaw (470) — [Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)
- Laser upwind mast bend moves the CE aft significantly (equivalent rake 11° at CE height) — [Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)
- Shallow-appendage boats carry more lift on the hull, whose Munk moment can significantly shift the CLR (stated for large yachts) — [Prince and Claughton 2013](https://generic.wordpress.soton.ac.uk/wolfsonunit/wp-content/uploads/sites/508/2024/02/INNOVSAIL2013MPARC.pdf)
- Rudder angle changes move the CLR far more than sail trim can move the aerodynamic CE (large yacht design context) — [Prince and Claughton 2013](https://generic.wordpress.soton.ac.uk/wolfsonunit/wp-content/uploads/sites/508/2024/02/INNOVSAIL2013MPARC.pdf)

### Inferences
Illustrative ILCA state: about 14 kn true, close-hauled, heel 15°, V = 2.8 m/s, leeway 4°, sail side force 300 N, drive 80 N (assumed). Rudder conversion about 47 Nm per degree (earlier report's rough figure).

| Term | Estimate | Rough helm equivalent | Basis | Check in sim |
|---|---|---|---|---|
| Drive × h_CE sin φ | 80 × 2.7 × sin 15° ≈ 56 Nm (74 Nm at 20°) | 1.2 to 1.6° weather | assumed h and drive; form from 470 eq. 6 | log sail F_x, CE lateral position |
| Drive × boom/camber lateral offset (upright too) | 80 × 0.15 to 0.25 ≈ 12 to 20 Nm | 0.3 to 0.4° weather | my geometry: CE ~0.9 m aft of mast at 10 to 15° boom angle | log CE y at zero heel |
| Longitudinal CE, per 0.1 m | 300 × 0.1 = 30 Nm | 0.6° | arithmetic | perturb CE |
| Mast bend aft shift (~0.29 m in sim) | up to ~87 Nm | ~2° | earlier report / sim docs | on/off |
| Hull resistance line moving to leeward with heel | e.g. 60 N hull drag × 0.1 to 0.2 m = 6 to 12 Nm, lee | −0.1 to −0.25° | assumed values | log resistance application y |
| Hull Munk moment (Day eq. 14, Δ = 167 kg) | N0 = 0.0216; (π/2)·1025·2.8²·0.070·0.0216 ≈ 19 Nm upright; × 1.44 at 15° ≈ 27 Nm | ~0.5° weather | formula evaluated by me | compare term |
| Heel-only hull asymmetry (zero leeway) | ~70 to 200 Nm if cruiser N'_φ transferred; 470 qualitative | possibly 1 to 4° weather | very uncertain scaling | heeled tow, sim currently expected ~0 |
| Zero-lift drift angle λ0 (Day) | order 1 to 3° extra leeway at 15 to 20° heel if in degrees | changes foil and hull moments | formula, units unconfirmed | check units against original |
| Rudder downwash and wake | inflow 0.9 V gives 0.81 of dynamic pressure; downwash reduces rudder flow angle from leeway | scales every rudder degree | Day; Masuyama γ_R | compare rudder α with leeway, and force per degree |
| Yaw-rate: rudder α = −atan(l_R r/U) plus hull/board damping | zero in steady straight sailing; l_R ≈ 2 m, r = 0.5 rad/s, U = 2 m/s gives 27° | dominant in tacks | Masuyama eq. 9; assumed values | check rudder uses local velocity |
| Mast/hull/crew windage yaw | not quantified | unknown | no source | log windage N separately |

- Suggested term-by-term tests: (1) rudder N' per degree, normalised with ½ρV²L²D, against the 470 value 0.00067/deg using the 470's L and D definitions; (2) board and rudder centres of pressure at quarter chord, 43 % draft; (3) Munk term against Day eq. 14; (4) sail yaw moment against heel against 470 eq. 6; (5) tow at zero leeway and rudder at 0/10/20° heel, comparing the equivalent rudder angle to roughly 0.15° per degree of heel as a cruiser-derived reference, not a target.
- If a heel-only hull term is added, check for double counting with any existing mechanism that already produces moment from heeled buoyancy or resistance offsets.
- Unstayed rig specifics (mast bend aft and to leeward under load, kicker coupling bend and twist) change CE position directly; this is more important than in a stayed rig with fixed rake, but no ILCA measurement of CE under load upwind exists in the sources read.

### Gaps
- No published term-by-term upwind yaw budget for any dinghy was found.
- No measured ILCA heel-only hull moment, hull/board side-force point, rudder downwash, yaw damping or upwind sail CE.
- Wave yaw effects were out of scope (sim has no wave validation).
