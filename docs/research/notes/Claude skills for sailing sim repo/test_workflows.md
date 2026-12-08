# Test and measurement workflows of the ILCA 7 sailing simulation repo

Method: read of C# code, docs, tracked outputs, git log and the project's `Logs/Editor.log` (anchored grep only) on 2026-12-05. Unity was not started and no Unity test was run. Two Python scripts were run with `python3 -B` (Python 3.13.0). Source links are relative to this file.

Ratings used: **confirmed** = there is evidence of a completed run (tracked output, log line or my own run); **probably** = code path is complete and it ran earlier, but not shown to run on the current code, or its output is not tracked; **unverified/broken** = no evidence, or a defect found.

## How are test suites started (menu, run_suite.flag, other flags and menu items), and do docs match the code?

### Takeaway
The suite has nine categories, started by `Tools > Boat > Tests` or a number 1 to 9 in `TestResults/run_suite.flag` followed by Play; code, CLAUDE.md and docs agree on this. Probes have their own flags and menu items, and there are a few small doc/code mismatches and traps.

### Cited Findings

Suite start mechanics
- The flag is read in an `AfterSceneLoad` hook: only if no menu request (PlayerPrefs `BoatTestSuite.RunOnce`) is pending; the text is trimmed and parsed as an integer, the file is deleted, and the category is `(TestCategory)(number - 1)`. Non-numeric content is deleted and nothing runs. The boat is found by `HullBuoyancy`; without it an error "BoatTestSuite: no HullBuoyancy in the scene." is logged. [BoatTestSuite.cs](../../../../Assets/Simulation/Tests/BoatTestSuite.cs)
- Enum: All=0, Hydrostatics=1, SailAerodynamics=2, BuoyancyModes=3, Hydrodynamics=4, Speed=5, Tack=6, SpeedVariants=7, TackPaper=8, so flag = enum + 1. [BoatTestSuite.cs](../../../../Assets/Simulation/Tests/BoatTestSuite.cs)

| Flag | Menu item under `Tools/Boat/Tests/` | Graded | Measured duration (project log) | Main outputs in `TestResults/` |
|---|---|---|---|---|
| 1 | Run All Tests (= 2 + 3 + 5) | yes | 331 s (2026-12-04 11:56) | `suite_report.txt`, `suite_history.csv`, plus those of 2, 3, 5 |
| 2 | Run Hydrostatics Only (calm water, no wind) | yes | 141 to 144 s (12-01, 12-03) | `report.txt`, `scorecard.csv`, `history.csv`, `heave*.csv`, `heel.csv`, `righting.csv`, `symmetry.csv`, `laser_form.csv`, `hull_stations.csv` |
| 3 | Run Sail Aerodynamics Only | yes | 137 s (12-03 15:43) | `sail_wind_report.txt`, `sail_wind.csv`, `sail_wind_series.csv`, `sail_wind_benchmark.csv`, `sail_wind_history.csv` |
| 4 | Run Hydrostatics In Both Buoyancy Modes (columns vs plane) | yes | 158 s (12-04 12:15) | `mode_comparison.csv`, `report_columns.txt`, `report_plane.txt`, `scorecard_columns.csv`, `scorecard_plane.csv` |
| 5 | Run Hydrodynamics Only (towing, decay, waves) | yes | 129 s (12-04 10:32) | `hydro_report.txt`, `hydro_tow.csv`, `hydro_push.csv` (`hydro_waves.csv` only with Compare Old Model) |
| 6 | Run Speed Test (against ILCA figures) | yes | 195 to 200 s | `speed_report.txt`, `speed.csv`, `speed_series.csv`, `speed_history.csv` |
| 7 | Run Tack Test (diagnostic) | no | 273 to 296 s | `tack_report.txt`, `tack.csv`, `tack_series.csv` |
| 8 | Run Speed Variants (diagnostic) | no | 527 s (12-04 12:27) | `speed_variants.txt` |
| 9 | Run Tack Comparison (against an ILCA 7 study) | yes (flat 42° tack) | 121 s | `tack_paper_report.txt`, `tack_paper.csv`, `tack_paper_series.csv` |

