# Evidence ledger

What each boat's physics rests on and what each check can and cannot say. Started 2026-12-17 at the author's request: a well
rounded sim of the ILCA 7 and the SMS, built with as little patching as possible, with tests that mean something. It adds to
[`physics-overview.md`](physics-overview.md) (every model, its basis and its check) **which kind each check is**, and a list
of the patches.

Read from the docs and spot-checked in the code on 2026-12-17; baselines are from headless runs the same day.

## Two kinds of check

The author's split (2026-12-17): one kind says the boat was **constructed** as intended, the other says how the finished
boat **behaves** against the real world.

| Kind | What it is | A pass says | A pass cannot say |
| --- | --- | --- | --- |
| **Construction** | The mesh and masses match the published numbers they were made from; a model reproduces the data it was fitted to (tank towing, the sail tunnel, the ORC table); the test sailor holds its course | The boat was built as intended and nothing broke | That the physics is right: the data is what the model was made from, so it scores high by design |
| **Prediction** | Real inputs go in (wind, speed, a hull, a manoeuvre), the sim predicts something it was not told, and it is compared with a measurement or study it was not fitted to | The model works on something new. Only this may be called validation | Anything outside that case; one boat, one day |

**Not tested at all:** what holds by construction (displaced volume = mass / density, a symmetric boat floats level, the
heave period equals the formula it is written from). Removed from the suite 2026-12-17: they could not fail unless the code
was wrong in a way the other checks would show, and they filled the grade with 100 %s.
**Self-checks** compare two ways of computing one thing (GM from the righting curve against GM from the waterplane; the
settled heel against the static curve; mirror symmetry). They are pass or fail, never graded, and catch a bug in the
implementation.

