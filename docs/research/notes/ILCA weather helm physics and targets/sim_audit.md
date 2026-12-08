# Audit: yaw moment (weather helm) in the ILCA 7 simulation

Read-only audit of 2026-12-04. No Unity run. Offline arithmetic used the tracked logs; temporary scripts are `audit.py`, `rw.py`, `ma.py`, `p2.py` in `a temporary folder (not kept)` (not durable). Sign: yaw moment + = bow towards the wind. "Measured on mesh", "fitted", "assumed", "theory" are labelled. "Inferred" numbers are not logged by the sim.

Baseline used for arithmetic: helm probe case 2 (14 kn at 10 m, 45 deg TWA, heel 13 deg, 5.43 kn = 2.79 m/s, side S = 324 N, drive D = 141 N, helm 3.4 deg, rudder water angle 4.9 deg) ([helm.csv](../../../../TestResults/helm.csv)).

## Q1. Where does each force act, what does it ignore, and what could be wrong (with yaw-moment ranking)?

### Takeaway
Upright-to-moderate heel helm is a small residual of a sail moment of about 180 to 190 N.m (corrected) against the rudder, with about 50 N.m per degree of helm at 5.4 kn; the largest uncertainties are the sail centre of effort (fixed chordwise, plus an assumed mast bend worth about 100 N.m) and the rudder's effective wetted area and inflow. The helm probe also has a one-step timing error that overstates the sail moment by 11 to 18 N.m and creates the whole reported "hull cross-flow" moment.

### Cited Findings

#### Table of yaw moment sources (case 2 values; logged -> corrected for probe timing)