- Menu paths: [BoatTestSuiteMenu.cs](../../../../Assets/Simulation/Tests/Editor/BoatTestSuiteMenu.cs). In edit mode a menu item stores the request and enters Play; during Play it launches at once (ignored if a suite is already running). Same file and [BoatTestSuite.cs](../../../../Assets/Simulation/Tests/BoatTestSuite.cs).
- Durations are from the `BOAT TEST SUITE <time> (<category>, <n> s)` lines in the project's `Logs/Editor.log` / `Editor-prev.log` (untracked, local) and from earlier committed versions of [suite_report.txt](../../../../TestResults/suite_report.txt) (`git show <commit>:...`, e.g. 4475bb4 "All, 331 s", 3f267b8 "Hydrostatics, 141 s"). Output file names: grep of write calls in [Tests/](../../../../Assets/Simulation/Tests/).

Environment the suite enforces
- It stores and restores wind, flat-water and flat-sea flags, kinematic state, sheet, Flat, Twist, hike, fore-aft, centreboard, inertia scale, windage and controls; `BoatControls` is disabled during the run. Calm wind, flat hull water and flat sea are re-forced every FixedUpdate and counted as violations. It does not store or force Wind Gradient. [BoatTestSuite.cs](../../../../Assets/Simulation/Tests/BoatTestSuite.cs)

Other start routes
| Workflow | Menu item | Flag file and content | Duration | Outputs |
|---|---|---|---|---|
| Sailing probe | Tools/Boat/Tests/Run Sailing Probe (diagnostic); ..., flat sea | `TestResults/run_probe.flag`: `<1 waves, 2 flat> [verticalDrag, -1 keep] [columns or plane] [wind m/s] [from deg] [sheet deg] [old or new] [gradient or uniform] [wing or cloth] [hold or trim]` | 40 s run | `sailing_probe<tag>.csv`, `sailing_probe_report<tag>.txt`, appends `sailing_probe_modes.csv` |
| Helm probe 1 / 2 / 3 | Run Helm Probe (diagnostic); ..., slow-boat variants; ..., assumption sweeps | `run_helm.flag`: "3" = sweeps, "2" = variants, anything else = 1 | docs: about 5 / 2.5 / 7 min | `helm_report.txt`, `helm.csv`, `helm_series.csv`; `helm2_*`; `helm3_report.txt`, `helm3.csv` (no series) |
| Held-boat forces | Run Held-Boat Forces (diagnostic) | `run_captive.flag`, content ignored | docs: about 2.5 min | `captive_report.txt`, `captive.csv` |
| Capsize drill | Run Capsize Drill (video comparison, not in the suite) | none | not stated | `capsize_sim_lerp.csv` + console |
| Hydro waves only (modifier, not a start) | none | `hydro_waves_only.flag` (exists = skip calm-water checks) | not stated | as category 5 |
| Performance probe | Tools/Boat/Perf/Build Probe Player | `Temp/build_perf.flag` (line 1 output path); `Temp/run_perf.flag` (line 1 output folder, line 2 scenarios or `all`, line 3 seconds) or player args `-perf-out`, `-perf-scenarios`, `-perf-measure` | depends on scenarios | `perf_report.json` in the chosen folder; `Temp/build_perf_result.txt` |

