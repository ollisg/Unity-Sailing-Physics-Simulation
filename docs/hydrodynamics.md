# Hull hydrodynamics

What the water does to the hull, how it is modelled here, and how much to trust each part. Written to learn from: each
section gives the idea first, then the formula, then what is assumed.

Code: `Simulation/Water/HullBuoyancy.cs` (floating), `HullHydrodynamics.cs` (moving), `AddedMass.cs` (inertia of the
water), `FoilForces.cs` (board and rudder), `Environment/GerstnerWaveController.cs` (the water under the hull).
Switch: **Hull Buoyancy > Use Hydrodynamics**. Off gives the earlier model, for comparison.

**Two hull models (since 2026-12-08).** Sections 1 to 6 describe the **Tank** model, built on the Laser's towing-tank
data. The default is now the **General** model (section 7), which works the same forces out from the hull mesh with
thin-ship theory, so it also works for other boats; buoyancy, added mass and radiation damping are shared. Switch:
`SimulationSettings > Hull Model`.

## The earlier model, and why it was not enough

Buoyancy plus a linear drag on each hull column. Three things were missing:

| Missing | What you saw |
| --- | --- |
| Realistic resistance (3 to 8 times too small from 4 to 8 kn) | Boat speeds far too high |
| Added mass and wave damping | The hull bounced like a cork on a spring: damping ratios of only 0.05 to 0.09 |
| Planing lift | Nothing lifted or steadied the hull at speed |

## 1. Resistance

Split the way towing tanks split it:

**Friction**, water dragging along the skin. The ITTC-1957 line:

    Re = U · L / ν          Cf = 0.075 / (log10 Re − 2)²          Rf = ½ ρ U² S Cf

L = 3.79 m waterline length, S ≈ 3.02 m² wetted area at 167 kg, ν = 1.19e-6 m²/s.

**Residuary**, mostly the energy that goes into the boat's own waves. There is no formula worth using for a dinghy, so it
is a table: Day & Nixon (2014) towing tests of a Laser hull (total minus friction), interpolated by displaced volume.
Below 2 kn it is assumed to fall as U⁴; above 9 kn the last slope is continued (not measured).

Idea to learn: the **Froude number** `Fn = U / √(g L)` decides how waves behave. Around Fn 0.4 to 0.6 (5 to 7 kn here) the
boat sits in the trough of its own wave and resistance climbs steeply, the "hump". Past it the hull starts to plane and
resistance grows much more slowly: 112 N at 6 kn, 216 N at 9 kn.

**Where the sailor sits.** The same tank tests towed the hull trimmed 'bow down' (2 to 5 kn) and 'stern down' (4 to
9 kn). The sim uses the ratios to level trim (switch Hull Hydrodynamics > Trim Resistance):

| Speed | Bow down 2.1° | Stern down 1.1° |
| --- | --- | --- |
| 2 kn | -2 % | 0 % (assumed) |
| 3 kn | +4 % | +12 % (assumed) |
| 4.5 kn | +11 % | +32 % |
| 5 kn | +10 % (held above) | +25 % |
| 6 kn | | +16 % |
| 7 kn | | +4 % |
| 8 to 9 kn | | -3 % |

- *Measured:* the ratios above (hull only, upright, towed).
- *Assumed:* the sailor's starting spot counts as level trim; moving them gives a static trim of
  `85 kg · g · distance / pitch stiffness` (0.35 m forward is about 0.7° bow down, 0.55 m aft about 1° bow up); the drag
  changes linearly with that angle and stays put beyond the tested trims. The trim angles of the tank's conditions are
  the ones that reproduce its waterline lengths on this hull model.
- *Left out:* the sail's own bow-down push (which a real sailor counters by sliding aft) does not enter this number, and
  neither does heel (light-wind sailors heel to leeward to lift wetted area out).
- *Seen in the sim* (flat water, automatic sailor): 0.4 m aft close-hauled in 10 kn of wind costs 0.25 kn (5.08 -> 4.83);
  planing on a 120° reach in 17 kn it gains 0.05 kn (7.58 -> 7.63) and lifts the bow from 1.5 to 2.2° (both measured
  before the 2026-12-04 sinkage fix, not repeated).

**Heel** (switch Hull Hydrodynamics > Heel Resistance, plane buoyancy only). A heeled dinghy hull has less skin in the
water, so less friction. At start-up the hull mesh is heeled both ways, sunk to the boat's weight and its wetted area
read; the friction is multiplied by that ratio:

| Heel | 0° | 5° | 10° | 15° | 20° | 30° | 45° |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Wetted area | 100 % | 97.7 % | 91.6 % | 84.7 % | 80.3 % | 76.7 % | 74.8 % |

- *Measured on the model:* the ratios. Day (2017) estimates the change the same way, from a CAD model.
- *Left out:* the change in wave-making (residuary) resistance with heel, which Day takes from the Delft series. It
  works against the friction gain, so the gain from heel here is an **upper bound**.
- *Seen in the speed variants:* holding 10° of windward heel on a 9 kn broad reach gained 0.05 kn.

**Where it acts** (switch Hull Hydrodynamics > Drag At Hull). The water drags on the hull, so the resistance acts across
the hull at the centre of the displaced water (`HullBuoyancy.CentreOfBuoyancy`, this step), at waterline height. The
idea to learn: a force that does not pass through the centre of mass also turns the boat. When the sailor hikes, the
centre of mass of boat and sailor moves to windward, and when the boat heels, the displaced water moves to leeward. In
steady sailing that gap is the righting lever (heeling moment / weight, about half a metre close-hauled with the
sailor hiked). Drag acting that far to leeward of the centre of mass turns the bow away from the wind. It works against
the sail's drive, which acts to leeward at the sail and turns the bow towards the wind. Together they make the heeled
boat's weather helm.