| Source | How computed; point of application | Status | N.m, case 2 | Ignores | Code |
|---|---|---|---|---|---|
| Sail wing force | CL/CD from AoA between apparent wind and boom in the plane across the mast, one 7.06 m2 wing; applied at one point `WingPoint` | CL/CD fitted (ORC table, tunnel plate values); AR, camber factor, luffing 0-10 deg chosen | 200 -> about 182 | CE movement with AoA, stall, luff, Flat; twist along height; unsteady lag | [SailWing.cs:102-142](../../../../Assets/Simulation/Air/SailWing.cs), [BoomRig.cs:611-648](../../../../Assets/Simulation/Air/BoomRig.cs), [SailCloth.cs:845-854](../../../../Assets/Simulation/Air/SailCloth.cs) |
| Sail CE position | Height 0.364 of sail height above boom; 0.33 of foot (about 0.90 m) aft of luff along the boom; fixed | Day (2017) | inside sail | AoA dependence | [SailWing.cs:59-61](../../../../Assets/Simulation/Air/SailWing.cs), [BoomRig.cs:375-387](../../../../Assets/Simulation/Air/BoomRig.cs) |
| Mast bend | CE shifted along the boom by `_bendAft` (0.29 m) x sheet fade (25-70 deg) x load/300 N (0.3 s filter) x height^2 | Rake 10.6 deg read from photos (Day); fade and 300 N assumed | about +100 (computed below) | sideways (leeward) mast deflection; drawn mast does not bend | [BoomRig.cs:401-455](../../../../Assets/Simulation/Air/BoomRig.cs), [SailWing.cs:75-87](../../../../Assets/Simulation/Air/SailWing.cs) |
| Centreboard | Lift+drag, finite wing 2piAR/(AR+2), stall 14-22 deg to flat plate; point = fitted quarter-chord line at mid wet span; full 3-D so heel geometry is in | Area 0.264 m2, AR 3.0 from mesh; end plate 1.6, e 0.85, CD0 0.012 assumed | 71 -> about 83 (inferred) | CP movement with AoA, hull interference beyond end plate, free surface | [FoilForces.cs:325-439](../../../../Assets/Simulation/Water/FoilForces.cs), [hydrodynamics.md section 6](../../../../docs/hydrodynamics.md) |
| Rudder | Same law, same point rule; flow = water velocity - point velocity (includes yaw and roll rate) + board wake; wet fraction from flat/wave water height at mid leading edge | Mesh area 0.152 m2, AR 4.8 when fully wet; end plate 1.3 assumed | -229 -> about -222 (inferred) | hull wake (inflow = full boat speed), hull flow straightening, stern wave, ventilation, CP movement | [FoilForces.cs:333-411](../../../../Assets/Simulation/Water/FoilForces.cs), [FoilForces.cs:423-439](../../../../Assets/Simulation/Water/FoilForces.cs) |
| Downwash on rudder | Instantaneous change of water velocity opposite board lift, 0.6 x U x 2CL/(pi e AR) | Share 0.6 assumed | acts through rudder angle (about 1.7 deg) | transport delay (about 2.1 m / U), change with heel/yaw | [FoilForces.cs:102](../../../../Assets/Simulation/Water/FoilForces.cs), [FoilForces.cs:412-413](../../../../Assets/Simulation/Water/FoilForces.cs) |
| Hull side force (slender body) | Y = -(pi/2) rho T^2 U v at 0.35 x 3.79 = 1.33 m ahead of the CoM, at waterline; U, v taken below the CoM | theory | part of next row | local velocity at the bow (so no linear yaw-rate damping), heel asymmetry | [HullHydrodynamics.cs:465-468](../../../../Assets/Simulation/Water/HullHydrodynamics.cs), [:529-536](../../../../Assets/Simulation/Water/HullHydrodynamics.cs) |
| Hull Munk top-up (Day) | Pure couple raising the above to (pi/2) rho U v N0, N0 = (0.0002164 m - 0.014572)(1 + 0.00966 phi + 0.00134 phi^2), phi capped at 35 deg | Day regression, not measured here | side force + Munk = 20 | any moment at zero leeway | [HullHydrodynamics.cs:404-411](../../../../Assets/Simulation/Water/HullHydrodynamics.cs), [:537-545](../../../../Assets/Simulation/Water/HullHydrodynamics.cs) |
| Resistance acting off-centre | Along -heading, at waterline, moved sideways to the centre of buoyancy | Magnitude tank data (Day & Nixon) + heel friction ratio from mesh; application point assumed | -54 | friction acting nearer centreplane; heeled/yawed resistance | [HullHydrodynamics.cs:480-490](../../../../Assets/Simulation/Water/HullHydrodynamics.cs) |
| Hull cross-flow drag | 1/2 rho Cd A v|v| across heading on each buoyancy column; Cd 1.0, rest side area (0.24 m2), distributed by wet column plan area | assumed Cd; area measured | logged -18, true about 0 (see below) | heeled lateral profile; distribution follows plan area, not draft | [HullBuoyancy.cs:476-491](../../../../Assets/Simulation/Water/HullBuoyancy.cs) |
| Buoyancy (plane mode, used: `mode: 1`) | On flat water vertical force at clipped-volume centre: no yaw moment. In waves leans with slope | geometry | 0 on flat water | dynamic pressure on heeled hull | [HullBuoyancy.cs:517-531](../../../../Assets/Simulation/Water/HullBuoyancy.cs), [SimulationSettings.asset](../../../../Assets/Resources/SimulationSettings.asset) |
| Planing lift, wave damping, pitch/roll couples | Vertical or about horizontal axes: no yaw on flat water | tank-calibrated / assumed | 0 | heeled planing force direction | [HullHydrodynamics.cs:459-523](../../../../Assets/Simulation/Water/HullHydrodynamics.cs) |
| Windage: hull | Drag only, along apparent wind, at hull mid-length | Cd ORC, areas from mesh | total windage -9 | aerodynamic side-lift and forward CP of the hull; shielding | [Windage.cs:148-152](../../../../Assets/Simulation/Air/Windage.cs) |
| Windage: sailor, mast | At sailor CoM; mast bare/sleeve at their mid-heights on the straight axis | Day / Penwarden; blends assumed | included above | sheet, vang, boom drag; mast bend | [Windage.cs:155-175](../../../../Assets/Simulation/Air/Windage.cs) |
| Added mass | 6x6 inertial correction; no velocity-product (Coriolis/centripetal added-mass) terms, so no second Munk moment | strip theory with factors | "other" 0 steady; up to +53..+110 during rudder steps | frequency effects, added-mass coupling in turns | [AddedMass.cs:57-90](../../../../Assets/Simulation/Water/AddedMass.cs), [helm_series.csv](../../../../TestResults/helm_series.csv) |
| Foil added mass | rho pi c^2/4 per metre along foil normal at CP | strip theory | inertial only | | [FoilForces.cs:370-381](../../../../Assets/Simulation/Water/FoilForces.cs) |
| Boom/sail reaction torque | Not applied to hull with the wing sail | simplification | 0 steady | gybe/tack boom swing reaction | [BoomRig.cs:537-546](../../../../Assets/Simulation/Air/BoomRig.cs) |
| Rig in water | Buoyancy+drag on wet sail/mast points | assumed | 0 unless knocked down | | [RigWaterContact.cs:100-168](../../../../Assets/Simulation/Water/RigWaterContact.cs) |

