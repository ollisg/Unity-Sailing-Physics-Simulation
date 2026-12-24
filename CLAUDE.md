# AI context

ILCA 7 dinghy sailing physics simulation. Unity 6000.6.10f1, URP, macOS.
Docs: `docs/design-principles.md` (the aims: general physics before a Laser match), `physics-overview.md` (every model with its basis), `architecture.md` (folders, assemblies, script order), `evidence-ledger.md` (what each check proves, per boat; the patch list),
`hydrodynamics.md`, `sail-model.md`, `seabed.md`, `gpu-flow.md` (experiment: water solver on the GPU, not in the sim), `test-suite.md` (how tests work), `results-log.md` (dated findings),
`open-questions.md`, `openfoam-method.md` (offline CFD runs, budget, correction idea); `CHANGELOG.md`.

## Layout
- Code in `Assets/Simulation/`: `Boat/` (mass, `BoatSettings`), `Air/` (sail, boom, cloth, wind drag), `Water/` (hull, foils, added
  mass), `Environment/` (wind, sea), `Visuals/` (spray, wake, gulls: picture only, put on a hull by `HullVisuals`), `Controls/` (keys, `AutoSailor`), `Levels/` (courses, races), `Menu/` (start menu),
  `Diagnostics/` (taps, Rigidbody check), `Tests/`. Assemblies: `Sailing.Simulation`, `Sailing.Tests`, `Sailing.Menu`
  (uses both), `Sailing.Editor` (asmrefs pull in `Graphics/Character`, `Graphics/Sky` and every `Editor/` folder).
  The simulation cannot call test code.
- Play opens the start menu (`Menu/`; author's goal 2026-12-11: pick a boat, then races, free sail or tests). Boats are
  `BoatSettings` assets with prefabs in `Assets/Resources/Boats/` (`docs/boats.md`; the author wants to mod them): ILCA 7
  (the scene's `ILCA7` is its prefab's instance), Delft Sysser 1 (full size, a picture, towed only) and
  SMS (the sailing Delft Sysser 1, built by `DelftYachtBuilder`, look and rig by `SmsModel`; assumed masses and rig, one
  square-topped sail, rudder deeper than the series'; keep its cloth grid coarse; ungraded stability, speed and turning
  tests, by-hand check `-hand yes`; reference polar `tools/sysser_vpp.py`, Delft tank forces + ORC sail method, not the
  sim's models: the sim makes 97 to 101 % of it at the reference's heel, 2026-12-16, `docs/boats.md`). The towed hull is a
  test hull, listed after T. The menu builds the other sailing boats when it opens. Esc pauses; Back to
  start menu reloads the scene. Flags and `Tools > Boat > Tests` skip the menu; `Tools > Boat > Start Menu` turns it off.
- Shared constants (densities, viscosity, gravity, knot): `Utility/Physical.cs`. Folders: `Utility/ProjectPaths.cs`.
- The water sees `PhysicsHull` (`Graphics/Models/ILCA7simplifiedhull.fbx`, ~600 triangles, invisible); `Hull1` is the
  picture and the mass shell. Switch: Tools > Boat > Physics Hull. The bow is the boat object's +z.
- `TestResults/` (outputs, `run_*.flag`; `archive/` one-off runs), `ReferenceData/` (CSV with sources), `tools/` (Python).

## Physics
- Aim (author, 2026-12-08): physics that extrapolates to boats with no tank data; Laser data test it, not feed it.
  Hull forces per face of a simple mesh, one velocity per face, no motion-split formulas. Keep fitted models as switches.
- One boat Rigidbody, 0.02 s step. Script order (attributes only): BoomRig -200, SailCloth -150, BoatMassModel -100,
  HullBuoyancy -50, BoatIdentity -45 (Awake only), FoilForces -40, Windage -35, HullHydrodynamics -30, HullFaceForces -28, SeabedContact -20,
  RigWaterContact 0, MenuBoatHold 9000 (start menu only), AddedMass 10000 (last). Seabed -300.
- Hull Force Table (BoatSettings, tick Use Hull Force Table; `Resources/HullTables`): a boat's own forces from OpenFOAM and
  the tank in place of theory. Delft: drag, lift, pitch against speed. ILCA: upright drag set so the tow meets the tank (a
  calibration; 2026-12-22, tow again if mesh, mass or friction changes); heel and leeway side force, drag and yaw from OpenFOAM (`ILCA7_hull_cfd.csv`, on; `openfoam-method.md` §5c) or the
  GPU solver matrix (`ILCA7_hull_gpu.csv`, the switch: tried and set back 2026-12-15 by the author, `gpu-flow.md`). Both unchecked.
- Hull Model (SimulationSettings): General (default since 2026-12-08, author's choice: from the mesh and thin-ship
  theory, any hull; bow up 1° early at 5 to 7 kn; `hydrodynamics.md` §7) or Tank (Laser tank data, kept for comparison).
- All-up 167 kg (80 kg sailor, 5 kg clothing). Depowering: sheet, Flat (E / Q), Twist (C / Z). Windage is modelled.
- Hand steering keeps the rudder within its blade's stall (first lift peak) for the flow it meets (`FoilForces.RudderStallRange`,
  10° always allowed); tests set the rudder themselves.
