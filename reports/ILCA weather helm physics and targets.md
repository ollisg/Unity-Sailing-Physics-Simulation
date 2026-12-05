# Two lever arms explain your weather helm

> **Update (2026-12-04, after this report):** the probe error is fixed and confirmed by a Unity run (cross-flow about 0, sail moment 182 N·m at 13° heel).
> The logged rudder there is 63 % wet (0.102 m², aspect ratio 2.8) and the hand balance with it is within 0.7° of the sim. One correction: the
> resistance acts 0.61 m to leeward with 87 N, not 0.38 m; 0.38 m was its moment divided by the sail's drive.

Your simulated weather helm is mostly the product of **two distances: how far to leeward the sail's drive acts, and how far ahead of the sail's side force the centreboard's force acts**. At 14 kn of wind and 13° of heel they produce about 150 and 110 N·m of turn towards the wind, and the rudder cancels what is left after the hull and wind drag have added their smaller shares. You can now compare parts of this against numbers: a measured rudder side force from another dinghy class, a published hull-moment formula for the Laser, another dinghy's tank data, and bands for where the sail force should act. **No source gives a measured upwind sail moment or force position for an ILCA**, and the one on-water helm figure, about 3.3° ± 1.1°, is weak. The simulator's largest uncertainties are the sail's centre of effort (held fixed, plus an assumed mast bend worth about 2° of helm), the rudder's inflow and wetted area, and a hull moment from heel alone that the model does not have. One diagnostic is also wrong: the helm probe appears to overstate the sail moment by 11 to 18 N·m. Fix that first, then test one force and one assumption at a time before changing any physics.

Labels used below are **measured**, **fitted** (a curve through measurements), **computed** (formula or my arithmetic), **assumed** and **inferred** (back-solved from logs or read from code). A simulator audit made for this report, and my checks of it, read code and tracked logs and ran offline arithmetic. **No Unity run verified any of it.**

**Update, later the same evening:** the one-input sweeps of step 3 have been run and came out close to the predictions; steady helm spans 0.2 to 3.2° (45° flat), 1.3 to 4.6° (13° heel) and 0.8 to 2.5° (70°). Table in [docs/test-suite.md](../docs/test-suite.md).

## The rudder pays whatever the other forces leave over

Weather helm is the rudder angle needed to stop the boat turning towards the wind. A turning moment (yaw moment) is a force times its lever arm about the boat's centre of mass, here counted positive towards the wind, in newton metres. In a steady straight course all the moments add to zero. The sail's force splits into **drive**, along the course, and **side force**, across it. The drive acts out to leeward, because the boom is out and the mast leans, so it swings the bow towards the wind like a push on one handle of a wheelbarrow. The side force pushes the boat to leeward; applied ahead of the centre of mass it turns the bow away, applied behind it turns the bow up.

The water answers with side force to windward, mostly from the centreboard and rudder. The board sits ahead of the centre of mass and the rudder far behind it, so how the two share the load decides the turning moment. Because together they must roughly equal the sail's side force, the balance can be written as one line, which the project's [hand calculation](../BuoyancyTests/reference/yaw_balance.py) uses:

rudder side force = [drive × (sail's leeward arm − resistance's leeward arm) + side force × (board position − sail position) + hull moment + small terms] ÷ (distance from board to rudder)

The table applies this to the helm probe's 45° case at 13° heel, 5.4 kn boat speed and a logged helm of 3.4° ([helm report](../BuoyancyTests/helm_report.txt)). Sail force and arms come from the simulator, shifted by 5.6 cm fore and aft to remove the probe error described later. I solved the two foil forces from the balance, so they are inferred and ignore the hull's own small side force.

| Part | Force and arm | Moment (N·m, + towards wind) |
|---|---|---|
| Sail drive acting to leeward | 141 N × 1.45 m | +204 |
| Sail side force, 7 cm ahead of centre of mass | 324 N × 0.07 m | −23 |
| Centreboard, 40 cm ahead | about 197 N × 0.40 m | +79 |
| Hull at leeway (side force and Munk moment) | simulator value | +20 |
| Hull resistance, acting about 0.38 m to leeward | simulator value | −54 |
| Wind drag on hull, mast, sailor | simulator value | −9 |
| **Rudder, 1.72 m aft** | **about 127 N × 1.72 m** | **−218** |

