# Repeatable development workflows (other than running the test suites)

Local read-only review of the repository on 2026-12-05 (50 commits, HEAD `8fc5715`). Unity was not started. The only
project code run was `python3 -B tools/fit_sail_wing.py`. Commit hashes refer to `git show <hash>`.
Confidence: **confirmed** = concrete commits and files show it done successfully; **probable** = done, but the steps are
partly reconstructed or done only once; **unverified** = no evidence that it can be repeated.

## Q1. Which workflows recur and which are worth a skill?

### Takeaway
The strongest skill candidate is "change a model or benchmark", which already repeats with the same file set in many commits;
next are "add a test or diagnostic", "ship (docs, CHANGELOG, CLAUDE.md, branch, commit)" and "offline benchmark analysis".
Performance profiling and research reports were done successfully but only once or twice; the Blender hull pipeline cannot
be repeated from the repository.

### Cited Findings
| # | Workflow | Times seen | Confidence | Skill worth |
| --- | --- | --- | --- | --- |
| A | Change a physics model or benchmark and record it | many (`075fa1b`, `675fbfa`, `4475bb4`, `7c97c03`, `f8b254e`, `2afe7ba`, `fab25d6`) | confirmed | high |
| B | Add a graded test or an ungraded diagnostic | many (`38d82f8`, `675fbfa`, `7c97c03`, `f8b254e`, `fab25d6`, `2afe7ba`) | confirmed | high |
| C | Add or correct reference data and do offline (no Unity) analysis | several (`675fbfa`, `7c97c03`, `2afe7ba`, `fab25d6`) | confirmed | medium to high |
| D | Investigate a discrepancy without changing the model | several CHANGELOG entries | confirmed | medium (could be part of A) |
| E | Update docs, CHANGELOG, CLAUDE.md; branch, commit, fast-forward, public-repo hygiene | all recent commits | confirmed | high |
| F | Performance profiling | one full pass (`38afa4b`) plus one frame-spike diagnosis (`0effea8`) | confirmed once | medium to low |
| G | Research report on benchmarks (notes, report, audit, follow-up) | two reports, one commit (`8fc5715`) | probable | medium to low |
| H | Hull / mesh pipeline from Blender | one hull edit, scripts archived | unverified | not as a skill yet |

Evidence: [git log](../../../../), [CHANGELOG.md](../../../../CHANGELOG.md), [docs/performance.md](../../../../docs/performance.md), [reports/](../..), [Blender/archive/README.md](../../../../Blender/archive/README.md)

### Inferences
- A, B and E overlap in one commit each time. One "model change" skill that ends in a shared "record and ship" checklist would avoid duplication.
- G is largely covered by a generic research skill; only the project-specific rules (labels, simulator audit, public repo) are worth writing down.

### Gaps
- Session transcripts were not read, so steps that leave no trace in git or docs (order of work, failed attempts) are not covered.

## Q2. Exact steps, files, pitfalls, evidence and confidence per workflow

### Takeaway
Steps below are taken from repository files and commit contents. Where an ordering is my reconstruction, it is listed under Inferences.

### Cited Findings

