# Architecture

How the simulation fits together. Descriptions are condensed from the header comment of each script; where this page
and the code disagree, the code is right. What each model rests on (measured, fitted, theory, chosen, assumed):
[`physics-overview.md`](physics-overview.md); the aims behind them: [`design-principles.md`](design-principles.md).

## Data flow

```
StartMenu (Menu/)          at Play: choose a boat (BoatSettings in Resources/Boats, docs/boats.md), then a race
      |                    (RaceDay), a free sail or a test; the boat is held on its spot head to wind meanwhile
      |                    (MenuBoatHold) and put back at rest when one starts; Esc pauses (PauseMenu), and Back to
      |                    start menu reloads the scene
      v
WeatherController          the wind, set in the Inspector, the wind dial or by a test (SetWind)
      |  (the sea chases it, never jumps)
      v
GerstnerWaveController     sea state from wind; GPU surface via the GerstnerWater shader,
      |                    CPU-side GetHeight() so floating objects match the GPU surface;
      |                    a Seabed (-300, from a Terrain) gives the depth (grounding, wave height, tint; docs/seabed.md)
      v
the boat: ONE Rigidbody, 0.02 s step; force scripts run in this order every step
   -200  BoomRig           boom and sail swinging round the mast; SailWing gives the sail force
   -150  SailCloth         position-based cloth: the picture (and the force if the wing is off)
   -100  BoatMassModel     centre of mass and inertia: hull shell, mast, foils + moving parts
                           (SailorMassModel follows the animated sailor, BoomRig the boom)
    -50  HullBuoyancy      buoyancy on the hull mesh (columns or plane), cross-flow drag
    -45  BoatIdentity      Awake only: the boat's BoatSettings over the prefab's values (after Simulation Settings)
    -40  FoilForces        centreboard and rudder as small wings
    -35  Windage           wind drag on hull topsides, mast and sailor
    -30  HullHydrodynamics resistance, trim, planing, damping, side force, Munk, turning resistance
    -28  HullFaceForces    general hull model (the default; Hull Model switches it): the same from the mesh's faces and thin-ship theory
    -20  SeabedContact     hull and foils touching the bottom (only near a Seabed)
      0  RigWaterContact   rig in the water (capsize)
   9000  MenuBoatHold      only while the start menu shows: springs on position and heading (head to wind)
  10000  AddedMass         last: the water's inertia, solved implicitly on the sum of the forces above
  10001  HelmTapAfterAll   diagnostics read what the step added up to (HelmTap*, RigidbodyCheck)

BoatControls               keyboard / gamepad / wind dial -> rudder, sheet, hike, fore-aft, Flat, Twist, board
AutoSailor                 the tests' automatic sailor (and Boat Controls' depowering)
BoatTestSuite              runs the graded tests in a set environment (docs/test-suite.md)
```

Execution orders live only in `[DefaultExecutionOrder]` attributes, never in the Editor's Script Execution Order window.
A new force script must run before `AddedMass`, and the helm probe's taps (`Diagnostics/HelmTapAfter*.cs`) sit between
the scripts above, so check them when the order changes.

The sailor and the boom each track their own centre of mass and inertia, and `BoatMassModel` combines them with the fixed
parts, so hiking or swinging the boom changes how the boat heels and rolls. Switches there: **Hollow As Mesh Shell**
(on; off = the hull as a box) and **Sailor Reaction** (off; on = a moving sailor also pushes the boat the other way).

`Assets/Resources/SimulationSettings.asset` (sail model, buoyancy mode, hull model, grid counts) overrides the components at Play.
Then the boat's own `BoatSettings` (sailor mass, clothing, sail area; each only when ticked) override those, through
`BoatIdentity`. The scene's `ILCA7` is an instance of `Assets/Resources/Boats/ILCA 7.prefab` ([`boats.md`](boats.md)).

**Physics hull.** The water sees `Hull Buoyancy > Hull`. Since 2026-12-08 that is `PhysicsHull`, an invisible copy of
`Graphics/Models/ILCA7simplifiedhull.fbx` (about 600 triangles) next to the visual `Hull1` (about 13,000), which stays
for the picture and the mass model's hull shell. Switch with **Tools > Boat > Physics Hull** (simplified or Hull1; it
saves the scene). A physics hull must be closed below the deck and sit where the visual hull is. The bow is the boat
object's +z: the long axis of the mesh gives no direction (a mirrored mesh came out stern first until this was fixed).