**Cross-model comparisons** (Day's speed prediction, the offline polar, CFD) are not a kind. They are a prediction with a
note: the reference is another model, so it may share inputs with the sim. A note may lower a check's weight; the only weight
in use is 0.5 on Taylor's restoring moment (a rounded figure with no conditions).

Rules:
1. Every check says its kind in the report line. A prediction's limit is fixed before the first run and written in the
   report and docs, as the Delft series' was.
2. A prediction that is then used to tune something becomes construction from that date. Record it in `results-log.md`.
3. The two kinds are never averaged together. The headline is the prediction grade; construction is shown beside it.
4. Say "validation" only for predictions.

## Baseline, 2026-12-17 (headless, the new split)

| Test | Prediction | Construction | Self-checks |
| --- | --- | --- | --- |
| Hydrostatics | 74.8 % (0/1): Taylor's restoring moment at 7.5°, 170 against about 200 N·m, weight 0.5 | 91.2 % (54/56) | 5/5 |
| Sail aerodynamics | none | 94.1 % (51/52; tunnel 91.9 %) | - |
| Hydrodynamics | none | 87.7 % (9/11) | - |
| Speed | 94.4 % (6/6 speeds against Day's prediction) | 100 % (11/11 course held) | - |
| Tack comparison | 82.2 % (4/5) | - | - |
| Delft series tow (own run) | 42.2 % (3/13) | - | - |

Before this date the suite's "91.9 %" (64/67) mixed everything: about 50 mesh-against-published-numbers checks, 10 identities
and self-checks, and 1 prediction. Old history is in `TestResults/suite_history_before_2026-12-17.csv` and `history.csv`.

## ILCA 7

| Part | Basis | Check (where) | Kind | What it can say |
| --- | --- | --- | --- | --- |
| Hull lines, volume, form coefficients, trim at rest | Measured (Day 2017), **fitted**: the hull shape was fitted to every one of these numbers, each near 0.95 of its limit | Hydrostatics, 56 checks | Construction | The mesh reproduces Day's form numbers. Nothing about the water |
| Masses, centre of mass, sailor's hiking moment | Measured (Day 2017; Winter after Dempster), fitted to Day's swing test; seat position assumed | Hydrostatics (hiking moment against Taylor) | Construction (to verify whether the seat was adjusted to it) | The masses are as specified |
| Hull restoring moment at 7.5° | Buoyancy on the fitted mesh | Hydrostatics, against Taylor's rounded 200 N·m | **Prediction**, weight 0.5 | 170 N·m, 15 % low, just outside its limit; a weak reference |
| Upright resistance, trim and rise, 2 to 9 kn | **Fitted** (Day and Nixon tank). The hull force table's upright drag is the tank's | Hydrodynamics towing | Construction | The tow force at 9 kn is 6.1 % off, trim up to 1.05° off (limit 0.35°). Not a prediction |
| Heel and leeway forces on the hull | OpenFOAM (`ILCA7_hull_cfd.csv`), table on; no tank data | Held-boat forces (by hand, ungraded) | none | A CFD with unknown grid convergence; its vertical force is 11 to 27 % under the weight |
| General hull model with no table | Theory (friction, Michell, thin ship) | Delft series (4 hulls) | **Prediction** | 3 of 13 within limits set beforehand; bow up 1.7 to 2.1° too early on three hulls, hump drag +14 to +51 % on deep hulls |
| Foil lift, drag, stall | Theory; sizes measured on the meshes; stall peak assumed | Rudder force within 2 to 4 % of Finn tank data (one-off, to verify it is a suite check); tack comparison | one-off prediction | The rudder's size is right |
| Sail force law | **Fitted** (ORC mainsail table via Day; the ILCA 7 wind tunnel) | Sail aerodynamics, 52 checks | Construction | The wing law reproduces its own data |
| Sail force position, depowering, mast bend, luffing | Flat-plate data, Day's model, assumed 300 N bend, chosen 10° to 0° and 0.3 s | Speed test | Prediction (via speed) | See speed |
| Speed upwind and reaching, 6 to 18 kn | The sum of the above | Speed against Day's prediction, 94.4 % | **Prediction**, noted: Day's is a calculation from the same tank and tunnel data | The assembly (force balance, heel, leeway, depowering) agrees with Day's VPP. Not a measurement |
| Speed on the water | - | Binns et al. 2002 (measured, in waves): 12 kn beam reach 14 % above it. Shown, not graded | **Prediction candidate** | The only on-water speed measurement |
| Race leg speeds | - | Pan and Sun 2022, 63 races, wind only as a band, ±10 to 20 % (by hand) | **Prediction candidate**, weak | Right range or not |
| Tack | Added mass in turns, foil dynamic stall, cross-flow; the test sailor's settings | Tack comparison against Semb et al. 2025: 82.2 % (4/5) | **Prediction**, noted: the sailor's settings (flat 0.60, footing 10°) were chosen after seeing it | The grade moves about 30 points with the sailor's gains |
| Tack, per tack | - | Clark 2014 (local PDF; only its summary figures are in `ilca_manoeuvre_reference.csv`) | **Prediction candidate** | Not used yet |
| Motions in waves, above 9 kn, heeled and yawed hull | Theory | none | - | Unvalidated (`open-questions.md`) |

**Reading the ILCA's numbers.** Of everything graded, the predictions are the speed against Day (a calculation), the tack
comparison, Taylor's rounded figure and the Delft series. The 90 %s were construction. The on-water evidence (Binns, Pan and
Sun, Clark) is not graded yet.

## SMS

| Part | Basis | Check | Kind | What it can say |
| --- | --- | --- | --- | --- |
| Hull geometry | Measured (DSYHS Sysser 1 IGES, CC0) | Sysser 1 mesh volume 1.7 % under the hydrostatics | Construction | The mesh is the hull |
| Hull resistance, lift, pitch, 10 m | The hull force table: Delft tank and OpenFOAM pressure drag, full size only. Without it the General model is +18 to 175 % high | Tows of Sysser 1 (ungraded) | Construction | Reproduces what the table holds |
| Keel (series' standard) | Measured geometry, lofted blades | Delft tow with keel and rudder, heel 0 to 30° and leeway (ungraded) | Prediction, until the carry-over span was chosen on 2026-12-16 | Side force upright -5 to +7 %, heeled +25 to 29 % |
| Keel carry-over span | Theory (lifting line): the carried-over lift charged on a span to the waterline; the choice was made after seeing the leeway drag (+16 %, up to 2.4×) | The same Delft tow | **Construction** | The leeway drag is right where it was chosen to be (-8 %, rms 12 %) |
| Rudder | The series' rudder 2.3 times deeper (chosen); mass 60 kg assumed | Yacht turning test (ungraded) | none | - |
| Masses, centre of gravity, rig (mast 15.3 m, boom 7.6 m, 75 m2) | **Assumed**; the displacement is the DSYHS one | Stability: GM 1.35 m, vanishing at 136° (ungraded) | none | There is no real boat to check |
| Sail force | The dinghy's wing law on the yacht's area; rigid mast, no crew | Speed legs against the offline polar | Prediction, noted | See below |
| Speed | The sum of the above | `tools/sysser_vpp.py` polar: sim 97 to 101 % at the reference heel (ungraded) | Prediction, **noted**: the polar is another model | The sim's assembly agrees with an offline solver |
| Handling | - | Hand check (`-hand yes`, ungraded) | none | A beam reach holds; the helm let go rounds up |

**Reading the SMS's 97 to 101 %.** The polar is not a measured boat and shares inputs with the sim: hull and keel forces
come from the same Delft tank data as the table, the mainsail's lift and drag from the ORC method the sail law was fitted
to (to verify in `tools/sysser_vpp.py`), and the same assumed mass and rig. It checks that the force balance and helm are
assembled correctly, not that the inputs are right, so its weight should be low (the note). The SMS has no held-out speed
evidence, and none can exist for an assumed boat; the honest prediction is the Delft tank's heel and leeway forces on its
hull and keel, which the span choice already touched.

## Gaps, in the order proposed

1. **ILCA predictions graded:** Binns, Pan and Sun and Clark, limits fixed first, with the sim's conditions stated (wave
   height, wind height, sailor weight). No fitting to them afterwards.
2. **SMS predictions graded:** the Delft tow with keel and rudder (heel and leeway) with its current numbers, labelled
   construction for the span; the polar as a noted prediction with a low weight. Rig and masses marked assumed.
3. **Patch audit** (below): decide each item.
4. **The early bow-up** (and the hump drag) in the General hull model: the one model error both boats inherit.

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
| Carry-over span | `FoilForces.carryOverSpan` (default on) | Fixed the Delft leeway drag, +16 % to -8 % | **Keep, label as construction**; find whether lifting-line theory fixes the span without the Delft data |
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
| Tack: sail flat 0.60, steer by the wind, footing 10°, stiff hiking before the tack | chosen after seeing results (2026-12-10) | **Note on the tack comparison** (it stays a prediction, with this note), as rule 2 says: the settings were chosen after seeing the result says; the grade is S plus tuning |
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
