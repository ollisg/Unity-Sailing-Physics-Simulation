# Architecture

How the simulation fits together. Descriptions are condensed from the header comments of each script; where this page and the code disagree, the code is right.

## Data flow

```
WeatherController          the "real" wind, set in the Inspector or via SetWind
      |  (the sea chases it, never jumps)
      v
GerstnerWaveController     sea state from wind; GPU surface via the GerstnerWater shader,
      |                    CPU-side GetHeight() so floating objects match the GPU surface
      |                    (WaterClipmap draws the endless surface around the camera)
      v
HullBuoyancy               buoyancy (and the water averaged under the hull) on the boat Rigidbody
   |-- HullHydrodynamics   resistance, wave damping, planing lift, side force
   |-- FoilForces          centreboard and rudder as small wings
   |-- Windage             wind drag on hull topsides, mast and sailor
   |-- AddedMass           runs last: gives the water's inertia to the Rigidbody
   |-- RigWaterContact     buoyancy and drag when the sail/mast touch the water (capsize)
      ^
      |  centre of mass and inertia, every physics step
BoatMassModel              fixed parts (hull as a mesh shell; mast, foils as boxes) + moving MassSource parts:
   |-- SailorMassModel     body segments following the animated sailor bones
   |-- BoomRig             boom and sail swinging round the mast
         |-- SailWing      the sail force on the boat and the torque on the boom
         |-- SailCloth     position-based cloth; wind pressure on every triangle shapes it

BoatControls               keyboard / gamepad / wind dial  ->  hike, fore-aft position, sheet, flat, twist, rudder, centreboard
                           (auto-sailor, H: hike and fore-aft position by itself;
                            auto-trim, T: Flat, Twist and centreboard by themselves, as the speed test's sailor)
PolarDiagramHUD            live polar diagram
BoatTestSuite              runs BuoyancyTest, SailWindTest, HydroTest (SpeedTest, TackTest and CapsizeDrill have their own menu items)
```

There is a **single Rigidbody** for the boat. The sailor and the boom with sail each track their own centre of mass and inertia, and `BoatMassModel` combines them with the fixed parts, so hiking or swinging the boom changes how the boat heels and rolls. Switches there: **Hollow As Mesh Shell** (on; off = the hull as a box) and **Sailor Reaction** (off; on = a moving sailor also pushes the boat the other way, momentum conserved).

## Components

| Script | Folder | Role |
| --- | --- | --- |
| `WeatherController` | `Simulation/Environment` | Scene wind speed and direction, the same at every height |
| `GerstnerWaveController` | `Simulation/Environment` | Wind-driven sea state, wave sampling for physics and shader |
| `WaterClipmap`, `WaterGridMesh` | `Simulation/Environment` | Ocean surface meshes |
| `WaterFloater` | `Simulation/Environment` | Simple test floater: follows the surface or floats as a sphere with drag |
| `HullBuoyancy` | `Simulation/Water` | Archimedes buoyancy on hull columns or a plane, cross-flow drag |
| `HullHydrodynamics` | `Simulation/Water` | Tank-data resistance, damping, wave excitation, planing, hull side force ([notes](hydrodynamics.md)) |
| `AddedMass` | `Simulation/Water` | Added mass of hull and foils, solved implicitly after all other forces |
| `SimulationSettings` | `Simulation/Utility` | ScriptableObject choosing the sail model and the buoyancy mode |
| `FoilForces` | `Simulation/Water` | Lift and drag of centreboard (can be raised) and rudder, with stall; blade size measured from the meshes |
| `Windage` | `Simulation/Mass` | Wind drag of hull, mast and sailor ([notes](sail-model.md)) |
| `RigWaterContact` | `Simulation/Water` | Water forces on a rig that is in the water |
| `BoatMassModel`, `MassSource`, `MassMath` | `Simulation/Mass` | Mass, centre of mass and inertia of the whole boat |
| `SailorMassModel` | `Simulation/Mass` | Sailor mass from anthropometric segments (Winter 2009 after Dempster 1955) |
| `BoomRig` | `Simulation/Mass` | Boom angle as one degree of freedom, mainsheet limit |
| `SailWing` | `Simulation/Mass` | Wind force on the sail as one cambered wing, with flat and twist ([notes](sail-model.md)) |
| `SailCloth` | `Simulation/Mass` | Custom cloth replacing Unity's `Cloth`; with the wing model on it is the picture and passes that force to the boat |
| `BoatControls`, `PolarDiagramHUD` | `Simulation/Controls` | Test controls and live polar diagram |
| `BoatTestSuite`, `SailingProbe`, `TestGrade` | `Simulation/Tests` | Test runner, a diagnostic probe and the one grading rule of the checks |
| `RigidbodyCheck` | `Simulation/Tests` | Checks every step that Unity's Rigidbody only integrates the scripts' forces (no hidden force, torque or energy) |
| `MainCamera` | `Simulation` | Chase camera: swings behind the bow (with a lead into turns), looks ahead, widens the shot to keep the mast top, nearby marks and added targets in view; right-drag looks around, scroll zooms |
| `FrameRateCap` | `Simulation/Utility` | Caps the frame rate at 60 when VSync is off, applied at start-up |
| `BuoyancyTest`, `SailWindTest`, `HydroTest`, `SpeedTest`, `TackTest`, `CapsizeDrill` | `Simulation/Tests` | Test implementations; their menu items are in `Simulation/Tests/Editor` |
| `SailorPose` | `Graphics/Character` | Sailor pose and the hike variable |
| `SkyClouds` | `Graphics/Sky` | Sky and clouds |
| `WindParticles` | `Simulation/Environment` | Wind streak effect |

