---
name: boat-add-test
description: Adds a graded check, a test suite category or an ungraded diagnostic probe to the ILCA 7 boat simulation. Use when asked to write or extend a test, benchmark, measurement, sweep or probe.
---

# Add a test or diagnostic

First pick the smallest form: a new check inside an existing test, a standalone diagnostic, or a new suite category.
Speed up by cutting or reusing steps, never by hiding the boat: tests are watched in real time.

## Grading (`Assets/Simulation/Tests/TestGrade.cs`)

- Check with a target and an allowed error: `TestGrade.FromError(error, limit)` (100 % on target, 75 % at the limit,
  0 % at four limits; NaN grades 0).
- Requirement without a target: `TestGrade.Met(ok)`.
- Report lines: `TestGrade.Tag(grade, within)`. History files: `TestGrade.AppendHistory(path, header, row)`, which pads
  old rows when columns are added.
- Each test class has a local `Check(...)` helper; copy the pattern from `HydroTest.cs` or `SpeedTest.cs`.
- A limit is chosen by hand and most references are the data a model was built from. Say in the report and docs
  whether a check is calibration or an independent comparison.

## A. Standalone diagnostic (ungraded)

Examples to copy: `HelmProbe.cs` with `Editor/HelmProbeMenu.cs`, and `HeldBoatTest.cs`.

1. `Assets/Simulation/Tests/<Name>.cs`, started by a `[RuntimeInitializeOnLoadMethod]` that reads and deletes
   `BuoyancyTests/run_<name>.flag` (or the menu's PlayerPrefs request).
2. `Assets/Simulation/Tests/Editor/<Name>Menu.cs` under `Tools/Boat/Tests/`, with "(diagnostic)" in the label.
3. Save every setting the run touches and restore it, including wind, Wind Gradient, sheet, Flat, Twist, hike,
   centreboard and controls. Force the settings the result depends on instead of taking the scene's, and write them in
   the report header.
4. Write `BuoyancyTests/<name>_report.txt` and `<name>.csv`.
5. Add a section to `docs/test-suite.md` marked as ungraded, with how to start it and how long it took.

## B. New suite category (`BoatTestSuite.cs`)

1. Add to `enum TestCategory`. The flag number is the enum value + 1.
2. Write an `IEnumerator` like `Hydrostatics()`, give it an environment, and start it from `RunSuite`.
3. Save what it changes in the `_orig*` fields and put it back in `Restore()`.
4. Report and history output; add columns to `suite_history.csv` only through `AppendHistory`.
5. Menu item in `Tests/Editor/BoatTestSuiteMenu.cs`.
6. Update the flag comment in `Bootstrap()`, `docs/test-suite.md`, the flag list in `CLAUDE.md` and the table in the
   `boat-tests` skill.

## Check the test itself

- Let Unity create the `.meta` files and keep them with the scripts.
- Run it twice if cases can influence each other (an earlier sail test depended on case order; the fix was resetting
  with `BoomRig.ResetState` / `SailCloth.ResetShape` before each steady case).
- Confirm the settings were restored and `SampleScene` was not saved: `git status`.
- Record with `boat-record-change`.