## Folders and assemblies

Code lives in `Assets/Simulation/`, grouped by what the physics is about. Four assemblies (three since 2026-12-08,
`Sailing.Menu` since 2026-12-11), so an edit recompiles only its own part and the tests cannot creep into the simulation:

| Assembly | Folders | May use |
| --- | --- | --- |
| `Sailing.Simulation` | `Assets/Simulation/` except `Tests/`; `Graphics/Character`, `Graphics/Sky` (by `.asmref`) | Unity, URP, Input System, Burst, Collections, Mathematics |
| `Sailing.Tests` | `Simulation/Tests/` | `Sailing.Simulation` |
| `Sailing.Menu` | `Simulation/Menu/` | `Sailing.Simulation`, `Sailing.Tests` (it starts tests); nothing uses it |
| `Sailing.Editor` (Editor only) | `Assets/Editor/` and every `Editor/` folder above (by `.asmref`) | `Sailing.Simulation`, `Sailing.Tests` |

`Assets/Experiments/GpuFlow/` is apart from all of these: `Sailing.GpuFlow` and `Sailing.GpuFlow.Editor`, which neither
use nor are used by the simulation ([gpu-flow.md](gpu-flow.md)).

| Folder | Scripts | Role |
| --- | --- | --- |
| `Boat/` | `BoatMassModel`, `MassSource`, `MassMath`, `SailorMassModel`, `BoatSettings`, `BoatIdentity` | Mass, centre of mass and inertia of the whole boat; sailor segments (Winter 2009 after Dempster 1955); the boat's settings asset and the link to it ([boats](boats.md)) |
| `Air/` | `SailWing`, `BoomRig`, `SailCloth`, `SailClothNative`, `Windage` | Sail force (wing model, [notes](sail-model.md)), boom dynamics and sheet, cloth shape, wind drag on hull, mast and sailor |
| `Water/` | `HullBuoyancy`, `HullHydrodynamics`, `HullFaceForces`, `ThinShipHull`, `FoilForces`, `AddedMass`, `RigWaterContact`, `SeabedContact` | Buoyancy, hull resistance and motions from the mesh (general model, the default) or from tank data (switch; [notes](hydrodynamics.md)), foils, added mass, rig in the water, running aground ([seabed](seabed.md)) |
| `Environment/` | `WeatherController`, `GerstnerWaveController`, `Seabed`, `WaterClipmap`, `WaterFloater` | Wind, the sea bottom, sea state and its surface meshes (with the hull wave and foam maps), a test floater |
| `Visuals/` (since 2026-12-24) | `HullVisuals` (puts the next ones on every hull that floats; per-boat amounts), `HullWake` (wake foam, small crests, contact foam along the waterline and the hull's shape in the water), `HullSpray` (spray off the sides), `HullSplash` (impact bursts), `HullWaterline` (where the water meets the hull as it lies, for those three), `HullWakeSource` (the hull's pressure head for the hull wave map), `SprayDrops` (the drops in flight), `WakeEddies` (whirls that roll the wake's foam up), `WakeFoamMap` (the boats' own foam), `Gulls`, `WindParticles` | Picture only: nothing here pushes on the boat. `HullBuoyancy` raises `Floated` at its start and does not know who listens; a run without graphics gets none of it |
| `Controls/` | `BoatControls`, `AutoSailor`, `PolarDiagramHUD`, `Minimap`, `HudRaster`, `HandTackLogger` | Keyboard and gamepad, the automatic sailor, live polar diagram, minimap, the drawing both share, hand-tack log |
| `Diagnostics/` | `RigidbodyCheck`, `RigidbodyCheckStart`, `HelmTap`, `HelmTapAfter*` | Runtime instruments: Unity adds no force of its own; force and moment taps between the force scripts |
| `Tests/` | `BoatTestSuite`, `TestGrade`, `BuoyancyTest`, `SailWindTest`, `HydroTest`, `SpeedTest`, `TackTest`, probes | Graded tests and diagnostic probes; menu items in `Tests/Editor` |
| `Levels/` | `LevelLoader`, `LevelData`, `BuoyBuilder`, `BuoyLight`, `CourseProgress`, `RaceDay`, `FleetReplay`, `NaguLevel`, `LevelTrees`, `TreeModels` | Marks and courses, your next mark, the Altea races and their fleet, the Nagu archipelago and its trees ([notes](level-nagu.md)) |
| `Menu/` | `StartMenu`, `BoatCatalog`, `MenuStage`, `MenuBoatHold`, `PauseMenu`, `HeadlessRun` | The start menu: the boats (from `Resources/Boats`) and their test runs, the boat on show (made from its prefab), the camera circling it; the Esc pause with the way back; test runs without a window |
| `Utility/` | `Physical`, `ProjectPaths`, `SimulationSettings`, `KnotsAttribute`, `PerfMarkers`, `FrameRateCap`, `StartMenuGate`, `ObjMesh`, `SimFormat` | Shared constants (densities, viscosity, gravity, knot), result and reference folders, settings asset, knots in the Inspector, whether Play opens the start menu, the OBJ hull reader |
| (root) | `MainCamera` | Chase camera; its extra targets on the boat (the mast top) follow it to another boat |
| `Graphics/Character` | `SailorPose` | Sailor pose, the hike variable and its top speed |
| `Graphics/Sky` | `SkyClouds` | Sky and clouds: one field of 3D heaps, painted a few rows a frame into a map of the sky (`Resources/CloudMap.shader`) that the sky and the water's reflection read |

