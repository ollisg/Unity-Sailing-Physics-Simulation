# Blender archive

One-off and abandoned scripts, kept so the reasoning behind past modelling steps stays findable. They are **not** maintained and will not run as-is.

| File | What it did | Status |
| --- | --- | --- |
| `_hull_widen.py` / `.json` | Widened the ILCA 7 hull midship by 6 % (35-80 % of waterline length, waterline only), 2026-12-01 | Applied 2026-12-01 (see `CHANGELOG.md`) |
| `_hull_now.py` / `.json` | Wrote hull data to `_hull_now.json` (see the script) | One-off |
| `_hull_export.py` / `.json` | Exported the selected hull objects to `ILCA7.fbx` | One-off; reads `Blender/_to_delete/ILCA7_before_midship.fbx`, which no longer exists |
| `build_robot_sailor.py` | Generated the first, simple robot-style sailor | Abandoned design |
| `build_anime_sailor.py` | Generated a low-detail anime-style sailor | Abandoned design |

The first three hard-code `/Users/ollituunanen/...` paths. If one is ever reused, derive the paths from `bpy.data.filepath` instead.
| `hull_lines_2026-12-07/` | Reshaped `Hull1` below the waterline toward Day's Laser coefficients (`fit.py` fits, `apply_export.py` applies and exports the FBX, `compare.py` checks only the hull moved, `render.py` draws the pictures); run with Blender in background mode on `ILCA7.blend` | Applied 2026-12-07 (see `CHANGELOG.md`); the hull before it is in `Blender/backup/` |