- The sail luffs between 10° and 0° of attack (chosen) and refills with a 0.3 s time constant (assumed).
- `Assets/Resources/SimulationSettings.asset` (wing/cloth sail, buoyancy mode) overrides the components at Play.
- Seabed (2026-12-09, `seabed.md`): a Terrain read as depth; the boat can ground, shallow water is tinted, the waves'
  significant height is held to 0.6 × the depth (2026-12-22; no shoaling or refraction, removed 2026-12-09). The scene has open water only (sample island removed 2026-12-23); the test suite switches the Seabed off.
- The sail has one wind over its height (gradient removed 2026-12-05, author's choice); hull, mast and sailor meet the slower wind of their own height since 2026-12-23 (author's choice; Windage > Wind Slows Near Water, log profile). Shown in knots
  (`[Knots]`, HUD), stored and used in m/s. Benchmarks are mostly in knots. Gusts and shifts (2026-12-16, chosen sizes,
  in time only): free sail, G; `BoatControls.gusts` raises `WeatherController.gustLevel`, so tests and races have none.
- `Air/SailWing.cs` and `tools/fit_sail_wing.py` hold the same force law: change both. The force is on the 8.35 m² cloth
  area (Simulation Settings > Sail Area, since 2026-12-10); the tunnel-fitted plate keeps its 7.06 m² newtons.
- Tests sail with one `Controls/AutoSailor` (2026-12-08; was five drifting copies). Its gains are chosen; the tack grade
  moves about 30 points with them, so it grades the test sailor too. Stiff hiking (chosen) before the tack and in the helm probe.

## Skills
- Procedures live in `.claude/skills/`: use `boat-tests` (run and compare), `boat-model-change` (change or investigate
  physics), `boat-add-test` (new check or probe), `boat-add-boat` (add, copy or change a boat), `boat-check-visuals` (wake and spray in Play), `boat-record-change`
  (changelog, docs, commit) before such work.
- When a multi-step task that is likely to recur has been confirmed to work (by its output or by the author), add it
  to a skill in the same change, or create `.claude/skills/<name>/SKILL.md`, and say so in the reply. Do not write
  skills for one-offs or unconfirmed work.
- Record only steps that were run, with the date and the pitfalls met; label anything untried. If a skill step fails or
  proves wrong, fix the skill.
- Skill format: folder name = `name`; `description` in third person saying what it does and when to use it; short body,
  detail in `references/`; link to `docs/` and this file instead of copying numbers. No `allowed-tools` or hooks without
  asking. Public repo: relative paths only, nothing personal, no tokens.