#### Probe timing artefact (new finding)
- The probe computes sail, board and rudder moments from forces/points stored during the step but about `worldCenterOfMass` read after `WaitForFixedUpdate`, i.e. after the boat has advanced by U x 0.02 s; "hull cross" is defined as the first torque tap minus that sail moment. [HelmProbe.cs:137-156](../../../../Assets/Simulation/Tests/HelmProbe.cs), [HelmProbe.cs:244](../../../../Assets/Simulation/Tests/HelmProbe.cs)
- Predicted error S x U x 0.02 against logged "hull cross" and "tap check" (N.m): case 1: 13.8 / -14 / 14.3; case 2: 18.1 / -18 / 18.9; case 4: 13.3 / -13 / 12.2; case 8: 10.7 / -11 / 11.2; case 9: 17.8 / -18 / 18.9; case 10: 15.7 / -16 / 17.5. [helm.csv](../../../../TestResults/helm.csv)
- So true sail moment = logged minus 11 to 18 (102, 182, 220, 23, 208, 314 for cases 1, 2, 4, 8, 9, 10); true cross-flow is about 0; logged fore-aft positions are U x 0.02 (5 to 7 cm) too far aft (case 2: CE really 0.07 m ahead, board 0.40 m ahead, rudder 1.72 m aft). Sim physics is unaffected; only the report. The "agrees within about 6 %" tap check in [test-suite.md](../../../../docs/test-suite.md) is this error. `TackTest` computes foil and sail moments the same way. [TackTest.cs:262-295](../../../../Assets/Simulation/Tests/TackTest.cs)

#### Rudder wetted area (inferred, important)
- `RudderStallMoment` uses wet area but the full-span aspect ratio (4.8), while the force law uses the wet aspect ratio. [HelmProbe.cs:400-406](../../../../Assets/Simulation/Tests/HelmProbe.cs), [FoilForces.cs:389-391](../../../../Assets/Simulation/Water/FoilForces.cs)
- Back-solving the logged stall moments gives rudder wet area about 0.106 m2 (case 1, 3 deg heel, 70 % of 0.152), 0.103 (13 deg), 0.088 (21 deg, 58 %), 0.108 (70 deg TWA). Span-proportional wet AR is then about 3.3, 3.2, 2.8, 3.4. With these, the lifting-line law reproduces the logged rudder water angle: 3.3 vs 3.4, 4.6 vs 4.9, 2.4 vs 2.4 deg. [helm.csv](../../../../TestResults/helm.csv)
- [yaw_balance.py](../../../../tools/yaw_balance.py) assumes the full 0.152 m2, AR 4.8 and inflow 0.9. Rerun offline with the inferred wet rudder and inflow 1.0 (as the sim), and timing-corrected positions: 2.1 (sim 2.0), 3.6 (3.4), 0.8 (1.0), 2.0 (1.8), 5.1 (4.8) deg. The documented "by hand 0.6 to 1.8 deg lower" is therefore almost entirely the rudder area/AR assumption, not missing physics. [test-suite.md, Weather helm by hand](../../../../docs/test-suite.md)
- The same change moves the script's mid-range theory for the on-water study from 2.2 deg to 4.0 (inflow 1.0) or 5.5 (0.9); the study read is 3.3 +/- 1.1 deg. [yaw_balance.py](../../../../tools/yaw_balance.py)

#### Conversion used for ranking
- Case 2: wet rudder q x slope = 0.5 x 1025 x 7.78 x 0.103 x 3.87/rad = about 28 N per deg; lever board-rudder 2.12 m. Added couple dN changes rudder angle by dN x (0.0169 + 0.0069 leeway - 0.0039 downwash) = 0.020 deg per N.m: about **50 N.m per degree of helm**. Check: mast bend about 100 N.m = 2.0 deg, matching the documented "about 2 deg". [sail-model.md section 4](../../../../docs/sail-model.md), [helm.csv](../../../../TestResults/helm.csv)