- Until 2026-12-04 the force acted straight below the centre of mass, so it turned the boat not at all, and the helm
  carried the sail's part alone.
- *Assumed:* friction and wave resistance act at the same point across the hull (friction really acts over the wetted
  skin, a little nearer the centre plane). Fore and aft the point does not matter, and its height is unchanged.
- *Seen in the helm probe* (14 kn, flat water): 38 to 77 N·m of turn away from the wind. The steady helm fell by 0.5 to
  1.5°, speed changed by 0.03 kn or less, and at 20° of heel with the sheet in the boat now holds its course instead of
  rounding up ([test-suite.md](test-suite.md#helm-probe-diagnostic)).

## 2. Added mass

A hull cannot accelerate without accelerating water too. It behaves as if it were heavier, differently in each direction.
Estimated by **strip theory**: slice the hull, use a simple 2-D result for each slice, add them up.

| Direction | Per metre of hull | Result | Compare |
| --- | --- | --- | --- |
| Heave | 0.6 · ρ π b² / 2 | 660 kg | boat 167 kg |
| Pitch | 0.6 · ρ π b² x² / 2 | 434 kg·m² | boat 285 |
| Roll | 0.6 · ρ π b⁴ / 16 | 19 kg·m² | boat 112 |
| Sway | ρ π T² / 2 | about 32 kg | |
| Yaw | ρ π T² x² / 2 | about 22 kg·m² | |
| Surge | 5 % of boat mass | 8 kg | |

b = half beam of the slice, T = its draft, x = distance from the centre of flotation. The 0.6 is a judgement (flat-plate
values are too high for a short, rounded hull; the true value also depends on the frequency of the motion). The
centreboard and rudder add their own, ρ π c² / 4 per metre of wet span, reduced for short span.

**Implementation trick.** Unity's Rigidbody has one mass for all directions, and applying `−A · acceleration` as a force
using last step's acceleration explodes when A is bigger than the mass. `AddedMass` instead runs after all other forces
and solves `(M + A) · acceleration = forces + weight` (a 6×6 system), then adds the one correction force and torque that
make PhysX produce that acceleration. Weight acts on the real mass only.

**In a turn** (switch Added Mass > Turning Terms, on since 2026-12-07). The water's momentum is p = A · v, and the
force on the boat is −dp/dt (Kirchhoff's equations). The solve above gives −A · (acceleration), which treats the
water as extra boat: to bend its path through a turn the boat would need (m + A_sway) · u · r of side force, as if the
water it drags sideways had to be swung round too. But A turns with the hull, so the true sideways term is only
A_surge · u · r, and the water's sideways momentum is handed forward instead (+A_sway · v · r, where v is the
sideways speed): the glide out of a turn. The solver now adds the difference, −ω × (A V) + A (ω × v), before solving.
Sway added mass here is about 32 kg for the hull plus the board's and rudder's, so close to half the boat's mass is
no longer swung round. Left out: the heave added mass held to the water surface (it does not turn with the hull), and
the Munk moment (−v × p), which the hull has from Day and the foils' lift at a quarter chord already contains.
*Theory, nothing fitted.* Graded tack: exit / entry speed 0.40 -> 0.47, lowest forward speed 0.40 -> 0.59 kn.

## 3. Wave radiation damping

A bobbing hull sends waves away, and they carry energy off. This is what stops a real boat from bouncing. Set as a share
ζ of critical damping:

    force = −B · (hull velocity − water surface velocity)          B = 2 ζ √(K (M + A))

ζ = 0.30 heave, 0.30 pitch, 0.08 roll. **These are assumed typical values**, not measured for this hull. They are the
first thing to calibrate if free-decay measurements of a real ILCA ever become available.

## 4. What waves do to the hull

- **Averaging over the hull.** A wave much shorter than the hull pushes up on one part and down on another. Each wave is
  weighted by `exp(−(a² + c²) / 6)`, with a = wavenumber along the hull × half length and c the same across. Long waves
  pass unchanged, short ones vanish. (The earlier 5 × 3 point samples, 0.95 m apart, turned short waves into false heave
  and pitch.)
- **Upthrust leans with the water.** It acts along (−slope, 1, −slope), so a wave face can push the boat downhill.
  This is the Froude–Krylov force, and it is what makes surfing possible.
- **So do the other heave forces.** Wave damping, planing lift and the water's added mass in heave act along the water
  surface's normal too. Before 2026-12-03 they pointed straight up (added mass: along the mast), which in a head sea gave
  the boat a forward push that has no physical source. Past about 40° between hull and water the added mass turns over
  to the hull's own axis (fully by 70°), because a capsized hull is no longer a heaving hull.
- **The water accelerates the added mass.** Force = A · vertical acceleration of the surface, as met by the moving boat
  (the *encounter* rate: heading into waves meets them faster).
- **Physics clock.** Waves advance once per drawn frame; inside a physics step the sampling moves the phases to the
  physics time, so results do not depend on frame rate.

## 5. Planing

At speed, water thrown down by the bottom holds part of the weight. The model has two parts.

**Steady attitude (from data).** The tank measured trim and rise against speed. At start-up the actual hull mesh is put
at that trim and rise; whatever lift and moment buoyancy then fails to provide is taken to be hydrodynamic. Values for
this boat are printed to the Console ("attitude calibration"). Why not just stiffness × angle: the pitch restoring moment
is far from linear. At the boat's displacement it is 729 N·m at 2°, 1163 at 4° and only 1548 at 8°, where a linear
estimate says 3482. The linear version made the boat stand on its tail above 6.5 kn.

The steady force for this boat (weight 1638 N), from the console printout of 2026-12-04:

| Speed | Rise | Steady force (+ up) |
| --- | --- | --- |
| 4 kn | -11 mm | -356 N |
| 5 kn | -14 mm | -447 N |
| 6 kn | -5 mm | -255 N |
| 7 kn | +10 mm | +70 N |
| 8 kn | +21 mm | +300 N |
| 9 kn | +30 mm | +451 N |

A negative force is the suction that pulls a hull down below planing speed. Below 2 kn it grows with the square of the speed (Bernoulli; since
2026-12-07, before a straight line from zero), so a boat drifting at 0.5 kn feels about 10 N of it.

**A side effect to know about (assumed, not measured).** The steady force acts on the hull's centre plane, while the
upthrust moves to the low side when the boat heels. So the part of the righting moment that comes from the hull's shape
(not the sailor's hiking) grows or shrinks with the upthrust: worked out from the forces above, about 23 to 27 % more at
4.5 to 5.5 kn and about 18 to 28 % less at 8 to 9 kn. The tank tests were upright, so nothing says how the real dynamic
pressure acts on a heeled hull.

**Changes around it (from theory).** The speed part of Savitsky's (1964) flat planing plate,
`C_L = 0.012 √λ τ^1.1` (τ trim in degrees, λ wetted length / beam, force = C_L · ½ ρ U² b²), gives how lift changes with
the angle the bottom meets the water:

    angle = trim − water slope − tank trim − (vertical speed relative to the water) / U
    ΔL = Lα · angle,        Lα ≈ 515 U² N per radian (60 % of the flat plate, b = 1.07 m, λ = 3)

The `vertical speed / U` term is a damper that grows with speed, and the same lift spread over the wetted length damps
pitch (`Lα / U · length² / 12`). It fades in between 2 and 4.5 m/s and acts 0.15 m ahead of the centre of flotation.

**One assumption to know about.** When the bow rises above the measured trim, a real hull is met further aft, which
pushes the bow back down. This is represented by letting the steady bow-up couple fade out over 6° of extra trim (and
grow below it). Without it, waves could pump the boat into a stern-standing attitude. The 6° is a choice, not data.

## 6. Hull side force, board and rudder

- **Blade size from the mesh.** Area, mean chord and the quarter-chord line of board and rudder are measured strip by
  strip on the blade's outline; the board counts only below the hull's bottom (8.9 cm of the mesh sits inside the hull).
  Board: span 0.709 m, area 0.264 m², aspect ratio 3.0 with the hull as end plate. Rudder: 0.747 m, 0.152 m², 4.8.
  Until 2026-12-04 the chord came from the raked blade's bounding box: 0.352 and 0.193 m².
- Water crossing the hull sideways: `½ ρ Cd A v |v|`, Cd = 1.0, A = 0.24 m² underwater side area.
- Hull as a very short wing (slender-body theory): `Y = (π/2) ρ T² U v`, applied forward of the middle.
- **The hull's turning moment at leeway** (switch Day Yaw Moment). A slender hull moving a little sideways is also
  turned (the Munk moment). The lever of the side force above gave only about half of Day's (2017, eq. 13-14) value, so a
  pure couple tops it up: `N = (π/2) ρ U v N0`, `N0 = 0.0002164 · mass − 0.014572`, times
  `1 + 0.00966 φ + 0.00134 φ²` for heel φ in degrees (held at 35° beyond that). *From Day's regression, not measured
  here.* In the speed variants it changes the speed by 0.01 kn or less and the rudder angle by 0.1 to 0.2°.
- **The hull resisting a turn** (switch Hull Yaw Damping, on since 2026-12-07). Turning, the bow and stern slide
  sideways through the water in opposite directions; the Munk moment above sees only the leeway at the centre of mass,
  so before this the hull's only resistance to turning was its cross-flow drag (16 N·m·s at 2.5 m/s). Now
  `N = −N_r r`, `N_r = π (T/L)² (1/4 + 0.039 B/T − 0.56 B/L) · ½ ρ L⁴ U` (Clarke, Gedling and Hine 1983), with the
  floating draft T 0.093 m, waterline beam B 1.11 m and length L 3.79 m: 271 N·m·s at 2.5 m/s, about a ninth of what
  board and rudder give. *A regression of ships' hulls*, whose B/T is 2 to 4; this hull's is 12 and the B/T term makes
  most of the value, so it is an extrapolation (the 1/4 term alone, plain slender-body theory, would give 124). Upright
  value at every heel.
- **Hull carry-over of the centreboard's lift** (switch Foil Forces > Hull Carry Over, on since 2026-12-05). The hull
  ahead of a keel or board turns the water too, so together they make more side force than the board alone. Day (2017)
  takes this from Keuning and Verwerft's regression of yacht-keel tank tests: lift × (1 + 1.8 T / b), T the hull's draft
  (9.5 cm at rest), b the board's wet span (0.709 m down): 1.24, more with the board raised. The sim multiplies the board's
  C_L by it, and its induced drag grows to match. Day's lift slope for the same board, 5.7 AR / (1.8 + √(AR² + 4)) with
  AR = 2 b / c = 3.8, is 3.56 per radian, close to the sim's 3.79 (aspect ratio 3.0 with the hull as a 1.6 end plate), so
  only the carry-over was added. *From a yacht regression applied to a dinghy, as Day does; not measured on a Laser.*
  On the Delft series keel it is × 2.05 and the upright side force comes out within a few per cent of the tank's
  (2026-12-11), not an independent check: the regression was fitted to that series.
  **Its induced drag** (switch Foil Forces > Carry Over Span, on since 2026-12-16): the carried-over lift is made over the
  hull's draft as well, so the induced drag takes a span reaching from the board's tip to the waterline, the aspect ratio
  × ((b + T) / b)² (theory: a lifting surface that meets the free surface; nothing fitted). Before, all of it sat on the
  board's own span: on the Delft keel (gain 2.05, (b + T) / b = 1.59, span factor 2.5) the drag from leeway was 1.9 to 2.8
  times the tank's. Full-size Delft tow, the 47 runs with leeway: tow force against the tank mean +16.0 %, rms 36.7 %
  (largest +97 %) before, −7.9 %, rms 12.2 % after (what is left is mostly the hull's −10 % upright). On the ILCA
  ((b + T) / b = 1.13) the board's induced drag falls 22 %. The rudder's downwash still uses the board's own span.
- Foils: aspect ratio now follows the **wet** span (a half-raised rudder is a worse wing), the centreboard's **downwash**
  turns the flow reaching the rudder (60 % of the far-wake value, chosen), and both foils carry added mass.
- **Where the board's wake goes** (`FoilForces.downwashGeometry`, on since 2026-12-09). The wake trails along the
  water's flow, so at leeway β it passes about L tan β to one side of the rudder (L about 2 m). The downwash comes from
  the board's trailing vortices, its tip vortex and that vortex's mirror image in the hull, a pair about two wet spans
  apart; seen from far behind, the sideways flow they make falls off away from the wake as s² / (s² + z²), s = the
  board's wet span, z = the rudder's distance from the wake in the direction of the board's lift. Steady upwind (3° of
  leeway, z about 0.1 m) the rudder keeps 98 % of the downwash; sliding at 30° (z about 1.2 m) about a quarter. *Theory
  (a vortex pair), simplified: one point per foil, the wake taken straight.*
- **Stall at the section's lift** (`FoilForces.sectionStall`, on since 2026-12-09; `sectionMaxLift` 1.1, assumed).
  The sections of a short foil meet the water at less than its geometric angle, because its own trailing vortices turn
  the flow (lifting-line theory). So the stall is set where the foil's lift reaches the section's highest lift,
  C_L,max = 1.1 (a NACA 0012-like section at 1 to 5 × 10⁵ Reynolds number, about 1.0 to 1.2): at
  1.1 / (2π AR / (AR + 2)), 16.7° for the board (aspect ratio 3.0), 17.2° for the rudder two-thirds wet (2.8), 14.2° for
  the whole rudder (4.8). Before, every foil stalled at 14° whatever its shape, so the stubby blades topped out at
  C_L 0.9. The flat-plate blend above the stall is unchanged; the carry-over gain does not move the stall (it is the
  hull's lift, not the board section's).
- **Dynamic stall** (`FoilForces.dynamicStall`, on since 2026-12-10). The steady lift curve is a blend of attached
  lift and the flat plate's, weighted by the share of separated flow (0 below the stall, 1 from 8° past it). With
  dynamic stall that share follows its steady value with a time constant of 4 chords travelled (Øye 1991, the model
  wind-turbine codes use; `dynamicStallChords`). A foil whose angle grows fast keeps attached flow past the stall and
  lifts more, up to 2 × the section's 1.1 (`dynamicMaxLift`, assumed: pitching sections reach 1.5 to 2 × their steady
  peak); one whose angle falls keeps separated flow a little longer. Steady flow is unchanged. At 1 m/s the board's
  time constant is about 1.4 s, so it matters in a tack and when the boat starts sliding, not while sailing a course.
- **Lift lag** (`FoilForces.liftLag`, off; added 2026-12-10): Wagner's lift build-up (Jones' two-term fit); lift and
  drag follow the lagged attack. Off, see `results-log.md` (2026-12-10).
- **Going astern** (`FoilForces.asternFlow`, on since 2026-12-07): with the water coming from behind, the trailing edge
  leads, so the centre of pressure moves from a quarter chord behind the leading edge to a quarter chord ahead of the
  trailing edge (0.5 × the wet mean chord further aft, thin-aerofoil theory), and the centreboard's wake, which now
  flows forward, no longer reaches the rudder. Lift and drag coefficients are unchanged (symmetric section). In irons a
  backing boat's rudder force now acts at the right place on the blade.
- **Raising the centreboard** (`FoilForces.boardUp`, R / F, up to 75 %): the span below the hull gets shorter from the
  bottom, and area, aspect ratio, drag, side force, added mass and roll damping shrink with it. Off the wind there is
  little side force to resist, so less board means less friction. It is not a free gain upwind: leeway and the drag that
  comes with lift grow. Day (2017) assumes the board fully down upwind and half down downwind. The board's friction
  coefficient (0.012 on its planform area) is an estimate, and the 3 kg it moves is ignored.

## 7. The general hull model (2026-12-08)

Why it exists: [`design-principles.md`](design-principles.md) (general physics that extrapolates to boats with no tank
data, forces from the faces of a simple hull with one velocity per face). Everything above is built on the Laser's
towing-tank data, so it works for the Laser only. The general hull model
(`Water/HullFaceForces.cs`, `Water/ThinShipHull.cs`) works out the same forces from the hull mesh alone, so another
boat needs only its mesh and mass. The Laser's tank data then **test** it instead of feeding it. Switch:
`Assets/Resources/SimulationSettings.asset` > **Hull Model** = General (plane buoyancy mode). The default since 2026-12-08 (author's choice); Tank,
sections 1 to 6, stays for comparison.

Kept as they are: buoyancy (section 0 of `HullBuoyancy`), added mass (2), radiation damping (3), wave excitation (4).
Replaced: resistance (1), planing (5), the hull as a wing and its turning resistance (6), the columns' cross-flow drag.

| Term | Idea | Formula | Basis |
| --- | --- | --- | --- |
| Friction | Water sliding along each wet face drags it | ½ ρ C_f A \|v_t\| v_t per face, C_f = 0.075 / (log₁₀Re − 2)² at the wet length | Theory (ITTC 1957) |
| Cross-flow | Water crossing the hull pushes on the faces it meets, sucks on the ones it leaves | ½ ρ C (v_c·n)² A, push C = 1, suction C = 0.5; v_c = flow across the hull's long axis | Theory (push), chosen (suction) |
| Wave-making | The energy carried off by the waves the hull makes | Michell's thin-ship integral over the half-breadths cut from the mesh (160 × 20 cells, computed once at start) | Theory |
| Sinkage and trim | The same flow's pressure on the wet hull: suction at displacement speed, the stern in its own wave trough at speed | Thin-ship sources under a linear free surface; p = −ρUφ_x summed over the wet hull at rest; tables against speed at start | Theory |
| Slender-body side force | Water near the hull moves with it; a slice passing bow to stern changes its momentum | f(x) = U d/dx (m(x) w(x)), m = ρπd²/2 per section | Theory |
| Slender-body vertical lift | The same, up and down (planing lift), m = ρπb²/8 | **Off**: see below | Theory |

The cross-flow uses only the flow across the hull's long axis, the "cross-flow principle" of slender bodies: flow along a
streamlined hull makes friction and waves, not the bluff-body pressure that flow across it makes. Each face still has one
velocity (the boat's motion plus rotation, minus the water's); nothing switches at an angle.

**First results** (Laser, nothing fitted; reports in `TestResults/archive/*_general_2026-12-08.txt`):

| Speed through the water | 2 kn | 4 kn | 5 kn | 6 kn | 7 kn | 9 kn |
| --- | --- | --- | --- | --- | --- | --- |
| Michell wave-making / tank residuary (N) | 1.7 / 1.0 | 17 / 14 | 64 / 40 | 98 / 76 | 116 / 107 | 144 / 137 |
| Towed total / tank (N) | 7.7 / 6.9 | 38 / 34 | 96 / 71 | 142 / 120 | 175 / 164 | 237 / 228 |
| Trim, bow up ° / tank | 0.03 / 0.0 | 0.13 / 0.10 | 0.22 / 0.74 | 0.36 / 1.86 | 0.62 / 2.70 | 1.74 / 3.17 |

- Friction alone agrees with the tank's within about 2 %. The excess is Michell's hump around 5 kn (+35 % in total),
  which thin-ship theory is known to over-predict for a beamy hull; from 7 kn it is within 4 to 6 %.
- The cut reproduces the displaced volume (0.163 m³) from the mesh.
- Trim is too flat at speed: in the tank the stern settles into the hull's own wave trough. That vertical force and
  moment of the wave system is not modelled yet.
- Hydrodynamics 78.5 % (9/11; tank model 97.3 %, fitted). Free decay and the push into waves pass.
- Tack comparison 64.7 % (2/5; tank model 56.0 %): the boat keeps more speed through the tack (exit / entry 0.70, was
  0.51; lowest 1.4 kn, was 0.2) and changes course over the ground 93° (113°; study 80°). The faces resist turning and
  sliding less than Clarke's ship formula did at low speed.
- Speed test with the vertical slender-body lift on: 79.2 % (11/17). At 15 kn on a beam reach and 18 kn at 120° the bow
  dived 4 to 5° and the boat slowed to 6 kn with 12° of rudder. With a rigid-wall free surface this term's pitch moment
  is destabilising (a Munk moment in pitch: bow down makes more bow down), and at these speeds nothing opposes it. Off:
  **91.0 % (13/17)**, 15 kn beam reach 8.6 kn (tank model 9.3), 18 kn at 120° 10.4 (10.1), upwind 4 to 8 % slower than
  the tank model, the bow 1 to 3° down at speed (tank model 0 to 1° up). Kept off.

**Sinkage and trim (added the same day, switch Wave Trim).** The thin-ship sources that give Michell's resistance
also give the pressure the flow puts on the hull, p = −ρUφ_x. φ is split into the double-body flow (the free surface as
a rigid wall: the suction that sinks a hull at displacement speed, summed directly) and the free-surface part (the hull's
own waves, as a Fourier integral whose wave pole is taken so the waves form behind the hull). Summed over the wet hull
at rest this gives a vertical force and a bow-up moment against speed, applied about the resting waterline and scaled
by the wet area. Check: the same pressure along the hull gives 0.9 to 86 N of drag against Michell's 1.7 to 116 N
(2 to 7 kn), the right sign and size; lower above 7 kn.

| | 2 kn | 4 kn | 5 kn | 6 kn | 7 kn | 9 kn |
| --- | --- | --- | --- | --- | --- | --- |
| Towed / tank (N) | 7.1 / 6.9 | 34.1 / 34.4 | 70.7 / 71.2 | 105 / 120 | 148 / 164 | 227 / 228 |
| Trim, bow up ° / tank | 0.0 / 0.0 | 0.26 / 0.10 | 1.80 / 0.74 | 3.09 / 1.86 | 3.52 / 2.70 | 3.29 / 3.17 |
| Rise cm (tank: sinks up to 1.4 at 4.5 to 5 kn, +3 at 9 kn) | −0.2 | −1.0 | −1.9 | −1.2 | +0.1 | +1.6 |

- Hydrodynamics **84.2 % (9/11)**: resistance within −12 to +3 % (graded 4 to 9 kn: outside 6 % at 6 and 7 kn), the bow
  up about 1° too early at 5 to 7 kn, right at 9 kn.
- Speed test **94.0 % (15/17)** (tank model 95.3 %, 17/17): the bow 0.3 to 1.8° up at speed; 15 kn beam reach 9.0 kn,
  18 kn at 120° 10.2 kn; 12 kn upwind 4.99 kn (tank model 4.82, Day 5.25).
- Tack comparison **65.7 % (2/5)**: course change 88° (study 80°), exit / entry 0.70, lowest forward 1.5 kn.
- Reports: `TestResults/archive/*_general_trim_2026-12-08.txt`.

**Heel does not tip the sinkage and trim (2026-12-09, switch Wave Trim Level, on).** The tables are worked out for the
upright hull. Until now the force acted along the hull's own up and the moment about its own cross axis, so with heel φ
the bow-up moment M (about 1100 N·m at 5.5 kn) gained a part M sin φ about the vertical: a false turning moment, bow
away from the wind, −230 N·m at 12° of heel and −480 at 22°. Heel does not tip these forces, while trim does. Seen slice
by slice along the hull, a pressure that changes only fore and aft pushes each cross-section along the water surface's
normal, because the section's wet girth projects onto its waterline beam whatever the heel. Trimming the hull instead
changes how the section areas grow along it, and that adds lift × tan(trim) along the hull: exactly what the hull's own
up gives, so it stays. The force now acts along the hull's up with the heel taken out (the water surface's normal
projected across the hull), and the moment about the level cross axis. Upright nothing changes (the flat-water tows
repeat exactly).

A first version made the force fully vertical (trim taken out as well). It was wrong and was not kept: towed at the
tank's trim (2.5° from the hull's axis at 5 kn) the hull lost the suction's 27.6 N of forward component and its
resistance rose to +35 % at 5 kn (was −4 %), and the upright legs of the speed test slowed by 0.3 to 0.5 kn. That
component is the trimmed hull's pressure drag, which the level tables leave out.

