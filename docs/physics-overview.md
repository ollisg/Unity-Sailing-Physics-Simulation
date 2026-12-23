# Physics overview

Every model in the sim, in one table: what it does, where it lives, what its numbers rest on, and what checks it.
The aims behind them (general physics that extrapolates to other boats, forces from the hull's faces):
[`design-principles.md`](design-principles.md).
How independent each check is, and the list of patches: [`evidence-ledger.md`](evidence-ledger.md).
Details: [`hydrodynamics.md`](hydrodynamics.md) (hull and foils), [`sail-model.md`](sail-model.md) (sail and wind
drag), [`architecture.md`](architecture.md) (how the scripts fit together), [`test-suite.md`](test-suite.md) (the checks).

**Basis**, the words used throughout the docs and the Inspector headers:

| Word | Meaning |
| --- | --- |
| **Measured** | Taken from a measurement of a real Laser / ILCA 7 or of our meshes |
| **Fitted** | Tuned until the model matches a dataset; a check against that dataset is then calibration, not validation |
| **Theory** | Follows from textbook physics or a published regression, with no tuning |
| **Chosen** | Picked by judgement or by the author; the data cannot decide it |
| **Assumed** | A plausible value with no source; a candidate for measurement |

Code paths are under `Assets/Simulation/`.

## Boat (rigid body and mass)

| Model | In one line | Code | Basis | Checked by |
| --- | --- | --- | --- | --- |
| One rigid body | The whole boat is one Unity Rigidbody, stepped every 0.02 s | `Boat/BoatMassModel` | Chosen | `RigidbodyCheck`: Unity adds no force, torque or energy of its own |
| Gyroscopic term | −ω × Iω, which Unity leaves out | `Water/AddedMass` (`gyroscopic`) | Theory | Rigidbody check |
| Hull, mast, foils mass | Hull as a mesh shell, mast and foils as boxes; 167 kg all-up | `Boat/BoatMassModel` | Measured (masses, Day 2017; meshes), fitted to Day's swing test | Hydrostatics (trim at rest, heel moment) |
| Sailor mass | Body segments following the animated bones | `Boat/SailorMassModel` | Measured (Winter 2009 after Dempster 1955); seat position assumed | Hydrostatics (hiking moment against Taylor) |
| Sailor speed | The body moves at most 2.5 hike per second | `Graphics/Character/SailorPose` | Assumed | Tack comparison |
| Sailor Reaction | A moving sailor pushes the boat the other way (off) | `Boat/BoatMassModel` | Theory (momentum) | Speed, tack comparison |
| Boom | Swings by itself about the mast, stopped by the sheet | `Air/BoomRig` | Theory | Sail aerodynamics (boom checks) |
| Backing the sail | The sailor pushes the boom out (J / L), at most 200 N·m | `Air/BoomRig` | Assumed | By hand only |

## Water

| Model | In one line | Code | Basis | Checked by |
| --- | --- | --- | --- | --- |
| Buoyancy | Weight of the displaced water pushes up (Archimedes), on columns or a plane cut of the hull mesh | `Water/HullBuoyancy` | Theory; hull lines fitted to Day's form coefficients | Hydrostatics |
| Wave push | The upthrust tilts with the wave slope, so the boat can surf | `Water/HullBuoyancy` | Theory | Hydrodynamics (push into waves) |
| Resistance | Skin friction plus wave-making drag, acting at the hull | `Water/HullHydrodynamics` | Fitted to towing-tank data (Day and Nixon 2014) | Hydrodynamics (towing): calibration |
| Trim and rise with speed | Bow-up trim and squat / lift as in the tank | `Water/HullHydrodynamics` | Fitted to tank data + hull geometry | Hydrodynamics (trim) |
| Planing lift | At speed the water under the hull lifts it | `Water/HullHydrodynamics` | Theory (flat plate) with a judgement factor | Not checked above 9 kn |
| Heel and friction | Heel changes wetted area and so friction | `Water/HullHydrodynamics` | Measured on the mesh; wave-making change left out | – |
| Bobbing damping | Waves the boat makes carry heave, pitch and roll energy away | `Water/HullHydrodynamics` | Assumed damping ratios | Hydrodynamics (free decay, consistency only) |
| Added mass | The boat drags water along and acts heavier; solved last | `Water/AddedMass` | Theory (strip theory) with a judgement factor | Hydrodynamics (heave period) |
| Added mass in turns | That water turns with the hull and carries the glide | `Water/AddedMass` (`turningTerms`) | Theory | Tack comparison |
| Hull side force | The hull resists sliding sideways | `Water/HullHydrodynamics` | Theory (textbook approximations) | Held-boat forces |
| Munk moment | A hull sliding sideways turns further off course | `Water/HullHydrodynamics` | Day's regression | Held-boat forces (code only) |
| Turning resistance | Bow and stern pushing water sideways slow a turn | `Water/HullHydrodynamics` | Clarke's regression for ships, extrapolated | Held-boat forces (turning) |
| Board lift carry-over | The hull near the board adds to its lift | `Water/FoilForces` | Keuning and Verwerft's regression, as Day uses it | Speed, tack comparison |
| Carry-over induced drag | That lift's induced drag on a span down from the waterline (since 2026-12-16) | `Water/FoilForces` | Lifting-line theory | Delft tow with keel, speed, tack comparison |
| Centreboard and rudder | Small wings with lift, drag and stall (where the lift reaches the section's 1.1, assumed); the board's downwash on the rudder fades as its wake passes to one side; area and chord from the meshes | `Water/FoilForces` | Theory; sizes measured on the meshes (rudder force within 2 to 4 % of Finn tank data); downwash share 0.6 chosen | Held-boat forces (rudder) |
| Foil lift lag (off) | Lift builds over the chords travelled after the attack changes (Wagner, Jones' fit); lift and drag follow the lagged attack | `Water/FoilForces` (`liftLag`) | Theory; applying it to drag and past stall assumed | Tack comparison (off since 2026-12-10, `results-log.md`) |
| Sail force point moves aft | As the sail's flow separates the force moves from 33 % of the foot towards a flat plate's centre (up to half the chord) | `Air/SailWing` (`centreMovesAft`), `Air/BoomRig` | Flat-plate measurements (Fage and Johansen 1927, fitted curve); blend weight shared with the force law | Speed test (downwind rudder); no direct check |
| Foil dynamic stall | Stall comes late while a foil's angle grows fast and goes late while it falls: the share of separated flow lags its steady value by 4 chords travelled; lift up to 2 × the section's peak | `Water/FoilForces` (`dynamicStall`) | Theory (Øye 1991); time constant from the model, 2 × peak assumed | Tack comparison (low-speed helm after the turn) |
| Rudder stall limit | Hand steering keeps the rudder within its blade's stall (first peak of its lift curve) for the flow it meets (speed, leeway, yaw rate, board wake); 10° always allowed | `Water/FoilForces` (`RudderStallRange`), `Controls/BoatControls` | Theory (the blade's own lift curve); 10° chosen | Acceleration probe (stall-limit cases) |
| Rig in the water | Sail and mast float and drag when capsized | `Water/RigWaterContact` | Assumed coefficients | Capsize drill (video, not graded) |

### General hull model (the default since 2026-12-08)

`SimulationSettings > Hull Model = General` replaces resistance, planing, the hull as a wing and turning resistance above
with forces worked out from the hull mesh alone (`Water/HullFaceForces`, `Water/ThinShipHull`; details in
[`hydrodynamics.md`](hydrodynamics.md), section 7). **Default since 2026-12-08**; Tank is kept for comparison.

| Model | In one line | Basis | Checked by |
| --- | --- | --- | --- |
| Face friction | Water sliding along each wet face (ITTC 1957 line) | Theory | Tow test: within about 2 % of the tank's friction |
| Face cross-flow | Push and suction from water crossing the hull | Theory (push), chosen (suction 0.5) | Tack comparison |
| Michell wave-making | Wave energy from the hull's half-breadths | Theory | Tow test with trim: −12 to +3 % from 2 to 9 kn |
| Hull force table (ILCA, on; Delft) | A boat's own OpenFOAM and tank forces in place of the two rows of theory; off with a tick | ILCA upright drag set so the tow meets the tank's total (calibration); heel and leeway CFD, unchecked | ILCA tow within 0.5 %; speed test ([grades](evidence-ledger.md)) |
| Thin-ship sinkage and trim | The same flow's pressure on the hull: suction, and the stern in its own wave trough; tipped by trim, not by heel. **Known limit**: its pitch moment is about 1.7 times too large on dinghy beams (`hydrodynamics.md`, accepted 2026-12-17) | Theory, out of its range | Tow test: sinks 1.9 cm at 5 kn, bow up 1° early at 5 to 7 kn, right at 9 kn |
| Slender-body side force | Water momentum along the hull | Theory | Not yet (held-boat forces) |
| Slender-body vertical lift | The same, up and down | Theory; off (destabilising) | Speed test |

## Air

| Model | In one line | Code | Basis | Checked by |
| --- | --- | --- | --- | --- |
| Sail force | One cambered wing: lift and drag with the angle of attack, blended to a curved plate past the stall, on the cloth area 8.35 m² (since 2026-12-10; the plate keeps the tunnel's newtons) | `Air/SailWing`, `BoomRig` | Fitted (ORC table via Day 2017; ILCA 7 wind tunnel); area measured from the sail plan; aspect ratio and camber effect chosen | Sail aerodynamics: calibration |
| Luffing | The sail goes slack between 10° and 0° of attack and refills in 0.3 s | `Air/SailWing` | Chosen (range), assumed (time) | Tack comparison |
| Depowering | Sheet, Flat and Twist lower the force (Day's model) | `Air/SailWing` | Theory (Day 2017) | Speed test |
| Mast bend | Close-hauled the force acts further aft as the load bends the mast | `Air/SailWing`, `BoomRig` | Assumed (300 N for full bend) | Helm sweeps |
| Sail shape | Position-based cloth; the picture, and the force when the wing is off | `Air/SailCloth` | Chosen | – |
| Wind drag | Wind pushes on hull, mast and sailor | `Air/Windage` | Day (2017) areas and coefficients; the wind of each part's own height, log profile (on since 2026-12-23); sailor's facing and ducking in a tack assumed | Speed variants |
| Wind | Same strength at every height (author's choice). Free sail: gusts ±25 % and shifts ±10° in time, the same everywhere (G) | `Environment/WeatherController` | Chosen | – |

## Sea

| Model | In one line | Code | Basis | Checked by |
| --- | --- | --- | --- | --- |
| Waves | Gerstner waves whose height and length follow the wind | `Environment/GerstnerWaveController` | Fitted to the WMO Beaufort table | – |
| Moving water | The water inside a wave moves; hull and foils feel it | `Environment/GerstnerWaveController`, hull and foils | Theory | Motions in waves are unvalidated |
| Shallow water | Significant wave height held to 0.6 × the depth (2026-12-22); no shoaling or refraction (tried and removed 2026-12-09); tinted | `Environment/GerstnerWaveController`, `Seabed` | 0.6 measured on beaches (Thornton and Guza 1983) | Height against depth measured in the Editor ([`seabed.md`](seabed.md)) |
| Hull waves (picture only) | Linear free-surface waves under the hull's pressure head, dispersion fitted to g k tanh(kh) (`Linear`; `Simple` the old one) | `Environment/GerstnerWaveController`, `Resources/HullWaveUpdate.shader`, `Water/HullWakeSource` | Theory (thin ship, linear waves); weights fitted | By eye and the 19.47° lines of `Save Hull Wave Map`; no force reads it |
| Spray and splashes (picture only) | A sheet leaves up along the hull's surface where the water meets it, at 2 × the speed of the water's edge along the hull; the drops feel gravity, drag, wind and the hull | `Environment/HullSpray`, `HullSplash`, `HullWaterline`, `SprayDrops` | Direction and speed theory (Wagner's wedge); amounts, sizes, drag and side froth chosen | By eye against film; drops inside the hull counted |
| Wake foam (picture only) | Smooth middle, foam from the stern corners and widest part, small crests at 35°; whirls shed at the edges carry the foam | `Environment/HullWake`, `WakeEddies`, `WakeFoamMap` | Shape, sizes and times chosen; the whirl is a shielded vortex | By eye against film |
| Grounding | Hull and foil faces pushed out of the bottom, with friction | `Water/SeabedContact` | Chosen stiffness and damping, assumed friction | By eye only |

## Not in the sim

Gusts that vary over the water, a flogging sail's drag, a heel-only hull yaw moment, and (by default) the
sailor's push on the boat. Open questions with their status: [`open-questions.md`](open-questions.md).