Three things follow. First, **the drive and the hull resistance form a couple**: only the gap between their two lines of action (about 1.07 m here) turns the boat. Second, the board and rudder terms together reward a small sail-to-board distance: the effective gap is 0.33 m, so a 10 cm error in the sail's fore-aft position changes the demand by about 35 N·m. Third, **one degree of helm is worth about 50 N·m** in this state (inferred from the rudder's wetted area), so that 10 cm is about 0.7° of helm.

Heel raises helm mainly by swinging the sail out to leeward. At a fixed drive, each extra degree of heel adds about 6 N·m, or roughly 0.13° of helm (computed with an assumed 2.7 m force height). The rudder also loses wetted area as the boat heels, which raises the angle needed. Speed matters twice: rudder force grows with speed squared, so a slow boat needs far more angle for the same moment. In the probe the rudder's moment at stall is **790 N·m at 5.4 kn, 500 at 4.6 kn and 1 at 1.2 kn** ([helm report](../BuoyancyTests/helm_report.txt)). Yaw balance barely affects speed, changing a Laser performance model's upwind speed by only about 1.0 % ([Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)), so your speed grades say almost nothing about whether the helm is right.

## The water side has forces you can test today

The most direct force target is a rudder. Full-scale Finn rudders, **measured** in a towing tank at 2.315 m/s behind an upright hull with no leeway, gave **19.4, 38.8, 96.9 and 194 N of side force at 1, 2, 5 and 10°** for one blade, with 173 to 196 N at 10° across seven blades ([Persson et al. 2018](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2018-04__Persson_et_al___Performance_Evaluation_and_Ranking_of_7_rudders.pdf)). The simulator's wetted rudder works out to about 28 N per degree at 2.79 m/s, which scales to about 19 N per degree at the Finn's speed (inferred, not run). That agreement is encouraging, but the Finn blade is a different, larger shape whose area was not read, so treat it as a size check.