| Helm probe, 14 kn | hull-water turning moment, N·m | helm | speed kn |
| --- | --- | --- | --- |
| 45°, heel 12° | −255 → −42 | −0.3° → 4.3° | 5.52 → 5.31 |
| 45°, flat (3°) | −64 → −28 | 2.1° → 3.1° | 4.87 → 4.81 |
| 45°, Flat 0.6 / Twist 0.3 | −88 → −6 | −0.4° → 2.3° | 4.56 → 4.54 |
| 70°, heel 22° | −436 → −58 | −0.4° → 5.9° | 6.76 → 6.59 |

On-water target at about 13° of heel: 3.3° ± 1.1 (weak; `results-log.md`). Hydrodynamics 84.8 % (same); speed test
93.8 % (16/17; was 94.5 %): upright legs unchanged, heeled upwind legs carry 3.1 to 3.2° of helm (0.6 to 1.0) and are
0.07 to 0.19 kn slower; tack comparison 85.4 % (85.6 %), helm before the tack 2.93° (2.70).

**Simplified physics hull (2026-12-08).** The author's 600-triangle `ILCA7simplifiedhull.fbx` as the physics hull,
everything else the same: hydrostatics 91.9 % (64/67; outside: Cp 0.58 against 0.54, Cm 0.69 against 0.76, heel
moment 170 against about 200 N·m), sail aerodynamics 95.8 % (52/52), hydrodynamics 84.8 % (9/11; tow −2 to −14 %,
trim as with the visual hull), speed 94.5 % (16/17; every leg within 0.15 kn of the visual hull's), tack comparison
66.0 % (3/5; course change 87°). The thin-ship tables agree with the visual hull's within a few per cent.

**Tried and not kept: trim fed back into the flow (2026-12-08, switch Trim Feedback, off).** The thin-ship tables were
worked out for the hull turned −1 to 4.5° bow up (re-floated to the same displacement) and read at the boat's own trim,
to see whether a bow-up hull's deeper stern would raise the resistance at 6 and 7 kn and hold the bow down at 5 and
6 kn. It did the opposite of helping: with the sheet ending open at the transom the tow at 2 kn was 2.7 times the
tank's; closing the sheet at the transom (the wet transom filled in behind) still gave 69.4 % (8/11), the tow 40 to
190 % above the tank and the bow too low at 7 to 9 kn. Bow-up trim wets the Laser's wide, flat transom, and thin-ship
theory, made for hulls that taper to a point, turns that into far too much wave-making. Report:
`TestResults/archive/hydro_report_general_trimfeedback_2026-12-08.txt`. With both switches off the results are
unchanged (84.8 %, rerun).

**Dry transom (2026-12-08, switch Dry Transom, off).** At speed the flow leaves a transom's bottom edge and the stern
runs dry, leaving a hollow in the water that the waves treat as part of the hull. Modelled as extra sources behind the
transom: the hollow's bottom rises from the transom's depth back to the surface as T cos(k₀s) over a quarter wavelength,
πU²/(2g) (linear waves behind a step, theory), at most one hull length long (chosen, for start-up time). Slowly the
water fills in behind a wet transom instead: the sheet closes in one cell. Between the two, a smooth blend on the
transom's depth Froude number U/√(gT) from 2.5 to 4.5 (chosen within the range quoted for transom ventilation).
- On its own, on the level hull: 84.5 % (9/11), against 84.8 %. The Laser's transom is only 1.4 cm deep at rest, so
  little changes; the tow at 2 kn rises to +58 % (the wet-transom closure; 2 kn is not graded).
- With Trim Feedback: 69.6 % (8/11), the same failure as with the transom simply closed. At 4 to 5 kn the bow-up moment
  grows with trim (5 kn: 919 N·m level, 1042 at 1°), so the hull trims itself up to about 2.5° (tank 0.7°) where its
  wave-making is twice the tank's. The level table also sits below both neighbours (5 kn: 60 N against 72 at −1° and
  80 at +1°): part of that may be the slicing grid meeting a tilted mesh, not physics.