### Inferences

#### Ranked list: plausible change in yaw moment (or helm) at 14 kn upwind
Ranges are judgement-based sensitivities, not measured errors.

1. **Sail CE fore-aft vs angle of attack / chordwise value (about +/-65 N.m, +/-1.3 deg; possibly much more).** Offset is along the boom, so dN per metre = S cos(21) + D sin(21) = 302 + 51 = 353 N.m/m. A +/-0.18 m shift (+/-0.1 of a roughly 1.8 m local chord; chord is my estimate) gives +/-64. The sim's 0.90 m is about half that local chord. A cambered section's centre of pressure moves aft at low AoA and a luffing front moves load to the leech; the sim holds it fixed. The downwind tunnel comparison implies a lever of 0.24-0.38 m vs 0.90 (moment ratio 2.2-3.6x), flagged unresolved; if (not justified) applied upwind, -0.55 m x 353 = about -190 N.m, which would erase the helm. [test-suite.md](../../../../docs/test-suite.md), [yaw_balance.py part 3 output](../../../../tools/yaw_balance.py)
2. **Mast bend (assumed; present term about +100 N.m, uncertainty about +/-45, +/-0.9 deg).** S x 0.29 x cos21 = 88, plus D x 0.29 x sin21 = 15. Per degree of rake about 4.3 cm = 15 N.m; +/-3 deg = +/-45. Its load proportionality adds positive feedback (more force, more weather moment) below 300 N. Missing leeward mast deflection of 0.1-0.2 m (my assumption) would add D x dy = +14 to +28.
3. **Rudder effective area/AR (about 100 N.m equivalent, 2 deg).** If the whole 0.152 m2 (AR 4.8) were effective: water angle 4.9 x (0.103 x 3.87)/(0.152 x 4.43) = 2.9 deg, 2.0 deg less helm. This changes helm, not the moment demand. Stern wave would wet more; ventilation (more likely heeled and at large angle) less. Whether a real ILCA rudder has only about 70 % wetted is unverified.
4. **Sail side/drive force and leeward CE arm (+/-30 to 60 N.m).** N = D y - S x; y = 1.45 m. +/-10 % on D = +/-20; +/-0.2 m on y (sail twist, boom position, sailor hike) = +/-28. Twist of the upper sail by about 10 deg would move the CE about 0.19 m leeward (+27) and about 0.09 m forward (-30): roughly cancels.
5. **Downwash share (about +/-55 to 85 N.m equivalent).** Board CL about 0.2 gives 1.7 deg at 0.6. 0 share: helm -1.7 deg; 1.0 share: +1.1 deg. No delay or heel dependence.
6. **Rudder inflow wake (about +45 N.m equivalent, +1.1 deg).** Day uses 0.9 of boat speed ([yaw_balance.py](../../../../tools/yaw_balance.py), `RUDDER_INFLOW`); sim uses 1.0. 4.9/0.81 = 6.0 deg.
7. **Heeled-hull yaw moment (unknown; plausibly tens of N.m).** Sim has none at zero leeway; at leeway only 20 N.m (13 deg heel). Removing/doubling Day's value = -/+20 (0.4 deg). A heel-only asymmetry moment cannot be sized from repository data.
8. **Resistance application point (about +/-10 to 15 N.m).** Logged -54 N.m at about 0.6 m offset with about 90 N hull resistance (resistance force inferred, not logged); if about 35 N friction acted at half the offset, +10.
9. **Lift-slope formula (net about +0.3 deg).** Whicker-Fehlner vs lifting line: rudder (AR 3.2) 3.22 vs 3.87 per rad (+0.9 deg helm); board (AR 3) 3.16 vs 3.77 (leeway 3.1 to 3.7, -0.6 deg).
10. **Board CP (about +/-16 N.m).** +/-0.05 m on a 0.37 m chord (mesh area/span 0.264/0.709) x 324 N. Rudder CP moving to mid chord changes its 1.73 m lever by only about 0.05 m (3 %, about 7 N.m).
11. **Aerodynamic moments of hull/rig (about +/-10 N.m).** Windage total -9; moving a roughly 8 N hull side component 1 m forward (assumed) = about 8.
12. **Heeled foil geometry (already included, small).** Board drag about 18 N at about 0.27 m to windward at 21 deg heel = about +5.
13. **Zero in steady flat water but relevant in manoeuvres:** linear hull yaw damping absent (slender-body estimate at 30 deg/s: v at bow 0.69 m/s x about 55 N/(m/s) x 1.33 m = about 50 N.m, similar to the column cross-flow estimate of about 57); added-mass velocity terms absent; sail force lag absent; downwash delay absent.
14. **Waves and gusts:** unvalidated; in the tack comparison in waves the "steady" rudder ranged -3.5 to +5.1 deg. [tack_paper_report.txt](../../../../TestResults/tack_paper_report.txt)

