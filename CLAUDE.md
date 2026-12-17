# AI context

ILCA 7 dinghy sailing physics simulation. Unity 6000.6.10f1, URP, macOS.
Docs: `docs/design-principles.md` (the aims: general physics before a Laser match), `physics-overview.md` (every model with its basis), `architecture.md` (folders, assemblies, script order), `evidence-ledger.md` (what each check proves, per boat; the patch list),
`hydrodynamics.md`, `sail-model.md`, `seabed.md`, `gpu-flow.md` (experiment: water solver on the GPU, not in the sim), `test-suite.md` (how tests work), `results-log.md` (dated findings),
`open-questions.md`, `openfoam-method.md` (offline CFD runs, budget, correction idea); `CHANGELOG.md`.

## Layout
- Code in `Assets/Simulation/`: `Boat/` (mass, `BoatSettings`), `Air/` (sail, boom, cloth, wind drag), `Water/` (hull, foils, added
  mass), `Environment/` (wind, sea), `Controls/` (keys, `AutoSailor`), `Levels/` (courses, races), `Menu/` (start menu),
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
  the tank in place of theory. Delft: drag, lift, pitch against speed. ILCA: upright drag = tank (a
  calibration); heel and leeway side force, drag and yaw from OpenFOAM (`ILCA7_hull_cfd.csv`, on; `openfoam-method.md` §5c) or the
  GPU solver matrix (`ILCA7_hull_gpu.csv`, the switch: tried and set back 2026-12-15 by the author, `gpu-flow.md`). Both unchecked.
- Hull Model (SimulationSettings): General (default since 2026-12-08, author's choice: from the mesh and thin-ship
  theory, any hull; bow up 1° early at 5 to 7 kn; `hydrodynamics.md` §7) or Tank (Laser tank data, kept for comparison).
- All-up 167 kg (80 kg sailor, 5 kg clothing). Depowering: sheet, Flat (E / Q), Twist (C / Z). Windage is modelled.
- Hand steering keeps the rudder within its blade's stall (first lift peak) for the flow it meets (`FoilForces.RudderStallRange`,
  10° always allowed); tests set the rudder themselves.
- The sail luffs between 10° and 0° of attack (chosen) and refills with a 0.3 s time constant (assumed).
- `Assets/Resources/SimulationSettings.asset` (wing/cloth sail, buoyancy mode) overrides the components at Play.
- Seabed (2026-12-09, `seabed.md`): a Terrain read as depth; the boat can ground, shallow water is tinted, the waves
  ignore the depth (shoaling, breaking, refraction removed 2026-12-09). Sample island north of the start (z ≥ 150 m); the test suite switches the Seabed off.
