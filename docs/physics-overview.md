# Physics overview

All the physics in the sim, one line each. Details: [`hydrodynamics.md`](hydrodynamics.md), [`sail-model.md`](sail-model.md).

## Boat
- **One rigid body**: the whole boat moves as one Unity Rigidbody, stepped every 0.02 s.
- **Unity checked**: Unity adds no force of its own (`RigidbodyCheck`).
- **Gyroscopic term**: a spinning boat keeps its angular momentum, which Unity leaves out; added by us.
- **Mass**: hull, rig and sailor added up; the centre of mass moves when the sailor or boom moves. The sailor's body
  moves at most 2.5 hike per second (`SailorPose.hikeMaxSpeed`, assumed).
- **Boom**: swings by itself, stopped by the mainsheet.
- **Backing the sail**: the sailor pushes the boom out (J / L).

## Water
- **Buoyancy**: the weight of the displaced water pushes up (Archimedes).
- **Wave push**: the upthrust tilts with the wave slope, so the boat can surf.
- **Bobbing damping**: the waves the boat makes carry its up-down and rolling energy away.
- **Resistance**: skin friction plus wave-making drag from towing-tank data.
- **Planing**: at speed the water under the hull lifts it.
- **Hull side force**: the hull resists sliding sideways.
- **Munk moment**: a hull sliding sideways is turned further off course.
- **Turning resistance**: bow and stern pushing water sideways slow the turn.
- **Centreboard and rudder**: small wings with lift, drag and stall.
- **Added mass**: the boat drags some water along, so it acts heavier.
- **Added mass in turns**: that water turns with the hull and gives the boat its glide.
- **Rig in the water**: sail and mast float and drag when capsized.

## Air
- **Sail**: one curved wing with lift and drag that change with the angle to the wind.
- **Luffing**: the sail goes slack near the wind and refills in 0.3 s.
- **Depowering**: the sheet, Flat and Twist lower the sail's force.
- **Wind drag**: wind pushes on the hull, mast and sailor.
- **Wind**: the same strength at every height, no gusts.

## Sea
- **Waves**: their height and length are set by the wind.
- **Moving water**: the water inside a wave moves, and the hull and foils feel that motion.

## Not in the sim
Gusts, a flogging sail's drag, and the sailor's push on the boat (Sailor Reaction is off).