- Sources: [SailingProbe.cs](../../../../Assets/Simulation/Tests/SailingProbe.cs), [SailingProbeMenu.cs](../../../../Assets/Simulation/Tests/Editor/SailingProbeMenu.cs), [HelmProbe.cs](../../../../Assets/Simulation/Tests/HelmProbe.cs), [HelmProbeMenu.cs](../../../../Assets/Simulation/Tests/Editor/HelmProbeMenu.cs), [HeldBoatTest.cs](../../../../Assets/Simulation/Tests/HeldBoatTest.cs), [CapsizeDrill.cs](../../../../Assets/Simulation/Tests/CapsizeDrill.cs), [CapsizeDrillMenu.cs](../../../../Assets/Simulation/Tests/Editor/CapsizeDrillMenu.cs), [HydroTest.cs:171-172](../../../../Assets/Simulation/Tests/HydroTest.cs), [PerfProbe.cs](../../../../Assets/Simulation/Tests/PerfProbe.cs), [PerfBuildMenu.cs](../../../../Assets/Simulation/Tests/Editor/PerfBuildMenu.cs); durations from [test-suite.md](../../../../docs/test-suite.md).
- `TestResults/*.flag` and `Temp/`, `Logs/` are gitignored. [.gitignore](../../../../.gitignore)
- `BuoyancyTestMenu.cs` and `SailWindTestMenu.cs` contain only a "Superseded by BoatTestSuiteMenu.cs" comment. [Editor/](../../../../Assets/Simulation/Tests/Editor/)
- `BuoyancyTest`, `SailWindTest` and `CapsizeDrill` still have `runOnPlay` and context-menu starts; the three `runOnPlay` entries in the scene are 0. [BuoyancyTest.cs](../../../../Assets/Simulation/Tests/BuoyancyTest.cs), [SampleScene.unity](../../../../Assets/Scenes/SampleScene.unity)

Pitfalls and mismatches found
- `hydro_waves_only.flag` is checked with `File.Exists` and never deleted: left behind, every later hydrodynamics run (including Run All) skips the calm-water checks; the report says so, and git does not show the file because `*.flag` is ignored. [HydroTest.cs:171-172](../../../../Assets/Simulation/Tests/HydroTest.cs), [.gitignore](../../../../.gitignore)
- The suite report footer says "Tools > Boat > Run Capsize Drill"; the real path is `Tools/Boat/Tests/Run Capsize Drill (...)`. The CapsizeDrill class comment says results go to `capsize_sim.csv`; the code writes `capsize_sim_lerp.csv`. [BoatTestSuite.cs](../../../../Assets/Simulation/Tests/BoatTestSuite.cs), [CapsizeDrill.cs](../../../../Assets/Simulation/Tests/CapsizeDrill.cs), [CapsizeDrillMenu.cs](../../../../Assets/Simulation/Tests/Editor/CapsizeDrillMenu.cs)
- The capsize menu item adds the component with `Undo.AddComponent` before entering Play, i.e. in the edit-mode scene if the boat lacks it. [CapsizeDrillMenu.cs](../../../../Assets/Simulation/Tests/Editor/CapsizeDrillMenu.cs)
- Sailing probe flag: wind, from and sheet are applied only when all three are present (more than 5 words); the word `gradient` does not switch the gradient on (only `uniform` switches it off); the file-name tag omits the sheet angle, so runs differing only in sheet overwrite each other (the last point is also in the docs). [SailingProbe.cs](../../../../Assets/Simulation/Tests/SailingProbe.cs), [test-suite.md](../../../../docs/test-suite.md)
- test-suite.md says wind, flat-water flag, sheet, hike, fore-aft, inertia and controls are "saved first and restored after" in the sailing probe section. `SailingProbe.cs` restores gradient, wing switch, flat-sea flag and controls, sets the sheet to the probe's sheet value, and contains no restore of wind speed/direction or hike. [test-suite.md](../../../../docs/test-suite.md), [SailingProbe.cs](../../../../Assets/Simulation/Tests/SailingProbe.cs)

### Inferences
- A flag number above 9 gives an enum value matching no category; the code would then still write a report and append a `suite_history.csv` row with only environment columns. Read from code, not tried.
- The probe menu items (sailing, helm, held-boat) only set PlayerPrefs and `isPlaying = true`; chosen during Play they would do nothing now and fire on the next Play. Not tried.
- Leaving more than one flag file in place would start several runners on the same Play (each has its own hook). Not tried; check `ls TestResults/*.flag` first.
- Stopping Play mid-suite would leave no suite report (it is written after the last category); the helm probe is an exception because it writes its report progressively.

### Gaps
- No evidence found of how the flag route behaves while Unity is already in Play (the hook only runs at scene load).
- Unity's own behaviour when `Assets/` files change during Play was not verified; "do not edit Assets/ during a run" is a rule in [CLAUDE.md](../../../../CLAUDE.md).