## Modelling choices worth knowing

- **Sea follows wind.** Wind speed sets peak wavelength and wave height (fitted to the WMO Beaufort table); short chop turns to a new wind direction quickly, long swell slowly, so a wind shift gives a natural cross-sea.
- **Hull buoyancy** has two modes. In columns mode the hull mesh is cut into vertical columns and each submerged column pushes up at the middle of its wet part; in plane mode the hull is handled differently (see `HullBuoyancy`). Which one is active is set in `SimulationSettings`.
- **Sail force from a wing, shape from the cloth.** Pressure on cloth triangles cannot make the lift of a curved sail upwind, so the force comes from lift and drag coefficients of the whole sail at its angle of attack ([`sail-model.md`](sail-model.md)). Switch: Use Wing Sail in `Resources/SimulationSettings`.
- **Wind is the same at every height** (shown in knots, stored in m/s). A weaker wind near the water (logarithmic profile, "Wind Gradient") was modelled from 2026-12-03 and removed on 2026-12-05: it made benchmarks hard to compare and the set wind hard to read.
- **Sail cloth** is simulated in the boat's own frame, so it cannot trail behind the hull; it feels the boat's accelerations as inertial forces and the apparent wind including boat speed.
- **Hike variable**: 0 is ducked in the middle, up to 1 is maximum hike on one side; the sailor model is mirrored to continue to the other side.
- **Fore-aft position** (`SailorPose.foreAft`, m, + towards the bow, 0 = where the sailor stands in the scene): moves the sailor object, so the mass and the trim follow; the hull's drag also changes (`hydrodynamics.md`).

## Known gaps

Collected from `docs/test-suite.md`: the sail model is calibrated rather than validated upwind, light-wind upwind speed is 11 to 14 % below Day's prediction, wave damping ratios and added mass are estimates, motions in waves are not validated, and some Laser reference figures state no boat condition. Sail force gaps are listed in [`sail-model.md`](sail-model.md), hydrodynamic gaps in [`hydrodynamics.md`](hydrodynamics.md).

## Folder structure

Done (2026-12-02): the ocean, weather and wind scripts moved from the root of `Assets/` to `Simulation/Environment`, the test implementations and their menu items to `Simulation/Tests`, and `FrameRateCap` to `Simulation/Utility`. Files were moved together with their `.meta` files, so asset GUIDs and scene references are unchanged.

Still to do: assembly definitions for runtime, editor and tests code; the water shader files (`GerstnerWater.shader`, `GerstnerWaterCommon.hlsl`, `GerstnerWave1.mat`) still sit at the root of `Assets/`; and splitting the 1,097-line `GerstnerWaveController`.