#### A. Change a physics model or benchmark (confirmed)
Steps and files:
1. Read the matching doc: `docs/sail-model.md`, `docs/hydrodynamics.md`, `docs/test-suite.md`, `docs/architecture.md`. — [CLAUDE.md](../../../../CLAUDE.md)
2. Edit the C# under `Assets/Simulation/{Mass,Water,Environment,...}`; keep `.meta` files with assets. — [CLAUDE.md](../../../../CLAUDE.md)
3. A new force script needs a `[DefaultExecutionOrder]` value in the chain (see Q4); `AddedMass` (10000) must stay after all force scripts. — [AddedMass.cs](../../../../Assets/Simulation/Water/AddedMass.cs)
4. Put new behaviour behind a switch or neutral default where practical: Use Hydrodynamics, Use Wing Sail, `dragAtHull`, `rudderInflow` default 1, test-only `rudderAllWet`. For `fab25d6` the unchanged cases reproduced the earlier result. — [CHANGELOG.md](../../../../CHANGELOG.md)
5. Sail force law: change `SailWing.cs` and `tools/fit_sail_wing.py` together, then run `python3 -B tools/fit_sail_wing.py` (`--refit` repeats the upwind fit). It reads `TestResults/sail_wind_benchmark.csv`, written by the sail aerodynamics test. — [fit_sail_wing.py](../../../../tools/fit_sail_wing.py)
6. Checked today: the script runs without Unity, reports "wind tunnel: 22 / 22 within tolerance (largest difference from the sim's values 0.007)", and its constants (AR 4.5, camber 0.65, full at 10 deg, max lift 1.47, loss 0.0082, stall 14, width 50, viscous 0.042, plate 1.378, pull 0.094 / 0.23, twist drag 8) equal those in `SailWing.cs` and in the saved scene. — [SailWing.cs](../../../../Assets/Simulation/Air/SailWing.cs), [SampleScene.unity](../../../../Assets/Scenes/SampleScene.unity)
7. Run the relevant tests (other researcher's area); compare tracked outputs with `git diff` and `*_history.csv`. — [CLAUDE.md](../../../../CLAUDE.md)
8. Add a dated CHANGELOG entry. Entries state what changed, the switch, before and after numbers, whether values are measured / fitted / assumed / chosen, and which tests were NOT repeated. — [CHANGELOG.md](../../../../CHANGELOG.md)
9. Update the matching doc and, if needed, CLAUDE.md baselines and open issues; commit outputs with the code. `f8b254e` (new `Windage.cs`, depowering, helm probe, scene, outputs, docs, CHANGELOG) and `2afe7ba` (26 files: code, outputs, reference CSV, CHANGELOG, CLAUDE.md, README, two docs) show the full set. — [git `f8b254e`, `2afe7ba`](../../../../)

Pitfalls with evidence:
- `SimulationSettings.asset` overrides components at Play, but only the sail model switch and the buoyancy mode and grid counts (`ApplyTo`); it is loaded from `Resources` in `HullBuoyancy`. The class default `planeSamplesAlong` is 3 while the asset stores 5. — [SimulationSettings.cs](../../../../Assets/Simulation/Utility/SimulationSettings.cs), [HullBuoyancy.cs](../../../../Assets/Simulation/Water/HullBuoyancy.cs), [SimulationSettings.asset](../../../../Assets/Resources/SimulationSettings.asset)
- Values serialized in the scene win over new code defaults. A controls change renamed settings "so the old values stored in the scene no longer apply". — [CHANGELOG.md](../../../../CHANGELOG.md)
- `SampleScene` has `windGradient: 0`; a run left that way was discarded and its history rows removed. Tick it for baseline speed and helm runs, do not save the scene. — [CHANGELOG.md](../../../../CHANGELOG.md), [SampleScene.unity](../../../../Assets/Scenes/SampleScene.unity)
- Mass changes ripple: 155.5 to 167.0 kg required added-mass values to change, planing forces to be recalibrated, and the Laser hull references (interpolated at displaced volume) to move. — [CHANGELOG.md](../../../../CHANGELOG.md), [docs/test-suite.md](../../../../docs/test-suite.md)
- Benchmark rules change comparability: grading change (`38d82f8`) means hydrostatics and tunnel grades compare only from 2026-12-03 19:04 on. Benchmark changes are labelled "Benchmark change" in CHANGELOG. — [docs/test-suite.md](../../../../docs/test-suite.md), [CHANGELOG.md](../../../../CHANGELOG.md)
- Reference data can be wrong: sinkage rows had been read off the wrong curve of the tank paper (fixed in `7c97c03`). — [CHANGELOG.md](../../../../CHANGELOG.md)
- Diagnostics can be wrong: the sailing probe's rudder controller had the wrong sign (earlier speeds not comparable); the helm probe used the after-step centre of mass (false 11 to 18 N·m); the sail test was order-dependent (-100 N vs +106 N, fixed in `c34ce7c`). — [CHANGELOG.md](../../../../CHANGELOG.md), [git `c34ce7c`](../../../../)

#### B. Add a graded check, test or diagnostic (confirmed)
- Grading rule: `TestGrade.FromError(error, limit)` for checks with a target (100 % on target, 75 % at the limit, 0 % at 4x; NaN grades 0); `TestGrade.Met(ok)` for requirements; `TestGrade.Tag` for report lines; `TestGrade.AppendHistory(path, header, row)` pads old rows when columns are added. — [TestGrade.cs](../../../../Assets/Simulation/Tests/TestGrade.cs)
- Each test class has a local `Check(name, ok, detail, grade = null)`; omitting the grade makes it a requirement. Example: `Check("tow force within 6 % ...", worstR < 0.06f, ..., TestGrade.FromError(worstR, 0.06f))`. — [HydroTest.cs](../../../../Assets/Simulation/Tests/HydroTest.cs), [SpeedTest.cs](../../../../Assets/Simulation/Tests/SpeedTest.cs)
- Suite category: add to `enum TestCategory`, wire into `BoatTestSuite` (environment, report, history), save and restore every setting touched (`_orig*` fields and `Restore()`), add a menu item in `Tests/Editor/BoatTestSuiteMenu.cs`; the flag number is enum value + 1; update the flag comment in `Bootstrap()`, `docs/test-suite.md` (environment table), CLAUDE.md and README if relevant. — [BoatTestSuite.cs](../../../../Assets/Simulation/Tests/BoatTestSuite.cs), [git `7c97c03`](../../../../)
- Standalone diagnostic: new `Tests/X.cs` + `.meta`, `Tests/Editor/XMenu.cs` + `.meta`, a `TestResults/run_x.flag` read in a `[RuntimeInitializeOnLoadMethod]`, outputs `x.csv` and `x_report.txt` in `TestResults/`, a section in `docs/test-suite.md` marked "diagnostic, not graded", CHANGELOG entry. Examples: `HelmProbe` (`run_helm.flag`, `f8b254e`), `HeldBoatTest` (`run_captive.flag`, `fab25d6`). `TestResults/*.flag` is git-ignored. — [HelmProbe.cs](../../../../Assets/Simulation/Tests/HelmProbe.cs), [HeldBoatTest.cs](../../../../Assets/Simulation/Tests/HeldBoatTest.cs), [.gitignore](../../../../.gitignore)
- Pitfalls: the suite sets and checks wind and sea itself and `Windage` is off in the hydrostatics, sail and hydrodynamics categories; a grade is not validation, and requirements pull means up; the sail test starts each steady case from `BoomRig.ResetState` / `SailCloth.ResetShape`. — [docs/test-suite.md](../../../../docs/test-suite.md)

#### C. Reference data and offline analysis (confirmed)
- Reference data live in `ReferenceData/` as CSV with source rows or a comment header giving paper, DOI and licence: `day_nixon_2014_reference.csv`, `ilca_speed_reference.csv` (`source,kind,tws_kn,twa_deg,speed_kn,note`), `ilca_manoeuvre_reference.csv`. — [reference/](../../../../ReferenceData)
- Reading uncertainty of digitized values is stated (about ±0.1 kn, ±0.2 kn for measured reaching points). Calibration vs validation is stated explicitly. — [docs/test-suite.md](../../../../docs/test-suite.md), [docs/sail-model.md](../../../../docs/sail-model.md)
- Offline scripts are standard-library Python: `fit_sail_wing.py` (force law copy, refit) and `yaw_balance.py` (imports `force, SIM` from the former; reads the last `helm.csv`; part 3 needs an untracked file in `ResearchMaterial/`). Run with `python3 -B`. — [yaw_balance.py](../../../../tools/yaw_balance.py), [docs/test-suite.md](../../../../docs/test-suite.md)
- `yaw_balance.py` part 1 shares the sim's force, positions and hull formula: it checks arithmetic, not physics. — [yaw_balance.py](../../../../tools/yaw_balance.py)

#### D. Investigate a gap without changing the model (confirmed)
- Pattern in CHANGELOG: one-off or temporary sweep, data or report saved in `TestResults/` (`upwind_sweep.csv`, `strong_wind_report.txt`, `pace_table_report.txt`, `speed_report_uniform_wind.txt`), findings logged with "Nothing changed in the model"; temporary scripts removed. — [CHANGELOG.md](../../../../CHANGELOG.md)
- One-assumption-at-a-time sweeps (speed variants, helm assumption sweeps) are used to give ranges; defaults left unchanged. — [docs/test-suite.md](../../../../docs/test-suite.md), [git `fab25d6`](../../../../)
- A result tuned after seeing it is declared: the tack comparison sailor change was "Chosen after the first result, run once" (86.6 to 93.1 %), including the metric that got worse. — [CHANGELOG.md](../../../../CHANGELOG.md)

#### E. Documentation, CLAUDE.md, commits, branches, public-repo hygiene (confirmed)
- CLAUDE.md rules: update it in the same change when a line goes stale; only checked facts; keep under about 45 lines; mention the edit; modelling or benchmark changes update CHANGELOG and the doc; commit or push only when asked. — [CLAUDE.md](../../../../CLAUDE.md)
- CLAUDE.md was updated inside feature commits `38d82f8`, `7c97c03`, `2afe7ba`, `fab25d6`. — [git](../../../../)
- Commit message style in recent history: imperative summary line without prefix tags ("Add ...", "Fix ...", "Move ..."), body with bullets or prose including graded results and what is not graded, `Co-Authored-By: Claude ...` trailer (17 commits: 15 Sonnet, 2 Opus). Older commits are informal ("Random", "Level stuff"). — [git log](../../../../)
- Branch flow: a topic branch with a descriptive kebab-case name, commit, fast-forward merge into `main`; seven such branches exist, all merged and all also present on the remote; reflog shows "merge ...: Fast-forward"; there are no merge commits and `gh pr list --state all` returned an empty list. — [git reflog / branches](../../../../)
- Hygiene: `.gitignore` excludes `ResearchMaterial/*` except README, `references.bib` and own `_gif_analysis` outputs, plus `*.flag`, `*.blend1`, `/Claude outputs/`, `Blender/_to_delete/`, `.idea/`, `.DS_Store`, Unity `Library/Temp/Logs/UserSettings`, `*.csproj`, `*.sln`. No `.pdf` is tracked. Every tracked `.cs` under `Assets/` has a `.meta`. — [.gitignore](../../../../.gitignore), [ResearchMaterial/README.md](../../../../ResearchMaterial/README.md)
- Existing leak of a local home-directory path: three archived Blender scripts hard-code it (their README says so). `Assets/TutorialInfo/Layout.wlt` also holds a path from the Unity template. — [Blender/archive/README.md](../../../../Blender/archive/README.md)
- Git LFS is not enabled; `.gitattributes` has commented-out lines and marks binaries. — [.gitattributes](../../../../.gitattributes), [docs/setup.md](../../../../docs/setup.md)

#### F. Performance profiling (confirmed as done once; repeatable steps documented)
- Create `Temp/build_perf.flag` (line 1 output path), run `Tools > Boat > Perf > Build Probe Player` (result in `Temp/build_perf_result.txt`); the menu strips the inactive SSAO renderer feature for the build and restores the asset. — [PerfBuildMenu.cs](../../../../Assets/Simulation/Tests/Editor/PerfBuildMenu.cs)
- Run with `open -n -W Sailing.app --args -screen-fullscreen 1 -perf-out <folder> [-perf-scenarios a,b] [-perf-measure 10]`; or in the Editor `Temp/run_perf.flag` (folder, scenarios, seconds) and Play. Output `perf_report.json` with ablation scenarios and exactness checks. — [docs/performance.md](../../../../docs/performance.md), [PerfProbe.cs](../../../../Assets/Simulation/Tests/PerfProbe.cs)
- Success: physics step 4.4 to 1.9 ms, capped 120 fps 117.3 to 119.1 fps, p99 16.7 to 9.1 ms; optimizations verified equal to the old code to about 1e-6 m. — [docs/performance.md](../../../../docs/performance.md), [git `38afa4b`](../../../../)
- Pitfalls: use a player, not the Editor; a normal player build renders nothing (SSAO); a visible recording Profiler window causes 40 ms+ spikes; the boat sometimes goes NaN on the first physics step (cause open); frame cap is still 60. — [docs/performance.md](../../../../docs/performance.md)

#### G. Research reports (probable)
- Layout: `docs/research/notes/<topic>/<subtopic>.md` (four files per topic; notes with per-question Takeaway / Cited Findings), synthesis in `docs/research/<topic>.md`. Two topics, committed together in `8fc5715`. — [research_notes/](..), [reports/](../..)
- The physics report labels numbers measured / fitted / computed / assumed / inferred, includes a read-only simulator audit with code line links, states that no Unity run verified it, and carries dated "Update" blocks after follow-up runs confirmed the probe error and the sweeps. — [ILCA weather helm physics and targets.md](<../../ILCA weather helm physics and targets.md>), [sim_audit.md](<../ILCA weather helm physics and targets/sim_audit.md>)
- Follow-through is visible: `fab25d6` fixed the probe, added held-boat tests and sweeps. — [git `fab25d6`](../../../../)
- Pitfalls: audit line numbers go stale as code changes; the audit's temporary scripts were not kept. — [sim_audit.md](<../ILCA weather helm physics and targets/sim_audit.md>)

#### H. Blender hull / mesh pipeline (unverified)
- One hull edit is documented: midship widened +6 % via `Blender/_hull_widen.py` on 2026-12-01. — [CHANGELOG.md](../../../../CHANGELOG.md)
- The scripts are now in `Blender/archive/`, declared unmaintained and "will not run as-is"; `_hull_widen.py` imports `_hull_lib` from `Blender/_to_delete`, a git-ignored folder that does not exist on disk. — [archive README](../../../../Blender/archive/README.md), [_hull_widen.py](../../../../Blender/archive/_hull_widen.py)
- `Blender/ILCA7.fbx` and `Assets/Graphics/Models/ILCA7.fbx` differ (`cmp`), although Unity uses the latter. No export settings are documented; the Blender version is "TODO". — [docs/setup.md](../../../../docs/setup.md)
- Other scripts: `Blender/inspect_scene.py` (dumps objects and materials to a dict) and `Blender/fix_cap_skin.py` (skins the sailor cap to a deform bone for FBX export). I found no record of verification for either. — [inspect_scene.py](../../../../Blender/inspect_scene.py), [fix_cap_skin.py](../../../../Blender/fix_cap_skin.py)
- A mesh change affects physics: buoyancy cuts the hull mesh, and foil area, chord and quarter-chord line are measured from the meshes (a change to this moved board area 0.352 to 0.264 m²). — [CHANGELOG.md](../../../../CHANGELOG.md), [docs/architecture.md](../../../../docs/architecture.md)

### Inferences
- Suggested skill "sim-model-change": read doc, make change with switch, sync `fit_sail_wing.py` if sail law, check SimulationSettings and scene overrides, pick execution order, run affected tests, CHANGELOG + doc + CLAUDE.md, list tests not repeated. The order is my reconstruction from commit contents.
- Suggested skill "sim-add-test": the two templates in B (suite category vs standalone diagnostic).
- Suggested skill "sim-ship": the E checklist, plus a pre-commit check for home paths, files under `ResearchMaterial/`, missing `.meta`, unintended `SampleScene.unity` or `.mat` changes (`f35d79c` is a water-material settings commit; the scene appears in several feature diffs).
- Because `fit_sail_wing.py` duplicates constants by hand, a skill could include a constant comparison step; nothing in the repo automates it.
- Adding a force-applying script probably also needs a look at the helm probe taps (`HelmTapAfter*`), since they attribute moments by execution order.
- A Blender skill would first need a working, path-independent export script and a decision on which FBX is the source.

### Gaps
- Whether the two FBX files differ only in metadata or in geometry was not determined.
- How `fix_cap_skin.py` and the character import were verified is unknown.
- No recorded procedure exists for adding a new force script; item 3 in A follows from the attributes and comments only.
- The performance workflow was not re-run; whether it still works on the current code is unchecked.
- Whether Claude or the author performed the branch merges and pushes cannot be told from git.

## Q3. Do CLAUDE.md statements match the code? Mismatches

### Takeaway
The checked technical statements in CLAUDE.md match. The only mismatch found inside CLAUDE.md is its own length rule; README and docs/architecture.md have stale paths.

### Cited Findings
Matches:
- Unity 6000.6.10f1: matches. — [ProjectVersion.txt](../../../../ProjectSettings/ProjectVersion.txt)
- 0.02 s step: `Fixed Timestep: 0.02`. — [TimeManager.asset](../../../../ProjectSettings/TimeManager.asset)
- Script order BoomRig -200, SailCloth -150, BoatMassModel -100, HullBuoyancy -50, FoilForces -40, Windage -35, HullHydrodynamics -30, AddedMass 10000: all match the attributes. — [Assets/Simulation](../../../../Assets/Simulation)
- Test flags 1 to 9: match `TestCategory` (value + 1) and the `Bootstrap` comment. — [BoatTestSuite.cs](../../../../Assets/Simulation/Tests/BoatTestSuite.cs)
- Flat E / Q and Twist C / Z: match key fields. — [BoatControls.cs](../../../../Assets/Simulation/Controls/BoatControls.cs)
- SimulationSettings override and path, `Tests/TestGrade.cs`, the 100 / 75 / 4x rule, `SailWing.cs` and `fit_sail_wing.py` paths, `yaw_balance.py`: all exist and match. — [TestGrade.cs](../../../../Assets/Simulation/Tests/TestGrade.cs)
- `SampleScene` keeps Wind Gradient off: `windGradient: 0`. — [SampleScene.unity](../../../../Assets/Scenes/SampleScene.unity)
- Baselines (hydrostatics 86.6 % 57/67; sail 96.0 % 53/53, tunnel 93.8 %; hydrodynamics 97.1 % 11/11; speed 91.6 % 11/13; tack comparison 93.1 % 5/5) agree with docs/test-suite.md and CHANGELOG; speed 91.6 and hydrostatics 86.598 also appear in history files. — [docs/test-suite.md](../../../../docs/test-suite.md), [history.csv](../../../../TestResults/history.csv), [speed_history.csv](../../../../TestResults/speed_history.csv)

Mismatches or stale text:
- CLAUDE.md says to keep itself under about 45 lines; it is 51 lines (`wc -l`). — [CLAUDE.md](../../../../CLAUDE.md)
- CLAUDE.md's order list omits the test-only taps (`HelmTapAfter*` -45, -38, -33, -25, 10001); `RigWaterContact` has no attribute (default 0). An omission, not an error. — [Tests/](../../../../Assets/Simulation/Tests)
- README layout and docs/architecture.md say the water shader and material are still at the root of `Assets/`; they are in `Assets/Graphics/` (moved in `9e78e3d`). — [README.md](../../../../README.md), [docs/architecture.md](../../../../docs/architecture.md)
- docs/architecture.md calls `GerstnerWaveController` 1,097 lines; it is 1,218. — [docs/architecture.md](../../../../docs/architecture.md)
- docs/sail-model.md says `fit_sail_wing.py` "prints the tables below", but the upwind table differs slightly from today's script output (e.g. at 90 deg: doc sheet 49.5, lift 1.12; script 51.5, 1.09). The doc table is labelled as the held-boat results, so only the sentence is imprecise. — [docs/sail-model.md](../../../../docs/sail-model.md)
- `docs/report-2026-12-04.md` is a snapshot ("Nothing is committed", speed before the later drag-at-hull change) and is not in CLAUDE.md's doc list. — [report](../../../history/report-2026-12-04.md)

### Inferences
- A "refresh CLAUDE.md" step in a ship skill should include a line count and a trim into `docs/`.

### Gaps
- The 167 kg all-up mass was checked against docs and CHANGELOG, not recomputed from code or scene masses.
- Hydrodynamics, sail aerodynamics and tack comparison baselines were not each traced to a history-file row.
- Run durations and the open-issue statements (knockdowns, rounding up, wave swings) cannot be verified without Unity.

## Q4. Where are script execution orders defined?

### Takeaway
Only in C# `[DefaultExecutionOrder]` attributes; no `.meta` file sets a non-zero execution order.

### Cited Findings
- Simulation: `Mass/BoomRig.cs` -200, `Mass/SailCloth.cs` -150, `Mass/BoatMassModel.cs` -100, `Water/HullBuoyancy.cs` -50, `Water/FoilForces.cs` -40, `Mass/Windage.cs` -35, `Water/HullHydrodynamics.cs` -30, `Water/AddedMass.cs` 10000. — [Assets/Simulation](../../../../Assets/Simulation)
- Test taps: `HelmTapAfterHull` -45, `HelmTapAfterFoils` -38, `HelmTapAfterWindage` -33, `HelmTapAfterHydro` -25, `HelmTapAfterAll` 10001, each in `Assets/Simulation/Tests/`. — [Tests/](../../../../Assets/Simulation/Tests)
- A search of all `Assets/**/*.cs.meta` found no non-zero `executionOrder`. — [Assets](../../../../Assets)

### Inferences
- A new script's order can be reviewed entirely in code diffs; setting it in the Editor's Script Execution Order window would create a second, hidden source and should be avoided.

### Gaps
- Execution order inside Unity was not observed at run time.