- Both off by default; rerun with them off gives 84.8 % again. Reports:
  `TestResults/archive/hydro_report_general_drytransom*_2026-12-08.txt`. The start-up calculation was made about twice
  as fast on the way (1.8 s).

Next physics for this model: why the bow comes up early at 5 to 7 kn (the theory's thin-hull assumption, or the trim
not feeding back into the flow), a planing lift that accounts for the free surface, and wave-making and trim with heel. Held-boat forces and the helm probe have not
been run with it.

## How it is checked

Hydrodynamics category on 2026-12-04 with the 167 kg boat: 97.1 %, 11/11; tow forces within 0.4 % of the tank at this
volume (6.9 to 229 N at 2 to 9 kn); head-sea push mean 4.83 kn, lowest 2.20. Details below are of earlier runs.

`Tools > Boat > Tests` (see [test-suite.md](test-suite.md)), output `TestResults/hydro_report.txt`.

- **Towing, flat water, 2 to 9 kn:** tow force within 0.6 % and trim within 0.05° of the tank; no porpoising.
  This is a **calibration check**: the model is built from the same data.
- **Free decay:** heave, pitch and roll periods and damping come out as the added mass and damping ratios say they should.
  This checks the implementation, not nature.
- **Steady push into a head sea** (8 m/s wind, Hs 1.34 m): speed must not collapse. See below.
- **Whole-boat speed:** the [speed test](test-suite.md#speed-test).
- **A hull nothing was fitted to (2026-12-10):** the Delft series parent hull (DSYHS Sysser 1, CC0 data from TU
  Delft) towed by `DsyhsTowTest`. Friction and sinkage up to Fn 0.4 agree; Michell's wave-making is 1.3 to 5 times the
  tank's and peaks early, so the tow force is 17 to 170 % high and the bow rises early. At full size (10 m waterline,
  9.4 t) the same: 18 to 175 % high. Tables in `results-log.md`.
  With the series' standard keel and rudder (2026-12-11), heeled 0 to 30° at leeway: side force upright within
  −5 to +7 % (the foils with the hull carry-over below), heeled 20 to 24 % high; its centre 0.2 m too far forward
  upright (most likely the bare hull's slender-body turning moment on top of the keel's); drag from leeway 2.4 times the
  tank's for the same side force; foil drag upright half the tank's appendage share.
