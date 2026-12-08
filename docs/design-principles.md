# Design principles

The aims behind the physics, as the author set them (2026-12-08). Use them to decide between two ways of modelling
something. What each model rests on: [`physics-overview.md`](physics-overview.md).

## 1. General physics before a perfect Laser match

The sim models one boat today, the ILCA 7 (Laser), but the author wants to add more boats later, and those will have
no towing-tank data. So a model should **extrapolate**: work out its forces from the boat's geometry and textbook
physics, with as few boat-specific numbers as possible, rather than reproduce one boat's measured curves.

- The Laser's measured data (Day and Nixon's tank tests, Day's speeds, the tack study) **test** the model; they do not
  feed it. A fitted model scoring higher on the data it was fitted to is calibration, not validation.
- A lower grade is accepted for generality. Example: the general hull model grades 84.8 % in hydrodynamics against the
  tank-fitted model's 97.3 %, and it became the default because it needs no tank data (2026-12-08).
- The fitted model is not thrown away: it stays as a switch (**Hull Model = Tank**) to compare against.

## 2. Forces from the faces of a simple hull, not from motion-split formulas

The hull's water forces come from its mesh, face by face (`Water/HullFaceForces.cs`; details in
[`hydrodynamics.md`](hydrodynamics.md), section 7).

- **One velocity per face.** Each wet face feels the water moving past it: the boat's motion plus its rotation, minus
  the water's own motion. Forward, sideways, turning, heaving and rolling are not split into separate formulas with
  their own coefficients and angle limits, so nothing switches at a threshold, and turning and roll resistance come out
  of the same faces as forward resistance instead of from regressions for ships (which never fitted a dinghy well).
- **Named physical terms on top, each with its basis**: friction per face (ITTC 1957), push and suction of the flow
  across the hull, wave-making and the trim and sinkage it causes (thin-ship theory), the momentum of water along the
  hull (slender body). A new effect, such as planing lift, is added as another term computed from the same faces and
  flow, not as a separate mode.
- **Few chosen numbers, each labelled.** In the general hull model only the suction coefficient (0.5) is chosen;
  everything else follows from the mesh and the theory.

## 3. The physics hull is a simple mesh anyone can make

The water sees a simplified, invisible hull (`Graphics/Models/ILCA7simplifiedhull.fbx`, about 600 triangles), not the
visual mesh. It must be closed below the deck, sit where the visual hull is, and have its bow along the boat object's
+z. Switch: **Tools > Boat > Physics Hull**. A new boat needs a mesh like this, its masses, and its foils and sail; no
tank data.

## 4. Honest about where the theory stops

Each term's limits are written down, and failed attempts stay in the code behind switches (off) with their results, so
they can be reproduced. Known limit today: thin-ship theory assumes a thin hull, and a Laser is about a third as wide as
it is long, so the bow comes up about 1° too early at 5 to 7 kn. Feeding trim back into the flow and modelling the dry
transom were tried and made it worse ([`open-questions.md`](open-questions.md)). The next step is a method that uses the
real hull surface (a panel method), not a fitted correction.

## 5. Steering like a sailor, not past the stall

Controls should keep a sailor's judgement where the physics would otherwise reward a mistake. Hand steering keeps the
rudder within its blade's stall, the first peak of the blade's lift curve, for the flow it meets now (2026-12-08):
past it the blade mostly brakes. The limit is worked out from the rudder's own lift curve and flow, not set per speed,
so it holds for any boat and any speed.