## How does one know a run finished, how are grades computed, and how are they compared with history?

### Takeaway
A finished suite run shows as a new timestamped `suite_report.txt`, a `Debug.Log` of the report in the project's `Logs/Editor.log`, and the on-screen test banner disappearing; Play stays on. Grades are linear in error over limit, and comparison is by history CSVs and `git diff`.

### Cited Findings
- The suite writes `suite_report.txt`, appends `suite_history.csv` (not for mode comparison), logs the report, then sets stage "done"; the OnGUI banner "Test suite · stage · seconds (controls off)" is drawn only while running. [BoatTestSuite.cs](../../../../Assets/Simulation/Tests/BoatTestSuite.cs)
- Among the test scripts only `PerfProbe` leaves Play mode itself (`EditorApplication.isPlaying = false`). [PerfProbe.cs:186-188](../../../../Assets/Simulation/Tests/PerfProbe.cs)
- The log lines were found in `Logs/Editor.log` inside the project (18 `BOAT TEST SUITE` lines, plus `SPEED TEST`, `HELM PROBE`, `HELD-BOAT FORCES`, `TACK ...` headers). `~/Library/Logs/Unity/Editor.log` had none. [.gitignore](../../../../.gitignore) (Logs ignored); observation on the local machine.
- `Logs/Editor.log` has a line matching "accesstoken" (count only was checked): search it with anchored patterns such as `grep -nE "^BOAT TEST SUITE" Logs/Editor.log`, never print it whole. Consistent with the token warning in [CLAUDE.md](../../../../CLAUDE.md).
- Grade rule: `clamp(1 - |error| / (4 * limit), 0, 1)`, so 100 % on target, 75 % at the limit, 0 at 4x; NaN, infinity or non-positive limit gives 0; requirements are 1 or 0; lines below the limit carry "OUTSIDE LIMIT". [TestGrade.cs](../../../../Assets/Simulation/Tests/TestGrade.cs)
- Category grade is the mean of its checks (hydrostatics weighted 0.5, 1 or 2); environment checks are shown, not counted. [test-suite.md](../../../../docs/test-suite.md)
- `AppendHistory` upgrades an older header by padding old rows with empty columns. [TestGrade.cs](../../../../Assets/Simulation/Tests/TestGrade.cs)
- History files: `suite_history.csv` (hydrostatics pass/total/grade, aero pass/total/grade, tunnel, hydrodynamics grade, environment), `history.csv` (hydrostatics overall, laws, real Laser), `sail_wind_history.csv`, `speed_history.csv` (with speeds), `sailing_probe_modes.csv`. [BoatTestSuite.cs](../../../../Assets/Simulation/Tests/BoatTestSuite.cs), [BuoyancyTest.cs:892-895](../../../../Assets/Simulation/Tests/BuoyancyTest.cs), [SailWindTest.cs](../../../../Assets/Simulation/Tests/SailWindTest.cs), [SpeedTest.cs](../../../../Assets/Simulation/Tests/SpeedTest.cs)
- Speed, tack and tack-comparison runs also append a `suite_history.csv` row, with only time and environment filled (e.g. rows 2026-12-04 12:03 to 19:47); speed grade and tack-comparison grade are not stored in that file. The "last time" lines in `suite_report.txt` read only the last row, so they vanish after such a run. [suite_history.csv](../../../../TestResults/suite_history.csv), [BoatTestSuite.cs](../../../../Assets/Simulation/Tests/BoatTestSuite.cs)
- Hydrostatics and tunnel columns before 2026-12-03 19:04 used another grading rule; compare only from then on. [test-suite.md](../../../../docs/test-suite.md), visible as 98.8 to 86.5 in [history.csv](../../../../TestResults/history.csv)
- The mode comparison runs hydrostatics twice, so it overwrites `report.txt` and `scorecard.csv` and appends two `history.csv` rows (columns 83.73 at 12:14, plane 86.53 at 12:15); the current `report.txt` is from that run (header 12:14, Plane, 86.5 %). [BoatTestSuite.cs](../../../../Assets/Simulation/Tests/BoatTestSuite.cs), [history.csv](../../../../TestResults/history.csv), [report.txt](../../../../TestResults/report.txt)