- **Waves, old against new (off by default):** both models towed at 8 kn through the same sea (6 m/s wind, Hs 83 cm).

Results of 2026-12-03 (repeat runs differ by a few tenths, the wave timing depends slightly on the frame timing):

| Towed at 8 kn | Pitch sd | Vertical acceleration rms | Height over the water sd |
| --- | --- | --- | --- |
| Head sea, earlier model | 5.6° | 3.9 m/s² | 3.5 cm |
| Head sea, new | 5.0° | 1.7 m/s² | 2.3 cm |
| Following sea, earlier model | 2.7° | 0.86 m/s² | 2.0 cm |
| Following sea, new | 2.9° | 0.11 m/s² | 0.6 cm |

| Sailing on its own (probe) | Speed mean / max | Pitch sd | Vertical acceleration rms | Rudder less than half wet |
| --- | --- | --- | --- | --- |
| 6 m/s, from 100°, earlier | 7.2 / 7.5 kn | 1.9° | 1.07 m/s² | 4.6 % of the time |
| 6 m/s, from 100°, new | 5.5 / 7.1 kn | 2.3° | 0.49 m/s² | 3.2 % |
| 9 m/s, from 125°, earlier | 11.4 / 11.7 kn | 3.8° | 1.04 m/s² | 11 % |
| 9 m/s, from 125°, new | 7.3 / 9.4 kn | 2.9° | 0.44 m/s² | 0 % |

