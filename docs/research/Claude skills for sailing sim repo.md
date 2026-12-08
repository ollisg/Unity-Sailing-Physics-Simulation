# Package four proven workflows as skills

Create four project skills in `.claude/skills/`: **`boat-tests`** (run, check and compare tests and probes), **`boat-model-change`** (change or investigate a physics model), **`boat-add-test`** (add a graded check or diagnostic) and **`boat-record-change`** (changelog, docs, `CLAUDE.md`, commit). Each covers a procedure that tracked outputs or git history show working more than once. Performance profiling, the research-report routine, the sailing probe and the Blender pipeline do not get skills yet, because they ran once, have not run on current code, or cannot run from the repository. `CLAUDE.md` should keep the facts and safety rules every session needs, route to the skills in one line, and require that new skills record only steps that were actually run, after the author agrees. The repository has no `.claude/` folder today, so this is a clean start. Nothing here comes from a new Unity run: the evidence is code, outputs, logs and git read on 2026-12-05, plus runs of the two Python scripts, and the on-screen steps Claude uses to operate Unity are not yet recorded anywhere.

## Four skills cover the proven work

A project skill is a folder holding a `SKILL.md`, committed with the repository and discovered from the starting directory up to the repository root ([Skills docs](https://code.claude.com/docs/en/skills)). Claude Code treats every frontmatter field as optional, but the open specification requires `name` and `description`, with a lowercase hyphenated name matching the folder and a description of at most 1,024 characters ([Agent Skills specification](https://agentskills.io/specification)). **Write to the stricter rules**, put what the skill does and the words the author would type into a third-person description, and keep each body well under the 500-line ceiling, with detail in files linked one level deep ([Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)). A shared `boat-` prefix keeps the set recognisable and avoids reserved names such as `ship` ([Skills docs](https://code.claude.com/docs/en/skills)).

| Workflow | Evidence | Decision |
|---|---|---|
| Test suite categories 1 to 6 and 9 | Tracked reports and history rows ([suite history](../../TestResults/suite_history.csv), [speed history](../../TestResults/speed_history.csv)) | `boat-tests` |
| Tack test (7), speed variants (8) | Ran 2026-12-04, before later changes ([tack report](../../TestResults/tack_report.txt), [variants](../../TestResults/speed_variants.txt)) | `boat-tests`, marked "not rerun" |
| Helm probe runs 1 and 3, held-boat forces | Tracked outputs from 2026-12-04 ([helm](../../TestResults/helm_report.txt), [sweeps](../../TestResults/helm3_report.txt), [held boat](../../TestResults/captive_report.txt)) | `boat-tests`, probes reference file |
| Change or investigate a model | Repeated across many commits with the same file set ([CHANGELOG](../../CHANGELOG.md)) | `boat-model-change` |
| Add a test or diagnostic | Repeated; two clear templates ([HelmProbe](../../Assets/Simulation/Tests/HelmProbe.cs), [HeldBoatTest](../../Assets/Simulation/Tests/HeldBoatTest.cs)) | `boat-add-test` |
| Offline Python analysis | Both scripts ran cleanly on 2026-12-05 ([fit](../../tools/fit_sail_wing.py), [yaw balance](../../tools/yaw_balance.py)) | Reference file in `boat-model-change` |
| Record and commit | All recent commits | `boat-record-change` |
| Performance profiling | One full pass, documented ([performance](../../docs/performance.md)) | Leave in `docs/`; skill after a second success |
| Research reports | Two topics, one commit ([reports](.)) | No project skill yet |
| Sailing probe, capsize drill, helm variants (run 2) | Not shown to work on current code | Mention as unconfirmed only |
| Blender hull pipeline | Archived scripts that will not run as they are ([archive notes](../../Blender/archive/README.md)) | No skill |

Four is deliberately few. Overlapping or vague descriptions make Claude load the wrong skill or miss one ([Features overview](https://code.claude.com/docs/en/features-overview)), so probes sit inside the test skill instead of competing with it. All four should stay model-invocable and carry no `allowed-tools`: a committed skill's tool grants apply even in a non-interactive run in a folder that was never trusted ([Skills docs](https://code.claude.com/docs/en/skills)). The documentation notes that task skills with side effects are often set to manual invocation ([Skills docs](https://code.claude.com/docs/en/skills)). That is the alternative for `boat-tests`, which takes over the screen and overwrites tracked files, but it would also hide the procedure from Claude exactly when a model change needs verifying. Announcing the run before taking control solves the problem better.

The following frontmatter is ready to use.

```yaml
# .claude/skills/boat-tests/SKILL.md
---
name: boat-tests
description: Runs and checks the boat simulation's Unity tests and probes in the visible Editor and compares grades with the baseline. Use when asked to run tests, the suite, hydrostatics, sail aero, hydrodynamics, speed or tack tests, the helm probe or held-boat forces, or to compare results with the baseline.
---

# .claude/skills/boat-model-change/SKILL.md
---
name: boat-model-change
description: Guides changes to and investigations of the ILCA 7 physics models and benchmarks. Use when changing sail, hull, foil, mass, wind or water physics, refitting the sail wing, correcting reference data, or explaining a gap between the simulation and a benchmark.
---

# .claude/skills/boat-add-test/SKILL.md
---
name: boat-add-test
description: Adds a graded check, a test suite category or an ungraded diagnostic probe to the boat simulation. Use when asked to write a new test, benchmark, measurement, sweep or probe.
---

# .claude/skills/boat-record-change/SKILL.md
---
name: boat-record-change
description: Records finished work in the changelog, docs and CLAUDE.md and prepares a safe commit for this public repository. Use when wrapping up a modelling or benchmark change, updating documentation, or when asked to commit, branch, merge or push.
---
```

## The test skill has to guard against silent traps

`boat-tests` earns its place because the mistakes it prevents do not announce themselves. Its `SKILL.md` should open with a preflight: tell the author a watched run is starting, check `git status`, list `TestResults/*.flag`, confirm `SampleScene` is open, and leave the [settings asset](../../Assets/Resources/SimulationSettings.asset) at wing sail and Plane buoyancy, since it overrides the components at Play. **A leftover `hydro_waves_only.flag` makes every later hydrodynamics run, including Run All, skip the calm-water checks**, and git hides the file ([HydroTest](../../Assets/Simulation/Tests/HydroTest.cs), [.gitignore](../../.gitignore)). The report does note the skip.

Wind Gradient is the second trap. The committed scene has it off while baselines use it on ([SampleScene](../../Assets/Scenes/SampleScene.unity), [CLAUDE.md](../../CLAUDE.md)). **Tick it before speed (6), tack (7), speed variants (8), the helm probe and the sailing probe**, which take the scene's value; untick it afterwards without saving. Sail aerodynamics, tack comparison and held-boat forces set it themselves ([SpeedTest](../../Assets/Simulation/Tests/SpeedTest.cs), [TackTest](../../Assets/Simulation/Tests/TackTest.cs), [HeldBoatTest](../../Assets/Simulation/Tests/HeldBoatTest.cs)). Speed variants force it off for their uniform-wind cases. `CLAUDE.md` currently names only the speed and helm tests.

The skill then starts a run from `Tools > Boat > Tests`, or writes the number to `TestResults/run_suite.flag` and presses Play from edit mode, because the flag is read when the scene loads ([BoatTestSuite](../../Assets/Simulation/Tests/BoatTestSuite.cs)). Durations below come from the local Editor log and committed reports and set expectations for waiting.

| Flag | Category | Typical duration | Main report in `TestResults/` |
|---|---|---|---|
| 1 | All (2, 3 and 5) | 331 s | `suite_report.txt` |
| 2 | Hydrostatics | 141 to 144 s | `report.txt` |
| 3 | Sail aerodynamics | 137 s | `sail_wind_report.txt` |
| 4 | Both buoyancy modes | 158 s | `mode_comparison.csv` |
| 5 | Hydrodynamics | 129 s | `hydro_report.txt` |
| 6 | Speed | 195 to 200 s | `speed_report.txt` |
| 7 | Tack (ungraded) | 273 to 296 s | `tack_report.txt` |
| 8 | Speed variants (ungraded) | 527 s | `speed_variants.txt` |
| 9 | Tack comparison | 121 s | `tack_paper_report.txt` |

A run has no exit code, and Play stays on when it ends. **Treat it as finished when `suite_report.txt` carries a header newer than the start and the right category**, and the on-screen test banner is gone; for probes, check the matching report. If the log is needed, the skill must say to search `Logs/Editor.log` with an anchored pattern such as `grep -nE "^BOAT TEST SUITE"` and never print it, because the file contains a line matching an access token. Grades fall linearly with error: 100 % on target, 75 % at the limit and 0 % at four limits ([TestGrade](../../Assets/Simulation/Tests/TestGrade.cs)). Compare grades and measured values, since timestamps alone make every report differ in `git diff`. Speed and tack-comparison grades are not stored in `suite_history.csv`, whose rows for those runs hold only time and environment. Category 4 overwrites `report.txt` and `scorecard.csv` and adds two rows to `history.csv`. Hydrostatics and tunnel grades compare only from 2026-12-03 19:04 onward ([test-suite doc](../../docs/test-suite.md)).

A `references/probes.md` file should hold the rest. The helm probe reads `run_helm.flag` (`3` for assumption sweeps, `2` for slow-boat variants, anything else for the base run) and takes about 5, 2.5 and 7 minutes for runs 1, 2 and 3; held-boat forces reads `run_captive.flag` and takes about 2.5 minutes ([test-suite doc](../../docs/test-suite.md)). Keep only one flag file in place, and choose probe menu items from edit mode: the code indicates that several flags would start together and that a probe chosen during Play waits for the next one, though neither was tried. The sailing probe's last recorded run predates the 2026-12-04 physics changes. Its code restores the gradient, wing switch, flat-sea flag and controls but not wind or hike, contrary to the documentation, and its output names omit the sheet angle ([SailingProbe](../../Assets/Simulation/Tests/SailingProbe.cs)). The skill should link to [test-suite.md](../../docs/test-suite.md) for case definitions and read baselines from `CLAUDE.md`, not copy them.

One part cannot be written from evidence yet. The repository records menu paths and flags, but not **how Claude brings Unity forward, waits for compilation, presses Play and stops it**. Perform one short watched run, such as category 9, and record exactly what worked.

## The other three skills turn repeated commits into checklists

`boat-model-change` should start by reading the matching document among [architecture](../../docs/architecture.md), [sail model](../../docs/sail-model.md), [hydrodynamics](../../docs/hydrodynamics.md) and the test suite, and by stating what is measured, fitted or assumed. It should put new behaviour behind a switch or neutral default where practical, then check two override layers: **values saved in the scene beat new code defaults**, and the settings asset overrides the sail model and buoyancy mode and grid counts at Play ([CHANGELOG](../../CHANGELOG.md), [SimulationSettings](../../Assets/Simulation/Utility/SimulationSettings.cs)). A new force script needs a `[DefaultExecutionOrder]` attribute that keeps [AddedMass](../../Assets/Simulation/Water/AddedMass.cs) last; no `.meta` file sets an order, so it should stay that way. The helm probe's timing taps deserve a look too, since they attribute moments by order. That force-script step is inferred from attributes and comments, because no procedure for it is recorded.

The same skill needs the sail-law loop. [SailWing.cs](../../Assets/Simulation/Air/SailWing.cs) and `fit_sail_wing.py` change together, and their constants are matched by hand. After a change, **run sail aerodynamics first, then the script**, because it compares against the benchmark CSV that the Unity test writes. On 2026-12-05 it matched **22 of 22 tunnel points, largest difference 0.007**, and its `--refit` option reproduced the constants in use without writing files ([script](../../tools/fit_sail_wing.py)). Run both scripts with `python3 -B` to avoid an unignored `__pycache__`; they need only the standard library. The yaw balance depends on the helm probe's case names and columns, its first part checks arithmetic rather than physics, and its tunnel part needs an untracked file and skips without it ([yaw_balance](../../tools/yaw_balance.py)). A short section on investigations should require one assumption at a time, "nothing changed in the model" when true, and an explicit note when a setting was chosen after seeing a result. The history justifies the caution: the project has caught a wrong-signed probe controller, a wrong centre of mass in the helm probe and reference points read off the wrong curve ([CHANGELOG](../../CHANGELOG.md)).

`boat-add-test` should offer exactly two templates. A graded suite category extends `TestCategory`, wires environment, report and history into [BoatTestSuite](../../Assets/Simulation/Tests/BoatTestSuite.cs), saves and restores every setting it touches, and adds a menu item; its flag number is the enum value plus one. A standalone diagnostic adds a script, an editor menu script, both `.meta` files, a `run_x.flag` hook, CSV and text outputs, and a section in the test-suite document marked as ungraded. Checks with a target use `TestGrade.FromError`, requirements use `TestGrade.Met`, and history goes through `AppendHistory`, which pads old rows when columns grow ([TestGrade](../../Assets/Simulation/Tests/TestGrade.cs)). The skill should remind Claude that a good grade on data used to build the model is calibration.

`boat-record-change` is the shared ending, so the other skills should point to it. It adds a dated changelog entry with the change, its switch, before and after numbers, the status of each value and **the tests that were not repeated**; updates the matching document and any stale `CLAUDE.md` line; and keeps outputs with the code that produced them. It commits or pushes only on request. Recent history uses an imperative summary on a descriptive topic branch, fast-forwarded into `main`. Before staging, check for unintended scene or material changes, missing `.meta` files, anything from `ResearchMaterial/`, tokens, personal data and home-directory paths. Some archived Blender scripts already hard-code a local path ([archive notes](../../Blender/archive/README.md)), which shows the check is needed.

## CLAUDE.md keeps the rules and routes the procedures

Official guidance puts facts needed every session in `CLAUDE.md` and multi-step procedures in skills, with a target under 200 lines ([Memory docs](https://code.claude.com/docs/en/memory)). Model-invocable skill descriptions already load in every session ([Features overview](https://code.claude.com/docs/en/features-overview)), so a catalogue in `CLAUDE.md` would only go stale. In the Testing section, **replace the how-to-start, output and grading bullets** with the lines below; keep the baselines, calibration warning and open issues. Then add the Skills section. No official wording exists for self-authored skills, so this text is a proposal built on the documented practice of capturing a workflow after it succeeds and revising it from observed failures ([Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)).

```markdown
## Testing
- Always run tests in the foreground: Unity in front where the author can watch (full-screen control; no background,
  headless or batch runs). Use the `boat-tests` skill to start, check and compare runs.
- Do not edit files under `Assets/` while in Play. `Logs/Editor.log` holds an access token: search it with anchored
  patterns, never print it.
- Baselines use Wind Gradient on. Speed (6), tack (7), speed variants (8) and the helm and sailing probes take the
  scene's setting: tick it on WeatherControl for the run, do not save the scene, untick it after.

## Skills
- Facts and rules for every session stay here; procedures live in `.claude/skills/`. Use the matching skill before
  running tests, changing a model, adding a test, or recording and committing work.
- If a skill step fails or proves wrong, fix the skill in the same change and mention it in the reply.
- When a multi-step procedure that is likely to recur has been confirmed to work (by its output or by the author),
  propose a new skill or an addition to an existing one. Write it after the author agrees.
- Record only steps that were run, with the date and the pitfalls met; label anything untried. Prefer extending a skill.
- One source of truth: link to `docs/` and this file for baselines, versions and open issues instead of copying them.
- Format: folder name equals `name`; third-person `description` saying what and when; short `SKILL.md`, detail in files
  it links directly. Add no `allowed-tools` or hooks without asking.
- Public repo: relative paths only; no tokens, personal data, home-directory paths or third-party material.
```

The file is already **51 lines against its own limit of about 45** ([CLAUDE.md](../../CLAUDE.md)), and this edit will not shrink it enough by itself. Shorten each open issue to its headline with a pointer to the test-suite document, which keeps the warning in every session and moves the numbers to one place.

Text instructions guide but do not enforce; a rule that must hold every time belongs in a hook or permission rule ([Features overview](https://code.claude.com/docs/en/features-overview)). The token and public-repository rules are the plausible candidates if either is ever broken. Alongside the skills, add `.claude/settings.local.json`, `CLAUDE.local.md`, `.claude/worktrees/`, `.claude/agent-memory-local/` and `__pycache__/` to `.gitignore`, while keeping the rest of `.claude/` trackable ([.claude directory](https://code.claude.com/docs/en/claude-directory), [Worktrees](https://code.claude.com/docs/en/worktrees)). Validate with `claude plugin validate .claude/skills`, and run `/doctor prompt-audit` periodically to catch stale commands and contradictions, where the installed version supports them ([Skills docs](https://code.claude.com/docs/en/skills), [Memory docs](https://code.claude.com/docs/en/memory)).

## Cleanup and one watched run should come first

Skills that link to documents inherit their errors. The [README](../../README.md) and [architecture document](../../docs/architecture.md) still place the water shader and material at the root of `Assets/`, though they now live in `Assets/Graphics/`. The sailing-probe restore statement in [test-suite.md](../../docs/test-suite.md) disagrees with the code. The [suite report footer](../../Assets/Simulation/Tests/BoatTestSuite.cs) gives a wrong menu path for the capsize drill, and the [drill's comment](../../Assets/Simulation/Tests/CapsizeDrill.cs) names the wrong output file. The [sail-model document](../../docs/sail-model.md) says the fit script prints its tables, but the upwind values differ slightly from current output.

A larger caveat concerns the numbers themselves. The hydrostatics, sail aerodynamics and hydrodynamics baselines come from the **11:56 run on 2026-12-04, and physics scripts changed in later commits** ([suite history](../../TestResults/suite_history.csv), [CHANGELOG](../../CHANGELOG.md)). Some of those changes keep earlier behaviour by default, but only a new Run All can show whether the baselines still hold on current code. That run is also the natural first trial of `boat-tests`.

Build in that order: `boat-tests` and the `CLAUDE.md` edit first, then `boat-record-change`, then the model and test-writing skills when the next such task arrives. For each, give a fresh session about three realistic requests, watch what it loads and where it stumbles, and revise from that ([Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)).

## Conclusion

The repository does not lack documentation. It lacks a way to bring the right warning forward at the moment of action: the unticked gradient box, the invisible leftover flag, the stale benchmark CSV and the log that must not be printed. Skills are worth their upkeep here mainly as preflight and completion checks, with the physics explanations left in `docs/`.

"Confirmed to work" also has a shelf life in a simulator that changes daily. Recording the run date beside each procedure, and demoting a step to untried when the code under it changes, applies to skills the same honesty the project already applies to calibration and validation. The open questions are practical ones that the first watched run can answer: the exact Editor interaction, whether current baselines reproduce and how much they vary between identical runs.
