# Limitations: draft for the thesis (2026-12-19)

Draft from `docs/open-questions.md` and `docs/evidence-ledger.md`, written to be rewritten in the author's own words. Every number is from the test results in `TestResults/` as of commit 6df7f67 (2026-12-19). The thesis goal is one reference boat, the ILCA 7, within ±5 % of reality.

## 1. What was validated, and how strongly

- **Hull, mass and rig geometry.** The mesh and masses reproduce Day (2017) and published ILCA figures (54 hydrostatic checks). These were tuned to, so they show that the model reproduces its own sources, not that it is independently right.
- **Upright resistance 2 to 9 kn.** Built from tank data and tuned to it; the sim still misses its own data by 6.1 % (and 1.05° in trim).
- **Speed against Day's prediction, flat water.** Of the 13 graded legs, 9 are within 5 %. Upwind: 6 kn −2 %, 9 kn −1 %, 12 kn −7 %, 15 kn +1 %. The sailor in the test is automatic and steady.
- **Rudder force.** Within 2 to 4 % of Finn rudder tank data (another class, a larger blade).
- **Hiking moment.** 783 N·m at full hike for an 85 kg sailor, against Taylor's 712 ± 38 N·m at 79.4 kg (762 N·m scaled). Adjusted until it matched.
- **Tack comparison.** 2 of 7 checks within limits (46.9 %). Exit speed ratio is 0.85 against the study's 0.92. The grade depends on the test sailor, so it grades the sailor too.

How limits were handled: some checks are marked "iterated against", "tuned to" or "untouched". Limits for the strong-wind legs were fixed before the hull-drag correction was made, and the graded Delft series tow test was removed because the general hull model is not designed to accept hulls that are not fitted to tank data and CFD.

## 2. Known errors, with the best explanation so far

- **Reaching is too fast (12 kn, 90°: 8.37 kn against 7.36 measured, +14 %).** Ruled out by tests: sail coefficients (the sim's sail sits on the ORC 2013 table at the operating point), heeling and righting moment (606 N·m heeling against 783 N·m full hike), waves (take 0.22 kn), sail area, hiking. Reducing the sail's power by 13 to 15 % reproduces the measured speed. A real sailor would depower in gusts and waves; the simulated sailor does not. This part of the gap is therefore partly a result of flat water, steady wind and a perfect sailor. It is not proven.
- **Strong wind (18 to 20 kn).** Hull drag above the tank's last point (9 kn) is a guess: it grows with speed squared. This brought two of four graded legs inside the limits. The 20 kn, 120° leg is still about 13 % above the race-fleet median. No Laser drag data above 9 kn exists to check it.
- **No surfing or pumping.** Downwind speeds in waves cannot be graded (measured 150° is 35 % above Day's flat-water prediction; sim waves give +11 %).
- **Weather helm too strong** (4.2° against the study's 3.3° ± 0.17). The Munk couple was tested and ruled out (helm unchanged with it off). The leading hypothesis, untested, is heel-induced yaw from friction and wave-drag forces acting off-centre on the heeled hull.
- **Tack exit and recovery slow.** Wind drag is the biggest loss. Time back to 80 % of entry speed is 8.5 s against 7.6 s.
- **12 kn upwind −7 %.** Within the uncertainty of the chain, not explained.
- **Foils.** Upright foil drag is 20 to 30 % low (no thickness or interference drag). Heeled keel side force is 16 to 21 % high on the Delft hull.

## 3. Chosen, not measured

Heel limit of 8° and the sailor's hiking gains; the roll tack's gains; foil dynamic stall cap; sail luffing range; plate force below 30° of attack; the sailor's seat position; damping ratios; mast bend load. These are listed in open question 22. The thin-ship hull model's limits (pitch about 1.7 times the tank value, hump drag early) are accepted: the ILCA 7 uses force tables, and only a panel method would change the general model.

## 4. Not covered

Crew weight and reefing for the larger SMS boat, shallow-water physics, wave-motion validation, and the CFD and GPU solvers (they feed nothing in the sailing model). The sail's real power at 60 to 150° apparent wind has no published Laser data (see `docs/research/sail-reaching-data-search-2026-12-19.md`).

## Sentences to check before using

- "The limits were fixed before the correction" is true for the strong-wind legs only; the other graded checks were iterated against.
- "Within ±5 % of reality" is met for 9 of 13 graded speeds against Day's calculation, but Day is itself a calculation, not a measurement.