Pitch angle includes following the wave slope, so it need not shrink much; the harsh bouncing shows in the acceleration.
In the 6 m/s sailing case the new model pitches and heels (rms 4.3° against 2.9°) a little more than the earlier one.
The capsize drill's fit to the video changed both ways (rms error of the three variants 36 / 33 / 40° before,
26 / 41 / 51° now); nothing was tuned to it.
## Speed lost in waves

In a head sea the boat's speed over the ground swings a lot. Pushed with the force that gives 5 kn in flat water, into
the sea of 8 m/s wind (Hs 1.34 m), 40 s on the same waves:

| | Mean | Lowest | 5 % below | Highest |
| --- | --- | --- | --- | --- |
| Heave forces straight up (before) | 5.15 kn | 2.42 | 4.04 | 6.69 |
| Along the water normal (now) | 4.82 kn | 2.16 | 3.39 | 7.25 |

- The change removed a forward force that should not have been there (the average of the forces other than the wave slope
  went from 13 to 1 N), so the mean is now below the flat-water speed, as it should be in a head sea.
- It did **not** make the dips smaller. Most of the swing is the wave-slope force: the boat slows up the face and gains
  down the back. The water itself moves back and forth in a wave, and a rough estimate for this sea is about ±1.9 kn,
  similar to the swing seen. No measurement of an ILCA in waves was found or used to check it.