Baseline evidence (all 2026-12-04)
| Category | Result | Evidence | Rating |
|---|---|---|---|
| Hydrostatics | 86.6 %, 57/67 | suite_history row 11:56; history.csv 11:51 = 86.598 | confirmed; not rerun in Run All after later physics changes |
| Sail aerodynamics | 96.0 %, 53/53; tunnel 93.8 %, 22/22 | suite_history 11:56; sail_wind_history 11:53; [sail_wind_report.txt](../../../../TestResults/sail_wind_report.txt) | confirmed; same caveat |
| Hydrodynamics | 97.1 %, 11/11 | suite_history 11:56; [hydro_report.txt](../../../../TestResults/hydro_report.txt) 11:53 | confirmed; same caveat |
| Run All as a whole | 331 s | `Logs/Editor.log` "(All, 331 s)" 11:56 | confirmed |
| Buoyancy modes (4) | columns 83.7 %, plane 86.5 % | [mode_comparison.csv](../../../../TestResults/mode_comparison.csv), history.csv, log "(BuoyancyModes, 158 s)" | confirmed |
| Speed (6) | 91.6 %, 11/13 | [speed_history.csv](../../../../TestResults/speed_history.csv) 15:53; [speed_report.txt](../../../../TestResults/speed_report.txt) | confirmed |
| Tack comparison (9) | 93.1 %, 5/5, 121 s | [suite_report.txt](../../../../TestResults/suite_report.txt) 19:47 | confirmed (latest suite run on record) |
| Speed variants (8) | table | [speed_variants.txt](../../../../TestResults/speed_variants.txt) 12:19, log 12:27 | probably (not run since later changes) |
| Tack test (7) | 9 cases | [tack_report.txt](../../../../TestResults/tack_report.txt) 12:33, log 12:38 | probably (`TackTest.cs` changed in commit 2afe7ba after that run) |

- Git history shows physics scripts changed in commits made after the 11:56 Run All: f8b254e (14:42), 2afe7ba (20:07; hull resistance moved), fab25d6 (21:16; BoomRig, SailWing, FoilForces), e3d6233 (21:39; HullHydrodynamics, controls). [CHANGELOG.md](../../../../CHANGELOG.md) records the 2026-12-04 afternoon changes (mast bend with load, resistance at the hull) and "no tests rerun" for the controls remap.

### Inferences
- Practical completion check: wait for the `suite_report.txt` header time to be newer than the start and its category to match; for probes, the matching report file or log header.
- Every report carries a timestamp, so `git diff` always shows changes; judge by grade and measured values. Save a copy or rely on git before running category 4, since it replaces `report.txt`.
- The hydrostatics, aero and hydrodynamics baselines in CLAUDE.md describe code from before the later 2026-12-04 changes. Some later changes are test hooks with unchanged defaults (CHANGELOG says unchanged helm cases reproduced), but a fresh Run All would be needed to confirm the numbers on current HEAD.

### Gaps
- There is no machine-readable "done" marker or exit code for suite runs.
- Run-to-run repeatability of the current baselines was not measured here.
- The 11:56 run's exact code state cannot be tied to a commit (working tree was committed later).

## Which probes exist and how are they run (sailing probe, helm probe, held-boat forces, auto-sailor etc.)?

### Takeaway
Helm probe and held-boat forces are recent and confirmed; sailing probe, capsize drill and perf probe are older and less proven on current code. The "auto-sailor" is a gameplay assist, not a test.

