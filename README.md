# Sailing Physics Simulation

A Unity simulation of an ILCA 7 (Laser) dinghy sailing on a wind-driven sea, built to study the forces on a small sailing boat and to benchmark them against published data. It is the practical part of an engineering thesis.

The boat, sailor and sail are modelled from scratch: a Gerstner-wave ocean that follows the wind, buoyancy computed from the real hull mesh, centreboard and rudder as small wings, a sail whose force comes from a calibrated wing model and whose shape from a position-based cloth, a boom with its own dynamics, and a sailor whose posture moves the centre of mass. A built-in test suite grades the model against theory and published Laser data.

## Status

Work in progress. Hydrostatics, sail aerodynamics, hull hydrodynamics (resistance, added mass, damping, planing; [notes](docs/hydrodynamics.md)), the wing sail model ([notes](docs/sail-model.md)) and the capsize drill are in place. Motions in waves are not yet validated against measurements. See [`docs/test-suite.md`](docs/test-suite.md) for what is graded, [`docs/open-questions.md`](docs/open-questions.md) for the known weak spots, and [`CHANGELOG.md`](CHANGELOG.md) for modelling changes.

## Quick start

1. Install Unity **6000.6.10f1** (Universal Render Pipeline 17.6.0).
2. Clone this repo and open the folder as a Unity project.
3. Open `Assets/Scenes/SampleScene.unity` and press Play. The start menu opens: choose a boat (← → and Enter, or
   the mouse), then **Races**, **Free Sail** or **Tests**, then one of the choices it lists. **Esc** pauses, with a way
   back to the menu. Boats are assets you can copy and change: [`docs/boats.md`](docs/boats.md).

Details, including the Blender side, are in [`docs/setup.md`](docs/setup.md).

## Controls (test controls)

| Input | Action |
| --- | --- |
| A / D (or triggers) | Rudder; tap for a small correction, hold to move it faster. Let go and it drifts back to the middle (15°/s); up to 35° either side |
| W / S (or right stick up/down) | Ease / pull in the mainsheet |
| J / L (hold) | Push the boom out to the left / right by hand (backing the sail). Stuck head to wind, push it out on the side the wind comes from: the boat goes backwards and the bow turns towards the boom, onto the new tack. The sheet is eased to 60° and stays eased |
| Left / Right arrow (or left stick left/right) | Hike to one side / the other; 0 is ducked in the middle. The sailor speeds up and brakes |
| Up / Down arrow (or left stick up/down) | Sailor moves forward (towards the sail) / aft (towards the rudder); changes trim and hull drag |
| H (or gamepad north button) | Auto-sailor on / off (on at start): hikes to about 5° of heel and moves fore and aft for the speed; with the boom out (30° or more) it stays off the boom's side and crosses only on a gybe. Steering and sail trim stay with you; the arrows switch it off |
| T (or gamepad west button) | Auto-trim on / off (on at start): Flat, Twist and the centreboard set themselves (board up off the wind; flatten, then twist, once the heel passes 8°). Sheet and steering stay with you; E / Q, C / Z or R / F switch it off |
| M, - / + | Minimap on / off; zoom out / in (100 m to 6.4 km to the edge; the grid steps 25 m, 50 m, 100 m, 250 m, 500 m, 1 km, 2 km with it) |
| N | Next-mark marker on / off |
| R / F (or d-pad up / down) | Raise / lower the centreboard (raise it off the wind for less drag; a fixed keel stays down) |
| E / Q (or d-pad right / left) | Flatten the sail / let it fill again (less force in strong wind) |
| C / Z (or right / left shoulder) | Let the top of the sail twist off / close it (lower, less heeling) |
| G | Gusts and wind shifts on / off (on in free sail): up to 25 % in speed and 10° either way about the set wind |
| Wind dial (top right) | Click or hold inside the circle to set wind direction and speed (knots) |