### Gaps
- Rudder wet area, wet AR, downwash angle and true hull resistance are not logged; values above are back-solved.
- Local sail chord at CE height was not read from the mesh (needs Unity or mesh parsing).
- Day (2017) moment reference point for eq. 13-14 was not checked against the sim's use about the CoM.
- No measurement in the repo of upwind sail CP vs AoA or heeled-hull yaw moment.

## Q2. Do CoM, hull side force/Munk and cross-flow give sensible yaw behaviour with heel? Is there heel-dependent hull yaw moment?

### Takeaway
There are only two heel-dependent hull yaw paths: Day's leeway-proportional Munk factor (small, towards the wind) and resistance acting at the leeward-shifted centre of buoyancy (larger, away from the wind). There is no heel-only (zero-leeway) hull yaw moment, and the logged cross-flow moment is a probe artefact.

### Cited Findings
- N0 = 0.0216 upright, 0.0292 at 13 deg, 0.0387 at 21 deg, 0.054 at 30 deg, capped 0.064 at 35 deg (m = 167). Formula check: case 1 13.5 (sim 14), case 2 19.8 (20), case 4 20.6 (19), case 9 10.7 (11) N.m. [HullHydrodynamics.cs:406-411](../../../../Assets/Simulation/Water/HullHydrodynamics.cs), [helm.csv](../../../../TestResults/helm.csv)
- The moment is proportional to U x v, so zero at zero leeway at any heel. It falls at 70 deg TWA (11 and 7 N.m) because leeway is small. [HullHydrodynamics.cs:529-545](../../../../Assets/Simulation/Water/HullHydrodynamics.cs), [helm.csv](../../../../TestResults/helm.csv)
- Resistance moment: -38 (3 deg), -54 (13 deg), -29 (21 deg, unsteady average), -77 and -62 at 70 deg TWA. Effective offset per unit sail drive 0.32, 0.38, 0.18, 0.36, 0.30 m. [helm.csv](../../../../TestResults/helm.csv)
- Resistance at the hull (instead of under the CoM) reduced steady helm 0.5 to 1.5 deg. [test-suite.md](../../../../docs/test-suite.md)
- Cross-flow side force at 3 deg leeway: v about 0.15 m/s, 0.5 x 1025 x 1 x 0.24 x 0.15^2 = about 3 N, so it cannot produce -18 N.m; see Q1 artefact. [HullBuoyancy.cs:485](../../../../Assets/Simulation/Water/HullBuoyancy.cs)
- Pure Munk estimate from the sim's own added masses, (32 - 8 kg) x U x v = about 10 N.m at case 2 values (v = 0.15), about half of Day's 20. Added masses: [hydrodynamics.md section 2](../../../../docs/hydrodynamics.md)
- Switching Day's top-up off changed speed 0.01 kn or less and rudder 0.1-0.2 deg in speed variants. [hydrodynamics.md section 6](../../../../docs/hydrodynamics.md)
- Mass: all-up 167 kg including sailor; probe moments are about the whole-boat CoM, so hiking moves the reference point to windward, which enters both sail arm y and resistance offset. [CLAUDE.md](../../../../CLAUDE.md), [HelmProbe.cs:139](../../../../Assets/Simulation/Tests/HelmProbe.cs)