### Cited Findings
- Helm probe (confirmed): 14 kn, flat water, per-part yaw moments read with `HelmTapAfter*` components; tracked outputs `helm_report.txt` (header 2026-12-04 20:30, commit fab25d6) and `helm3_report.txt` (21:02); log headers at the same times. `helm2_report.txt` is older (14:16, commit f8b254e), made before the probe's centre-of-mass correction, so variants (run 2) are "probably". [helm_report.txt](../../../../TestResults/helm_report.txt), [helm2_report.txt](../../../../TestResults/helm2_report.txt), [helm3_report.txt](../../../../TestResults/helm3_report.txt), [CHANGELOG.md](../../../../CHANGELOG.md)
- Helm probe takes the scene's Wind Gradient and records which in its report line; the CHANGELOG notes it was run with the box ticked by hand and unticked after. [HelmProbe.cs:234](../../../../Assets/Simulation/Tests/HelmProbe.cs), [CHANGELOG.md](../../../../CHANGELOG.md)
- Held-boat forces (confirmed): boat held at chosen speed, heel, leeway; sets Wind Gradient on itself and restores it; output header 2026-12-04 20:49; docs say mirrored cases agree within 2 %. [HeldBoatTest.cs:243-252](../../../../Assets/Simulation/Tests/HeldBoatTest.cs), [captive_report.txt](../../../../TestResults/captive_report.txt), [test-suite.md](../../../../docs/test-suite.md)
- Sailing probe (probably): last tracked row in `sailing_probe_modes.csv` is 2026-12-03 15:44 and `SailingProbe.cs` was last committed 2026-12-03 (675fbfa); the physics changed on 12-04. [sailing_probe_modes.csv](../../../../TestResults/sailing_probe_modes.csv), [SailingProbe.cs](../../../../Assets/Simulation/Tests/SailingProbe.cs)
- Capsize drill (probably): docs report a 2026-12-04 run (peak heel 50° at 3.2 s against 67° at 2.8 s in the video); `capsize_sim_lerp.csv` last committed in f8b254e; not graded. [test-suite.md](../../../../docs/test-suite.md), [capsize_sim_lerp.csv](../../../../TestResults/capsize_sim_lerp.csv)
- Perf probe (probably; unverified on current code): docs give measurements of 2026-12-02 from a development player; recommended steps: write output path to `Temp/build_perf.flag`, Build Probe Player, `open -n -W Sailing.app --args -screen-fullscreen 1 -perf-out <folder>`. The build menu temporarily strips an inactive SSAO renderer feature from the renderer asset and restores it, because a player of this project otherwise draws nothing. An Editor route with `Temp/run_perf.flag` also exists. [performance.md](../../../../docs/performance.md), [PerfBuildMenu.cs](../../../../Assets/Simulation/Tests/Editor/PerfBuildMenu.cs)
- performance.md also records a measurement pitfall: a visible, recording Profiler window causes frame spikes every 0.5 s. [performance.md](../../../../docs/performance.md)
- Auto-sailor: `BoatControls.autoSailor` (H or gamepad north), off by default, hikes for 5° heel and moves fore/aft; tried once with a temporary helmsman script since removed. The test sailors are separate code inside the tests. [BoatControls.cs](../../../../Assets/Simulation/Controls/BoatControls.cs), [CHANGELOG.md](../../../../CHANGELOG.md)
- One-off reports with no menu route: `strong_wind_report.txt` ("temporary code; not part of any test menu"), `pace_table_report.txt`, `speed_report_uniform_wind.txt` (a manual run with Wind Gradient unticked), `upwind_sweep.csv` (temporary sweep). Rating: not repeatable as they stand, except the uniform-wind speed run. [strong_wind_report.txt](../../../../TestResults/archive/strong_wind_report.txt), [pace_table_report.txt](../../../../TestResults/archive/pace_table_report.txt), [speed_report_uniform_wind.txt](../../../../TestResults/archive/speed_report_uniform_wind.txt), [CHANGELOG.md](../../../../CHANGELOG.md)

