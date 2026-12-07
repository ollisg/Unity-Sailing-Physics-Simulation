# AI context

ILCA 7 dinghy sailing physics simulation. Unity 6000.6.10f1, URP, macOS. Code in `Assets/Simulation/`.
Details: `docs/` (`physics-overview` lists every model, `architecture`, `test-suite`, `hydrodynamics`, `sail-model`), `CHANGELOG.md`.

## Physics
- One boat Rigidbody, 0.02 s step. Script order matters: BoomRig -200, SailCloth -150, BoatMassModel -100,
  HullBuoyancy -50, FoilForces -40, Windage -35, HullHydrodynamics -30, AddedMass 10000 (solves added mass last).
- All-up 167 kg (80 kg sailor, 5 kg clothing). Depowering: sheet, Flat (E / Q), Twist (C / Z). Windage is modelled.
- The sail luffs between 10° and 0° of attack (chosen) and refills with a 0.3 s time constant (assumed).
- `Assets/Resources/SimulationSettings.asset` (wing/cloth sail, buoyancy mode) overrides the components at Play.
- Wind Speed is the same at every height (gradient removed 2026-12-05 by the author's choice), shown in knots
  (`[Knots]`, HUD), stored and used in m/s. Benchmarks are mostly in knots.
- `SailWing.cs` and `BuoyancyTests/reference/fit_sail_wing.py` hold the same force law: change both.

## Skills
- Procedures live in `.claude/skills/`: use `boat-tests` (run and compare), `boat-model-change` (change or investigate
  physics), `boat-add-test` (new check or probe), `boat-record-change` (changelog, docs, commit) before such work.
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
- Always run tests in the foreground: Unity in front on screen where the author can watch (take full-screen control;
  no background app control, no headless or batch runs).
- Start tests only through `Tools > Boat > Tests`, or a number in `BuoyancyTests/run_suite.flag` and Play:
  1 all, 2 hydrostatics, 3 sail aero, 4 both buoyancy modes, 5 hydrodynamics, 6 speed, 7 tack, 8 speed variants
  (7 and 8 ungraded), 9 tack comparison with an ILCA 7 study. Probes and held-boat forces have their own menu items.
- Do not edit files under `Assets/` while in Play. `Logs/Editor.log` holds an access token: do not print it.
- Baseline grade (within limit). 2026-12-07, second hull-lines fit: hydrostatics 92.5 % (67/67), sail aero 96.0 %
  (52/52; tunnel 93.3 %), hydrodynamics 97.3 % (11/11), speed 95.3 % (17/17), tack comparison 56.0 % (2/5, gentler test
  sailor; 57.5 % before). Earlier hulls: `Blender/backup/`.
- Hull shape is fitted to every hydrostatics check (offline grader `Blender/archive/hull_lines_2026-12-07b/`); Cp, Cm,
  the 7.5° heel moment and the trim at rest (0.72° bow up, 0.47° from the transom-touching 0.25°, limit 0.5°) each sit
  near 0.95 of their limits. Masses checked against Day's swing test; the sailor's seat is assumed (`docs/test-suite.md`).
- Fixed 2026-12-07: hydrostatics sometimes read 83 to 85 % (displaced volume +2.6 %): the boat still drifted at rest and
  the hull's low-speed squat pulled it down; the static stage now stops the boat first (report shows the drift).
- Sailor Reaction (`BoatMassModel`, off) conserves momentum. With the body's top speed and gentler test sailors
  (2026-12-07) speed holds 17/17 with it on, but the tack comparison falls (56.0 to 51.0 %; more sideways slide). The tack grade
  swings 51 to 85 % with the test sailor's gains alone (`docs/test-suite.md`): it grades the test sailor too.
- Most checks are calibration (models were built or fitted from the same data). Do not call it validation.
- Open: knockdowns in 16 kn and more and tacking, by hand. A hand tack at 16 kn stuck in irons (2026-12-07); hand tacks
  are recorded in `BuoyancyTests/hand_tacks.csv` (`HandTackLogger`, not in git). From the first six: rudder at 50 to 60°
  barely turned the boat (limit now 35°). Split: the moment resisting at head to wind is the sail's (it refills with the
  sheet in and turns the bow back up at no speed), not the hull's. Backing the sail (J / L) turns it out of irons, going backwards fast (`docs/test-suite.md`).
  Slow after the tack (`AccelProbe`, 2026-12-07): from 0.5 kn at 25° the boat slides sideways (leeway 49°, board stalled)
  and needs 10.3 s to 80 % (7.1 s from 1 kn at 45°); luffing, foil stall angle and the sheet are not the cause.
- Tack comparison at the study's 17.9 kn (author's choice). Uniform wind put the approach in a slow, high state (3.1 kn,
  7.5° leeway, 47.6 %); the hull carry-over of board lift (Day's method) took it out: 4.0 kn, 79.7 %, helm 4.05°.
  Rigidbody angular damping 0 (was 0.05): 83.8 %. With the shell hull (yaw 136, was 215 kg·m²) the course over
  ground changes 99° and the grade is 65.2 %. Not a steering overshoot (the bow peaks 4 to 5° past the new course): the
  boat nearly stops and slides sideways with the board stalled (2026-12-07, `docs/test-suite.md`).
  Force split (2026-12-05, 2026-12-07): wind on hull, mast and sailor and the centreboard each cost about 1 kn up to head
  to wind; without wind drag in the turn the exit / entry ratio is 0.69 (0.50; study 0.92). Momentum balances within 2 %.
  A scripted roll tack was tried and not kept: the test sailor crosses too slowly (`docs/test-suite.md`).
- Open: luffing range. 0 to 15 / 20° were tried (with the gradient): the tack comparison fell to 67 / 20 %.
- Open: helm probe (14 kn, uniform wind, 2026-12-05): at 20° heel (45° and 70° off the wind) and 30° the boat rounds up
  and stalls with full rudder; with the gradient 20° held. Carry-over off changes neither (`docs/test-suite.md`).
  The wing keeps its side force as the boat heads up with the sheet held (luffing range chosen).
- Open: against Day (2017) every leg is 2 to 9 % slow (6 and 12 kn upwind 9 %); wind drag is a third to half of the
  sail's drive upwind (Day's own method, so not the gap to Day; hull topsides are half of it; cross-flow
  hull drag, a diagnostic variant, gives +0.16 / +0.45 kn at 9 / 15 kn). Reaching 12 kn at 120° is 26 % below the measured 8.2 kn (waves there), slower than at 90°.
  Planing legs (15, 18 kn) reach 9.5 to 10.1 kn with the bow up only 0.3 to 1.2° (`docs/test-suite.md`).
- Assumed: hull-shape heel stiffness changes with speed; heel lowers friction only (its gain is an upper bound).
- Open: weather helm (quote with its sweep range, 14 kn 13° heel: 3.6°, carry-over off 3.7°; sweep 1.3 to 4.6 with the gradient) has one weak on-water target (3.3° ± 1.1; sim 4.05° at 40° off the wind since the carry-over, 0.8° with the gradient). Downwind sail yaw moment is 2 to 4x the
  tunnel's, whose yaw moment disagrees with its own roll and pitch: not a target. Hand calculation: `BuoyancyTests/reference/yaw_balance.py`.
- Open: large speed swings in waves (wave slope, wave Height Scale = 1). Motions in waves are unvalidated.

## Working rules
- The author is curious about the physics: explain models plainly and say what is measured, fitted or assumed.
- Speed up tests by cutting or reusing steps, keeping the boat visible in real time.
- Modelling or benchmark changes: update `CHANGELOG.md` and the matching doc.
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
