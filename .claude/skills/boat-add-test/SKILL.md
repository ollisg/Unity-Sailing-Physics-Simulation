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
- **Say which kind each check is** (author's split, 2026-12-17; `TestGrade.Book`, `docs/evidence-ledger.md`):
  **assertive** (the answer is known from a spec, a symmetry or two ways of computing one thing; pass or fail, tight
  tolerance, `Book.Assert(ok)`) or **derivative** (the answer comes from data through the model; graded;
  `Book.Derive(grade, ok, note)`). A derivative check carries a note of what we did with its data: `TestGrade.Untouched`
  (limit fixed before the first run), `Iterated`, `Tuned` or `Replays`; fitting is a note, not a category. Put the kind in the
  report line, keep the tallies apart, never average them. Do not test what cannot fail (displaced volume = mass / density).
  A check marked untouched that is later used to tune the model becomes iterated: record the date. A cross-model reference is
  a remark and may lower the weight.

## A. Standalone diagnostic (ungraded)

Examples to copy: `HelmProbe.cs` with `Editor/HelmProbeMenu.cs`, and `HeldBoatTest.cs`.

1. `Assets/Simulation/Tests/<Name>.cs`, started by a `[RuntimeInitializeOnLoadMethod]` that reads and deletes
   `TestResults/run_<name>.flag` (or the menu's PlayerPrefs request).
2. `Assets/Simulation/Tests/Editor/<Name>Menu.cs` under `Tools/Boat/Tests/`, with "(diagnostic)" in the label.
3. A test that sails the boat uses `Controls/AutoSailor.cs` (steering, hiking, depowering) with its default gains,
   not a new copy of a controller. Physical constants and knots come from `Utility/Physical.cs`, folders from
   `Utility/ProjectPaths.cs` (`Results`, `Reference`). Test code is in the `Sailing.Tests` assembly: the simulation
   cannot call it, so anything the simulation needs at run time goes in `Diagnostics/` or `Utility/`.
4. Save every setting the run touches and restore it, including wind, sheet, Flat, Twist, hike,
   centreboard and controls. Force the settings the result depends on instead of taking the scene's, and write them in
   the report header.
5. Write `TestResults/<name>_report.txt` and `<name>.csv`.
6. Add a row to the diagnostics table in `docs/test-suite.md`, with how to start it and how long it took; dated
   results go in `docs/results-log.md`.
7. If it belongs in the start menu (2026-12-11): a `BoatTest` value in `Boat/BoatSettings.cs` (keep the numbers:
   assets store them), its entry in `BoatCatalog.Info` (`Menu/`) calling a public static `Launch(...)` (as
   `DsyhsTowTest.Launch`), and the value in the Tests list of each boat's asset in `Assets/Resources/Boats/`
   (`docs/boats.md`). A test that sits in the scene and starts in its own `Start` must also be listed in
   `StartMenu.SceneTestAsked`, or the menu opens over it.

## B. New suite category (`BoatTestSuite.cs`)

1. Add to `enum TestCategory`. The flag number is the enum value + 1.
2. Write an `IEnumerator` like `Hydrostatics()`, give it an environment, and start it from `RunSuite`.
3. Save what it changes in the `_orig*` fields and put it back in `Restore()`.
4. Report and history output; add columns to `suite_history.csv` only through `AppendHistory`.
5. Menu item in `Tests/Editor/BoatTestSuiteMenu.cs`; for the start menu a `BoatTest` value and its `BoatCatalog.Info`
   entry (as step A7), added to `Assets/Resources/Boats/ILCA 7.asset`'s Tests.
6. Update the flag comment in `Bootstrap()`, `docs/test-suite.md`, the flag list in `CLAUDE.md` and the table in the
   `boat-tests` skill.

## C. Another filmed tack

As done for London 2012 (2026-12-22 and 23; `TackTest` video mode, `docs/results-log.md`). Fix every assumption before the first run and report the differences as they are.

1. Fit the camera to hull and mast directions in several stills. Read the times from stills 0.2 to 0.25 s apart.
2. Speed: the hull's motion over the foam of its own wake, less the foam's drift (found from the short waves, whose speed follows from their length). Pitfall: with the drift only guessed the lowest speed read 0.8 kn high.
3. Waves: fit deep-water waves to stills laid on each other by the foam; test on stills left out and with time reversed. Keep only wavelengths that beat the reversed run. Put them in a class like `TackVideoWaves` and hold them.
4. End with about four telling numbers and their accuracy (`SummaryRow`), those the film measures well; draw the margins at random to see which.
5. A moored mark in the picture is the best reference there is (second film, 2026-12-23, `GybeVideoTest`): it gives the path and the speed over the ground, and the foam's own drift. Several cameras: one `TackVideoView.Take` each in a `Scene`, with the time of the cut.
   Copy what the sailor does (heading, sheet, crossing) and compare what the boat does (speed, path, when the sail crosses). Pitfall: the ends of a curve fitted through the path give useless speeds.
6. No stills or film in git. The film itself goes into `ResearchMaterial/videos/` by the author.

## Check the test itself

- Let Unity create the `.meta` files and keep them with the scripts.
- Run it twice if cases can influence each other (an earlier sail test depended on case order; the fix was resetting
  with `BoomRig.ResetState` / `SailCloth.ResetShape` before each steady case).
- A second hull built at run time (`DsyhsTowTest`, 2026-12-10): set `HullBuoyancy.flatWater` as well as the sea's
  `forceFlatSea` (without it the hull still read the waves), and hold yaw and sway stiffly when towing (a bare hull is
  unstable in yaw; with a weak hold it turned across the flow and stalled).
- A hull held at a set heel or leeway (`DsyhsTowTest` with keel and rudder, 2026-12-11): a spring alone let the hull's
  own turning moment add 0.1 to 0.5° to the leeway (a quarter of one side-force gap); hold with an integral term and
  write the angle reached next to the angle asked for. Read the forces from the holds, as a tank reads its guides.
- Confirm the settings were restored and `SampleScene` was not saved: `git status`.
- Record with `boat-record-change`.