### Inferences
- The signs are physically coherent: hiking/heel raises the sail drive's leeward lever (weather) and the drag offset (lee). With drive and total resistance nearly equal in steady sailing, the pair behaves like a couple across the gap between sail CE and hull drag point.
- Heel sensitivity of the sail term at fixed force: D x h x cos(phi) with h about 2.7 m (my estimate) = 141 x 2.6 = about 365 N.m/rad = 6.4 N.m per degree, about 0.13 deg of helm per degree of heel. Rudder wet-area loss with heel (70 % to 58 %) adds helm on top; so much of the sim's heel-helm sensitivity comes from the rudder, not the hull.
- Fore-aft CoM position cancels out of the steady helm to first order (only CE-to-board and board-to-rudder distances matter), as the yaw_balance formula shows.
- Day factor grows only with heel magnitude and ignores heel side; fine for leeward heel, not meaningful for windward heel with leeway.

### Gaps
- No heeled/yawed tank data for the hull; [hydrodynamics.md](../../../../docs/hydrodynamics.md) states nothing heeled or yawed is validated.

## Q3. In the 14 kn probe at 20-30 deg heel, why round up/stall or rudder oscillation?

### Takeaway
The 21 deg case is mainly an unsettled controller transient (course integrator plus sheet/hike integrators) on top of a real but modest authority margin; the 30 deg case ends in a real equilibrium of the model (sheeted sail balanced near luff, rudder dead for lack of flow), but the probe's setup drives it there and partly holds it there. Neither case logs how the state was entered.

### Cited Findings
- Controllers: rudder = 0.8 x error + integral (0.5 /s, only when |error| < 15 deg) - 0.05 x yaw rate, limit 30 deg, 60 deg/s; hike P 0.04 + I 0.02; sheet ease integrates 1 deg/s per degree of heel above target + 3, and winds back below it. Start: upright, 4.5 kn, hike 0, sheet 8; settle 10 s, average 4 s. [HelmProbe.cs:227-272](../../../../Assets/Simulation/Tests/HelmProbe.cs), [HelmProbe.cs:38-39](../../../../Assets/Simulation/Tests/HelmProbe.cs)
- Case 4 during t = -4..0: TWA 38-56 deg, speed 3.7-5.6 kn, heel 17-25 deg, sheet 18 to 11 deg, helm 2.7-26 deg, rudder water angle -6.5 to -21 deg (-31.7 at t = -5), sail moment 115-275, rudder 180-289 N.m, yaw rate -12 to +5 deg/s. Cases 1, 2, 9, 10 are steady by comparison (case 2: helm 2.9-3.6, sail 187-220). [helm_series.csv](../../../../TestResults/helm_series.csv)
- Term swings in case 4 (t = -5..0): sail about 160 N.m, rudder about 115, board about 53 (19-72), hull hydro about 31 (-19..+12), windage about 8, "cross" about 12 (artefact). [helm_series.csv](../../../../TestResults/helm_series.csv)
- Rudder course integral reconstructed as helm + 0.8 (TWA - 45) - 0.05 x yaw rate: 16.9 (t=-5), 19.3 (-4.4), 21.2 (-2.6), 14.2 (-1.0), 9.0 (0). [helm_series.csv](../../../../TestResults/helm_series.csv), [HelmProbe.cs:263-265](../../../../Assets/Simulation/Tests/HelmProbe.cs)
- Sheet change matches the heel integrator (e.g. about -3 deg/s around t = -4 with heel about 3 deg under the 23 deg threshold). [helm_series.csv](../../../../TestResults/helm_series.csv)
- At t = 0 (TWA 53, 5.6 kn) 30 deg of rudder bears away to 90 deg in 2.8 s. [helm_report.txt](../../../../TestResults/helm_report.txt)
- Cases 6/7: mean 1.2 kn, leeway 84 deg, rudder 30 deg meeting water at 110 deg, rudder stall moment about 1 N.m; series t = -5..0: TWA 21-24, forward speed +0.6 falling to -0.2, sail moment -12..+8, board +15..25, rudder -14..-25, hydro -4..+11. [helm.csv](../../../../TestResults/helm.csv), [helm_series.csv](../../../../TestResults/helm_series.csv)
- In the steady phase the controller does not reverse the tiller going backwards; only the manoeuvre phase does (threshold -0.15 m/s). [HelmProbe.cs:260-276](../../../../Assets/Simulation/Tests/HelmProbe.cs)
- Case 7 (sheet eased to 60, tiller reversing): goes backwards 1.2 kn, reaches 70 deg in 10 s with heel under 30. Case 6 (let go, sheet and weight held) goes to 38 deg and then heels to 90. [helm_series.csv](../../../../TestResults/helm_series.csv)
- Static sail moment from the force law (offline, 20 deg heel, assumed arms), coefficient N/(qA) at sheet 8: -0.15 (AWA 10), 0.16 (15), 0.43 (20), 0.61 (25), 0.78 (30), 0.97 (40). At sheet 12: zero near AWA 16-17. At sheet 21: zero near 25. Drive x leeward arm dominates; the side-force term is under 10 %. [fit_sail_wing.py](../../../../tools/fit_sail_wing.py), [BoomRig.cs:441-455](../../../../Assets/Simulation/Air/BoomRig.cs)
- With sheet held, the wing keeps nearly all side force from AWA 30 to about 15 deg while drive falls; the 0-10 deg luffing range is chosen. [test-suite.md](../../../../docs/test-suite.md), [sail-model.md](../../../../docs/sail-model.md)
- Slow-boat variants (run 14:16, an older build before drag-at-hull; not directly comparable): mast bend off lets the irons case reach 90 deg in 11 s; 20 deg heel without bend is steady, helm 4.3 deg, 5.41 kn; Munk top-up off changes nothing. [helm2_report.txt](../../../../TestResults/helm2_report.txt)

