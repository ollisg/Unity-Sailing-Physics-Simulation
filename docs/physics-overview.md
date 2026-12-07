# Physics overview

Every piece of physics the simulation has, with one or two lines on how each works. Detail, formulas and sources are in
[`hydrodynamics.md`](hydrodynamics.md), [`sail-model.md`](sail-model.md), [`architecture.md`](architecture.md) and
[`test-suite.md`](test-suite.md). Words in **bold** after an item are its switch, so you can turn it off and compare.

## The body

- **One rigid body.** The whole boat (hull, rig, sailor) is one Unity Rigidbody, stepped every 0.02 s. Other parts
  move inside the boat (boom, sailor) and report their mass. They push on the hull through forces only.
- **Mass and inertia** (`BoatMassModel`). The hull is a mesh shell and the mast and foils are boxes. The moving parts
  are added to these. All together that is 167 kg, with an 80 kg sailor and 5 kg of clothing. The centre of mass and
  the inertia are recomputed every step, so hiking or swinging the boom changes how the boat heels and turns. The
  masses were checked against Day's swing test. **Hollow As Mesh Shell**
- **Sailor's body** (`SailorMassModel`). Segment masses follow the animated bones (Winter / Dempster tables). Hiking
  moves the centre of mass outboard, and the fore-aft position moves it along the boat.
- **Sailor reaction** (off). A moving sailor also pushes the boat the other way, so momentum is conserved. It is off
  because the test sailors move instantly. **Sailor Reaction**
- **Boom swing** (`BoomRig`). The boom has one degree of freedom, integrated on its own. It feels the wind torque,
  gravity when heeled, and the boat's acceleration and turning (centrifugal and Coriolis). It also has gooseneck
  friction and air damping. The mainsheet is an end stop it bounces off. The boat takes the opposite of the boom's
  change in momentum.
- **Backing the sail** (J / L). The sailor's hand pushes the boom out with a limited, spring-like torque.

## Water: floating

- **Buoyancy** (`HullBuoyancy`). Either vertical columns cut from the hull mesh, each pushed up by ρ·g·(wet volume) at
  the middle of its wet part, or one plane through the hull. Heel and trim follow from where the water is. The
  upthrust tilts with the wave slope (Froude–Krylov), which is what lets a boat surf. **Mode** (Simulation Settings)
- **Wave averaging.** Each wave's push is weighted down if the wave is short against the hull, so ripples don't make
  the boat bob.
- **Heave, pitch and roll damping.** Radiation damping is a fraction of critical damping: 0.30 in heave and pitch,
  0.08 in roll. These ratios are assumed. They stand for the energy carried off by the waves the hull makes.

## Water: moving through it (`HullHydrodynamics`)

- **Resistance.** Friction from the ITTC-1957 line on the wetted area, plus wave-making resistance from Day & Nixon's
  towing tank table for a Laser hull (measured). Fore-aft trim changes it (tank ratios). Heel lowers the friction in
  proportion to the wetted area, which is an upper bound.
- **Where the drag acts.** It acts at the centre of the displaced water, so a heeled, hiked boat is turned by it. This
  is part of weather helm. **Drag At Hull**
- **Planing.** The steady lift and bow-up couple are fitted to the tank's trim and rise. Changes around that steady
  state follow Savitsky's planing plate, which also damps heave and pitch at speed.
- **Hull side force.** Water crossing the hull sideways makes drag (Cd 1, assumed). The hull also acts as a very short
  wing (slender-body theory).
- **Munk moment.** A hull moving slightly sideways is turned further away from its path. Day's regression is used.
  **Day Yaw Moment**
- **Turning resistance.** The bow and stern slide sideways in opposite directions, which resists the turn. This uses
  Clarke's ship regression, extrapolated to this flat hull. **Hull Yaw Damping**

## Water: centreboard and rudder (`FoilForces`)

- **Lift and drag.** Each blade is a short wing with lift slope 2π·AR/(AR+2) up to stall at about 14°. Above that it
  blends into flat-plate behaviour, and backwards flow is handled too. The induced drag comes from the aspect ratio.
  Blade sizes are measured from the meshes, and the local flow includes the boat's rotation.
- **Hull carry-over.** The hull ahead of the board adds lift, (1 + 1.8 T/b), from Day's yacht regression.
  **Hull Carry Over**
- **Downwash.** The board turns the water that reaches the rudder.
- **Going astern.** The centre of pressure moves to the trailing-edge quarter chord. **Astern Flow**
- **Raising the board** (R / F). Span, area, aspect ratio, side force and drag all shrink with it.

## Water: inertia (`AddedMass`)

- **Added mass.** To accelerate, the boat must also accelerate some water. Strip theory gives a different amount in
  each direction: heave 660 kg, sway about 32 kg plus the foils, surge 5 %. These are estimates. After all other
  forces, one 6 × 6 solve gives the right acceleration, which keeps it stable even when the added mass exceeds the
  boat's mass.
- **Turning terms of added mass** (2026-12-07, Kirchhoff's equations). The water the hull drags sideways turns with the
  hull. It is not swung around the turn like extra boat, and its sideways momentum is handed into forward motion (the
  glide). **Turning Terms**
- **Waves accelerate it.** The heaving water surface pushes on the added mass too.

## Air

- **Sail** (`SailWing`). The whole sail is treated as one cambered wing. Its lift slope comes from the aspect ratio
  and the camber shift from thin-wing theory. Its maximum lift and drag are fitted to ORC and wind-tunnel data. At
  large angles it switches to a curved-plate model. The force acts at a centre of effort that moves with the angle of
  attack. The same force law is copied in `BuoyancyTests/reference/fit_sail_wing.py`. **Use Wing Sail** (Simulation
  Settings)
- **Luffing and refilling.** The sail goes slack between 10° and 0° of attack (chosen) and refills with a 0.3 s lag
  (assumed).
- **Depowering.** Flat (E / Q) and Twist (C / Z) lower the camber and the maximum lift, and easing the sheet changes
  the angle. Mast bend rakes the centre of effort.
- **Sail cloth** (`SailCloth`). Position-based cloth in the boat's frame, filled by wind pressure on every triangle.
  With the wing model on it is only the picture. Off, its pressures are the force (the older model).
- **Windage** (`Windage`). Drag ½ρV²·CdA on the hull topsides, mast and sailor, each in the apparent wind at its own
  height (Day 2017, ORC). Since 2026-12-07 the sailor is taken to face across the boat, so wind from ahead meets the
  side of the body (assumed). **Sailor Faces Across**
- **Wind.** It is the same at every height and set in knots (`WeatherController`). There are no gusts.

## Sea

- **Gerstner waves** (`GerstnerWaveController`). The wind sets the wave length and height (fitted to the Beaufort
  table). Short chop follows a wind shift quickly and long swell slowly. The same surface is computed on the CPU for
  the physics and on the GPU for the picture.
- **Orbital velocity.** The water under a wave moves. Drag and foil flow use the water's velocity, which decays with
  depth.

## Capsize

- **Rig in the water** (`RigWaterContact`). Sail triangles and mast get buoyancy and drag when they touch the water.
  The drag is implicit, so a flat sail slapping the water stays stable.

## Not modelled

Gusts and a wind gradient (the gradient was removed on 2026-12-05). Sail flogging drag. Unsteady foil lift, apart
from added mass and refill lag. Spray and the wave pattern's own interference. Heel's effect on wave-making
resistance. Any sailor motion forces when Sailor Reaction is off. Open gaps against the benchmarks are listed in
`CLAUDE.md`.
