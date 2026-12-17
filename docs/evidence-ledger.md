# Evidence ledger

What each boat's physics rests on and what each check can and cannot say. Started 2026-12-17 at the author's request:
a well rounded sim of the ILCA 7 and the SMS, built with as little patching as possible, with tests that say plainly what
they prove. It adds one thing to [`physics-overview.md`](physics-overview.md) (which has every model, its basis and its
check): **how independent each check is**, and a list of the patches.

Read from the docs and spot-checked in the code on 2026-12-17; nothing here was rerun except where a date says so.
Where a row says "to verify", the docs do not settle it.

## Two words that are not the same: basis and evidence

- **Basis** (measured, fitted, theory, chosen, assumed) says where a number came from. Defined in `physics-overview.md`.
- **Evidence class** says what a *check* proves. A check can be fully honest and still prove only a little.

There is no "honest" category: calibration is honest when it is labelled. It answers "was the model built right, and did a
change break it?". It cannot answer "is the physics right?", because the data it compares with already shaped the model.
Held-out data answers that, and so is the only one of these that may be called validation.

| Class | Meaning | What a pass proves | What it cannot prove |
| --- | --- | --- | --- |
| **C** calibration | The model was built, fitted or tuned on this data | The code still does what it was set to do (a regression guard) | That the physics is right |
| **H** held-out | Measured data nothing was fitted to; the limit was fixed before the first look | The model predicts something it was not told | Anything outside that case; a single boat or day |
| **X** cross-model | Compared with another model (a VPP, CFD), not a measurement | The two agree, so the sim's assembly is consistent with it | That either is right; shared inputs make it weaker still |
| **S** study | One real study's conditions, with uncontrolled parts (a sailor, a day) | The sim is in the right range | Fine detail; the grade moves with the test sailor |
| **-** none | Not checked, or by eye only | - | - |

Rules (proposed, they follow `design-principles.md` section 1):

1. A check's class is written in its report line and is part of its name. A held-out check's limit is fixed before the
   first run and written in the report and docs, as the Delft series' was.
2. A held-out check that is then used to tune something becomes **C** from that date. Record it in `results-log.md`.
   Re-labelling is better than hiding it.
3. A **C** or **X** grade is never averaged with an **H** grade. The suite report already separates them (2026-12-17).
4. Say "validation" only for **H**.

## ILCA 7

| Part | Basis | Check (where) | Class | What it can say |
| --- | --- | --- | --- | --- |
| Hull lines, volume, form coefficients, trim at rest | Measured (Day 2017) and **fitted**: the hull shape was fitted to every hydrostatics check, each near 0.95 of its limit | Hydrostatics (67 checks, 91.9 %) | C | The hull mesh reproduces Day's form numbers. Nothing about the water |
| Masses, centre of mass | Measured (Day 2017), fitted to Day's swing test | Hydrostatics | C | As above |
| Sailor mass and hiking moment | Measured (Winter after Dempster); seat position assumed | Hydrostatics, hiking moment against Taylor | C or H: to verify whether the seat was adjusted to it | A plausible moment arm |
| Upright resistance, trim and rise, 2 to 9 kn | **Fitted** (Day and Nixon 2014 tank). The hull force table's upright drag is the tank's | Hydrodynamics towing (9/11, 87.7 %) | C | The tow force at 9 kn is 6.1 % off, trim up to 1.05° off (limit 0.35°). Not a prediction |
| Heel and leeway forces on the hull | OpenFOAM (`ILCA7_hull_cfd.csv`), table on. No tank data | Held-boat forces (by hand) | X at best | CFD against the sim's own assembly. Grid convergence is unknown and the CFD's vertical force is 11 to 27 % under the weight |
| General hull model without a table | Theory (friction, Michell, thin ship) | The Delft series tows (4 hulls, 2026-12-17), not the ILCA | **H** (for the theory only) | 3 of 13 within limits set beforehand. Bow-up 1.7 to 2.1° too early on three hulls, hump drag +14 to +51 % on deep hulls |
| Foil lift and drag, stall | Theory; sizes measured on the meshes; stall peak assumed | Rudder force within 2 to 4 % of Finn tank data (`hydrodynamics.md`, one-off); tack comparison | H once, S | The rudder's size is right; not graded in the suite as far as the docs say |
| Board lift carry-over | Keuning and Verwerft's regression (published), as Day uses it | Speed, tack | C / S | - |
| Sail force law | **Fitted** (ORC mainsail table via Day; the ILCA 7 wind tunnel) | Sail aero: 52 checks, 94.1 %; tunnel 22 values, 91.9 % | C | The wing law reproduces its own tunnel data |
| Sail force position, depowering, mast bend, luffing | Flat-plate data (fitted curve), Day's model, assumed 300 N bend, chosen 10° to 0° and 0.3 s | Speed test, helm sweeps | C / S | - |
| Wind drag | Day's areas and coefficients | Speed variants (ungraded) | - | - |
| Speed upwind and reaching, 6 to 18 kn | The sum of the above | Speed test against Day's prediction (98.0 %) | **C and X**: Day's VPP is a model built from the same tank and tunnel data | The assembly (force balance, heel, leeway, depowering) agrees with Day's. Not a measurement |
| Speed on the water | - | Binns et al. 2002 (measured, in waves), shown not graded; 12 kn beam reach is 14 % above it | H candidate | The only on-water speed measurement. Waves, wind height and sailor weight are not controlled |
| Race leg speeds | - | Pan and Sun 2022, 63 races, wind only as a band, ±10 to 20 % (`results-log.md`, 2026-12-09, by hand) | H candidate, weak | Whether the sim is in the right range |
| Tack | Added mass in turns, foil dynamic stall, cross-flow, test sailor | Tack comparison against Semb et al. 2025: 4/5 within limit, 82.2 % | S | The grade moves about 30 points with the test sailor's gains; the sailor was also chosen after seeing the result (flat 0.60, footing 10°) |
| Tack, per tack | - | Clark 2014 thesis, rudder angles per tack (local PDF; only its summary figures are in `ilca_manoeuvre_reference.csv`) | H candidate | Not used yet |
| Motions in waves, above 9 kn, heeled and yawed hull | Theory | None | - | Unvalidated (`open-questions.md`) |