A live polar diagram (boat speed versus true wind angle) is drawn in the bottom-right corner.
A round minimap in the bottom-left corner turns with the camera (ahead on screen is up) and shows your boat
(yellow), the course marks (start pins green, buoys orange, finish red; ones off the map sit on its rim), the
race fleet (white), your next mark (green ring), land and water shallower than 3 m from the seabed, north and the
wind (blue arrow). A green marker with the mark's name and distance stands over your next mark (at the screen's edge
when it is out of view), and its lamp turns green; a mark counts as rounded once you come within 30 m of it (a
gate: half its width + 10 m; a level's buoy 15 m), then the next one lights up.

## Running the tests

In the Unity Editor: press Play and choose the boat's **Tests** in the start menu, or **Tools > Boat > Tests > Run All Tests** (about 6 minutes; a windowless runner gives the same grades much faster, see the test suite page). Use only the menu items to start tests: the suite sets and checks the wind and sea itself. Results are written to `TestResults/` (`suite_report.txt`, `suite_history.csv` and per-test detail files). Full description: [`docs/test-suite.md`](docs/test-suite.md).

## Repository layout

| Path | Contents |
| --- | --- |
| `Assets/Simulation/` | `Boat/` (mass, boat settings), `Air/` (sail, wind drag), `Water/` (hull, foils), `Environment/` (wind, sea), `Visuals/` (spray, wake, gulls; picture only), `Controls/`, `Levels/` (courses, races), `Menu/` (start menu), `Diagnostics/`, `Tests/` |
| `Assets/Graphics/` | Models, materials, shaders, sky, wind effect, sailor character |
| `Blender/` | Source `.blend` files, reference images, export scripts; `archive/` holds one-off scripts |
| `TestResults/` | Test output and the `run_*.flag` files; `archive/` holds one-off runs |
| `ReferenceData/` | Published and measured data used as benchmarks, as CSV with sources |
| `tools/` | Offline Python scripts (fits, checks, data conversion), the windowless test runner; `openfoam/` holds the CFD runs for hull forces |
| `docs/` | Documentation (map below); `research/` holds literature reviews |
| `ResearchMaterial/` | Local research files; see below |

### Documentation map

| To find out | Read |
| --- | --- |
| What the physics aims for | [`docs/design-principles.md`](docs/design-principles.md) |
| Every model and what it rests on | [`docs/physics-overview.md`](docs/physics-overview.md) |
| How the code fits together | [`docs/architecture.md`](docs/architecture.md) |
| Hull and foil forces, the sail, the seabed | [`docs/hydrodynamics.md`](docs/hydrodynamics.md), [`docs/sail-model.md`](docs/sail-model.md), [`docs/seabed.md`](docs/seabed.md) |
| Offline CFD | [`docs/openfoam-method.md`](docs/openfoam-method.md) |
| GPU water flow experiment | [`docs/gpu-flow.md`](docs/gpu-flow.md) |
| How it is tested, and what was found | [`docs/test-suite.md`](docs/test-suite.md), [`docs/results-log.md`](docs/results-log.md) |
| What is still weak | [`docs/open-questions.md`](docs/open-questions.md) |

## Research material

`ResearchMaterial/` holds the papers, theses, videos and analysis used for the thesis. This repository is public, so third-party documents and the thesis plan are **git-ignored** and exist only on the author's disk. Only the author's own analysis outputs and a bibliography are tracked. See [`ResearchMaterial/README.md`](ResearchMaterial/README.md).

## Reference data

Benchmarks use published Laser data, mainly Day & Nixon (2014) on resistance measurement and prediction, and Day (2017) on performance prediction for sailing dinghies. The transcribed table is in `ReferenceData/day_nixon_2014_reference.csv`. All rights to the original publications remain with their authors and publishers.

## License

MIT, see [`LICENSE`](LICENSE). To cite this work, see [`CITATION.cff`](CITATION.cff).