### Inferences
- Case 4 chain: initial overpowering (not logged) -> speed loss and heading above course -> integrator winds up to about 20 deg -> rudder at 22-26 deg is stalled (31.7 deg to the water at t=-5) -> sail eased and slow -> bear-away overshoot to 56 deg as sheet integrator pulls in and sail moment doubles -> integrator unwinds, helm falls to 2.7 deg -> boat starts rounding again. Period about 7 s. The integrator's corner (0.5/0.8 = 0.6 rad/s) is close to the oscillation frequency (about 0.9 rad/s), which supports a controller-induced component.
- Stalled-rudder braking is large: at t = -5, q about 0.5 x 1025 x 2.0^2 x 0.09 = 185 N, CD = 0.012 + 2 sin^2(31.7) = 0.56, drag about 105 N, comparable with the sail drive (about 140-160 N). This lowers speed and hence authority, a destabilising loop a sailor would avoid.
- Authority margin (real in the model): stall moment k U^2 with k about 23 N.m/kn^2 at 21 deg heel, but about 13-20 % less once the wet AR is used, so about 20. Against about 235 N.m demand, the minimum speed is sqrt(235/20 to 23) = 3.2-3.4 kn. The boat swings between 3.7 and 5.6 kn, i.e. margin of only about 1.2-1.4x at the low end; the earlier stuck state at 3.1 kn (before drag-at-hull) sits just below it. At 13 deg heel k about 27 and demand 229 (probably 2.9-3.2 kn).
- Statically, with sheet and rudder held, the sail moment rises as the boat bears away (dN/dAWA > 0), so yaw alone is self-limiting: the boat weathercocks to the angle where sail moment vanishes. "Round-up" is convergence to that upwind equilibrium, which is unusable because speed and rudder authority collapse. The destabilising couplings are speed (authority proportional to U^2) and heel (more weather moment, less wet rudder), with the course/heel controllers adding lag.
- Case 6: sail moment about 0 at TWA 21 matches the static zero near AWA 12-15 at sheet 8. Foil moments are drift-driven and nearly cancel. So the trap is a model equilibrium; whether a real ILCA's sheeted sail keeps that much side force at AWA 15 is untested. Artefact contributions: heel target 30 means the sailor deliberately does not hike (hike about -0.2 to -0.3 in magnitude near zero); sheet held at 8; 30 deg rudder; tiller not reversed with sternway; initial transient.
- The "12.9 deg helm" is not a helm value. Quasi-steady points late in the window (5.4 deg helm, 6.5 deg water angle at t=-1) suggest an equilibrium helm of roughly 5-9 deg; the offline balance with inferred wet rudder gives 8.5, but from averages of an oscillation (resistance offset 0.18 is suspect).

### Gaps
- History before t = -5 s is not logged, so the cause of the first round-up in cases 4 and 6 cannot be identified.
- Whether a steady sailing equilibrium exists at 30 deg heel with sheet 8 is unknown (never approached quasi-statically).
- Boat speed at the rudder, wet fraction, apparent wind angle and sail AoA are not in the series.