- The sea is large for a dinghy: **Height Scale** on the wave controller is 1, which is a sea that has had all the room it
  needs to grow. For a lake or sheltered water, lower it.
- Sailing close-hauled in the same wind with the automatic sheet (probe, 40 s): mean 5.7 kn, lowest 4.5, highest 6.7,
  much the same before and after the change.

Run of 2026-12-04, after the sinkage fix: mean 4.82 kn, lowest 1.94, 5 % below 3.61, highest 7.27. The wave-slope force
in the report grew (111 -> 138 N rms) because the upthrust is larger while the hull is pulled down; the suction leans with
the same slope, and the total along the course is as before (110 -> 109 N rms). The sailing probe and the towed waves
above were not repeated.

## What is still unchecked

- **Not validated at all:** motions in waves, behaviour above 9 kn, anything heeled or yawed.

## How much to trust each part

| Part | Basis |
| --- | --- |
| Upright resistance, 2 to 9 kn | Tank data |
| Steady trim and rise | Tank data + hull geometry |
| Heel stiffness at speed | Follows from where the steady force is put; not measured (section 5) |
| Added mass | Strip theory with a judgement factor |
| Damping ratios | Assumed |
| Changing planing lift | Flat-plate theory with a judgement factor |
| Couple fade, centre of changing lift | Assumed |
| Side force, cross-flow, downwash | Textbook approximations |
| Friction with heel | Wetted area measured on the mesh; wave-making change left out |
| Where the resistance acts across the hull | Centre of the displaced water (geometry); friction assumed to act there too |
| Hull yaw moment at leeway | Day's regression |
| Hull resistance to turning | Clarke's regression of ships' hulls, extrapolated |
| Hull carry-over of board lift | Keuning and Verwerft's yacht regression, as Day uses it |