**Reading the ILCA's 90 %s.** Three of the four headline grades (hydrostatics, sail aero, hydro, and the speed test
against Day) are C or X. They guard against breakage and show the model reproduces what it was built from. The evidence
that the physics is right for a boat is thin: the tack study (S), one on-water speed measurement and a race table (both
ungraded), and the Delft series (H, for the hull theory, which the ILCA's own table then replaces).

## SMS

| Part | Basis | Check | Class | What it can say |
| --- | --- | --- | --- | --- |
| Hull geometry | Measured (DSYHS Sysser 1 IGES, CC0) | Sysser 1 mesh volume 1.7 % under the hydrostatics | H | The mesh is the hull |
| Hull resistance, lift, pitch, 10 m | The hull force table: Delft tank and OpenFOAM pressure drag, full size only. Without the table the General model is +18 to 175 % high | Tows of Sysser 1 (`DsyhsTowTest`, ungraded) | C | Reproduces what the table holds |
| Keel (series' standard) | Measured geometry, lofted blades | Delft tow with keel and rudder, heel 0 to 30° and leeway | H, then **C** since 2026-12-16 | Side force upright -5 to +7 %, heeled +25 to 29 %; tow force with leeway -8 % (rms 12 %) |
| Keel carry-over span | Theory (lifting line): the carried-over lift charged on a span to the waterline. The choice was made after seeing the Delft tow with leeway (was +16 %, up to 2.4×) | The same Delft tow | **C** | The leeway drag is right where it was chosen to be right |
| Rudder | The series' rudder, 2.3 times deeper (chosen); the boat's own mass of 60 kg assumed | Yacht turning test (ungraded) | - | - |
| Masses, centre of gravity, rig (mast 15.3 m, boom 7.6 m, 75 m2 sail) | **Assumed**; the displacement is the DSYHS one | Stability: GM 1.35 m, vanishing at 136° (ungraded) | - | There is no real boat to check against |
| Sail force | The dinghy's wing law (fitted to a dinghy tunnel and an ORC table), on the yacht's area; rigid mast, no crew | Speed legs against the reference polar | X | See below |
| Speed | The sum of the above | `tools/sysser_vpp.py` polar: sim 97 to 101 % at the reference heel (10 and 15 kn) | **X, weak** | The sim's assembly agrees with an offline solver |
| Handling | - | Hand check (`-hand yes`, ungraded) | - | It sails a beam reach and rounds up with the helm let go |

**Reading the SMS's 97 to 101 %.** The polar is not a measured boat, and it shares inputs with the sim: hull and keel forces
come from the same Delft tank data the table is built from, the mainsail's lift and drag from the ORC method that the sail
law was already fitted to (to verify the overlap in `tools/sysser_vpp.py`), and the same assumed mass and rig. It tests that
the sim's force balance and helm are assembled correctly, not that its inputs are right. It is a good regression guard
for the integration and should be labelled that way. The SMS has no held-out speed evidence, and none can exist for an
assumed boat; its honest held-out evidence is the Delft tank's own heel and leeway forces on its hull and keel.

## Gaps, in the order proposed

1. **ILCA hold-outs graded and labelled.** Binns, Pan and Sun and Clark, limits fixed first, as an **H** block beside
   the calibration block. Needs the data read into `ReferenceData/` and the sim's conditions stated (wave height, wind
   height, sailor weight). No fitting to them afterwards.
2. **SMS graded where it has real data:** the Delft tow with keel and rudder (heel and leeway) as a graded, labelled
   check with its current numbers, and the polar as an **X** check. Mark the rig and masses as assumed in the report.
   The tow check will be **C** for the span, so it must say so.
3. **Patch audit** (below): decide each item.
4. **The early bow-up** (and the hump drag) in the General hull model: the one model error that both boats inherit and
   that the series shows on hulls nothing was fitted to.

## Patch audit

Everything that was added to make a result come out, or that stands in for physics not yet in the sim. "Proposed" is my
suggestion for the author to decide. All entries are from the docs and a few code lookups on 2026-12-17.

### Stand-ins for hull physics (the big ones)

| Patch | Where | Why it exists | Proposed |
| --- | --- | --- | --- |
| ILCA hull force table (heel and leeway from OpenFOAM, upright drag = tank) | `Resources/HullTables/ILCA7_hull_cfd.csv`, `BoatSettings` | The General model's hump drag, bow-up and slender-body couple are wrong on a Laser | **Keep and label**: say in every report that it is on. Removing it needs step 4 first. A table switch pair is already in the report header since 2026-12-17 |
| Delft hull force table (SMS and the towed hull) | `Sysser1_full_size_pressure_drag.csv` | The same, +18 to 175 % without it | **Keep and label** |
| Table side and yaw factors | `BoatSettings.hullTableSideFactor` / `...YawFactor` | A tuning knob on the CFD | Both are 1 on ILCA 7 and SMS (checked 2026-12-17): **keep at 1**, remove if never used |
| Tank hull model | `SimulationSettings > Hull Model` | The fitted comparison | **Keep as a switch** (the design principle) |
| GPU hull table | `ILCA7_hull_gpu.csv` | Tried and set back by the author 2026-12-15 | **Keep, off** |
| Carry-over span | `FoilForces.carryOverSpan` (default on) | Fixed the Delft leeway drag, +16 % to -8 % | **Keep, label as C**; find whether lifting-line theory fixes the span without the Delft data |
| Slender-body vertical lift | `HullFaceForces` | Destabilising | Off already; **remove the code if it stays unused** |
| Michell wave drag, thin-ship sinkage and trim | `ThinShipHull` | The theory | Not a patch. This is the model to **fix** (gap 4) |

### Chosen and assumed constants

| Item | Value | Basis | Proposed |
| --- | --- | --- | --- |
| Suction coefficient | 0.5 | Chosen | Keep; the only chosen number in the General model |
| Planing lift factor, added-mass factor | judgement factors | Assumed | Keep; test against held-out data when there is some (planing is unchecked above 9 kn) |
| Damping ratios (bobbing) | - | Assumed | Keep; free decay checks consistency only |
| Stall limit 1.1, dynamic stall 2 × peak | - | Assumed | Keep; checked by the tack comparison (S) |
| Mast bend, 300 N for full bend | - | Assumed | Keep; helm sweeps |
| Luff range 10° to 0°, refill 0.3 s | - | Chosen, assumed | Keep; label |
| Sailor speed 2.5 hike per s, seat position | - | Assumed | Keep; label |
| Hand-steering stall limit (10° always allowed) | 10° | Chosen | Keep |
| Wind the same at every height | - | The author's choice (2026-12-05) | Keep; the wind drag and the sail both depend on it, state it |
| Waves fitted to the Beaufort table | - | Fitted | Keep; motions in waves stay unvalidated |
| Sail force ceiling `SailCloth.maxBoatForce` 3000 N, scaled by area since 2026-12-16 | 3000 N × area | A safety cap; it starved SMS when it did not scale | **Investigate**: is the cap ever reached on the ILCA? If not, remove it |
| `Windage` mast sizes | - | Per boat | **Investigate**: the same trap as the cap (SMS's mast drag differs) |

### The test sailor

These move the tack grade by about 30 points, so they are part of what is graded and must be reported.

| Item | Value | Proposed |
| --- | --- | --- |
| AutoSailor gains | chosen | Keep; report them in every sailing test |
| Tack: sail flat 0.60, steer by the wind, footing 10°, stiff hiking before the tack | chosen after seeing results (2026-12-10) | **Label the tack comparison as C for these settings**, as rule 2 says; the grade is S plus tuning |
| Yacht test helm (yaw damping 3, steer by heading) | chosen 2026-12-16 | Keep; it fixed the test, not the physics (`results-log.md`) |
| Yacht heel limit 28 | a run option | Keep as an option; say which value a number used |

### Off by default

Sailor Reaction (more sideways slide when on), foil lift lag (off since 2026-12-10), the Tank hull model (comparison).
Keep, each with its result in the docs.

### Still to look up

- Whether the sailor's seat position and the hiking moment were adjusted to Taylor's data.
- Whether the Finn rudder-force check is a suite check or a one-off.
- Which of the sail model's inputs the VPP polar shares (sail lift and drag, mast, windage).
- Whether the carry-over span has a theory value that does not depend on the Delft data.