Outside `Assets/`: `TestResults/` (test outputs and `run_*.flag` files; `archive/` for one-off runs), `ReferenceData/`
(measured and published data as CSV with sources), `tools/` (offline Python and the headless test runner; `openfoam/` for the CFD runs),
`Blender/` (models and hull-fitting scripts), `docs/`.

## Data the models hold

- **Units**: SI everywhere in code (m, kg, s, N, rad inside formulas). Angles shown to people are in degrees; wind and
  boat speed are stored in m/s and shown in knots (`[Knots]` attribute, HUD). Shared constants are in `Utility/Physical.cs`.
- **Tunable numbers** are Inspector fields, grouped under headers that say their basis (for example "Fitted to the ORC
  mainsail table (Day 2017)" in `SailWing`). Each field's tooltip says what it does and where its value comes from.
- **Tank data** (Day and Nixon 2014) are tables in `HullHydrodynamics` copied from
  `ReferenceData/day_nixon_2014_reference.csv`; the tests read the CSV files themselves.
- **The sail force law** is in `SailWing.cs` and, as a copy, in `tools/fit_sail_wing.py`. Change both.

## Modelling choices worth knowing

- **Sea follows wind.** Wind speed sets peak wavelength and wave height (fitted to the WMO Beaufort table); short chop
  turns to a new wind direction quickly, long swell slowly, so a wind shift gives a natural cross-sea.
- **Hull buoyancy** has two modes: columns (the hull mesh cut into vertical columns, each pushing up at the middle of its
  wet part) and plane (the mesh cut exactly at the water plane). The baseline is plane.
- **Sail force from a wing, shape from the cloth.** Pressure on cloth triangles cannot make the lift of a curved sail
  upwind, so the force comes from lift and drag coefficients of the whole sail ([`sail-model.md`](sail-model.md)).
- **The sail has one wind over its height** (hull, mast and sailor meet the slower wind of their own height since 2026-12-23, `Windage`). A logarithmic gradient was modelled from 2026-12-03 and removed on 2026-12-05
  (author's choice): it made benchmarks hard to compare and the set wind hard to read.
- **Sail cloth** is simulated in the boat's own frame: it feels the boat's accelerations as inertial forces and the
  apparent wind including boat speed.
- **Hike**: 0 is ducked in the middle, up to 1 is full hike on one side; the sailor model is mirrored for the other side.
- **Fore-aft position** (`SailorPose.foreAft`, m, + towards the bow): moves the sailor, so mass, trim and hull drag follow.

## Still to do

- `GerstnerWaveController` (about 1,350 lines) mixes sea-state physics, wave sampling and shader upload; its `gravity`
  field duplicates `Physical.Gravity`.
- No namespaces: the assemblies separate the code, and class names are already distinct.
- `BuoyancyTest` (about 1,100 lines), `SailCloth`, `HullBuoyancy` are long; split when next touched.