**Note on the sinkage data.** Until 2026-12-04 the sinkage rows in `ReferenceData/day_nixon_2014_reference.csv`
were wrong: Figure 5 of the paper draws sinkage and trim in one plot with two axes, and the rows held the trim curve read
off the sinkage axis. They now come from the marker positions in the paper's PDF (80 kg series, positive down), and the
model uses them: the hull sinks up to 14 mm at 4.5 to 5 kn and rises 30 mm at 9 kn. The paper already shows 5 mm of
sinkage at 2 kn, its lowest speed; the model goes linearly to zero at rest (assumed).

## Accepted limit of the General hull model (2026-12-17)

Thin-ship theory assumes a hull whose beam is small against its length. A dinghy's is not (beam over length 0.22 to 0.25 on the ILCA and the four
Delft hulls tested). Result, from the independent Delft series (42.2 %, 3 of 13 within limits set beforehand): the bow-up pitch moment of the free-surface
part is about 1.7 times what the tank's trim implies from Fn 0.5 to 0.7, so the trim peaks at 3.4 to 4.2° where the tanks give 1.6 to 2.5°, and the force
at the hump is 14 to 51 % high on the deeper hulls. The theory's own switches do not cure it (Trim Feedback and Dry Transom: 9.3 and 19.7 %).
So **the General model is a theory for slender hulls used outside its range**: it works out the friction and cross-flow from the mesh, and gives the
right size and shape of wave drag and trim, not their right values. Both boats therefore take the hull's forces that matter from measured tables
(Hull Force Table: ILCA upright drag from the tank, heel and leeway from OpenFOAM; Delft Sysser 1 from the Delft tank and OpenFOAM), and the General
model is the fall-back for a hull with no table. A proper fix would be a panel method in place of the thin-ship sources; not planned.

## Still missing

- Wave-making resistance changes with heel; any resistance change with leeway, the trimming push of the sail, and in a
  seaway (only what the motions themselves add). Friction with heel and the sailor's fore-aft trim are in (section 1).
- How the dynamic sinking and lifting force acts on a heeled hull (section 5).
- The boat's own wave interacting with it, and spray.
- Ventilation of rudder and board near the surface.
- Frequency dependence and memory of added mass and damping.
- Proper forces on a swamped or capsized hull (the current ones are only kept from misbehaving).

## To read further

- J. N. Newman, *Marine Hydrodynamics* (1977): added mass, waves, strip ideas.
- O. M. Faltinsen, *Sea Loads on Ships and Offshore Structures* (1990): seakeeping and damping.
- O. M. Faltinsen, *Hydrodynamics of High-Speed Marine Vehicles* (2005): planing and porpoising.
- D. Savitsky, "Hydrodynamic design of planing hulls", *Marine Technology* (1964).
- N. Salvesen, E. O. Tuck, O. Faltinsen, "Ship motions and sea loads", *SNAME Transactions* (1970): strip theory.
- L. Larsson, R. Eliasson, *Principles of Yacht Design*: resistance and foils for sailing boats.
- Day & Nixon (2014): the Laser tank tests used here.