The ILCA class-rule drawing, marked not to scale, suggests a rudder blade of at most about 0.107 m² and a board of about 0.232 m² below the keel (computed from its dimensions) ([class rules](https://ilcasailing.org/wp-content/uploads/2026/07/ILCA_Class-Rules-2026-July-2026-MR.pdf)). The simulator's mesh gives a 0.152 m² rudder and a 0.264 m² board ([hydrodynamics](../docs/hydrodynamics.md)). The rudder's inferred **wetted** area, about 0.09 to 0.11 m², is close to the drawing's blade, so the mesh total probably includes parts that should stay dry. The board is about 14 % larger than the estimate. A tape measure on a real boat settles both.

For the hull, the only formula applied to a Laser is **Day's fit to the Munk moment**, the turning moment on a slender body moving slightly sideways. It rests on yacht theory and has no dinghy measurement behind it. At 167 kg, 2.5 m/s and 4° leeway it gives these values (computed), and the moment scales with leeway ([Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)).

| Heel | 0° | 10° | 20° | 30° |
|---|---|---|---|---|
| Hull moment towards wind (N·m) | 15 | 18 | 26 | 37 |

The simulator reproduces this formula to within about 2 N·m in the probe states, which verifies the code and says nothing about a real Laser. Day also gives the foils a zero-lift drift angle that grows with heel, about 2.5° at 20° if its result is in degrees (units not stated in the text read). The simulator lacks it. Because it shifts board and rudder alike, its main effect on helm should be through the extra leeway on the hull, about 16 N·m at 20° (computed).

The closest **measured** dinghy substitute is the 470, a two-person boat with a 4.4 m hull. Upright, its hull alone turns towards the wind, adding the rudder reverses the trend with leeway, and adding the board brings back a slight windward trend. The combined water force acts about **0.22 m ahead of hull centre at 4° leeway and 0.08 m at 10°** (0.05 and 0.017 hull lengths, read from figures). Its rudder force is linear to about 15° and then stops growing while drag rises ([Masuyama and Ogihara 2020](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)). Compare signs, trends and lever arms as fractions of length, never absolute moments.

**The missing term is a hull moment from heel with no leeway at all.** A heeled hull is lopsided under water and steers itself. The 470 study describes this without giving numbers. On three keel cruisers 6.5 to 10.4 m long it was **measured**, and cancelling it takes about **0.15° of rudder per degree of heel** on all three (computed from their coefficients), or 3° at 20° heel ([Masuyama and Fukasawa 2011](http://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2011-01.pdf)). Scaling to an ILCA at 15° heel gives anything from 70 to 200 N·m, a range too wide and too dependent on hull shape to install as a coefficient. A flat, wide dinghy hull is not a fin-keel cruiser. The sign is solid; the size is unknown.

## The sail's position decides the answer and nobody measured it upwind

No readable source gives a measured chordwise force position or yaw moment for an ILCA, Finn, OK or Optimist sail upwind. Day **assumes** the force acts 33 % of the foot length aft of the mast, 36.4 % of the luff length above the boom, and adds an 11° equivalent mast rake read from photographs to represent mast bend ([Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)). The simulator copies this. The 33 % of foot is about 0.90 m, or roughly half of the local chord at that height, and it stays there at every angle of attack.

A real cambered sail moves its force. Compiled measurements of two-dimensional sail sections without a mast, at their best camber, put the lift 45.5 to 49.5 % of chord aft of the leading edge ([Remmlinger](https://remmlinger.com/2D%20aerodynamics.pdf)). Textbook thin-wing theory says the point sits at 0.25 + π × (camber ratio) ÷ (lift coefficient) of the chord. With 9 % camber it moves from about 60 % at a lift coefficient of 0.8 to 47 % at 1.3 (computed). So **sheeting in moves the force forward and easing moves it aft**; flattening moves it forward and more camber moves it aft. A reasonable band for an attached or lightly stalled sail is 40 to 55 % of local chord, 0.70 to 0.96 m aft of the mast. This is theory that ignores the mast, twist and the three-dimensional rig. The simulator sits at the aft half of the band, and a 0.18 m error is worth about 65 N·m or 1.3°.

Heel is the best-supported sail target. The extra windward moment should equal **drive × force height × sin(heel)**, about 96 N·m per 100 N of drive at 20° with a 2.8 m height. Wind-tunnel tests of a 470 mainsail and jib, **measured**, support this form to 20° of heel; their authors say it over-predicts at 30°, where the sails were under-trimmed. At 30° apparent wind the moment coefficient read from their figure grows from about 0.22 upright to 0.31 at 20° heel ([470 study](https://higherlogicdownload.s3.amazonaws.com/SNAME/1516f098-2760-4bff-86fa-9ca63a85f102/UploadedImages/2020-02__Masuyama_and_Ogihara__Science_of_the_470_Sailing_Performance.pdf)). A sail force computed in the heeled frame should reproduce this automatically, so test it directly.

The ILCA 7 downwind tunnel needs a warning that changes earlier advice. Its roll and pitch moments put the force **2.9 to 3.3 m above the water**, close to what geometry suggests. Its yaw moments change with heel as if the height were only 0.7 to 1.2 m. I recomputed both from the [published data file](https://zenodo.org/records/7905073) and the disagreement of about a factor of three stands. The same factor would repair an implausibly short broadside lever of 0.24 m. The paper's definitions (reference length 1.75 m at full scale, moments about the mast station) match how the project's script reads them ([paper](https://research.chalmers.se/publication/546299/file/546299_Fulltext.pdf)). A different length in the yaw normalisation or an error in the moment transformation could explain it, but neither is established. Therefore **the simulator's 2.2 to 3.6 times larger downwind yaw moment does not show that the simulator is wrong**. Use the height and the signs (tighter kicker adds windward moment, windward heel reduces it), not the absolute yaw values, until the authors' thesis or the authors resolve it.

| Target | Value to compare | Strength | Simulator now |
|---|---|---|---|
| Sail force position along chord, upwind | 40 to 55 %, forward when sheeted in | theory only | about 52 %, fixed |
| Force height above water | 2.9 to 3.3 m | measured, downwind | about 2.8 m |
| Extra sail moment from heel | drive × height × sin(heel) | geometry, 470 tunnel to 20° | not tested alone |
| Rudder side force | Finn 19.4 N per degree at 2.3 m/s | measured, other class | about 19 (inferred) |
| Hull moment at 4° leeway | 15 to 37 N·m at 2.5 m/s | model | reproduces it |
| Water force position, upright | 0.05 to 0.017 hull lengths ahead of centre | measured, 470 | not tested |
| Hull moment from heel alone | towards wind, size unknown | measured on cruisers | none |
| Steady upwind helm, about 18 kn | 3.3° ± 1.1° | weak, on water | 0.8° at 40°, 2.1° at 45° |

The last row comes from rudder traces read off the figures of a 12-tack study of one elite ILCA 7 sailor ([Semb et al. 2025](https://doi.org/10.3390/app15158629); [digitised values](../BuoyancyTests/reference/ilca_manoeuvre_reference.csv)). The two tacks read **6.6° and −0.1°**, the samples are short and next to tacks, the water had waves, and the sensor zero, sail trim and sailor mass are not given ([test notes](../docs/test-suite.md)). The hand calculation with assumed ranges for those conditions gives 2.2°, with 90 % of random draws between 0.5 and 4.2°. Boat speed, leeway, side force and sail position each move that answer by 1.5° or more.

## The simulator has one probe error, several soft assumptions and a gap

**The probe error is in the report, not the physics.** The [helm probe](../Assets/Simulation/Tests/HelmProbe.cs) reads the sail and foil forces from the step just simulated but takes moments about the centre of mass after the boat has moved on by one 0.02 s step. The predicted error, side force × speed × 0.02, is 18.1 N·m in the table's case against a logged "hull cross-flow" of −18, and it matches in the other steady cases too. I confirmed the code order and the arithmetic. The conclusion is that the true sail moment is 11 to 18 N·m lower, true cross-flow is about zero, and logged fore-aft positions are 5 to 7 cm too far aft. The tack test computes its moments the same way. Steady rudder angles are unaffected.

The hand calculation had also read 0.6 to 1.8° below the simulator. The audit traces this to the script using the full 0.152 m² rudder at aspect ratio 4.8, while the simulator's flat or heeled rudder is only partly wet. With the inferred wet rudder and full boat speed at the blade, the audit's offline rerun agrees within 0.3°. The same change would lift the on-water theory estimate from 2.2° to between 4.0 and 5.5°. These reruns were not repeated here and the wet area is back-solved, not logged. If they hold, that theory estimate depends heavily on the rudder assumption and should not be quoted without it.

The soft assumptions can be ranked by what a plausible change does to helm. These are sensitivity estimates by judgement and linear arithmetic, not measured errors.

| Assumption | Now | Plausible effect on helm |
|---|---|---|
| Sail force fixed along the boom | 33 % of foot | about ±1.3°, possibly more |
| Rudder wetted area and aspect ratio | from water height at mid blade | up to 2° less if fully wet |
| Mast bend shift | 29 cm, full at 300 N, fades between 25 and 70° boom angle | about 2° in total; ±0.9° for ±3° of rake |
| Sail drive and leeward arm | force law and geometry | ±0.6 to 1.2° |
| Board downwash on rudder | 60 % of far-wake value | −1.7° at none, +1.1° at full |
| Water speed at rudder | full boat speed | +1.1° at Day's 90 % |
| Heel-only hull moment | zero | unknown, possibly several degrees |
| Hull moment at leeway; resistance point | Day; centre of buoyancy | about ±0.4°; ±0.3° |

Mast bend deserves special suspicion. Its rake comes from photographs, the load and boom angles that govern it are assumed ([sail model](../docs/sail-model.md)), it ignores sideways bend to leeward, and its growth with load feeds back into helm. The fixed sail position, an assumed rudder inflow and the missing heel term can also cancel one another, so a helm angle that looks right is not evidence that the parts are right.

The round-ups at high heel are two different things. **The 12.9° "helm" at 21° heel is not a steady value**: the rudder swung from 3 to 26° during averaging. The audit reads the log as an oscillation of about 7 s in which the probe's course and sheet controllers lag, the rudder stalls and brakes, speed falls and the cycle repeats, on top of a real but thin margin of rudder authority. That explanation is inferred; the start of the first round-up was never logged. The 30° case, stopped at 1.2 kn, is a real resting state of the model: the sheeted sail's moment falls to zero near head to wind while the rudder has no flow. The probe helps cause it, since its sailor holds the sheet in, aims for 30° of heel and does not reverse the tiller going backwards in the steady phase. The state also relies on the wing keeping nearly all its side force down to about 15° apparent wind, which follows from a chosen luffing range and has not been measured. Adding aft travel of the sail force at low angles could deepen the trap, so change luffing force and force position together (inference).

Manoeuvres have further gaps that vanish in steady sailing: the hull's slender-body force gives no linear yaw damping, added mass lacks its velocity-product terms, and sail force and downwash respond without delay (all read from code).

## Fix the instrument first, then vary one thing

Write each expected result down before running, and follow the project's rule of visible, foreground runs. The predictions below are the audit's and are the pass criteria I propose.

| Order | Action | Expected result or decision |
|---|---|---|
| 1 | Fix the probe to use the centre of mass from before the step; log rudder wet area and aspect ratio, speed and downwash at the rudder, apparent wind and attack angle, true force position, resistance arm and controller states from the start | Cross-flow falls from −18 to about 0, sail moment from 200 to about 182 N·m; residual under 5 N·m |
| 2 | Captive tests with speed, leeway and heel prescribed: rudder sweep, hull alone, hull plus rudder plus board, sail alone against heel | Compare with the Finn forces, 470 trends and force positions, Day's table and the heel formula; mirrored tacks agree within 0.2° |
| 3 | One-input sweeps in the 3°, 13° and 70° cases: force position 27, 33 and 39 % of foot; mast rake 0, 7.6 and 10.6°; downwash 0, 0.6 and 1; rudder fully wet; rudder inflow 0.9 (needs a new setting) | About ±58 N·m for force position and −100 for no bend; publish a helm range beside every helm value |
| 4 | Separate controller from physics at 20° heel: longer settle, no course integrator, frozen sheet and sailor, locked heel, then a slow heel ramp from 10 to 35° | If the swing vanishes with frozen controls, it was the sailor; if it diverges with heel locked, it is speed and rudder authority |
| 5 | Read the sources: Clark's Laser thesis (already held locally, not yet analysed for steady rudder angle), Keuning and Vermeulen 2003 on heeled yaw balance, Magnander's 2022 thesis on the tunnel moments, Flay 1992 | Look for steady helm on a Laser, a heel-only hull term, the factor of three, and upwind force position |
| 6 | Measure a real ILCA: mast step, board and rudder positions from the transom, rake, wetted rudder at 0 to 25° heel (photos) | Replaces mesh-derived geometry |
| 7 | Only then add physics, each behind a switch: force position moving with attack angle, a heel-only hull moment as a labelled uncertainty, rudder inflow factor | Keep a change only if it improves a target it was not tuned to |
| 8 | Sail your own test: rudder-head sensor, steady legs on both tacks near 0, 10 and 20° heel with the sheet marked, and a sail-less heeled tow | Fit helm against heel; averaging tacks cancels zero error and the slope ignores it |

The project's record of Clark's thesis currently holds only a mean largest tack rudder angle of 49° and a movement time of 6.0 s ([reference file](../BuoyancyTests/reference/ilca_manoeuvre_reference.csv), [thesis record](https://figshare.utas.edu.au/articles/thesis/Validation_of_a_sailing_simulator_using_full_scale_experimental_data/23235968)). Day, who used the same trials, reported uncertainties of 0.5 kn in boat speed and 1.1 kn in wind, no recorded board position and suspect speed data ([Day 2017](https://pureportal.strath.ac.uk/files-asset/64217569/Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf)), so set criteria before overlaying it. The Keuning paper's [university page](https://research.tudelft.nl/en/publications/the-yaw-balance-of-sailing-yachts-upright-and-heeled/) and the [Magnander thesis record](https://odr.chalmers.se/handle/20.500.12380/305825) need opening in a browser, and copyrighted files should stay out of the public repository.

## Conclusion

The lack of a single force to compare against is real, but it no longer blocks progress. The balance breaks into parts of very unequal knowledge: rudder force can be checked against measurement now, the hull formula only against itself and a cousin dinghy, and the sail's position, which carries the most weight, only against theory. That ordering suggests that **more tuning towards a helm angle would teach you nothing**, while a moment budget with an uncertainty beside each line would show which single measurement is worth your next afternoon on the water.

The most informative such measurement is the one that separates the two heel effects. A tow of the heeled hull without sail isolates the missing hull moment, and the slope of helm against heel under sail then tests whether it and the sail's leeward arm add up. Until then, treat 0.8 to 5° of simulated steady helm as plausible in sign and size, calibrated in places and validated nowhere.
