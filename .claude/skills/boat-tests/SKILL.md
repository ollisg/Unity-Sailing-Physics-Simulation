---
name: boat-tests
description: Runs and checks the ILCA 7 boat simulation's Unity tests and probes in the visible Editor and compares the grades with the baseline. Use when asked to run tests, Run All, the suite, hydrostatics, sail aero, hydrodynamics, speed or tack tests, the helm probe or held-boat forces, to verify a physics change, or to compare results with the baseline.
---

# Run the boat tests

Tests run headless in the built player (the author's rule since 2026-12-14; see Headless below). The visible Editor,
described first below, is for when the author wants to watch, and for probes and hand sailing. Baseline grades and open issues are in `CLAUDE.md`; what each check means is in `docs/test-suite.md`.

## Preflight

1. `git status`: know what is already modified, because runs overwrite tracked files.
2. `ls TestResults/*.flag`: there should be none. A leftover `hydro_waves_only.flag` is never deleted, is hidden from
   git, and makes every later hydrodynamics run (including Run All) skip the calm-water checks.
3. `Assets/Resources/SimulationSettings.asset` overrides the boat at Play. Baselines: `useWingSail: 1`, `mode: 1` (Plane),
   `hullModel: 1` (General, since 2026-12-08; 0 = Tank).
4. Tell the author which run is starting and how long it takes.

## Start (verified 2026-12-05 with flag 1)

1. `request_access` for "Unity", full-screen control, `open_application` "Unity".
2. Screenshot. Confirm the title shows `SampleScene` and the Editor is in edit mode (Play button not highlighted).
   If scripts were just edited, wait for compilation to finish first.
3. Write the flag: `echo 1 > TestResults/run_suite.flag`
4. Click Play (top centre). The flag is read when the scene loads, so it does nothing if Play is already on.
   The menu `Tools > Boat > Tests` starts the same runs. A flag or that menu skips the start menu.
   Or from the start menu (2026-12-11): Play, wait about 9 s, click the Game view, then keys: Enter (select ILCA 7),
   Down, Down, Enter (Tests), Down to the category, Enter. The Delft Sysser 1 (Right until it shows, Enter, Enter)
   holds the tows. Esc pauses a run; Back to start menu ends it (its report is written only at the end) and reopens the menu on the same boat
   with its list open: Esc three times reaches the boat page (one Esc too few starts that list's first item).
   Play is at the top centre of the Editor (657, 66 in full-screen coordinates on 2026-12-11); check a zoom of it.
5. After about 15 s, screenshot: a banner "Test suite · <stage>" sits at the bottom of the Game view.

Do not edit anything under `Assets/` while Unity is in Play.

| Flag | Category | Time | Main output in `TestResults/` |
|---|---|---|---|
| 1 | All (2, 3, 5) | 344 s (2026-12-05) | `suite_report.txt` |
| 2 | Hydrostatics | about 1.5 min | `report.txt` |
| 3 | Sail aerodynamics | about 2.5 min | `sail_wind_report.txt` |
| 4 | Both buoyancy modes | about 2.5 min | `mode_comparison.csv`; also overwrites `report.txt`, `scorecard.csv` |
| 5 | Hydrodynamics | about 2 min | `hydro_report.txt` |
| 6 | Speed | 5 min (301 s, 11 legs, 2026-12-05) | `speed_report.txt` |
| 7 | Tack (ungraded) | about 5 min | `tack_report.txt` |
| 8 | Speed variants (ungraded) | 748 s (2026-12-09) | `speed_variants.txt` |
| 9 | Tack comparison | 2 min | `tack_paper_report.txt` |
| (headless `DelftSeries`; flag 7 in `run_dsyhs.flag`) | Delft series tows, independent | 41 to 59 s headless (2026-12-17) | `dsyhs_series_report.txt` |

Only flag 1 was run while writing this skill. Other times come from earlier logs and reports; 7 has not
been run since later code changes on 2026-12-04. Probes: see [references/probes.md](references/probes.md).

## Pitfalls met (2026-12-05)

- **New serialized fields keep their first compiled default** in the open scene: changing the default in code and
  recompiling does not change them. Reopen the scene (`File > Open Recent Scene`, Don't Save only if the unsaved changes
  are your own) and check the values in the Inspector before running, or the run silently uses the old ones.
- To try a value without editing code, type it in the Inspector in edit mode, run, then reopen the scene without saving.
- Test components the suite adds at run time (`TackTest`, from `BoatTestSuite`) are not in the scene, so they always take
  the code defaults. Worked 2026-12-10: change the default in code in edit mode, cmd+R, run, then restore it (or keep it
  and say it was chosen after the result). Copy the default run's outputs to the scratchpad first.
- Worked 2026-12-09 for one switch at a time: select `ILCA7` in the Hierarchy, scroll the Inspector far down (scroll
  amount 100, three times) to Foil Forces, untick, run, tick back. The scene shows as changed (`SampleScene*`): do not save.
  Copy the outputs you will commit to the scratchpad first; the variant run overwrites them.
- Hydrostatics used to read 83 to 85 % now and then (displaced volume +1.7 to +2.8 %). Cause found 2026-12-07: the boat
  still drifted at rest. The static stage now stops the boat first, and its report line shows `drift`; if that is not
  0.00 kn, the result is not a rest measurement.
- Scripts edited while Unity is already in front are not picked up by themselves: press cmd+R and wait about 45 s.
- After moving scripts or editing an `.asmdef` (2026-12-08): cmd+R, wait about 45 s, then check that
  `Library/ScriptAssemblies/Sailing.*.dll` have the new time and `grep -c "error CS" Logs/Editor.log` is 0 before Play.
- The tack comparison took up to 158 s plus loading; wait for the Console line before stopping Play.
- After a helm probe Play may already be off, so a "stop" click starts it again. Screenshot first.
- One screen-control batch times out at 300 s: split longer waits (the speed test) into several calls.
- The tack comparison's flat-water cases repeat exactly between runs; its wave cases do not (they can change from a clean
  tack to a knockdown with the same code). To judge a change on them, rerun with the switch off as well (2026-12-05).

- Run In Background is off, so Play pauses whenever another app is in front, and ending a turn brings the Claude window
  forward (2026-12-14: 3 minutes of sailing in 23). Stay in the turn with screen-control waits until the run is done.
  The yacht tests switch it on for their own run.

## Headless (the default, verified 2026-12-14)

1. Build or rebuild in the Editor after any change under `Assets/`: `Tools > Boat > Tests > Build Headless Player`
   (Console: `HeadlessBuild: Succeeded`). The build adds a preloaded asset to `ProjectSettings.asset`: revert that file.
2. `tools/run_headless.sh <BoatTest> ["boat asset name"]`; details in `docs/test-suite.md`. To keep the tracked outputs,
   run the player with `-project <scratch folder>` holding `TestResults/` and links to `Assets` and `ReferenceData`.
   Speed-test diagnostics (2026-12-18): `tools/run_headless.sh Speed "" -speedopt strong` ran in 13 s; it overwrites the
   tracked `speed_*` and `suite_*` outputs, so copy the report to `TestResults/archive/` and `git checkout` them. Before the
   build, Assets > Refresh in Unity (by `app_menu`) and the build menu item worked without full-screen control.
3. Checked against the Editor: Run All and yacht stability (identical), speed (one leeway value 0.1° apart). Tack
   comparison has run headless but was not compared; tack test and DSYHS tows are untried.
4. Comparing a BoatSettings switch (2026-12-14): set it in the asset, cmd+R in Unity, rebuild (seconds), run, and set it back.
5. `DelftSeries` ran headless 2026-12-17 (about a minute); it overwrites `dsyhs_tow.csv` with the parent hull's run. A new series hull:
   unzip its IGES from `geometriesIGSmodelscale.zip` (`unzip -j '*SYSSERnn_surface.igs'`), `tools/dsyhs_hull.py` for the OBJ,
   `tools/dsyhs_reference.py` for the CSV (see `docs/test-suite.md`), let Unity import, rebuild the player. Check the OBJ gives
   columns (a mesh with no deck stops the run with "couldn't find the hull's bottom and deck").
6. The Delft speed test does not repeat exactly from run to run (seen 2026-12-14): run it twice before blaming a change.

## Finish

1. Wait with screen-control waits in steps of up to 100 s, then screenshot. Do not wait with a background shell loop
   on the output file: the author wants the whole run watched in the foreground (2026-12-09). Done means the banner is gone and the Console shows
   `BOAT TEST SUITE <date time> (<category>, <n> s)`.
2. Confirm from the file: `head -1 TestResults/suite_report.txt` has the new time and the right category.
3. Play stays on. Click Play again to stop, and check that `SampleScene` was not saved with changes.
4. Release full-screen control if you have more work to do off screen.

If you need the log, use the project's `Logs/Editor.log` and only anchored patterns such as
`grep -E "^BOAT TEST SUITE" Logs/Editor.log`. The file contains an access token: never print it whole.

## Compare

- Read grades and "within limit" counts from `suite_report.txt` and compare with the baseline in `CLAUDE.md`.
- History: `suite_history.csv`, `history.csv`, `sail_wind_history.csv`, `speed_history.csv`. Speed, tack and tack
  comparison runs add near-empty rows to `suite_history.csv`; the tack comparison grade has no history file.
- `git diff` always shows changes (timestamps and small numeric noise). On 2026-12-05 an unchanged Run All gave the
  same grades, while the towed push into waves moved a little (lowest speed 2.20 to 2.14 kn). Judge values, not diffs.
- Hydrostatics and tunnel grades compare only from 2026-12-03 19:04 on (grading rule changed).
- Report: category, grade, checks within limit, what changed against the baseline, and what was not run.
  A high grade is mostly calibration, not validation.
- Commit the outputs of a valid run with the code that produced them (`boat-record-change`). Leave outputs of a run
  with a wrong setup uncommitted and say so.