- Wind Speed is the same at every height (gradient removed 2026-12-05 by the author's choice), shown in knots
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
- Run tests headless (author's rule since 2026-12-14): build the player in Unity (`Tools > Boat > Tests > Build
  Headless Player`, again after any change under `Assets/`), then `tools/run_headless.sh` (`docs/test-suite.md`). Use the
  visible Editor only when the author wants to watch, and for probes and hand sailing, which headless does not cover.
- Start tests only through the start menu (boat > Tests), `Tools > Boat > Tests`, or a number in `TestResults/run_suite.flag` and Play:
  1 all, 2 hydrostatics, 3 sail aero, 4 both buoyancy modes, 5 hydrodynamics, 6 speed, 7 tack, 8 speed variants
  (7 and 8 ungraded), 9 tack comparison with an ILCA 7 study. Probes and held-boat forces have their own menu items. Delft series
  (independent, graded 2026-12-17): `tools/run_headless.sh DelftSeries`, or 7 in `run_dsyhs.flag`.
- Do not edit files under `Assets/` while in Play. `Logs/Editor.log` holds an access token: do not print it.
- Baseline, 2026-12-17 headless, **every derivative check within 5 % of its reference** (the author's one rule, set after the first runs; `TestGrade.DerivativeLimit`,
  `docs/evidence-ledger.md`; zero-crossing references read as that file says). **Assertive** (a spec, a symmetry): 100 % in every test. **Derivative**
  (data through the model; bracket = the old hand-set limits): hydrostatics 84.6 % (48/57; tuned 85.6, iterated 88.8, untouched Taylor 24.5) [90.9], sail aero 88.5 % (27/30, tuned) [90.6],
  hydrodynamics 34.9 % (0/2: tow 6.1 %, trim 1.05°, tuned) [49.9], speed 73.5 % (8/13, iterated) [88.0], tack comparison 36.0 % (2/7: Semb 1/5 (the helm only), Clark settling time 1/1 untouched, tack turn 0/1) [81.5],
  Delft series 9.5 % (0/13, untouched, own run) [42.2], SMS appended tow 40.1 % (1/7) [80.5]. Grades before and after the rule are not comparable.
- Only derivative checks marked untouched are validation; the others (tuned to, iterated against) are calibration, so do not
  call them that. Assertive checks (a spec, a symmetry) say nothing about the physics. Delft series (2026-12-17, four hulls): bow up 1.7 to 2.1° too early on three hulls,
  force +14 to +51 % at the hump on deep hulls (`results-log.md`).
- Hull shape is fitted to every hydrostatics check (`Blender/archive/hull_lines_2026-12-07b/`), to the old limits (the 5 % rule now
  misses 9 of 57). Sailor Reaction (`BoatMassModel`, off): with it on the tack comparison falls (more sideways slide).

## Open (detail: `docs/open-questions.md`)
- SMS: no crew weight or reefing (`docs/open-questions.md`). A force ceiling or size meant for the dinghy can cut or
  starve a bigger boat (found with `SailCloth.maxBoatForce` and `Windage`'s mast sizes, 2026-12-16).
- General hull model, accepted limit (2026-12-17, `docs/hydrodynamics.md`): thin-ship theory on dinghy beams gives about 1.7 times the tank's
  pitch moment (bow up 1.7 to 2.1° too early on three Delft hulls) and +14 to +51 % hump drag; both boats take their hull forces from tables.
- Speed 0 to 7 % below Day (table off: 1 to 7 %, General hull +11 to 16 % drag at the hump); 12 kn beam reach
  14 % above its measured point; the tack grade moves with the test sailor's trim and its roll after the tack (foil lift lag off for that); one ungraded flat tack still nearly
  stops and slides sideways; weather helm 4.3° at 12° heel against a weak 3.3°; irons and knockdowns by hand; motions in
  waves unvalidated; the author doubts the 14 kn+ wind results. General hull on DSYHS Sysser 1 (independent, `DsyhsTowTest`,
  2026-12-10): Michell wave drag 1.3 to 5× the tank's, hump early. With keel and rudder (2026-12-11): side force right
  upright, +20 to 24 % heeled, its centre: the hull's slender-body couple is the cause; with CFD hull numbers (couple x0.54, net side force) the full-size Delft is 0.54 m forward upright and 0.1 to 0.35 m aft heeled (with the CFD heel yaw moment too), side force 1.00 of the tank's upright and 16 to 21 % high heeled since the hull's own net side force was set to 0 (2026-12-17; the keel carry-over already holds the hull's lift; the slender-body side lift is not the cause); tow force with leeway −8 % (rms 12 %) since the carry-over span (2026-12-16; was +16 %, up to 2.4×).
  Wave drag: `tools/panel_wave.py` (offline panels, 2026-12-11) beats Michell on six Delft hulls, worse on the ILCA, unusable planing; not in the sim.
  OpenFOAM (`tools/openfoam`, 2026-12-14): ILCA 6 kn pressure drag 74 to 79 N on even 31k to 59k grids run 6000 iterations (tank residuary 72.5); vertical force 11 to 27 % under the weight (unexplained). Fine grids stopped too early, grid convergence unknown (`openfoam-method.md` §5).
  OpenFOAM on Delft Sysser 1 at 10 m (2026-12-12, 77k-cell grid, tank pose): pressure drag -15 / -9 / +11 / +11 % at Froude 0.3 / 0.4 / 0.5 / 0.6, vertical force within 8 % of the weight; Froude 0.2 +223 N too high (cause not found); at Froude 0.4 drag 1345 / 1466 / 1402 N on 24k / 77k / 188k cells (tank 1619).

- GPU water solver (`Assets/Experiments/GpuFlow/`, `docs/gpu-flow.md`, skill `boat-gpu-flow`): the author wants it
  developed (2026-12-14). Passes known-answer checks; hulls float (`free=1`); `hold=1` keeps one at a tank's measured pose for the data set (author, 2026-12-15; ILCA held 3 to 9 kn: drag 0.6 to 1.5 of the tank, lift half the weight from 6 kn; `IlcaHeldFactor` corrects its drag, rms 15.5 N). `full=1` (whole hull) allows `heel=` and `leeway=`, for a hull force matrix (author's plan). Drag is corrected by cell size (`DragFactor`) and speed (`SpeedFactor`, one formula with Lwl/vol^(1/3), 2026-12-15): Delft Fn 0.3 to 0.6 within 4 %, ILCA only 5.5 to 6 kn (no balance point above 6 kn, author's limit; wave drag below the noise under 5.5 kn). The free ILCA, also in the real tank's 1:1 box, sinks 21 to 23 mm and trims 3.6° bow up (tank 5 mm, 1.86°; drag 90 to 170 N; the centre of mass is the paper's, the detailed hull gives the same, the stern lacks lift; the water behind the transom is a wet pool, but forcing an air pocket there makes trim worse, 5.9°) while the free Delft Sysser 1 floats
  within 10 to 30 % of the tank's sinkage and trim, drag within 10 % of the tank at Froude 0.3, 0.4, 0.5 on 15 cm cells; nothing feeds the sim.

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