## Testing
- Ask for every permission a task needs at its start, in one go: Unity (and Unity Hub) access and full-screen control
  before the first run, so the author is not interrupted mid-task (author's preference, 2026-12-07).
- Full-screen computer control is needed only for tests run in the visible Unity Editor (it only advances while in front). Shell commands, file work
  and doc edits need no full-screen takeover (author, 2026-12-19).
- Run tests headless (author's rule since 2026-12-14): build the player in Unity (`Tools > Boat > Tests > Build
  Headless Player`, again after any change under `Assets/`), then `tools/run_headless.sh` (`docs/test-suite.md`). Use the
  visible Editor only when the author wants to watch, and for probes and hand sailing, which headless does not cover.
- Start tests only through the start menu (boat > Tests), `Tools > Boat > Tests`, or a number in `TestResults/run_suite.flag` and Play:
  1 all, 2 hydrostatics, 3 sail aero, 4 both buoyancy modes, 5 hydrodynamics, 6 speed, 7 tack, 8 speed variants
  (7 and 8 ungraded), 9 tack comparison with an ILCA 7 study, 10 a filmed tack and 11 a filmed leeward mark gybe (London 2012, ungraded, visible Editor for the picture), 12 speeds against GPS of ILCA 7 fleets (ungraded). Probes and held-boat forces have their own menu items. (The graded Delft series tow was removed 2026-12-19: the sim does not take general hulls.)
- Do not edit files under `Assets/` while in Play. `Logs/Editor.log` holds an access token: do not print it.
- Baseline, 2026-12-22 headless, **every derivative check within 5 % of its reference, or 1° when it is in degrees** (the author's rules, 2026-12-17 and 2026-12-22, both set after runs; `TestGrade.DerivativeLimit`, `DerivativeLimitDegrees`,
  `docs/evidence-ledger.md`; zero-crossing references read as that file says). **Assertive** (a spec, a symmetry): 100 % in every test. **Derivative**
  (data through the model; bracket = the old hand-set limits): hydrostatics 91.9 % (48/49, tuned) [90.9], sail aero 89.3 % (27/29, tuned) [90.6],
  hydrodynamics 85.7 % (1/2: tow 0.5 %, trim 1.05°, tuned) [49.9], speed 89.8 % (9/9: iterated 8/8, untouched 1/1 = 15 kn downwind −4.9 % against Day's calculation) [88.0], tack comparison 81.5 % (5/6; 57.6 %, 3/7 before Clark's regrade 2026-12-22: his settling time within his own ±2.18 s, the one exception to 5 %; the turn alone ungraded; since 2026-12-18 the test sailor points the bow at 40°, ducks in the turn and foots 20°: entry, exit, mean speed and helm within; recovery out) [81.5],
  SMS appended tow 66.7 % (3/7; 40.1 % before the two heeled side force corrections, on for the SMS only since 2026-12-22) [80.5]. **13 weak references are shown, not graded, since 2026-12-22** (`TestGrade.Shown`; 83.8, 88.5, 81.0 and 71.7 % before it, same physics). Grades before and after any of these rules are not comparable (1° alone: hydrostatics +2.4, hydrodynamics +37, tack +11 points).
- Only derivative checks marked untouched are validation; the others (tuned to, iterated against) are calibration, so do not
  call them that. Assertive checks (a spec, a symmetry) say nothing about the physics. The General hull model on four other Delft hulls (2026-12-17, test since removed): bow up 1.7 to 2.1° too early on three hulls,
  force +14 to +51 % at the hump on deep hulls (`results-log.md`).
- Hull shape is fitted to every hydrostatics check (`Blender/archive/hull_lines_2026-12-07b/`), to the old limits (the 5 % rule now
  misses 1 of 49, Cm). Sailor Reaction (`BoatMassModel`, off): with it on the tack comparison falls (more sideways slide).

## Open (detail: `docs/open-questions.md`)
- SMS: no crew weight or reefing (`docs/open-questions.md`). A force ceiling or size meant for the dinghy can cut or
  starve a bigger boat (found with `SailCloth.maxBoatForce` and `Windage`'s mast sizes, 2026-12-16).
- General hull model, accepted limit (2026-12-17, `docs/hydrodynamics.md`): thin-ship theory on dinghy beams gives about 1.7 times the tank's
  pitch moment (bow up 1.7 to 2.1° too early on three Delft hulls) and +14 to +51 % hump drag; both boats take their hull forces from tables.
- **Top problem: too fast upwind (+3 to +8 % against Day) and into a tack (2.78 against 2.43 m/s)** since the slower wind near the water became the default (2026-12-23, author's choice: real physics). It mended the slow recovery after a tack (7.8 s, measured 7.6).
  Current grades (Editor, 2026-12-23): speed 80.4 %, 6/9; tack comparison 84.9 %, 5/6. The baseline above is from before it.
- Tack tests end with about four telling numbers and plain accuracy per cent, chosen per test by what the source measures well (author, 2026-12-23): do the same for another film. Thesis results are gathered in `ResearchMaterial/Lopulliset-testitulokset-*` (private; keep them).
- GPS test (`SpeedTest.gps`, 2026-12-23, 506 race legs): upwind +9 %, beam reach +4 % (within), broad reach −11 %, **downwind −21 %**; no single wind error explains it; not the steady wake or waves with a passive sailor, likely the sailor moving the sail. Accepted (author): left to the player, no fixed force for it (`open-questions.md` 27). Final benchmarks (author, 2026-12-23): the two film tests (10, 11) and this one (12).
- Video gybe (`GybeVideoTest`, 2026-12-23): 0/4 within its margins: 23 % slow on the run, 34 % fast after the rounding (`results-log.md`).
- Video tack: its waves are held as read from the video (`TackVideoWaves`, `GerstnerWaveController.HoldWaves`), so one run repeats exactly; one sure run with a wide margin rather than averages over seeds (author, 2026-12-23).
- `docs/open-questions.md` takes only faults with evidence (a disagreement with a reference, missing physics, or never compared), no impressions (author, 2026-12-23). Item numbers there are fixed.
- Ungraded speeds: 12 kn 90° +13 %, 9 kn 90° about −9 % (the sail is on its ORC table, leave it), 18 to 20 kn reaches at 105 to 120° up to +10 % over race fleets (hull drag above the tank's 9 kn is extrapolated).
  General hull on the Delft hulls, panel wave drag and OpenFOAM numbers: `docs/open-questions.md` (items 12, 17), `hydrodynamics.md`, `openfoam-method.md`.

- GPU water solver (`Assets/Experiments/GpuFlow/`, `docs/gpu-flow.md`, skill `boat-gpu-flow`): the author wants it developed (2026-12-14). Passes known-answer checks, hulls float,
  `hold=1` / `full=1` runs feed the hull force matrix idea; nothing feeds the sim. Details and numbers: `docs/gpu-flow.md` and `docs/open-questions.md` (item 18).

## Working rules
- The author is curious about the physics: explain models plainly and say what is measured, fitted or assumed.
- Speed up tests by cutting or reusing steps, keeping the boat visible in real time.
- Modelling or benchmark changes: update `CHANGELOG.md` and the matching doc; dated findings go in `results-log.md`.
- Always commit and push finished work to `main` without asking; no branches (the author reverts if needed). Check
  what goes in first (`boat-record-change`). Keep `.meta` files with their assets.
- The repo is public: no third-party papers or media (`ResearchMaterial/` stays ignored), no personal data or tokens.
  Unity's process arguments contain an access token, so do not print them.

## Keeping this file current
- Update it as part of the same change when a line here turns out wrong or goes stale (versions, script order, test
  flags, baseline results with their date, open issues), or when a later session needs a new fact or the author states
  a lasting preference. Mention the edit in your reply.
- Only write what was checked. Replace or delete old lines instead of appending; keep it under about 60 lines and put
  detail in `docs/` and procedures in skills.