## Q4. Which measurements or sweeps would discriminate between hypotheses?

### Takeaway
First fix the probe's logging (pre-step CoM, rudder wet state, apparent wind, CE position, integrators, full history), then separate controller from physics with frozen-control and slow-ramp runs, then do one-parameter sensitivity sweeps.

### Cited Findings
- Switches already available per case: mast bend, Day yaw moment ([HelmProbe.cs:52](../../../../Assets/Simulation/Tests/HelmProbe.cs)); drag-at-hull ([HullHydrodynamics.cs:49](../../../../Assets/Simulation/Water/HullHydrodynamics.cs)); downwash, end plate ([FoilForces.cs:48](../../../../Assets/Simulation/Water/FoilForces.cs), [:102](../../../../Assets/Simulation/Water/FoilForces.cs)); `centreAft`, `bentRakeDeg`, `bendFullForce`, luffing `fullAtDeg` ([SailWing.cs:34-87](../../../../Assets/Simulation/Air/SailWing.cs)); windage apply ([Windage.cs](../../../../Assets/Simulation/Air/Windage.cs)).
- No rudder inflow-factor setting exists; flow is point velocity plus wake. [FoilForces.cs:367-368](../../../../Assets/Simulation/Water/FoilForces.cs)

### Inferences
Proposed (none run):
1. **Probe fix check:** record CoM before the physics step. Prediction: "hull cross" goes from about -18 to about 0, sail moment drops by the same, tap check about 0.
2. **Log:** rudder wet fraction/area/AR, downwash angle, U at rudder, apparent wind angle at CE, sail AoA, `filled`, `BendAft`, true CE x/y, resistance and offset, course integral, hike integral, ease; from t = 0.
3. **Controller vs physics (case 4):** (a) settle 60 s; (b) anti-windup / no integrator, rudder limit 12-14 deg; (c) freeze sheet and hike at window means; (d) heel locked at 20 deg. Oscillation vanishing in b-c = controller; persisting with frozen controls and free roll = heel-yaw dynamics; divergence with heel locked = speed/authority.
4. **Quasi-static heel ramp** 10 to 35 deg at 0.2 deg/s with sheet fixed, then sheet-trimmed: find where required helm diverges and whether hysteresis (two states: sailing vs trapped) exists.
5. **Captive yaw-balance maps** (prescribe speed, leeway, heel; read total torque): N vs rudder angle -35..35 (true maximum vs speed and heel); N_sail vs AWA 8..45 at sheet 5..25; N vs heel at zero leeway (should be sail only, hull zero); N vs yaw rate (damping).
6. **Trap tests:** case 6 with tiller reversed on sternway; with rudder 0 / 10 / 30; with hike allowed; luffing `fullAtDeg` 10 vs 20 (checks whether side force at AWA 15 is what holds the boat).
7. **Sensitivity matrix at cases 1, 2, 4:** centreAft 0.27/0.33/0.39 (about +/-58 N.m predicted); bentRake 0/7.6/10.6; downwash 0/0.6/1.0 (helm -1.7/0/+1.1 predicted); rudder forced fully wet (helm -2 deg predicted at 13 deg heel); rudder inflow 0.9 (+1.1); Day yaw off (-0.4); drag-at-hull off (+about 1).
8. **External measurements that would settle the big items:** upwind sail yaw moment / CP vs AoA and sheet for an ILCA sail; photo or measurement of immersed rudder area sailing at 0-25 deg heel; on-water rudder angle with synchronous heel, speed, apparent wind in flat water; towed heeled/yawed hull yaw moment.
- Corresponding documentation items to correct later (not edited): helm table "Hull" column and yaw_balance `other` include the artefact; yaw_balance rudder area/AR differs from the sim's wet rudder.

### Gaps
- The on-water helm target is weak (read from figures, port 6.6 vs starboard -0.1 deg, in waves) and the study heel/wind direction are uncertain; the sim's tack comparison has 0.8 deg at 40 deg off the wind. [test-suite.md](../../../../docs/test-suite.md), [yaw_balance.py output](../../../../tools/yaw_balance.py)
- Baselines were run with Wind Gradient on; the scene keeps it off, so reruns must record the setting. [CLAUDE.md](../../../../CLAUDE.md)