### Inferences
- A speed run with uniform wind can be repeated by running category 6 with Wind Gradient unticked (the scene's current state), then renaming the output; it is not a graded baseline, and it appends to `speed_history.csv`, which has no column saying which wind setup was used.

### Gaps
- Capsize drill and sailing probe durations beyond the 40 s probe run were not measured.
- No tracked perf outputs were found in `TestResults/`.

## What do the Python scripts do, what do they need, and do they run now?

### Takeaway
Both reference scripts are standard-library only and ran successfully today without changing the repo; their numbers agree with the docs.

### Cited Findings
- `fit_sail_wing.py` (confirmed): Python copy of the wing sail force law; reads `TestResults/sail_wind_benchmark.csv` (written by the sail aero tests); `--refit` refits five upwind numbers and only prints. [fit_sail_wing.py](../../../../tools/fit_sail_wing.py)
- Run 2026-12-05, `python3 -B tools/fit_sail_wing.py`: exit 0; "wind tunnel: 22 / 22 within tolerance (largest difference from the sim's values 0.007)"; lift model/ORC at 28/60/90/120° = 1.39/1.35, 1.20/1.24, 1.09/1.12, 0.87/0.84; drive 0.48/0.48, 0.94/0.96, 1.09/1.12, 1.25/1.24. [fit_sail_wing.py](../../../../tools/fit_sail_wing.py)
- `--refit` run 2026-12-05: exit 0; best seed (1, cost 0.404) max_lift 1.4696, loss 0.0082, stall 14.10, width 50.42, viscous 0.0420, which matches the script's `SIM` values (1.47, 0.0082, 14, 50, 0.042). Other seeds gave costs 0.407 to 0.465. [fit_sail_wing.py](../../../../tools/fit_sail_wing.py)
- `yaw_balance.py` (confirmed): (1) hand yaw balance from `helm.csv` and `helm_series.csv`; (2) 20 000 random draws for the Semb 2025 tacking conditions, compared with `ilca_manoeuvre_reference.csv`; (3) downwind yaw moment against the Magnander tunnel file in ignored `ResearchMaterial/`, skipped if missing. Imports `fit_sail_wing`. [yaw_balance.py](../../../../tools/yaw_balance.py)
- Run 2026-12-05 with `-B`: exit 0. Part 1 hand vs sim: 2.4 vs 2.0° (45° flat), 4.0 vs 3.4° (heel target 10°, the docs' "13°"), 1.0 vs 1.0° (Flat 0.6 / Twist 0.3), 2.2 vs 1.8° (70°), 5.5 vs 4.8° (70°, heel target 20°); two unsteady cases skipped. Part 2: 2.2°, 90 % of draws 0.5 to 4.2°; study 3.3° ± 1.1. Part 3 ran (data file present locally): sim/tunnel 2.2 to 3.6, side force height 3.2 m. [yaw_balance.py](../../../../tools/yaw_balance.py); matches [test-suite.md](../../../../docs/test-suite.md)
- `git status` showed no changes after these runs (only before this notes file was written).
- numpy is not installed for this Python; neither script needs it. [yaw_balance.py](../../../../tools/yaw_balance.py)
- The script docstring gives the command without `-B`; docs use `python3 -B`. [yaw_balance.py](../../../../tools/yaw_balance.py), [test-suite.md](../../../../docs/test-suite.md)
- `SailWing.cs` and `fit_sail_wing.py` hold the same force law and must be changed together. [CLAUDE.md](../../../../CLAUDE.md)
- Other Python files are Blender asset scripts in `Blender/` and `Blender/archive/` (they import `bpy`, e.g. `inspect_scene.py`, `fix_cap_skin.py`, which saves the .blend); they are not test workflows. [Blender/](../../../../Blender/)

### Inferences
- Use `-B`: without it the import of `fit_sail_wing` would create `__pycache__` in `reference/`, and `.gitignore` has no entry for it.
- The 22/22 tunnel match checks the Python copy against the last sim run's benchmark CSV; after changing `SailWing.cs`, run category 3 first, otherwise the comparison is against stale values.
- `yaw_balance.py` depends on the case names and columns of the current helm probe outputs; changing the probe can silently change or break part 1.
- Part 1 shares the sim's forces and hull formula, so it checks arithmetic only (the script says so itself).

### Gaps
- Blender scripts were not run (need Blender).
- Part 3 cannot be reproduced from a fresh clone, since the data file is not tracked.

## What do SimulationSettings.asset and scene settings need before baseline runs?

### Takeaway
Keep the settings asset at wing sail on and Plane buoyancy, and tick Wind Gradient on WeatherControl for speed, helm (and tack, variants, sailing probe) runs because the committed scene has it off; untick afterwards without saving.

### Cited Findings
- Current asset: `useWingSail: 1`, `mode: 1` (Plane), 20x8 columns, plane samples 5x3, stationCount 40. [SimulationSettings.asset](../../../../Assets/Resources/SimulationSettings.asset)
- When Play starts, `HullBuoyancy` loads `Resources/SimulationSettings` if its slot is empty and `ApplyTo` overwrites buoyancy mode, grid, plane samples and the wing-model switch on the boat. [HullBuoyancy.cs:136-137](../../../../Assets/Simulation/Water/HullBuoyancy.cs), [SimulationSettings.cs](../../../../Assets/Simulation/Utility/SimulationSettings.cs)
- With the wing model off, sail aerodynamics Test D checks fail. [test-suite.md](../../../../docs/test-suite.md)
- `SampleScene.unity` has `windGradient: 0` (changed from 1 in commit f8b254e); the script default is true. [SampleScene.unity:473](../../../../Assets/Scenes/SampleScene.unity), [WeatherController.cs:27](../../../../Assets/Simulation/Environment/WeatherController.cs)
- Baselines use Wind Gradient on; tick it for speed and helm runs, do not save the scene, untick after. [CLAUDE.md](../../../../CLAUDE.md)

| Run | Wind Gradient handling in code |
|---|---|
| Sail aerodynamics | forced off, on only in test C, restored ([SailWindTest.cs:303-524](../../../../Assets/Simulation/Tests/SailWindTest.cs)) |
| Speed (6) | takes the scene's value ([SpeedTest.cs:238-262](../../../../Assets/Simulation/Tests/SpeedTest.cs)) |
| Speed variants (8) | scene value, forced off for the uniform-wind variants (same file) |
| Tack test (7) | takes the scene's value ([TackTest.cs:154-157](../../../../Assets/Simulation/Tests/TackTest.cs)) |
| Tack comparison (9) | forced on, restored ([TackTest.cs:155-173](../../../../Assets/Simulation/Tests/TackTest.cs)) |
| Helm probe | scene value ([HelmProbe.cs:234](../../../../Assets/Simulation/Tests/HelmProbe.cs)) |
| Held-boat forces | forced on, restored ([HeldBoatTest.cs:243-391](../../../../Assets/Simulation/Tests/HeldBoatTest.cs)) |
| Sailing probe | scene value; `uniform` forces off ([SailingProbe.cs:63-64](../../../../Assets/Simulation/Tests/SailingProbe.cs)) |

- Tests must be watched in the foreground, no headless or batch runs. [CLAUDE.md](../../../../CLAUDE.md); the perf probe asks for a maximised Game view in front. [PerfProbe.cs](../../../../Assets/Simulation/Tests/PerfProbe.cs)
- `FrameRateCap` sets a 60 fps target when VSync is off. [FrameRateCap.cs](../../../../Assets/Simulation/Utility/FrameRateCap.cs)

### Inferences
- Suggested preflight for any baseline: `git status` clean (or intended changes only); no stray `TestResults/*.flag`, especially `hydro_waves_only.flag`; settings asset unchanged; Wind Gradient set as the table requires; SampleScene open; after the run, check the report header (category, time, gradient text where printed), compare history rows, and confirm the scene was not saved.
- CLAUDE.md's sentence naming only speed and helm tests as taking the scene setting is incomplete: tack test 7, speed variants 8 and the sailing probe do too.
- The speed report prints whether wind was weaker towards the water, so a run made with the box forgotten can be recognised from its second line.

### Gaps
- Whether the 12:33 tack test and 12:19 speed variants used the gradient: the tack report header says "weaker towards the water"; the variants report header does not state it.
- Whether ticking the box during Play (rather than before) gives identical results was not tested.
