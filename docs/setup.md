# Setup

## Requirements

| Tool | Version | Notes |
| --- | --- | --- |
| Unity | 6000.6.10f1 | Pinned in `ProjectSettings/ProjectVersion.txt` |
| Render pipeline | URP 17.6.0 | Pinned in `Packages/manifest.json` |
| Input System | 1.20.1 | Same manifest |
| Blender | 5.2 (the version that saved the `.blend` files) | Only needed to edit `Blender/*.blend` or re-export models |
| Git | any recent | Git LFS is not used yet |

Developed on an Apple Silicon Mac (Metal). Other platforms are untested; the ocean shader uses tessellation, so a graphics API with tessellation support is needed.

## Open the project

1. Clone the repository.
2. In Unity Hub choose **Add > Add project from disk** and select the folder that contains `Assets/`.
3. Let Unity import the packages and assets; the first import takes a while and creates the git-ignored `Library/` folder.
4. Open `Assets/Scenes/SampleScene.unity` and press Play. The start menu opens (choose a boat, then Races, Free Sail
   or Tests; Esc pauses, with Back to start menu); **Tools > Boat > Start Menu** turns it off, and Play then sails at
   once. The boats are `BoatSettings` assets in `Assets/Resources/Boats/` ([boats.md](boats.md)).

`Library/`, `Temp/`, `Logs/`, `UserSettings/` and generated `*.csproj` / `*.sln` files are ignored by git and are rebuilt by Unity.

## Run the test suite

Play, then the boat's **Tests** in the start menu; or **Tools > Boat > Tests > Run All Tests**, or one category from the same menu. Start tests only from these menus: the suite sets the wind and sea and restores them afterwards. See [`test-suite.md`](test-suite.md).

Results land in `TestResults/`. Each run overwrites the per-test files; `suite_history.csv` keeps one line per run.

## Simulation settings

`Assets/Resources/SimulationSettings.asset` holds the choices between models: **Use Wing Sail** (the [wing sail model](sail-model.md) or the earlier pressure on the cloth) and how hull buoyancy is calculated (columns or plane). Changing it switches the whole simulation and the test suite. Its values replace the ones on the boat's components when Play starts. Create another settings asset with **Assets > Create > Sailing > Simulation Settings**.

## Blender files

| File | Purpose |
| --- | --- |
| `Blender/ILCA7.blend` | The boat model (hull, mast, boom, sail) |
| `Blender/Character.blend` | The sailor, rigged with Rigify |
| `Blender/ILCA7.fbx` | Export of the boat; the copy Unity uses is `Assets/Graphics/Models/ILCA7.fbx` |

Character materials and textures are set up in Unity, not Blender, because the Blender material setup does not survive the export. Blender writes `*.blend1` backups next to each save; they are git-ignored.

## Research material

Papers, theses and videos are not in the repository. If you cloned it, `ResearchMaterial/` will only contain the README and the author's own analysis outputs.
